using System.Text.Json;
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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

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
        var now = DateTimeOffset.UtcNow;
        var seq = await db.DocumentSequences.FirstOrDefaultAsync(
            x => x.TenantId == tenantId && x.SequenceKey == sequenceKey,
            ct);

        if (seq is null)
        {
            seq = new DocumentSequenceEntity
            {
                TenantId = tenantId,
                SequenceKey = sequenceKey,
                CurrentValue = 1,
                UpdatedAtUtc = now
            };
            db.DocumentSequences.Add(seq);
        }
        else
        {
            seq.CurrentValue += 1;
            seq.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);
        return seq.CurrentValue;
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
}
