using NERP.Domain.Shared;
using NERP.Modules.MasterData.Domain;

namespace NERP.Modules.MasterData.Application;

public interface IMasterDataRepository
{
    Task<UnitOfMeasure?> GetUomByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<UnitOfMeasure?> GetUomByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<UnitOfMeasure>> ListUomsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveUomAsync(UnitOfMeasure uom, CancellationToken ct = default);

    Task<ProductCategory?> GetCategoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<ProductCategory?> GetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductCategory>> ListCategoriesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveCategoryAsync(ProductCategory category, CancellationToken ct = default);

    Task<ProductBrand?> GetBrandByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<ProductBrand?> GetBrandByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductBrand>> ListBrandsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveBrandAsync(ProductBrand brand, CancellationToken ct = default);

    Task<ProductRecord?> GetProductBySkuAsync(Guid tenantId, string sku, CancellationToken ct = default);
    Task<ProductRecord?> GetProductByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductRecord>> ListProductsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveProductAsync(ProductRecord product, CancellationToken ct = default);

    Task<IReadOnlyList<ProductUomConversion>> ListConversionsAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    Task SaveConversionAsync(ProductUomConversion conversion, CancellationToken ct = default);

    Task<ProductBarcode?> GetBarcodeAsync(Guid tenantId, string barcode, CancellationToken ct = default);
    Task<IReadOnlyList<ProductBarcode>> ListBarcodesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveBarcodeAsync(ProductBarcode barcode, CancellationToken ct = default);

    Task<CustomerRecord?> GetCustomerByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<CustomerRecord?> GetCustomerByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerRecord>> ListCustomersAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveCustomerAsync(CustomerRecord customer, CancellationToken ct = default);

    Task<SupplierRecord?> GetSupplierByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<SupplierRecord>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveSupplierAsync(SupplierRecord supplier, CancellationToken ct = default);

    Task<PriceListRecord?> GetPriceListByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<PriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default);
    Task SavePriceListAsync(PriceListRecord priceList, CancellationToken ct = default);

    Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsAsync(Guid tenantId, Guid priceListId, Guid productId, CancellationToken ct = default);
    Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsByPriceListAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default);
    Task SavePriceListItemAsync(PriceListItemRecord item, CancellationToken ct = default);
}

public sealed record CsvImportRowError(int RowNumber, string Code, string Message);

public sealed record ProductCsvImportResult(
    int TotalRows,
    int ImportedCount,
    int SkippedDuplicatesCount,
    int ErrorCount,
    IReadOnlyList<CsvImportRowError> Errors);

public sealed class MasterDataService(IMasterDataRepository repository, IClock clock)
{
    public async Task<Result<UnitOfMeasure>> CreateUomAsync(Guid tenantId, string code, string name, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<UnitOfMeasure>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<UnitOfMeasure>.Failure("MD_INVALID_UOM", "UOM code and name are required.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetUomByCodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<UnitOfMeasure>.Failure("MD_DUPLICATE_UOM", $"UOM code '{normalized}' already exists.");
        }

        var uom = new UnitOfMeasure(Guid.NewGuid(), tenantId, normalized, name.Trim(), true, 0, clock.UtcNow, actor);
        await repository.SaveUomAsync(uom, ct);
        return Result<UnitOfMeasure>.Success(uom);
    }

    public async Task<Result<ProductCategory>> CreateCategoryAsync(Guid tenantId, string code, string name, Guid? parentId, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<ProductCategory>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<ProductCategory>.Failure("MD_INVALID_CATEGORY", "Category code and name are required.");
        }

        if (parentId.HasValue)
        {
            if (parentId.Value == Guid.Empty)
            {
                return Result<ProductCategory>.Failure("MD_INVALID_CATEGORY", "Parent category ID cannot be empty GUID.");
            }

            var parent = await repository.GetCategoryByIdAsync(tenantId, parentId.Value, ct);
            if (parent is null)
            {
                return Result<ProductCategory>.Failure("MD_PARENT_CATEGORY_NOT_FOUND", "Parent category not found in tenant scope.");
            }

            if (!parent.IsActive)
            {
                return Result<ProductCategory>.Failure("MD_PARENT_CATEGORY_INACTIVE", "Parent category is inactive.");
            }
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetCategoryByCodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<ProductCategory>.Failure("MD_DUPLICATE_CATEGORY", $"Category code '{normalized}' already exists.");
        }

        var cat = new ProductCategory(Guid.NewGuid(), tenantId, normalized, name.Trim(), parentId, true, 0, clock.UtcNow, actor);
        await repository.SaveCategoryAsync(cat, ct);
        return Result<ProductCategory>.Success(cat);
    }

    public async Task<Result<ProductBrand>> CreateBrandAsync(Guid tenantId, string code, string name, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<ProductBrand>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<ProductBrand>.Failure("MD_INVALID_BRAND", "Brand code and name are required.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetBrandByCodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<ProductBrand>.Failure("MD_DUPLICATE_BRAND", $"Brand code '{normalized}' already exists.");
        }

        var brand = new ProductBrand(Guid.NewGuid(), tenantId, normalized, name.Trim(), true, 0, clock.UtcNow, actor);
        await repository.SaveBrandAsync(brand, ct);
        return Result<ProductBrand>.Success(brand);
    }

    public async Task<Result<ProductRecord>> CreateProductAsync(
        Guid tenantId,
        string sku,
        string name,
        Guid categoryId,
        Guid brandId,
        Guid baseUomId,
        ProductTrackingMode trackingMode,
        string taxClassCode,
        string actor,
        CancellationToken ct = default,
        string? primaryBarcode = null)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<ProductRecord>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(name))
        {
            return Result<ProductRecord>.Failure("MD_INVALID_PRODUCT", "SKU and product name are required.");
        }

        if (categoryId == Guid.Empty || brandId == Guid.Empty || baseUomId == Guid.Empty)
        {
            return Result<ProductRecord>.Failure("MD_INVALID_PRODUCT", "CategoryId, BrandId, and BaseUomId must be valid non-empty IDs.");
        }

        var normalizedSku = sku.Trim().ToUpperInvariant();
        if (await repository.GetProductBySkuAsync(tenantId, normalizedSku, ct) is not null)
        {
            return Result<ProductRecord>.Failure("MD_DUPLICATE_SKU", $"SKU '{normalizedSku}' already exists in this tenant.");
        }

        var category = await repository.GetCategoryByIdAsync(tenantId, categoryId, ct);
        if (category is null)
        {
            return Result<ProductRecord>.Failure("MD_CATEGORY_NOT_FOUND", "Category not found in tenant scope.");
        }

        if (!category.IsActive)
        {
            return Result<ProductRecord>.Failure("MD_CATEGORY_INACTIVE", "Category is inactive.");
        }

        var brand = await repository.GetBrandByIdAsync(tenantId, brandId, ct);
        if (brand is null)
        {
            return Result<ProductRecord>.Failure("MD_BRAND_NOT_FOUND", "Brand not found in tenant scope.");
        }

        if (!brand.IsActive)
        {
            return Result<ProductRecord>.Failure("MD_BRAND_INACTIVE", "Brand is inactive.");
        }

        var baseUom = await repository.GetUomByIdAsync(tenantId, baseUomId, ct);
        if (baseUom is null)
        {
            return Result<ProductRecord>.Failure("MD_UOM_NOT_FOUND", "Base UOM not found in tenant scope.");
        }

        if (!baseUom.IsActive)
        {
            return Result<ProductRecord>.Failure("MD_UOM_INACTIVE", "Base UOM is inactive.");
        }

        var normalizedBarcode = string.IsNullOrWhiteSpace(primaryBarcode) ? null : primaryBarcode.Trim();
        if (normalizedBarcode is not null && await repository.GetBarcodeAsync(tenantId, normalizedBarcode, ct) is not null)
        {
            return Result<ProductRecord>.Failure("MD_DUPLICATE_BARCODE", $"Barcode '{normalizedBarcode}' already exists in this tenant.");
        }

        var product = new ProductRecord(
            Guid.NewGuid(),
            tenantId,
            normalizedSku,
            name.Trim(),
            categoryId,
            brandId,
            baseUomId,
            trackingMode,
            string.IsNullOrWhiteSpace(taxClassCode) ? "STANDARD" : taxClassCode.Trim().ToUpperInvariant(),
            true,
            0,
            clock.UtcNow,
            actor);

        await repository.SaveProductAsync(product, ct);
        if (normalizedBarcode is not null)
        {
            await repository.SaveBarcodeAsync(new ProductBarcode(Guid.NewGuid(), tenantId, product.Id, baseUomId, normalizedBarcode, true), ct);
        }

        return Result<ProductRecord>.Success(product);
    }

    public async Task<Result<ProductRecord>> UpdateProductAsync(
        Guid tenantId,
        Guid productId,
        string name,
        long expectedVersion,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || productId == Guid.Empty)
        {
            return Result<ProductRecord>.Failure("MD_INVALID_PRODUCT", "TenantId and ProductId are required.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Result<ProductRecord>.Failure("MD_INVALID_PRODUCT", "Product name is required.");
        }

        var existing = await repository.GetProductByIdAsync(tenantId, productId, ct);
        if (existing is null)
        {
            return Result<ProductRecord>.Failure("MD_PRODUCT_NOT_FOUND", "Product not found in tenant scope.");
        }

        if (existing.Version != expectedVersion)
        {
            return Result<ProductRecord>.Failure("CONCURRENCY_CONFLICT",
                $"Product version mismatch: expected {expectedVersion}, actual {existing.Version}.");
        }

        var updated = existing with
        {
            Name = name.Trim(),
            Version = existing.Version + 1,
            UpdatedAtUtc = clock.UtcNow,
            UpdatedBy = actor
        };

        await repository.SaveProductAsync(updated, ct);
        return Result<ProductRecord>.Success(updated);
    }

    public async Task<Result<ProductUomConversion>> AddUomConversionAsync(
        Guid tenantId,
        Guid productId,
        Guid fromUomId,
        Guid toUomId,
        decimal factor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || productId == Guid.Empty || fromUomId == Guid.Empty || toUomId == Guid.Empty)
        {
            return Result<ProductUomConversion>.Failure("MD_INVALID_CONVERSION", "TenantId, ProductId, FromUomId, and ToUomId must be valid non-empty IDs.");
        }

        if (factor <= 0m)
        {
            return Result<ProductUomConversion>.Failure("MD_INVALID_CONVERSION", "Conversion factor must be strictly positive.");
        }

        if (fromUomId == toUomId)
        {
            return Result<ProductUomConversion>.Failure("MD_INVALID_CONVERSION", "From UOM and To UOM must be different.");
        }

        if (await repository.GetProductByIdAsync(tenantId, productId, ct) is null)
        {
            return Result<ProductUomConversion>.Failure("MD_PRODUCT_NOT_FOUND", "Product not found.");
        }

        if (await repository.GetUomByIdAsync(tenantId, fromUomId, ct) is null || await repository.GetUomByIdAsync(tenantId, toUomId, ct) is null)
        {
            return Result<ProductUomConversion>.Failure("MD_UOM_NOT_FOUND", "Both FromUomId and ToUomId must exist in tenant scope.");
        }

        var conv = new ProductUomConversion(Guid.NewGuid(), tenantId, productId, fromUomId, toUomId, factor);
        await repository.SaveConversionAsync(conv, ct);
        return Result<ProductUomConversion>.Success(conv);
    }

    public async Task<Result<decimal>> ConvertQuantityAsync(Guid tenantId, Guid productId, decimal qty, Guid fromUomId, Guid toUomId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || productId == Guid.Empty || fromUomId == Guid.Empty || toUomId == Guid.Empty)
        {
            return Result<decimal>.Failure("MD_INVALID_CONVERSION", "TenantId, ProductId, FromUomId, and ToUomId are required.");
        }

        if (fromUomId == toUomId)
        {
            return Result<decimal>.Success(qty);
        }

        var conversions = await repository.ListConversionsAsync(tenantId, productId, ct);
        var direct = conversions.FirstOrDefault(c => c.FromUomId == fromUomId && c.ToUomId == toUomId);
        if (direct is not null)
        {
            return Result<decimal>.Success(qty * direct.Factor);
        }

        var inverse = conversions.FirstOrDefault(c => c.FromUomId == toUomId && c.ToUomId == fromUomId);
        if (inverse is not null)
        {
            return Result<decimal>.Success(Math.Round(qty / inverse.Factor, 6, MidpointRounding.AwayFromZero));
        }

        return Result<decimal>.Failure("MD_CONVERSION_NOT_FOUND", "No UOM conversion defined for requested UOM pair.");
    }

    public async Task<Result<ProductBarcode>> AddBarcodeAsync(Guid tenantId, Guid productId, Guid uomId, string barcode, bool isPrimary, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || productId == Guid.Empty || uomId == Guid.Empty)
        {
            return Result<ProductBarcode>.Failure("MD_INVALID_BARCODE", "TenantId, ProductId, and UomId must be valid non-empty IDs.");
        }

        if (string.IsNullOrWhiteSpace(barcode))
        {
            return Result<ProductBarcode>.Failure("MD_INVALID_BARCODE", "Barcode is required.");
        }

        var normalized = barcode.Trim();
        if (await repository.GetBarcodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<ProductBarcode>.Failure("MD_DUPLICATE_BARCODE", $"Barcode '{normalized}' is already assigned in this tenant.");
        }

        if (await repository.GetProductByIdAsync(tenantId, productId, ct) is null)
        {
            return Result<ProductBarcode>.Failure("MD_PRODUCT_NOT_FOUND", "Product not found.");
        }

        if (await repository.GetUomByIdAsync(tenantId, uomId, ct) is null)
        {
            return Result<ProductBarcode>.Failure("MD_UOM_NOT_FOUND", "UOM not found in tenant scope.");
        }

        var record = new ProductBarcode(Guid.NewGuid(), tenantId, productId, uomId, normalized, isPrimary);
        await repository.SaveBarcodeAsync(record, ct);
        return Result<ProductBarcode>.Success(record);
    }

    public async Task<Result<CustomerRecord>> CreateCustomerAsync(
        Guid tenantId,
        string code,
        string name,
        string? taxId,
        string? territoryCode,
        decimal creditLimitAmount,
        string currencyCode,
        int paymentTermsDays,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<CustomerRecord>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<CustomerRecord>.Failure("MD_INVALID_CUSTOMER", "Customer code and name are required.");
        }

        if (creditLimitAmount < 0m || paymentTermsDays < 0)
        {
            return Result<CustomerRecord>.Failure("MD_INVALID_CUSTOMER", "Credit limit and payment terms cannot be negative.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<CustomerRecord>.Failure("MD_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetCustomerByCodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<CustomerRecord>.Failure("MD_DUPLICATE_CUSTOMER", $"Customer code '{normalized}' already exists.");
        }

        var customer = new CustomerRecord(
            Guid.NewGuid(),
            tenantId,
            normalized,
            name.Trim(),
            taxId?.Trim(),
            territoryCode?.Trim().ToUpperInvariant(),
            new Money(creditLimitAmount, normalizedCurrency),
            paymentTermsDays,
            true,
            0,
            clock.UtcNow,
            actor);

        await repository.SaveCustomerAsync(customer, ct);
        return Result<CustomerRecord>.Success(customer);
    }

    public async Task<Result<SupplierRecord>> CreateSupplierAsync(
        Guid tenantId,
        string code,
        string name,
        string? taxId,
        string currencyCode,
        int paymentTermsDays,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<SupplierRecord>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<SupplierRecord>.Failure("MD_INVALID_SUPPLIER", "Supplier code and name are required.");
        }

        if (paymentTermsDays < 0)
        {
            return Result<SupplierRecord>.Failure("MD_INVALID_SUPPLIER", "Payment terms cannot be negative.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<SupplierRecord>.Failure("MD_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetSupplierByCodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<SupplierRecord>.Failure("MD_DUPLICATE_SUPPLIER", $"Supplier code '{normalized}' already exists.");
        }

        var supplier = new SupplierRecord(
            Guid.NewGuid(),
            tenantId,
            normalized,
            name.Trim(),
            taxId?.Trim(),
            normalizedCurrency,
            paymentTermsDays,
            true,
            0,
            clock.UtcNow,
            actor);

        await repository.SaveSupplierAsync(supplier, ct);
        return Result<SupplierRecord>.Success(supplier);
    }

    public async Task<Result<PriceListRecord>> CreatePriceListAsync(Guid tenantId, string code, string name, string currencyCode, bool isDefault, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<PriceListRecord>.Failure("TENANT_REQUIRED", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<PriceListRecord>.Failure("MD_INVALID_PRICELIST", "Price list code and name are required.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<PriceListRecord>.Failure("MD_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetPriceListByCodeAsync(tenantId, normalized, ct) is not null)
        {
            return Result<PriceListRecord>.Failure("MD_DUPLICATE_PRICELIST", $"Price list '{normalized}' already exists.");
        }

        var pl = new PriceListRecord(
            Guid.NewGuid(),
            tenantId,
            normalized,
            name.Trim(),
            normalizedCurrency,
            isDefault,
            true,
            0,
            clock.UtcNow,
            actor);

        await repository.SavePriceListAsync(pl, ct);
        return Result<PriceListRecord>.Success(pl);
    }

    public async Task<Result<PriceListItemRecord>> AddPriceListItemAsync(
        Guid tenantId,
        Guid priceListId,
        Guid productId,
        Guid uomId,
        decimal unitPrice,
        DateTimeOffset validFromUtc,
        DateTimeOffset? validToUtc,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || priceListId == Guid.Empty || productId == Guid.Empty)
        {
            return Result<PriceListItemRecord>.Failure("MD_INVALID_PRICE", "TenantId, PriceListId, and ProductId must be valid non-empty IDs.");
        }

        if (unitPrice < 0m)
        {
            return Result<PriceListItemRecord>.Failure("MD_INVALID_PRICE", "Unit price cannot be negative.");
        }

        if (validToUtc.HasValue && validToUtc.Value <= validFromUtc)
        {
            return Result<PriceListItemRecord>.Failure("MD_INVALID_PRICE_DATES", "validToUtc must be later than validFromUtc.");
        }

        var pl = await repository.GetPriceListByIdAsync(tenantId, priceListId, ct);
        if (pl is null)
        {
            return Result<PriceListItemRecord>.Failure("MD_PRICELIST_NOT_FOUND", "Price list not found.");
        }

        if (!pl.IsActive)
        {
            return Result<PriceListItemRecord>.Failure("MD_PRICELIST_INACTIVE", "Price list is inactive.");
        }

        var product = await repository.GetProductByIdAsync(tenantId, productId, ct);
        if (product is null)
        {
            return Result<PriceListItemRecord>.Failure("MD_PRODUCT_NOT_FOUND", "Product not found in tenant scope.");
        }

        if (!product.IsActive)
        {
            return Result<PriceListItemRecord>.Failure("MD_PRODUCT_INACTIVE", "Cannot price an inactive product.");
        }

        var effectiveUomId = uomId == Guid.Empty ? product.BaseUomId : uomId;
        var uom = await repository.GetUomByIdAsync(tenantId, effectiveUomId, ct);
        if (uom is null)
        {
            return Result<PriceListItemRecord>.Failure("MD_UOM_NOT_FOUND", "UOM not found in tenant scope.");
        }

        var item = new PriceListItemRecord(
            Guid.NewGuid(),
            tenantId,
            priceListId,
            productId,
            effectiveUomId,
            new Money(unitPrice, pl.CurrencyCode),
            validFromUtc,
            validToUtc,
            0);

        await repository.SavePriceListItemAsync(item, ct);
        return Result<PriceListItemRecord>.Success(item);
    }

    public async Task<Result<PriceListItemRecord>> ResolveEffectivePriceAsync(
        Guid tenantId,
        Guid priceListId,
        Guid productId,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default) =>
        await ResolveEffectivePriceAsync(tenantId, priceListId, productId, asOfUtc, null, ct);

    public async Task<Result<PriceListItemRecord>> ResolveEffectivePriceAsync(
        Guid tenantId,
        Guid priceListId,
        Guid productId,
        DateTimeOffset asOfUtc,
        Guid? uomId,
        CancellationToken ct = default)
    {
        var pl = await repository.GetPriceListByIdAsync(tenantId, priceListId, ct);
        if (pl is null)
        {
            return Result<PriceListItemRecord>.Failure("MD_PRICELIST_NOT_FOUND", "Price list not found.");
        }

        if (!pl.IsActive)
        {
            return Result<PriceListItemRecord>.Failure("MD_PRICELIST_INACTIVE", "Price list is inactive.");
        }

        var items = await repository.ListPriceListItemsAsync(tenantId, priceListId, productId, ct);
        var effective = items
            .Where(i => i.ValidFromUtc <= asOfUtc && (!i.ValidToUtc.HasValue || i.ValidToUtc.Value > asOfUtc));

        if (uomId.HasValue)
        {
            effective = effective.Where(i => i.UomId == uomId.Value);
        }
        else
        {
            var product = await repository.GetProductByIdAsync(tenantId, productId, ct);
            if (product is not null)
            {
                var baseUomMatches = effective.Where(i => i.UomId == product.BaseUomId).ToList();
                if (baseUomMatches.Count > 0)
                {
                    effective = baseUomMatches;
                }
            }
        }

        var active = effective
            .OrderByDescending(i => i.ValidFromUtc)
            .ThenBy(i => i.Id)
            .FirstOrDefault();

        return active is not null
            ? Result<PriceListItemRecord>.Success(active)
            : Result<PriceListItemRecord>.Failure("MD_PRICE_NOT_FOUND", "No effective price found for the requested date and UOM.");
    }

    /// <summary>
    /// Bulk imports products from RFC 4180 CSV with header: sku,name,category_code,brand_code,base_uom_code[,barcode]
    /// Supports quoted commas, escaped double quotes (""), preserves exact 1-based physical line numbers on errors,
    /// enforces tenant scope, and skips duplicate SKUs cleanly.
    /// </summary>
    public async Task<ProductCsvImportResult> ImportProductsCsvAsync(Guid tenantId, string? csvContent, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return new ProductCsvImportResult(0, 0, 0, 1, [new CsvImportRowError(1, "TENANT_REQUIRED", "Tenant ID is required.")]);
        }

        if (string.IsNullOrWhiteSpace(csvContent))
        {
            return new ProductCsvImportResult(0, 0, 0, 1, [new CsvImportRowError(1, "CSV_EMPTY", "CSV content is required.")]);
        }

        var rawLines = csvContent.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var nonEmptyLines = new List<(int LineNumber, string Text)>();
        for (var idx = 0; idx < rawLines.Length; idx++)
        {
            if (!string.IsNullOrWhiteSpace(rawLines[idx]))
            {
                nonEmptyLines.Add((idx + 1, rawLines[idx]));
            }
        }

        if (nonEmptyLines.Count <= 1)
        {
            return new ProductCsvImportResult(0, 0, 0, 1, [new CsvImportRowError(1, "CSV_EMPTY", "CSV must contain header and at least one data row.")]);
        }

        var errors = new List<CsvImportRowError>();
        var imported = 0;
        var skippedDuplicates = 0;

        for (var i = 1; i < nonEmptyLines.Count; i++)
        {
            var (rowNum, lineText) = nonEmptyLines[i];
            if (!TryParseRfc4180Line(lineText, out var cols, out var parseError))
            {
                errors.Add(new CsvImportRowError(rowNum, "CSV_MALFORMED_ROW", parseError));
                continue;
            }

            if (cols.Length < 5)
            {
                errors.Add(new CsvImportRowError(rowNum, "CSV_BAD_COLUMNS", "Expected at least 5 columns: sku,name,category_code,brand_code,base_uom_code[,barcode]."));
                continue;
            }

            var sku = cols[0];
            var name = cols[1];
            var catCode = cols[2].ToUpperInvariant();
            var brandCode = cols[3].ToUpperInvariant();
            var uomCode = cols[4].ToUpperInvariant();
            var barcode = cols.Length >= 6 ? cols[5] : string.Empty;

            var cat = await repository.GetCategoryByCodeAsync(tenantId, catCode, ct);
            var brand = await repository.GetBrandByCodeAsync(tenantId, brandCode, ct);
            var uom = await repository.GetUomByCodeAsync(tenantId, uomCode, ct);

            if (cat is null || brand is null || uom is null)
            {
                errors.Add(new CsvImportRowError(rowNum, "MD_MISSING_REFERENCE", $"Unresolved reference (category={catCode}, brand={brandCode}, uom={uomCode})."));
                continue;
            }

            var created = await CreateProductAsync(tenantId, sku, name, cat.Id, brand.Id, uom.Id, ProductTrackingMode.None, "STANDARD", actor, ct);
            if (!created.IsSuccess)
            {
                if (created.Error!.Code == "MD_DUPLICATE_SKU")
                {
                    skippedDuplicates++;
                }
                else
                {
                    errors.Add(new CsvImportRowError(rowNum, created.Error.Code, created.Error.Message));
                }

                continue;
            }

            if (!string.IsNullOrWhiteSpace(barcode))
            {
                var bcResult = await AddBarcodeAsync(tenantId, created.Value!.Id, uom.Id, barcode, true, ct);
                if (!bcResult.IsSuccess)
                {
                    errors.Add(new CsvImportRowError(rowNum, bcResult.Error!.Code, bcResult.Error.Message));
                }
            }

            imported++;
        }

        return new ProductCsvImportResult(nonEmptyLines.Count - 1, imported, skippedDuplicates, errors.Count, errors);
    }

    public static bool TryParseRfc4180Line(string line, out string[] columns, out string error)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        var fieldStart = true;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(ch);
                }
            }
            else
            {
                if (ch == ',' )
                {
                    result.Add(current.ToString().Trim());
                    current.Clear();
                    fieldStart = true;
                }
                else if (ch == '"' && fieldStart)
                {
                    inQuotes = true;
                    fieldStart = false;
                }
                else if (char.IsWhiteSpace(ch) && fieldStart)
                {
                    // Skip leading whitespace before an opening quote or value
                }
                else
                {
                    current.Append(ch);
                    fieldStart = false;
                }
            }
        }

        if (inQuotes)
        {
            columns = [];
            error = "Unterminated quoted CSV field.";
            return false;
        }

        result.Add(current.ToString().Trim());
        columns = result.ToArray();
        error = string.Empty;
        return true;
    }

    public Task<ProductRecord?> GetProductByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => repository.GetProductByIdAsync(tenantId, id, ct);
    public Task<CustomerRecord?> GetCustomerByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => repository.GetCustomerByIdAsync(tenantId, id, ct);
    public Task<IReadOnlyList<UnitOfMeasure>> ListUomsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListUomsAsync(tenantId, ct);
    public Task<IReadOnlyList<ProductCategory>> ListCategoriesAsync(Guid tenantId, CancellationToken ct = default) => repository.ListCategoriesAsync(tenantId, ct);
    public Task<IReadOnlyList<ProductBrand>> ListBrandsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListBrandsAsync(tenantId, ct);
    public Task<IReadOnlyList<ProductRecord>> ListProductsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListProductsAsync(tenantId, ct);
    public Task<IReadOnlyList<ProductBarcode>> ListBarcodesAsync(Guid tenantId, CancellationToken ct = default) => repository.ListBarcodesAsync(tenantId, ct);
    public Task<IReadOnlyList<CustomerRecord>> ListCustomersAsync(Guid tenantId, CancellationToken ct = default) => repository.ListCustomersAsync(tenantId, ct);
    public Task<IReadOnlyList<SupplierRecord>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default) => repository.ListSuppliersAsync(tenantId, ct);
    public Task<IReadOnlyList<PriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListPriceListsAsync(tenantId, ct);
    public Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsByPriceListAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default) => repository.ListPriceListItemsByPriceListAsync(tenantId, priceListId, ct);

    private static bool TryNormalizeCurrencyCode(string? currencyCode, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            normalized = "IDR";
            return true;
        }

        var trimmed = currencyCode.Trim().ToUpperInvariant();
        if (trimmed.Length == 3 && trimmed.All(char.IsAsciiLetter))
        {
            normalized = trimmed;
            return true;
        }

        normalized = string.Empty;
        return false;
    }
}
