using System.Collections.Concurrent;
using NERP.Modules.MasterData.Domain;

namespace NERP.Modules.MasterData.Application;

public interface IProductMdmRepository
{
    Task SaveProductTypeAsync(ProductTypeRecord rec, CancellationToken ct = default);
    Task<ProductTypeRecord?> GetProductTypeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductTypeRecord>> ListProductTypesAsync(Guid tenantId, CancellationToken ct = default);

    Task SaveProductUomAsync(ProductUomRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductUomRecord>> ListProductUomsAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    Task SavePackagingAsync(ProductPackagingRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductPackagingRecord>> ListPackagingAsync(Guid tenantId, Guid productId, CancellationToken ct = default);

    Task SaveAttributeAsync(ProductAttributeRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductAttributeRecord>> ListAttributesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveAttributeValueAsync(ProductAttributeValueRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductAttributeValueRecord>> ListAttributeValuesAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    Task SaveImageAsync(ProductImageRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductImageRecord>> ListImagesAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    Task SaveDocumentAsync(ProductDocumentRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductDocumentRecord>> ListDocumentsAsync(Guid tenantId, Guid productId, CancellationToken ct = default);

    Task SaveProductSupplierAsync(ProductSupplierRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductSupplierRecord>> ListProductSuppliersAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    Task SaveWarehouseSettingAsync(ProductWarehouseSettingRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductWarehouseSettingRecord>> ListWarehouseSettingsAsync(Guid tenantId, Guid productId, CancellationToken ct = default);

    Task SaveStatusHistoryAsync(ProductStatusHistoryRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    Task SaveChangeLogAsync(ProductChangeLogRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductChangeLogRecord>> ListChangeLogsAsync(Guid tenantId, Guid productId, CancellationToken ct = default);

    Task SaveImportJobAsync(ProductImportJobRecord rec, CancellationToken ct = default);
    Task<ProductImportJobRecord?> GetImportJobByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<ProductImportJobRecord?> GetImportJobByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveImportRowAsync(ProductImportRowRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<ProductImportRowRecord>> ListImportRowsAsync(Guid tenantId, Guid importJobId, CancellationToken ct = default);
}

public sealed class InMemoryProductMdmRepository : IProductMdmRepository
{
    private readonly ConcurrentDictionary<(Guid, Guid), ProductTypeRecord> _types = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductUomRecord> _uoms = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductPackagingRecord> _packs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductAttributeRecord> _attrs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductAttributeValueRecord> _attrVals = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductImageRecord> _imgs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductDocumentRecord> _docs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductSupplierRecord> _supps = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductWarehouseSettingRecord> _whs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductStatusHistoryRecord> _hist = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductChangeLogRecord> _logs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductImportJobRecord> _jobs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), ProductImportRowRecord> _rows = new();

    public Task SaveProductTypeAsync(ProductTypeRecord rec, CancellationToken ct = default) { _types[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<ProductTypeRecord?> GetProductTypeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_types.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<ProductTypeRecord>> ListProductTypesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductTypeRecord>>(_types.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToList());

    public Task SaveProductUomAsync(ProductUomRecord rec, CancellationToken ct = default) { _uoms[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductUomRecord>> ListProductUomsAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductUomRecord>>(_uoms.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.IsBase).ToList());
    public Task SavePackagingAsync(ProductPackagingRecord rec, CancellationToken ct = default) { _packs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductPackagingRecord>> ListPackagingAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductPackagingRecord>>(_packs.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).ToList());

    public Task SaveAttributeAsync(ProductAttributeRecord rec, CancellationToken ct = default) { _attrs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductAttributeRecord>> ListAttributesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductAttributeRecord>>(_attrs.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());
    public Task SaveAttributeValueAsync(ProductAttributeValueRecord rec, CancellationToken ct = default) { _attrVals[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductAttributeValueRecord>> ListAttributeValuesAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductAttributeValueRecord>>(_attrVals.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).ToList());
    public Task SaveImageAsync(ProductImageRecord rec, CancellationToken ct = default) { _imgs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductImageRecord>> ListImagesAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductImageRecord>>(_imgs.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ToList());
    public Task SaveDocumentAsync(ProductDocumentRecord rec, CancellationToken ct = default) { _docs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductDocumentRecord>> ListDocumentsAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductDocumentRecord>>(_docs.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).ToList());

    public Task SaveProductSupplierAsync(ProductSupplierRecord rec, CancellationToken ct = default) { _supps[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductSupplierRecord>> ListProductSuppliersAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductSupplierRecord>>(_supps.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.IsPreferred).ToList());
    public Task SaveWarehouseSettingAsync(ProductWarehouseSettingRecord rec, CancellationToken ct = default) { _whs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductWarehouseSettingRecord>> ListWarehouseSettingsAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductWarehouseSettingRecord>>(_whs.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).ToList());

    public Task SaveStatusHistoryAsync(ProductStatusHistoryRecord rec, CancellationToken ct = default) { _hist[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductStatusHistoryRecord>>(_hist.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.ChangedAtUtc).ToList());
    public Task SaveChangeLogAsync(ProductChangeLogRecord rec, CancellationToken ct = default) { _logs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductChangeLogRecord>> ListChangeLogsAsync(Guid tenantId, Guid productId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductChangeLogRecord>>(_logs.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.ChangedAtUtc).ToList());

    public Task SaveImportJobAsync(ProductImportJobRecord rec, CancellationToken ct = default) { _jobs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<ProductImportJobRecord?> GetImportJobByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_jobs.TryGetValue((tenantId, id), out var j) ? j : null);
    public Task<ProductImportJobRecord?> GetImportJobByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) => Task.FromResult(_jobs.Values.FirstOrDefault(x => x.TenantId == tenantId && x.IdempotencyKey.Equals(idempotencyKey, StringComparison.OrdinalIgnoreCase)));
    public Task SaveImportRowAsync(ProductImportRowRecord rec, CancellationToken ct = default) { _rows[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<ProductImportRowRecord>> ListImportRowsAsync(Guid tenantId, Guid importJobId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ProductImportRowRecord>>(_rows.Values.Where(x => x.TenantId == tenantId && x.ImportJobId == importJobId).OrderBy(x => x.RowNumber).ToList());
}
