using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Distribution.Application;
using NERP.Modules.Distribution.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for distribution.* tables (Wave DB-2):
/// atomic distribution.document_sequences, vehicles, routes, dispatch_manifests,
/// proof_of_deliveries, and platform.outbox_messages.
/// </summary>
public sealed class PostgresDistributionRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IDistributionRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> NextManifestNumberAsync(Guid tenantId, int year, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        var seq = await strategy.ExecuteAsync(async () =>
        {
            await db.Database.OpenConnectionAsync(ct);
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = """
                INSERT INTO distribution.document_sequences (tenant_id, doc_type, fiscal_year, last_number)
                VALUES (@tid, 'DSP', @fy, 1)
                ON CONFLICT (tenant_id, doc_type, fiscal_year)
                DO UPDATE SET last_number = distribution.document_sequences.last_number + 1
                RETURNING last_number;
                """;
            AddParam(cmd, "@tid", tenantId);
            AddParam(cmd, "@fy", year);
            var result = await cmd.ExecuteScalarAsync(ct);
            return Convert.ToInt64(result);
        });
        return $"DSP-{year}-{seq:D6}";
    }

    public async Task<VehicleRecord?> GetVehicleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionVehicles.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<VehicleRecord?> GetVehicleByPlateAsync(Guid tenantId, string plateNumber, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(plateNumber)) return null;
        var norm = plateNumber.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionVehicles.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.PlateNumber.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<VehicleRecord>> ListVehiclesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionVehicles.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.PlateNumber)
            .ToListAsync(ct);
    }

    public async Task SaveVehicleAsync(VehicleRecord vehicle, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.DistributionVehicles.AsNoTracking()
            .AnyAsync(x => x.TenantId == vehicle.TenantId && x.Id == vehicle.Id, ct);
        if (!exists) db.DistributionVehicles.Add(vehicle);
        else db.DistributionVehicles.Update(vehicle);
        await db.SaveChangesAsync(ct);
    }

    public async Task<RouteRecord?> GetRouteByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionRoutes.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<RouteRecord?> GetRouteByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionRoutes.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<RouteRecord>> ListRoutesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionRoutes.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task SaveRouteAsync(RouteRecord route, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.DistributionRoutes.AsNoTracking()
            .AnyAsync(x => x.TenantId == route.TenantId && x.Id == route.Id, ct);
        if (!exists) db.DistributionRoutes.Add(route);
        else db.DistributionRoutes.Update(route);
        await db.SaveChangesAsync(ct);
    }

    public async Task<DispatchManifestRecord?> GetManifestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.DistributionManifests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        return r is null ? null : ToManifest(r);
    }

    public async Task<IReadOnlyList<DispatchManifestRecord>> ListManifestsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.DistributionManifests.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.DispatchedAtUtc)
            .ToListAsync(ct);
        return rows.Select(ToManifest).ToList();
    }

    public async Task<IReadOnlyList<DispatchManifestRecord>> ListActiveManifestsByVehicleAsync(Guid tenantId, Guid vehicleId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.DistributionManifests.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.VehicleId == vehicleId && x.Status == ManifestStatus.Dispatched)
            .ToListAsync(ct);
        return rows.Select(ToManifest).ToList();
    }

    public async Task SaveManifestAsync(DispatchManifestRecord manifest, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.DistributionManifests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == manifest.TenantId && x.Id == manifest.Id, ct);
        var row = new DispatchManifestRow
        {
            Id = manifest.Id,
            TenantId = manifest.TenantId,
            WarehouseId = manifest.WarehouseId,
            VehicleId = manifest.VehicleId,
            RouteId = manifest.RouteId,
            ManifestNumber = manifest.ManifestNumber,
            DriverName = manifest.DriverName,
            TotalWeightKg = manifest.TotalWeightKg,
            TotalVolumeM3 = manifest.TotalVolumeM3,
            StopsJson = JsonSerializer.Serialize(manifest.Stops, JsonOptions),
            Status = manifest.Status,
            DispatchedAtUtc = manifest.DispatchedAtUtc,
            Version = manifest.Version
        };
        if (existing is null)
        {
            db.DistributionManifests.Add(row);
        }
        else
        {
            db.DistributionManifests.Update(row);
            db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task SavePodAsync(ProofOfDeliveryRecord pod, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.DistributionPods.AsNoTracking()
            .AnyAsync(x => x.TenantId == pod.TenantId && x.Id == pod.Id, ct);
        if (!exists) db.DistributionPods.Add(pod);
        else db.DistributionPods.Update(pod);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProofOfDeliveryRecord>> ListPodsByManifestAsync(Guid tenantId, Guid manifestId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DistributionPods.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ManifestId == manifestId)
            .OrderBy(x => x.DeliveredAtUtc)
            .ToListAsync(ct);
    }

    public async Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.OutboxMessages.Add(new OutboxRecordEntity(
            message.Id, message.TenantId, message.EventType, message.PayloadJson,
            message.CorrelationId, message.OccurredAtUtc, message.AttemptCount,
            message.ProcessedAtUtc, message.LastError));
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
            r.Id, r.TenantId, r.EventType, r.PayloadJson, r.CorrelationId,
            r.OccurredAtUtc, r.AttemptCount, r.ProcessedAtUtc, r.LastError)).ToList();
    }

    private static DispatchManifestRecord ToManifest(DispatchManifestRow r) =>
        new(
            r.Id, r.TenantId, r.WarehouseId, r.VehicleId, r.RouteId, r.ManifestNumber, r.DriverName,
            r.TotalWeightKg, r.TotalVolumeM3,
            JsonSerializer.Deserialize<List<ManifestStopItem>>(r.StopsJson, JsonOptions) ?? [],
            r.Status, r.DispatchedAtUtc, r.Version);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
