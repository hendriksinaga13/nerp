using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for all 10 masterdata.* tables
/// (Wave DB-1 — zero JSONB document indirection, fail-closed RLS + Composite Tenant FKs).
/// </summary>
public sealed class PostgresMasterDataRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IMasterDataRepository
{
    public async Task<UnitOfMeasure?> GetUomByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Uoms.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code == norm, ct);
    }

    public async Task<UnitOfMeasure?> GetUomByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Uoms.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<UnitOfMeasure>> ListUomsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Uoms.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveUomAsync(UnitOfMeasure uom, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.Uoms.AsNoTracking().AnyAsync(x => x.TenantId == uom.TenantId && x.Id == uom.Id, ct);
        if (exists) db.Uoms.Update(uom); else db.Uoms.Add(uom);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductCategory?> GetCategoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code == norm, ct);
    }

    public async Task<ProductCategory?> GetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<ProductCategory>> ListCategoriesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Categories.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveCategoryAsync(ProductCategory category, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.Categories.AsNoTracking().AnyAsync(x => x.TenantId == category.TenantId && x.Id == category.Id, ct);
        if (exists) db.Categories.Update(category); else db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductBrand?> GetBrandByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Brands.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code == norm, ct);
    }

    public async Task<ProductBrand?> GetBrandByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Brands.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<ProductBrand>> ListBrandsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Brands.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveBrandAsync(ProductBrand brand, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.Brands.AsNoTracking().AnyAsync(x => x.TenantId == brand.TenantId && x.Id == brand.Id, ct);
        if (exists) db.Brands.Update(brand); else db.Brands.Add(brand);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductRecord?> GetProductBySkuAsync(Guid tenantId, string sku, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = sku.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Sku == norm, ct);
    }

    public async Task<ProductRecord?> GetProductByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<ProductRecord>> ListProductsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Products.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Sku).ToListAsync(ct);
    }

    public async Task SaveProductAsync(ProductRecord product, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVersion = await db.Products.AsNoTracking()
            .Where(x => x.TenantId == product.TenantId && x.Id == product.Id)
            .Select(x => (long?)x.Version)
            .FirstOrDefaultAsync(ct);
        if (existingVersion.HasValue)
        {
            db.Products.Update(product);
            db.Entry(product).Property(x => x.Version).OriginalValue = existingVersion.Value;
        }
        else
        {
            db.Products.Add(product);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProductUomConversion>> ListConversionsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductUomConversions.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ProductId == productId)
            .ToListAsync(ct);
    }

    public async Task SaveConversionAsync(ProductUomConversion conversion, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.ProductUomConversions.AsNoTracking().AnyAsync(x => x.TenantId == conversion.TenantId && x.Id == conversion.Id, ct);
        if (exists) db.ProductUomConversions.Update(conversion); else db.ProductUomConversions.Add(conversion);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductBarcode?> GetBarcodeAsync(Guid tenantId, string barcode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductBarcodes.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Barcode == barcode, ct);
    }

    public async Task<IReadOnlyList<ProductBarcode>> ListBarcodesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductBarcodes.AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync(ct);
    }

    public async Task SaveBarcodeAsync(ProductBarcode barcode, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.ProductBarcodes.AsNoTracking().AnyAsync(x => x.TenantId == barcode.TenantId && x.Id == barcode.Id, ct);
        if (exists) db.ProductBarcodes.Update(barcode); else db.ProductBarcodes.Add(barcode);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CustomerRecord?> GetCustomerByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code == norm, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<CustomerRecord?> GetCustomerByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || id == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<CustomerRecord>> ListCustomersAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.Customers.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
        return rows.Select(ToDomain).ToList();
    }

    public async Task SaveCustomerAsync(CustomerRecord customer, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = ToRow(customer);
        var existingVersion = await db.Customers.AsNoTracking()
            .Where(x => x.TenantId == customer.TenantId && x.Id == customer.Id)
            .Select(x => (long?)x.Version)
            .FirstOrDefaultAsync(ct);
        if (existingVersion.HasValue)
        {
            db.Customers.Update(row);
            db.Entry(row).Property(x => x.Version).OriginalValue = existingVersion.Value;
        }
        else
        {
            db.Customers.Add(row);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<SupplierRecord?> GetSupplierByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code == norm, ct);
    }

    public async Task<IReadOnlyList<SupplierRecord>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Suppliers.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveSupplierAsync(SupplierRecord supplier, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVersion = await db.Suppliers.AsNoTracking()
            .Where(x => x.TenantId == supplier.TenantId && x.Id == supplier.Id)
            .Select(x => (long?)x.Version)
            .FirstOrDefaultAsync(ct);
        if (existingVersion.HasValue)
        {
            db.Suppliers.Update(supplier);
            db.Entry(supplier).Property(x => x.Version).OriginalValue = existingVersion.Value;
        }
        else
        {
            db.Suppliers.Add(supplier);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<PriceListRecord?> GetPriceListByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PriceLists.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code == norm, ct);
    }

    public async Task<PriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PriceLists.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PriceLists.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SavePriceListAsync(PriceListRecord priceList, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVersion = await db.PriceLists.AsNoTracking()
            .Where(x => x.TenantId == priceList.TenantId && x.Id == priceList.Id)
            .Select(x => (long?)x.Version)
            .FirstOrDefaultAsync(ct);
        if (existingVersion.HasValue)
        {
            db.PriceLists.Update(priceList);
            db.Entry(priceList).Property(x => x.Version).OriginalValue = existingVersion.Value;
        }
        else
        {
            db.PriceLists.Add(priceList);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsAsync(Guid tenantId, Guid priceListId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.PriceListItems.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PriceListId == priceListId && x.ProductId == productId)
            .ToListAsync(ct);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<PriceListItemRecord>> ListPriceListItemsByPriceListAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.PriceListItems.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PriceListId == priceListId)
            .ToListAsync(ct);
        return rows.Select(ToDomain).ToList();
    }

    public async Task SavePriceListItemAsync(PriceListItemRecord item, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = ToRow(item);
        var existingVersion = await db.PriceListItems.AsNoTracking()
            .Where(x => x.TenantId == item.TenantId && x.Id == item.Id)
            .Select(x => (long?)x.Version)
            .FirstOrDefaultAsync(ct);
        if (existingVersion.HasValue)
        {
            db.PriceListItems.Update(row);
            db.Entry(row).Property(x => x.Version).OriginalValue = existingVersion.Value;
        }
        else
        {
            db.PriceListItems.Add(row);
        }
        await db.SaveChangesAsync(ct);
    }

    private static CustomerRecord ToDomain(CustomerRow r) => new(
        r.Id, r.TenantId, r.Code, r.Name, r.TaxId, r.TerritoryCode,
        new Money(r.CreditLimitAmount, r.CurrencyCode), r.PaymentTermsDays,
        r.IsActive, r.Version, r.CreatedAtUtc, r.CreatedBy);

    private static CustomerRow ToRow(CustomerRecord c) => new()
    {
        Id = c.Id, TenantId = c.TenantId, Code = c.Code, Name = c.Name,
        TaxId = c.TaxId, TerritoryCode = c.TerritoryCode,
        CreditLimitAmount = c.CreditLimit.Amount, CurrencyCode = c.CreditLimit.CurrencyCode,
        PaymentTermsDays = c.PaymentTermsDays, IsActive = c.IsActive,
        Version = c.Version, CreatedAtUtc = c.CreatedAtUtc, CreatedBy = c.CreatedBy
    };

    private static PriceListItemRecord ToDomain(PriceListItemRow r) => new(
        r.Id, r.TenantId, r.PriceListId, r.ProductId, r.UomId,
        new Money(r.UnitPrice, r.CurrencyCode), r.ValidFromUtc, r.ValidToUtc, r.Version);

    private static PriceListItemRow ToRow(PriceListItemRecord i) => new()
    {
        Id = i.Id, TenantId = i.TenantId, PriceListId = i.PriceListId, ProductId = i.ProductId,
        UomId = i.UomId, UnitPrice = i.UnitPrice.Amount, CurrencyCode = i.UnitPrice.CurrencyCode,
        ValidFromUtc = i.ValidFromUtc, ValidToUtc = i.ValidToUtc, Version = i.Version
    };
}
