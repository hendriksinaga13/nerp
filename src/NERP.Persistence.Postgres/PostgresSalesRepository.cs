using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for sales.* tables (Wave DB-2):
/// atomic sales.document_sequences, sales.policies, sales_quotations,
/// sales_orders + sales_order_lines, delivery_orders, sales_invoices,
/// sales_returns, and platform.outbox_messages.
/// </summary>
public sealed class PostgresSalesRepository(IDbContextFactory<NerpPostgresDbContext> factory) : ISalesRepository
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
                INSERT INTO sales.document_sequences (tenant_id, legal_entity_id, doc_type, fiscal_year, last_number)
                VALUES (@tid, @le, @doc, @fy, 1)
                ON CONFLICT (tenant_id, legal_entity_id, doc_type, fiscal_year)
                DO UPDATE SET last_number = sales.document_sequences.last_number + 1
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

    public async Task<SalesPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.SalesPolicies.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId, ct);
        if (row is not null)
        {
            return new SalesPolicy(row.TenantId, row.LegalEntityId, row.MaxDiscountPercent, row.DefaultTaxRatePercent, row.CurrencyCode);
        }

        var defaultPolicy = new SalesPolicy(tenantId, legalEntityId, 10m, 0m, "IDR");
        await SavePolicyAsync(defaultPolicy, ct);
        return defaultPolicy;
    }

    public async Task SavePolicyAsync(SalesPolicy policy, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SalesPolicies.AsNoTracking()
            .AnyAsync(x => x.TenantId == policy.TenantId && x.LegalEntityId == policy.LegalEntityId, ct);
        var row = new SalesPolicyRow
        {
            TenantId = policy.TenantId,
            LegalEntityId = policy.LegalEntityId,
            MaxDiscountPercent = policy.MaxDiscountPercent,
            DefaultTaxRatePercent = policy.DefaultTaxRatePercent,
            CurrencyCode = policy.CurrencyCode,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        if (!exists) db.SalesPolicies.Add(row);
        else db.SalesPolicies.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveQuotationAsync(SalesQuotation quotation, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.SalesQuotations.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == quotation.TenantId && x.Id == quotation.Id, ct);
        var row = new SalesQuotationRow
        {
            Id = quotation.Id,
            TenantId = quotation.TenantId,
            LegalEntityId = quotation.LegalEntityId,
            BranchId = quotation.BranchId,
            WarehouseId = quotation.WarehouseId,
            CustomerId = quotation.CustomerId,
            PriceListId = quotation.PriceListId,
            DocNumber = quotation.DocNumber,
            CurrencyCode = quotation.CurrencyCode,
            TaxRatePercent = quotation.TaxRatePercent,
            SubtotalAmount = quotation.SubtotalAmount,
            TaxAmount = quotation.TaxAmount,
            TotalAmount = quotation.TotalAmount,
            Status = quotation.Status,
            ValidUntilUtc = quotation.ValidUntilUtc,
            ConvertedSalesOrderId = quotation.ConvertedSalesOrderId,
            LinesJson = JsonSerializer.Serialize(quotation.Lines, JsonOptions),
            CreatedBy = quotation.CreatedBy,
            CreatedAtUtc = quotation.CreatedAtUtc,
            Version = quotation.Version
        };
        if (existing is null)
        {
            db.SalesQuotations.Add(row);
        }
        else
        {
            db.SalesQuotations.Update(row);
            db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<SalesQuotation?> GetQuotationAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.SalesQuotations.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        return r is null ? null : new SalesQuotation(
            r.Id, r.TenantId, r.LegalEntityId, r.BranchId, r.WarehouseId, r.CustomerId, r.PriceListId,
            r.DocNumber, r.CurrencyCode, r.TaxRatePercent, r.SubtotalAmount, r.TaxAmount, r.TotalAmount,
            r.Status, r.ValidUntilUtc, r.ConvertedSalesOrderId,
            JsonSerializer.Deserialize<List<SalesLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.Version);
    }

    public async Task SaveOrderAsync(SalesOrder order, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var existing = await db.SalesOrders.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == order.TenantId && x.Id == order.Id, ct);
            var row = new SalesOrderRow
            {
                Id = order.Id,
                TenantId = order.TenantId,
                LegalEntityId = order.LegalEntityId,
                BranchId = order.BranchId,
                WarehouseId = order.WarehouseId,
                CustomerId = order.CustomerId,
                PriceListId = order.PriceListId,
                QuotationId = order.QuotationId,
                DocNumber = order.DocNumber,
                CurrencyCode = order.CurrencyCode,
                TaxRatePercent = order.TaxRatePercent,
                SubtotalAmount = order.SubtotalAmount,
                TaxAmount = order.TaxAmount,
                TotalAmount = order.TotalAmount,
                Status = order.Status,
                DiscountApprovedBy = order.DiscountApprovedBy,
                CreditOverrideBy = order.CreditOverrideBy,
                CreditOverrideReason = order.CreditOverrideReason,
                CancelReason = order.CancelReason,
                CreatedBy = order.CreatedBy,
                CreatedAtUtc = order.CreatedAtUtc,
                Version = order.Version
            };

            if (existing is null)
            {
                db.SalesOrders.Add(row);
            }
            else
            {
                db.SalesOrders.Update(row);
                db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
            }
            await db.SaveChangesAsync(ct);

            var oldLines = await db.SalesOrderLines
                .Where(l => l.TenantId == order.TenantId && l.SalesOrderId == order.Id)
                .ToListAsync(ct);
            if (oldLines.Count > 0)
            {
                db.SalesOrderLines.RemoveRange(oldLines);
                await db.SaveChangesAsync(ct);
            }

            for (var i = 0; i < order.Lines.Count; i++)
            {
                var line = order.Lines[i];
                db.SalesOrderLines.Add(new SalesOrderLineRow
                {
                    Id = Guid.NewGuid(),
                    TenantId = order.TenantId,
                    SalesOrderId = order.Id,
                    ProductId = line.ProductId,
                    OrderedQty = line.OrderedQty,
                    DeliveredQty = line.DeliveredQty,
                    InvoicedQty = line.InvoicedQty,
                    ReturnedQty = line.ReturnedQty,
                    UnitPrice = line.UnitPrice,
                    DiscountPercent = line.DiscountPercent,
                    NetLineAmount = line.NetLineAmount,
                    LotNo = line.LotNo,
                    LineOrder = i
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<SalesOrder?> GetOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.SalesOrders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        if (row is null) return null;

        var lines = await db.SalesOrderLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.SalesOrderId == id)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        return ToSalesOrder(row, lines);
    }

    public async Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.SalesOrders.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DocNumber)
            .ToListAsync(ct);
        if (rows.Count == 0) return [];

        var allLines = await db.SalesOrderLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        var bySo = allLines.GroupBy(l => l.SalesOrderId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<SalesOrderLineRow>)g.ToList());

        return rows.Select(r => ToSalesOrder(r, bySo.TryGetValue(r.Id, out var ls) ? ls : [])).ToList();
    }

    public async Task<decimal> GetOpenSalesOrderExposureAsync(Guid tenantId, Guid customerId, Guid? excludeOrderId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return 0m;
        await using var db = await factory.CreateDbContextAsync(ct);
        var orders = await db.SalesOrders.AsNoTracking()
            .Where(o => o.TenantId == tenantId
                        && o.CustomerId == customerId
                        && (!excludeOrderId.HasValue || o.Id != excludeOrderId.Value)
                        && (o.Status == SalesOrderStatus.Confirmed
                            || o.Status == SalesOrderStatus.PartiallyDelivered
                            || o.Status == SalesOrderStatus.FullyDelivered))
            .ToListAsync(ct);
        if (orders.Count == 0) return 0m;

        var orderIds = orders.Select(o => o.Id).ToList();
        var lines = await db.SalesOrderLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && orderIds.Contains(l.SalesOrderId))
            .ToListAsync(ct);
        var byOrder = lines.GroupBy(l => l.SalesOrderId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return orders.Sum(o =>
        {
            if (!byOrder.TryGetValue(o.Id, out var soLines)) return 0m;
            var uninvoicedSubtotal = soLines.Sum(l =>
            {
                var openQty = Math.Max(0m, l.OrderedQty - l.InvoicedQty - l.ReturnedQty);
                return Math.Round(openQty * l.UnitPrice * (1m - l.DiscountPercent / 100m), 4, MidpointRounding.AwayFromZero);
            });
            return Math.Round(uninvoicedSubtotal * (1m + o.TaxRatePercent / 100m), 4, MidpointRounding.AwayFromZero);
        });
    }

    public async Task<DeliveryOrder?> GetDeliveryByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.DeliveryOrders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        return r is null ? null : new DeliveryOrder(
            r.Id, r.TenantId, r.LegalEntityId, r.WarehouseId, r.SalesOrderId, r.DocNumber, r.IdempotencyKey,
            JsonSerializer.Deserialize<List<DeliveryOrderLine>>(r.LinesJson, JsonOptions) ?? [],
            r.DispatchedBy, r.DispatchedAtUtc);
    }

    public async Task SaveDeliveryAsync(DeliveryOrder delivery, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.DeliveryOrders.AsNoTracking()
            .AnyAsync(x => x.TenantId == delivery.TenantId && x.Id == delivery.Id, ct);
        var row = new DeliveryOrderRow
        {
            Id = delivery.Id,
            TenantId = delivery.TenantId,
            LegalEntityId = delivery.LegalEntityId,
            WarehouseId = delivery.WarehouseId,
            SalesOrderId = delivery.SalesOrderId,
            DocNumber = delivery.DocNumber,
            IdempotencyKey = delivery.IdempotencyKey.Trim(),
            LinesJson = JsonSerializer.Serialize(delivery.Lines, JsonOptions),
            DispatchedBy = delivery.DispatchedBy,
            DispatchedAtUtc = delivery.DispatchedAtUtc
        };
        if (!exists) db.DeliveryOrders.Add(row);
        else db.DeliveryOrders.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SalesInvoice?> GetInvoiceByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.SalesInvoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        return r is null ? null : new SalesInvoice(
            r.Id, r.TenantId, r.LegalEntityId, r.SalesOrderId, r.CustomerId, r.DocNumber, r.CurrencyCode,
            r.SubtotalAmount, r.TaxRatePercent, r.TaxAmount, r.TotalAmount,
            JsonSerializer.Deserialize<List<SalesInvoiceLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.IdempotencyKey);
    }

    public async Task SaveInvoiceAsync(SalesInvoice invoice, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SalesInvoices.AsNoTracking()
            .AnyAsync(x => x.TenantId == invoice.TenantId && x.Id == invoice.Id, ct);
        var row = new SalesInvoiceRow
        {
            Id = invoice.Id,
            TenantId = invoice.TenantId,
            LegalEntityId = invoice.LegalEntityId,
            SalesOrderId = invoice.SalesOrderId,
            CustomerId = invoice.CustomerId,
            DocNumber = invoice.DocNumber,
            CurrencyCode = invoice.CurrencyCode,
            SubtotalAmount = invoice.SubtotalAmount,
            TaxRatePercent = invoice.TaxRatePercent,
            TaxAmount = invoice.TaxAmount,
            TotalAmount = invoice.TotalAmount,
            LinesJson = JsonSerializer.Serialize(invoice.Lines, JsonOptions),
            CreatedBy = invoice.CreatedBy,
            CreatedAtUtc = invoice.CreatedAtUtc,
            IdempotencyKey = string.IsNullOrWhiteSpace(invoice.IdempotencyKey) ? null : invoice.IdempotencyKey.Trim()
        };
        if (!exists) db.SalesInvoices.Add(row);
        else db.SalesInvoices.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SalesReturn?> GetReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.SalesReturns.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        return r is null ? null : new SalesReturn(
            r.Id, r.TenantId, r.LegalEntityId, r.WarehouseId, r.SalesOrderId, r.DocNumber,
            r.TotalCreditAmount, r.CurrencyCode, r.Reason,
            JsonSerializer.Deserialize<List<SalesReturnLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.IdempotencyKey);
    }

    public async Task SaveReturnAsync(SalesReturn salesReturn, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SalesReturns.AsNoTracking()
            .AnyAsync(x => x.TenantId == salesReturn.TenantId && x.Id == salesReturn.Id, ct);
        var row = new SalesReturnRow
        {
            Id = salesReturn.Id,
            TenantId = salesReturn.TenantId,
            LegalEntityId = salesReturn.LegalEntityId,
            WarehouseId = salesReturn.WarehouseId,
            SalesOrderId = salesReturn.SalesOrderId,
            DocNumber = salesReturn.DocNumber,
            TotalCreditAmount = salesReturn.TotalCreditAmount,
            CurrencyCode = salesReturn.CurrencyCode,
            Reason = salesReturn.Reason,
            LinesJson = JsonSerializer.Serialize(salesReturn.Lines, JsonOptions),
            CreatedBy = salesReturn.CreatedBy,
            CreatedAtUtc = salesReturn.CreatedAtUtc,
            IdempotencyKey = string.IsNullOrWhiteSpace(salesReturn.IdempotencyKey) ? null : salesReturn.IdempotencyKey.Trim()
        };
        if (!exists) db.SalesReturns.Add(row);
        else db.SalesReturns.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SalesQuotation>> ListQuotationsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.SalesQuotations.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DocNumber)
            .ToListAsync(ct);
        return rows.Select(r => new SalesQuotation(
            r.Id, r.TenantId, r.LegalEntityId, r.BranchId, r.WarehouseId, r.CustomerId, r.PriceListId,
            r.DocNumber, r.CurrencyCode, r.TaxRatePercent, r.SubtotalAmount, r.TaxAmount, r.TotalAmount,
            r.Status, r.ValidUntilUtc, r.ConvertedSalesOrderId,
            JsonSerializer.Deserialize<List<SalesLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.Version)).ToList();
    }

    public async Task<IReadOnlyList<DeliveryOrder>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.DeliveryOrders.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DocNumber)
            .ToListAsync(ct);
        return rows.Select(r => new DeliveryOrder(
            r.Id, r.TenantId, r.LegalEntityId, r.WarehouseId, r.SalesOrderId, r.DocNumber, r.IdempotencyKey,
            JsonSerializer.Deserialize<List<DeliveryOrderLine>>(r.LinesJson, JsonOptions) ?? [],
            r.DispatchedBy, r.DispatchedAtUtc)).ToList();
    }

    public async Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.SalesInvoices.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DocNumber)
            .ToListAsync(ct);
        return rows.Select(r => new SalesInvoice(
            r.Id, r.TenantId, r.LegalEntityId, r.SalesOrderId, r.CustomerId, r.DocNumber, r.CurrencyCode,
            r.SubtotalAmount, r.TaxRatePercent, r.TaxAmount, r.TotalAmount,
            JsonSerializer.Deserialize<List<SalesInvoiceLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.IdempotencyKey)).ToList();
    }

    public async Task<IReadOnlyList<SalesReturn>> ListReturnsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.SalesReturns.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.DocNumber)
            .ToListAsync(ct);
        return rows.Select(r => new SalesReturn(
            r.Id, r.TenantId, r.LegalEntityId, r.WarehouseId, r.SalesOrderId, r.DocNumber,
            r.TotalCreditAmount, r.CurrencyCode, r.Reason,
            JsonSerializer.Deserialize<List<SalesReturnLine>>(r.LinesJson, JsonOptions) ?? [],
            r.CreatedBy, r.CreatedAtUtc, r.IdempotencyKey)).ToList();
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

    private static SalesOrder ToSalesOrder(SalesOrderRow r, IReadOnlyList<SalesOrderLineRow> lines) =>
        new(
            r.Id, r.TenantId, r.LegalEntityId, r.BranchId, r.WarehouseId, r.CustomerId, r.PriceListId, r.QuotationId,
            r.DocNumber, r.CurrencyCode, r.TaxRatePercent, r.SubtotalAmount, r.TaxAmount, r.TotalAmount, r.Status,
            lines.Select(l => new SalesLine(
                l.ProductId, l.OrderedQty, l.DeliveredQty, l.InvoicedQty, l.ReturnedQty,
                l.UnitPrice, l.DiscountPercent, l.NetLineAmount, l.LotNo)).ToList(),
            r.DiscountApprovedBy, r.CreditOverrideBy, r.CreditOverrideReason, r.CancelReason,
            r.CreatedBy, r.CreatedAtUtc, r.Version);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
