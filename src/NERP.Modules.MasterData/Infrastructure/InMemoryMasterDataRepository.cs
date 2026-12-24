using System.Collections.Concurrent;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;

namespace NERP.Modules.MasterData.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated MasterData repository mirroring PostgreSQL RLS semantics.
/// </summary>
public sealed class InMemoryMasterDataRepository : IMasterDataRepository
{
    private readonly ConcurrentDictionary<Guid, UnitOfMeasure> _uoms = new();
    private readonly ConcurrentDictionary<Guid, ProductCategory> _categories = new();
    private readonly ConcurrentDictionary<Guid, ProductBrand> _brands = new();
    private readonly ConcurrentDictionary<Guid, ProductRecord> _products = new();
    private readonly ConcurrentDictionary<Guid, ProductUomConversion> _conversions = new();
    private readonly ConcurrentDictionary<Guid, ProductBarcode> _barcodes = new();
    private readonly ConcurrentDictionary<Guid, CustomerRecord> _customers = new();
    private readonly ConcurrentDictionary<Guid, SupplierRecord> _suppliers = new();
    private readonly ConcurrentDictionary<Guid, PriceListRecord> _priceLists = new();
    private readonly ConcurrentDictionary<Guid, PriceListItemRecord> _priceItems = new();

    public Task<UnitOfMeasure?> GetUomByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _uoms.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<UnitOfMeasure?> GetUomByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _uoms.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task<IReadOnlyList<UnitOfMeasure>> ListUomsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<UnitOfMeasure>>(tenantId == Guid.Empty ? [] : _uoms.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveUomAsync(UnitOfMeasure uom, CancellationToken ct = default) { _uoms[uom.Id] = uom; return Task.CompletedTask; }

    public Task<ProductCategory?> GetCategoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _categories.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<ProductCategory?> GetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _categories.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task<IReadOnlyList<ProductCategory>> ListCategoriesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProductCategory>>(tenantId == Guid.Empty ? [] : _categories.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveCategoryAsync(ProductCategory category, CancellationToken ct = default) { _categories[category.Id] = category; return Task.CompletedTask; }

    public Task<ProductBrand?> GetBrandByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _brands.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<ProductBrand?> GetBrandByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _brands.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task<IReadOnlyList<ProductBrand>> ListBrandsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProductBrand>>(tenantId == Guid.Empty ? [] : _brands.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveBrandAsync(ProductBrand brand, CancellationToken ct = default) { _brands[brand.Id] = brand; return Task.CompletedTask; }

    public Task<ProductRecord?> GetProductBySkuAsync(Guid tenantId, string sku, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _products.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Sku, sku, StringComparison.OrdinalIgnoreCase)));

    public Task<ProductRecord?> GetProductByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _products.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task<IReadOnlyList<ProductRecord>> ListProductsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProductRecord>>(tenantId == Guid.Empty ? [] : _products.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Sku).ToList());

    public Task SaveProductAsync(ProductRecord product, CancellationToken ct = default) { _products[product.Id] = product; return Task.CompletedTask; }

    public Task<IReadOnlyList<ProductUomConversion>> ListConversionsAsync(Guid tenantId, Guid productId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProductUomConversion>>(tenantId == Guid.Empty ? [] : _conversions.Values.Where(x => x.TenantId == tenantId && x.ProductId == productId).ToList());

    public Task SaveConversionAsync(ProductUomConversion conversion, CancellationToken ct = default) { _conversions[conversion.Id] = conversion; return Task.CompletedTask; }

    public Task<ProductBarcode?> GetBarcodeAsync(Guid tenantId, string barcode, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _barcodes.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Barcode, barcode, StringComparison.Ordinal)));

    public Task<IReadOnlyList<ProductBarcode>> ListBarcodesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProductBarcode>>(tenantId == Guid.Empty ? [] : _barcodes.Values.Where(x => x.TenantId == tenantId).ToList());

    public Task SaveBarcodeAsync(ProductBarcode barcode, CancellationToken ct = default) { _barcodes[barcode.Id] = barcode; return Task.CompletedTask; }

    public Task<CustomerRecord?> GetCustomerByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _customers.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<CustomerRecord?> GetCustomerByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _customers.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task<IReadOnlyList<CustomerRecord>> ListCustomersAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CustomerRecord>>(tenantId == Guid.Empty ? [] : _customers.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveCustomerAsync(CustomerRecord customer, CancellationToken ct = default) { _customers[customer.Id] = customer; return Task.CompletedTask; }

    public Task<SupplierRecord?> GetSupplierByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _suppliers.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<SupplierRecord>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SupplierRecord>>(tenantId == Guid.Empty ? [] : _suppliers.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveSupplierAsync(SupplierRecord supplier, CancellationToken ct = default) { _suppliers[supplier.Id] = supplier; return Task.CompletedTask; }

    public Task<PriceListRecord?> GetPriceListByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _priceLists.Values.FirstOrDefault(x => x.TenantId == tenantId && string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<PriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _priceLists.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task<IReadOnlyList<PriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PriceListRecord>>(tenantId == Guid.Empty ? [] : _priceLists.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SavePriceListAsync(PriceListRecord priceList, CancellationToken ct = default) { _priceLists[priceList.Id] = priceList; return Task.CompletedTask; }

    public Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsAsync(Guid tenantId, Guid priceListId, Guid productId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PriceListItemRecord>>(tenantId == Guid.Empty ? [] : _priceItems.Values.Where(x => x.TenantId == tenantId && x.PriceListId == priceListId && x.ProductId == productId).ToList());

    public Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsByPriceListAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PriceListItemRecord>>(tenantId == Guid.Empty ? [] : _priceItems.Values.Where(x => x.TenantId == tenantId && x.PriceListId == priceListId).ToList());

    public Task SavePriceListItemAsync(PriceListItemRecord item, CancellationToken ct = default) { _priceItems[item.Id] = item; return Task.CompletedTask; }
}
