using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Procurement.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for procurement.* tables (Wave DB-2):
/// atomic procurement.document_sequences, procurement.policies, purchase_requisitions,
/// purchase_orders + purchase_order_lines, goods_receipts, supplier_invoices,
/// purchase_returns, and platform.outbox_messages.
/// </summary>
public sealed class PostgresProcurementRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IProcurementRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default)
    {
        var normalized = docType.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        var seq = await strategy.ExecuteAsync(async () =>
        {
            await db.Database.OpenConnectionAsync(ct);
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = """
                INSERT INTO procurement.document_sequences (tenant_id, legal_entity_id, doc_type, fiscal_year, last_number)
                VALUES (@tid, @le, @doc, @fy, 1)
                ON CONFLICT (tenant_id, legal_entity_id, doc_type, fiscal_year)
                DO UPDATE SET last_number = procurement.document_sequences.last_number + 1
                RETURNING last_number;
                """;
            AddParam(cmd, "@tid", tenantId);
            AddParam(cmd, "@le", legalEntityId);
            AddParam(cmd, "@doc", normalized);
            AddParam(cmd, "@fy", fiscalYear);
            var result = await cmd.ExecuteScalarAsync(ct);
            return Convert.ToInt64(result);
        });
        return $"{normalized}-{fiscalYear}-{seq:D6}";
    }

    public async Task<ProcurementPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.ProcurementPolicies.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId, ct);
        if (row is not null)
        {
            return new ProcurementPolicy(row.TenantId, row.LegalEntityId, row.ApprovalThresholdAmount, row.PriceVarianceTolerancePercent, row.CurrencyCode);
        }

        var defaultPolicy = new ProcurementPolicy(tenantId, legalEntityId, 10_000_000m, 2.0m, "IDR");
        await SavePolicyAsync(defaultPolicy, ct);
        return defaultPolicy;
    }

    public async Task SavePolicyAsync(ProcurementPolicy policy, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.ProcurementPolicies.AsNoTracking()
            .AnyAsync(x => x.TenantId == policy.TenantId && x.LegalEntityId == policy.LegalEntityId, ct);
        var row = new ProcurementPolicyRow
        {
            TenantId = policy.TenantId,
            LegalEntityId = policy.LegalEntityId,
            ApprovalThresholdAmount = policy.ApprovalThresholdAmount,
            PriceVarianceTolerancePercent = policy.PriceVarianceTolerancePercent,
            CurrencyCode = policy.CurrencyCode,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        if (!exists) db.ProcurementPolicies.Add(row);
        else db.ProcurementPolicies.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveRequisitionAsync(PurchaseRequisition requisition, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.PurchaseRequisitions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == requisition.TenantId && x.Id == requisition.Id, ct);
        var row = new PurchaseRequisitionRow
        {
            Id = requisition.Id,
            TenantId = requisition.TenantId,
            LegalEntityId = requisition.LegalEntityId,
            BranchId = requisition.BranchId,
            DocNumber = requisition.DocNumber,
            Status = "SUBMITTED",
            Notes = requisition.Notes,
            LinesJson = JsonSerializer.Serialize(requisition.Lines, JsonOptions),
            CreatedBy = requisition.CreatedBy,
            CreatedAtUtc = requisition.CreatedAtUtc,
            Version = existing is null ? 0 : existing.Version + 1
        };
        if (existing is null)
        {
            db.PurchaseRequisitions.Add(row);
        }
        else
        {
            db.PurchaseRequisitions.Update(row);
            db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<PurchaseRequisition?> GetRequisitionAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.PurchaseRequisitions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        return r is null ? null : new PurchaseRequisition(
            r.Id, r.TenantId, r.LegalEntityId, r.BranchId, r.DocNumber,
            JsonSerializer.Deserialize<List<RequisitionLine>>(r.LinesJson, JsonOptions) ?? [],
            r.Notes, r.CreatedBy, r.CreatedAtUtc);
    }

    public async Task SavePurchaseOrderAsync(PurchaseOrder po, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var existing = await db.PurchaseOrders.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == po.TenantId && x.Id == po.Id, ct);
            var row = new PurchaseOrderRow
            {
                Id = po.Id,
                TenantId = po.TenantId,
                LegalEntityId = po.LegalEntityId,
                BranchId = po.BranchId,
                WarehouseId = po.WarehouseId,
                SupplierId = po.SupplierId,
                RequisitionId = po.RequisitionId,
                DocNumber = po.DocNumber,
                CurrencyCode = po.CurrencyCode,
                ExchangeRate = po.ExchangeRate,
                TotalAmount = po.TotalAmount,
                BaseTotalAmount = po.BaseTotalAmount,
                Status = po.Status,
                CreatedBy = po.CreatedBy,
                ApprovedBy = po.ApprovedBy,
                ApprovedAtUtc = po.ApprovedAtUtc,
                CloseReason = po.CloseReason,
                CreatedAtUtc = po.CreatedAtUtc,
                Version = po.Version
            };

            if (existing is null)
            {
                db.PurchaseOrders.Add(row);
            }
            else
            {
                db.PurchaseOrders.Update(row);
                db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
            }
            await db.SaveChangesAsync(ct);

            var oldLines = await db.PurchaseOrderLines
                .Where(l => l.TenantId == po.TenantId && l.PurchaseOrderId == po.Id)
                .ToListAsync(ct);
            if (oldLines.Count > 0)
            {
                db.PurchaseOrderLines.RemoveRange(oldLines);
                await db.SaveChangesAsync(ct);
            }

            for (var i = 0; i < po.Lines.Count; i++)
            {
                var line = po.Lines[i];
                db.PurchaseOrderLines.Add(new PurchaseOrderLineRow
                {
                    Id = Guid.NewGuid(),
                    TenantId = po.TenantId,
                    PurchaseOrderId = po.Id,
                    ProductId = line.ProductId,
                    OrderedQty = line.OrderedQty,
                    ReceivedQty = line.ReceivedQty,
                    InvoicedQty = line.InvoicedQty,
                    ReturnedQty = line.ReturnedQty,
                    UnitPrice = line.UnitPrice,
                    LineOrder = i
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<PurchaseOrder?> GetPurchaseOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.PurchaseOrders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        if (row is null) return null;

        var lines = await db.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.PurchaseOrderId == id)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        return ToPurchaseOrder(row, lines);
    }

    public async Task<IReadOnlyList<PurchaseOrder>> ListPurchaseOrdersAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.PurchaseOrders.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DocNumber)
            .ToListAsync(ct);
        if (rows.Count == 0) return [];

        var allLines = await db.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        var byPo = allLines.GroupBy(l => l.PurchaseOrderId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PurchaseOrderLineRow>)g.ToList());

        return rows.Select(r => ToPurchaseOrder(r, byPo.TryGetValue(r.Id, out var ls) ? ls : [])).ToList();
    }

    public async Task<GoodsReceipt?> GetGoodsReceiptByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.GoodsReceipts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        return r is null ? null : ToGoodsReceipt(r);
    }

    public async Task SaveGoodsReceiptAsync(GoodsReceipt grn, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.GoodsReceipts.AsNoTracking()
            .AnyAsync(x => x.TenantId == grn.TenantId && x.Id == grn.Id, ct);
        var row = new GoodsReceiptRow
        {
            Id = grn.Id,
            TenantId = grn.TenantId,
            LegalEntityId = grn.LegalEntityId,
            WarehouseId = grn.WarehouseId,
            PurchaseOrderId = grn.PurchaseOrderId,
            DocNumber = grn.DocNumber,
            IdempotencyKey = grn.IdempotencyKey.Trim(),
            LinesJson = JsonSerializer.Serialize(grn.Lines, JsonOptions),
            ReceivedBy = grn.ReceivedBy,
            ReceivedAtUtc = grn.ReceivedAtUtc
        };
        if (!exists) db.GoodsReceipts.Add(row);
        else db.GoodsReceipts.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SupplierInvoice?> GetSupplierInvoiceAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.SupplierInvoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        return r is null ? null : ToSupplierInvoice(r);
    }

    public async Task<SupplierInvoice?> GetSupplierInvoiceByNumberAsync(Guid tenantId, Guid poId, string supplierInvoiceNo, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(supplierInvoiceNo)) return null;
        var norm = supplierInvoiceNo.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.SupplierInvoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.PurchaseOrderId == poId && x.SupplierInvoiceNo.ToUpper() == norm, ct);
        return r is null ? null : ToSupplierInvoice(r);
    }

    public async Task SaveSupplierInvoiceAsync(SupplierInvoice invoice, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SupplierInvoices.AsNoTracking()
            .AnyAsync(x => x.TenantId == invoice.TenantId && x.Id == invoice.Id, ct);
        var row = new SupplierInvoiceRow
        {
            Id = invoice.Id,
            TenantId = invoice.TenantId,
            LegalEntityId = invoice.LegalEntityId,
            PurchaseOrderId = invoice.PurchaseOrderId,
            SupplierId = invoice.SupplierId,
            DocNumber = invoice.DocNumber,
            SupplierInvoiceNo = invoice.SupplierInvoiceNo.Trim(),
            CurrencyCode = invoice.CurrencyCode,
            ExchangeRate = invoice.ExchangeRate,
            TotalAmount = invoice.TotalAmount,
            BaseTotalAmount = invoice.BaseTotalAmount,
            PriceVariance = invoice.TotalPriceVariance,
            Status = invoice.Status,
            LinesJson = JsonSerializer.Serialize(invoice.Lines, JsonOptions),
            VarianceApprovedBy = invoice.VarianceApprovedBy,
            VarianceReason = invoice.VarianceReason,
            CreatedBy = invoice.CreatedBy,
            CreatedAtUtc = invoice.CreatedAtUtc
        };
        if (!exists) db.SupplierInvoices.Add(row);
        else db.SupplierInvoices.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PurchaseReturn?> GetPurchaseReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.PurchaseReturns.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        return r is null ? null : ToPurchaseReturn(r);
    }

    public async Task SavePurchaseReturnAsync(PurchaseReturn purchaseReturn, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.PurchaseReturns.AsNoTracking()
            .AnyAsync(x => x.TenantId == purchaseReturn.TenantId && x.Id == purchaseReturn.Id, ct);
        var row = new PurchaseReturnRow
        {
            Id = purchaseReturn.Id,
            TenantId = purchaseReturn.TenantId,
            LegalEntityId = purchaseReturn.LegalEntityId,
            WarehouseId = purchaseReturn.WarehouseId,
            PurchaseOrderId = purchaseReturn.PurchaseOrderId,
            DocNumber = purchaseReturn.DocNumber,
            TotalDebitAmount = purchaseReturn.TotalDebitAmount,
            CurrencyCode = purchaseReturn.CurrencyCode,
            Reason = purchaseReturn.Reason,
            LinesJson = JsonSerializer.Serialize(purchaseReturn.Lines, JsonOptions),
            CreatedBy = purchaseReturn.CreatedBy,
            CreatedAtUtc = purchaseReturn.CreatedAtUtc,
            IdempotencyKey = string.IsNullOrWhiteSpace(purchaseReturn.IdempotencyKey) ? null : purchaseReturn.IdempotencyKey.Trim()
        };
        if (!exists) db.PurchaseReturns.Add(row);
        else db.PurchaseReturns.Update(row);
        await db.SaveChangesAsync(ct);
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

    private static PurchaseOrder ToPurchaseOrder(PurchaseOrderRow r, IReadOnlyList<PurchaseOrderLineRow> lines) =>
        new(
            r.Id, r.TenantId, r.LegalEntityId, r.BranchId, r.WarehouseId, r.SupplierId, r.RequisitionId,
            r.DocNumber, r.CurrencyCode, r.ExchangeRate, r.TotalAmount, r.BaseTotalAmount, r.Status,
            lines.Select(l => new PurchaseOrderLine(l.ProductId, l.OrderedQty, l.ReceivedQty, l.InvoicedQty, l.ReturnedQty, l.UnitPrice)).ToList(),
            r.CreatedBy, r.ApprovedBy, r.ApprovedAtUtc, r.CloseReason, r.CreatedAtUtc, r.Version);

    private static GoodsReceipt ToGoodsReceipt(GoodsReceiptRow r) =>
        new(r.Id, r.TenantId, r.LegalEntityId, r.WarehouseId, r.PurchaseOrderId, r.DocNumber, r.IdempotencyKey,
            JsonSerializer.Deserialize<List<GoodsReceiptLine>>(r.LinesJson, JsonOptions) ?? [],
            r.ReceivedBy, r.ReceivedAtUtc);

    private static SupplierInvoice ToSupplierInvoice(SupplierInvoiceRow r) =>
        new(r.Id, r.TenantId, r.LegalEntityId, r.PurchaseOrderId, r.SupplierId, r.DocNumber, r.SupplierInvoiceNo,
            r.CurrencyCode, r.ExchangeRate, r.TotalAmount, r.BaseTotalAmount, r.PriceVariance, r.Status,
            JsonSerializer.Deserialize<List<SupplierInvoiceLine>>(r.LinesJson, JsonOptions) ?? [],
            r.VarianceApprovedBy, r.VarianceReason, r.CreatedBy, r.CreatedAtUtc);

    private static PurchaseReturn ToPurchaseReturn(PurchaseReturnRow r) =>
        new(r.Id, r.TenantId, r.LegalEntityId, r.WarehouseId, r.PurchaseOrderId, r.DocNumber, r.TotalDebitAmount,
            r.CurrencyCode, r.Reason,
            JsonSerializer.Deserialize<List<PurchaseReturnLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.IdempotencyKey);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
