using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Shared fail-closed EF Core 8 + Npgsql document, sequence, and outbox store backed by
/// platform.module_documents, platform.document_sequences, and platform.outbox_messages
/// (all protected by PostgreSQL 16 FORCE ROW LEVEL SECURITY).
/// </summary>
public sealed class PostgresDocumentStore(IDbContextFactory<NerpPostgresDbContext> factory)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };
        opts.Converters.Add(new ReadOnlySetJsonConverterFactory());
        return opts;
    }

    public async Task<T?> GetByIdAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        string entityId,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.ModuleDocuments.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.TenantId == tenantId
                     && x.ModuleName == moduleName
                     && x.EntityType == entityType
                     && x.EntityId == entityId,
                ct);
        return row is null ? null : Deserialize<T>(row.PayloadJson);
    }

    public async Task<T?> GetByNaturalKeyAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        string naturalKey,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.ModuleDocuments.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.TenantId == tenantId
                     && x.ModuleName == moduleName
                     && x.EntityType == entityType
                     && x.NaturalKey == naturalKey,
                ct);
        return row is null ? null : Deserialize<T>(row.PayloadJson);
    }

    public async Task<T?> GetGlobalByNaturalKeyAsync<T>(
        string moduleName,
        string entityType,
        string naturalKey,
        CancellationToken ct = default) where T : class
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.ModuleDocuments.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ModuleName == moduleName
                     && x.EntityType == entityType
                     && x.NaturalKey == naturalKey,
                ct);
        return row is null ? null : Deserialize<T>(row.PayloadJson);
    }

    public async Task<List<T>> ListAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var payloads = await db.ModuleDocuments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ModuleName == moduleName && x.EntityType == entityType)
            .Select(x => x.PayloadJson)
            .ToListAsync(ct);
        return payloads.Select(Deserialize<T>).OfType<T>().ToList();
    }

    public async Task<List<T>> ListByParentAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        string parentId,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var payloads = await db.ModuleDocuments.AsNoTracking()
            .Where(x => x.TenantId == tenantId
                        && x.ModuleName == moduleName
                        && x.EntityType == entityType
                        && x.ParentId == parentId)
            .Select(x => x.PayloadJson)
            .ToListAsync(ct);
        return payloads.Select(Deserialize<T>).OfType<T>().ToList();
    }

    public async Task UpsertAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        string entityId,
        T value,
        string? naturalKey = null,
        string? parentId = null,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("TenantId is required for PostgreSQL RLS persistence.");
        }

        var json = JsonSerializer.Serialize(value, JsonOptions);
        var now = DateTimeOffset.UtcNow;

        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.ModuleDocuments.FirstOrDefaultAsync(
            x => x.TenantId == tenantId
                 && x.ModuleName == moduleName
                 && x.EntityType == entityType
                 && x.EntityId == entityId,
            ct);

        if (existing is null)
        {
            db.ModuleDocuments.Add(new ModuleDocumentEntity
            {
                TenantId = tenantId,
                ModuleName = moduleName,
                EntityType = entityType,
                EntityId = entityId,
                NaturalKey = naturalKey,
                ParentId = parentId,
                PayloadJson = json,
                UpdatedAtUtc = now
            });
        }
        else
        {
            existing.NaturalKey = naturalKey;
            existing.ParentId = parentId;
            existing.PayloadJson = json;
            existing.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Atomically locks a single document row (SELECT ... FOR UPDATE) inside a retry-safe transaction,
    /// invokes <paramref name="transform"/>, and persists the updated payload only when non-null.
    /// </summary>
    public async Task<bool> TryUpdateLockedAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        string entityId,
        Func<T, T?> transform,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty)
        {
            return false;
        }

        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var rows = await db.ModuleDocuments
                .FromSqlRaw(
                    """
                    SELECT * FROM platform.module_documents
                    WHERE tenant_id = {0} AND module_name = {1} AND entity_type = {2} AND entity_id = {3}
                    FOR UPDATE
                    """,
                    tenantId, moduleName, entityType, entityId)
                .ToListAsync(ct);
            var row = rows.FirstOrDefault();

            if (row is null)
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            var current = Deserialize<T>(row.PayloadJson);
            if (current is null)
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            var next = transform(current);
            if (next is null)
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            row.PayloadJson = JsonSerializer.Serialize(next, JsonOptions);
            row.UpdatedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        });
    }

    public async Task InsertAppendOnlyAsync<T>(
        Guid tenantId,
        string moduleName,
        string entityType,
        string entityId,
        T value,
        string duplicateMessage,
        string? naturalKey = null,
        string? parentId = null,
        CancellationToken ct = default) where T : class
    {
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("TenantId is required for PostgreSQL RLS persistence.");
        }

        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.ModuleDocuments.AsNoTracking().AnyAsync(
            x => x.TenantId == tenantId
                 && x.ModuleName == moduleName
                 && x.EntityType == entityType
                 && x.EntityId == entityId,
            ct);

        if (exists)
        {
            throw new InvalidOperationException(duplicateMessage);
        }

        db.ModuleDocuments.Add(new ModuleDocumentEntity
        {
            TenantId = tenantId,
            ModuleName = moduleName,
            EntityType = entityType,
            EntityId = entityId,
            NaturalKey = naturalKey,
            ParentId = parentId,
            PayloadJson = JsonSerializer.Serialize(value, JsonOptions),
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(ct);
    }

    public async Task<long> NextSequenceAsync(Guid tenantId, string sequenceKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("TenantId is required for PostgreSQL sequence generation.");
        }

        await using var db = await factory.CreateDbContextAsync(ct);
        var values = await db.Database
            .SqlQueryRaw<long>(
                """
                INSERT INTO platform.document_sequences (tenant_id, sequence_key, current_value, updated_at_utc)
                VALUES ({0}, {1}, 1, NOW())
                ON CONFLICT (tenant_id, sequence_key)
                DO UPDATE SET current_value = platform.document_sequences.current_value + 1, updated_at_utc = NOW()
                RETURNING current_value AS "Value"
                """,
                tenantId,
                sequenceKey)
            .ToListAsync(ct);

        return values[0];
    }

    public async Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.OutboxMessages.Add(new OutboxRecordEntity(
            message.Id,
            message.TenantId,
            message.EventType,
            message.PayloadJson,
            message.CorrelationId,
            message.OccurredAtUtc,
            message.AttemptCount,
            message.ProcessedAtUtc,
            message.LastError));
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.OutboxMessages.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.OccurredAtUtc)
            .ToListAsync(ct);

        return rows.Select(r => new OutboxMessage(
            r.Id,
            r.TenantId,
            r.EventType,
            r.PayloadJson,
            r.CorrelationId,
            r.OccurredAtUtc,
            r.AttemptCount,
            r.ProcessedAtUtc,
            r.LastError)).ToList();
    }

    private static T? Deserialize<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json, JsonOptions);

    private sealed class ReadOnlySetJsonConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) =>
            typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(IReadOnlySet<>);

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            var elementType = typeToConvert.GetGenericArguments()[0];
            var converterType = typeof(ReadOnlySetJsonConverter<>).MakeGenericType(elementType);
            return (JsonConverter)Activator.CreateInstance(converterType)!;
        }
    }

    private sealed class ReadOnlySetJsonConverter<T> : JsonConverter<IReadOnlySet<T>>
    {
        public override IReadOnlySet<T>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null;
            }

            var items = JsonSerializer.Deserialize<List<T>>(ref reader, options);
            if (items is null)
            {
                return null;
            }

            if (typeof(T) == typeof(string))
            {
                return (IReadOnlySet<T>)(object)new HashSet<string>((IEnumerable<string>)(object)items, StringComparer.Ordinal);
            }

            return new HashSet<T>(items);
        }

        public override void Write(Utf8JsonWriter writer, IReadOnlySet<T> value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var item in value)
            {
                JsonSerializer.Serialize(writer, item, options);
            }
            writer.WriteEndArray();
        }
    }
}
