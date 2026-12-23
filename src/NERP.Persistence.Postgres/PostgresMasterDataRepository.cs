using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresMasterDataRepository(PostgresDocumentStore store) : IMasterDataRepository
{
    private const string Mod = "masterdata";

    public Task<UnitOfMeasure?> GetUomByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<UnitOfMeasure>(tenantId, Mod, "uom", code.Trim().ToUpperInvariant(), ct);

    public Task<UnitOfMeasure?> GetUomByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<UnitOfMeasure>(tenantId, Mod, "uom", id.ToString("D"), ct);

    public async Task<IReadOnlyList<UnitOfMeasure>> ListUomsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<UnitOfMeasure>(tenantId, Mod, "uom", ct)).OrderBy(x => x.Code).ToList();

    public Task SaveUomAsync(UnitOfMeasure uom, CancellationToken ct = default) =>
        store.UpsertAsync(uom.TenantId, Mod, "uom", uom.Id.ToString("D"), uom, naturalKey: uom.Code.Trim().ToUpperInvariant(), ct: ct);

    public Task<ProductCategory?> GetCategoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<ProductCategory>(tenantId, Mod, "category", code.Trim().ToUpperInvariant(), ct);

    public Task<ProductCategory?> GetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<ProductCategory>(tenantId, Mod, "category", id.ToString("D"), ct);

    public async Task<IReadOnlyList<ProductCategory>> ListCategoriesAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<ProductCategory>(tenantId, Mod, "category", ct)).OrderBy(x => x.Code).ToList();

    public Task SaveCategoryAsync(ProductCategory category, CancellationToken ct = default) =>
        store.UpsertAsync(category.TenantId, Mod, "category", category.Id.ToString("D"), category, naturalKey: category.Code.Trim().ToUpperInvariant(), ct: ct);

    public Task<ProductBrand?> GetBrandByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<ProductBrand>(tenantId, Mod, "brand", code.Trim().ToUpperInvariant(), ct);

    public Task<ProductBrand?> GetBrandByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<ProductBrand>(tenantId, Mod, "brand", id.ToString("D"), ct);

    public async Task<IReadOnlyList<ProductBrand>> ListBrandsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<ProductBrand>(tenantId, Mod, "brand", ct)).OrderBy(x => x.Code).ToList();

    public Task SaveBrandAsync(ProductBrand brand, CancellationToken ct = default) =>
        store.UpsertAsync(brand.TenantId, Mod, "brand", brand.Id.ToString("D"), brand, naturalKey: brand.Code.Trim().ToUpperInvariant(), ct: ct);

    public Task<ProductRecord?> GetProductBySkuAsync(Guid tenantId, string sku, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<ProductRecord>(tenantId, Mod, "product", sku.Trim().ToUpperInvariant(), ct);

    public Task<ProductRecord?> GetProductByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<ProductRecord>(tenantId, Mod, "product", id.ToString("D"), ct);

    public async Task<IReadOnlyList<ProductRecord>> ListProductsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<ProductRecord>(tenantId, Mod, "product", ct)).OrderBy(x => x.Sku).ToList();

    public Task SaveProductAsync(ProductRecord product, CancellationToken ct = default) =>
        store.UpsertAsync(product.TenantId, Mod, "product", product.Id.ToString("D"), product, naturalKey: product.Sku.Trim().ToUpperInvariant(), ct: ct);

    public async Task<IReadOnlyList<ProductUomConversion>> ListConversionsAsync(Guid tenantId, Guid productId, CancellationToken ct = default) =>
        await store.ListByParentAsync<ProductUomConversion>(tenantId, Mod, "uom_conversion", productId.ToString("D"), ct);

    public Task SaveConversionAsync(ProductUomConversion conversion, CancellationToken ct = default) =>
        store.UpsertAsync(conversion.TenantId, Mod, "uom_conversion", conversion.Id.ToString("D"), conversion, parentId: conversion.ProductId.ToString("D"), ct: ct);

    public Task<ProductBarcode?> GetBarcodeAsync(Guid tenantId, string barcode, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<ProductBarcode>(tenantId, Mod, "barcode", barcode, ct);

    public Task SaveBarcodeAsync(ProductBarcode barcode, CancellationToken ct = default) =>
        store.UpsertAsync(barcode.TenantId, Mod, "barcode", barcode.Id.ToString("D"), barcode, naturalKey: barcode.Barcode, parentId: barcode.ProductId.ToString("D"), ct: ct);

    public Task<CustomerRecord?> GetCustomerByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<CustomerRecord>(tenantId, Mod, "customer", code.Trim().ToUpperInvariant(), ct);

    public async Task<IReadOnlyList<CustomerRecord>> ListCustomersAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<CustomerRecord>(tenantId, Mod, "customer", ct)).OrderBy(x => x.Code).ToList();

    public Task SaveCustomerAsync(CustomerRecord customer, CancellationToken ct = default) =>
        store.UpsertAsync(customer.TenantId, Mod, "customer", customer.Id.ToString("D"), customer, naturalKey: customer.Code.Trim().ToUpperInvariant(), ct: ct);

    public Task<SupplierRecord?> GetSupplierByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<SupplierRecord>(tenantId, Mod, "supplier", code.Trim().ToUpperInvariant(), ct);

    public async Task<IReadOnlyList<SupplierRecord>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<SupplierRecord>(tenantId, Mod, "supplier", ct)).OrderBy(x => x.Code).ToList();

    public Task SaveSupplierAsync(SupplierRecord supplier, CancellationToken ct = default) =>
        store.UpsertAsync(supplier.TenantId, Mod, "supplier", supplier.Id.ToString("D"), supplier, naturalKey: supplier.Code.Trim().ToUpperInvariant(), ct: ct);

    public Task<PriceListRecord?> GetPriceListByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<PriceListRecord>(tenantId, Mod, "price_list", code.Trim().ToUpperInvariant(), ct);

    public Task<PriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<PriceListRecord>(tenantId, Mod, "price_list", id.ToString("D"), ct);

    public async Task<IReadOnlyList<PriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<PriceListRecord>(tenantId, Mod, "price_list", ct)).OrderBy(x => x.Code).ToList();

    public Task SavePriceListAsync(PriceListRecord priceList, CancellationToken ct = default) =>
        store.UpsertAsync(priceList.TenantId, Mod, "price_list", priceList.Id.ToString("D"), priceList, naturalKey: priceList.Code.Trim().ToUpperInvariant(), ct: ct);

    public async Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsAsync(Guid tenantId, Guid priceListId, Guid productId, CancellationToken ct = default) =>
        await store.ListByParentAsync<PriceListItemRecord>(tenantId, Mod, "price_list_item", $"{priceListId:D}:{productId:D}", ct);

    public Task SavePriceListItemAsync(PriceListItemRecord item, CancellationToken ct = default) =>
        store.UpsertAsync(item.TenantId, Mod, "price_list_item", item.Id.ToString("D"), item, parentId: $"{item.PriceListId:D}:{item.ProductId:D}", ct: ct);
}
