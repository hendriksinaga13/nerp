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
public sealed class PostgresMasterDataRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IMasterDataRepository, ICustomerMdmRepository, IProductMdmRepository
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
        r.IsActive, r.Version, r.CreatedAtUtc, r.CreatedBy,
        r.LegalName, r.CustomerTypeId, r.CustomerGroupId, r.CustomerChannelId, r.ParentCustomerId,
        r.PrimaryPhone, r.PrimaryEmail, r.Website,
        Enum.TryParse<CustomerStatus>(r.Status, ignoreCase: true, out var st) ? st : CustomerStatus.Active,
        r.Notes, r.MetadataJson, r.UpdatedAtUtc, r.UpdatedBy);

    private static CustomerRow ToRow(CustomerRecord c) => new()
    {
        Id = c.Id, TenantId = c.TenantId, Code = c.Code, Name = c.Name,
        TaxId = c.TaxId, TerritoryCode = c.TerritoryCode,
        CreditLimitAmount = c.CreditLimit.Amount, CurrencyCode = c.CreditLimit.CurrencyCode,
        PaymentTermsDays = c.PaymentTermsDays, IsActive = c.IsActive,
        Version = c.Version, CreatedAtUtc = c.CreatedAtUtc, CreatedBy = c.CreatedBy,
        LegalName = c.LegalName, CustomerTypeId = c.CustomerTypeId, CustomerGroupId = c.CustomerGroupId,
        CustomerChannelId = c.CustomerChannelId, ParentCustomerId = c.ParentCustomerId,
        PrimaryPhone = c.PrimaryPhone, PrimaryEmail = c.PrimaryEmail, Website = c.Website,
        Status = c.Status.ToString(), Notes = c.Notes, MetadataJson = c.MetadataJson,
        UpdatedAtUtc = c.UpdatedAtUtc ?? c.CreatedAtUtc, UpdatedBy = c.UpdatedBy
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

    // =========================================================================
    // Customer MDM V3 (Waves CUST-1..CUST-5 — 20 Relational Tables)
    // =========================================================================
    private async Task UpsertAsync<T>(T entity, Func<NerpPostgresDbContext, DbSet<T>> setSelector, Guid tenantId, Guid id, CancellationToken ct) where T : class, ITenantScoped
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var set = setSelector(db);
        var exists = await set.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && EF.Property<Guid>(x, "Id") == id, ct);
        if (exists) set.Update(entity); else set.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveCustomerTypeAsync(CustomerTypeRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerTypes, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerTypeRecord>> ListCustomerTypesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerTypes.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task SaveCustomerGroupAsync(CustomerGroupRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerGroups, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerGroupRecord>> ListCustomerGroupsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerGroups.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task SaveCustomerChannelAsync(CustomerChannelRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerChannels, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerChannelRecord>> ListCustomerChannelsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerChannels.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task SaveClassificationTypeAsync(CustomerClassificationTypeRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerClassificationTypes, rec.TenantId, rec.Id, ct);
    public Task SaveClassificationAsync(CustomerClassificationRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerClassifications, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerClassificationRecord>> ListClassificationsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerClassifications.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToListAsync(ct);
    }

    public Task SaveAddressAsync(CustomerAddressRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerAddresses, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerAddressRecord>> ListAddressesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerAddresses.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.IsPrimary).ToListAsync(ct);
    }

    public Task SaveContactAsync(CustomerContactRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerContacts, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerContactRecord>> ListContactsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerContacts.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.IsPrimary).ToListAsync(ct);
    }

    public Task SaveContactChannelAsync(CustomerContactChannelRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerContactChannels, rec.TenantId, rec.Id, ct);

    public Task SaveIdentifierAsync(CustomerIdentifierRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerIdentifiers, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerIdentifierRecord>> ListIdentifiersAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerIdentifiers.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToListAsync(ct);
    }
    public async Task<IReadOnlyList<CustomerIdentifierRecord>> FindIdentifiersByHashAsync(Guid tenantId, string searchHash, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerIdentifiers.AsNoTracking().Where(x => x.TenantId == tenantId && x.IdentifierSearchHash == searchHash).ToListAsync(ct);
    }

    public Task SaveDocumentAsync(CustomerDocumentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerDocuments, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerDocumentRecord>> ListDocumentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerDocuments.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToListAsync(ct);
    }

    public Task SaveRelationshipAsync(CustomerRelationshipRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerRelationships, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerRelationshipRecord>> ListRelationshipsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerRelationships.AsNoTracking().Where(x => x.TenantId == tenantId && (x.FromCustomerId == customerId || x.ToCustomerId == customerId)).ToListAsync(ct);
    }

    public Task SaveBranchAssignmentAsync(CustomerBranchAssignmentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerBranchAssignments, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerBranchAssignmentRecord>> ListBranchAssignmentsAsync(Guid tenantId, Guid? customerId = null, Guid? branchId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.CustomerBranchAssignments.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (customerId.HasValue) q = q.Where(x => x.CustomerId == customerId.Value);
        if (branchId.HasValue) q = q.Where(x => x.BranchId == branchId.Value);
        return await q.ToListAsync(ct);
    }

    public Task SaveSalesAssignmentAsync(CustomerSalesAssignmentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerSalesAssignments, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerSalesAssignmentRecord>> ListSalesAssignmentsAsync(Guid tenantId, Guid? customerId = null, Guid? salesmanId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.CustomerSalesAssignments.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (customerId.HasValue) q = q.Where(x => x.CustomerId == customerId.Value);
        if (salesmanId.HasValue) q = q.Where(x => x.SalesmanId == salesmanId.Value);
        return await q.ToListAsync(ct);
    }

    public Task SaveTerritoryAssignmentAsync(CustomerTerritoryAssignmentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerTerritoryAssignments, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerTerritoryAssignmentRecord>> ListTerritoryAssignmentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerTerritoryAssignments.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToListAsync(ct);
    }

    public Task SaveNoteAsync(CustomerNoteRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerNotes, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerNoteRecord>> ListNotesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerNotes.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public Task SaveStatusHistoryAsync(CustomerStatusHistoryRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerStatusHistories, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerStatusHistories.AsNoTracking().Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);
    }

    public Task SaveChangeRequestAsync(CustomerChangeRequestRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerChangeRequests, rec.TenantId, rec.Id, ct);
    public async Task<CustomerChangeRequestRecord?> GetChangeRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerChangeRequests.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }
    public async Task<IReadOnlyList<CustomerChangeRequestRecord>> ListChangeRequestsAsync(Guid tenantId, string? status = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.CustomerChangeRequests.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        return await q.OrderByDescending(x => x.RequestedAtUtc).ToListAsync(ct);
    }

    public Task SaveMergeHistoryAsync(CustomerMergeHistoryRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerMergeHistories, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerMergeHistoryRecord>> ListMergeHistoryAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerMergeHistories.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.MergedAtUtc).ToListAsync(ct);
    }

    public Task SaveImportJobAsync(CustomerImportJobRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerImportJobs, rec.TenantId, rec.Id, ct);
    public async Task<CustomerImportJobRecord?> GetImportJobByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerImportJobs.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public Task SaveImportRowAsync(CustomerImportRowRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.CustomerImportRows, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerImportRowRecord>> ListImportRowsAsync(Guid tenantId, Guid importJobId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.CustomerImportRows.AsNoTracking().Where(x => x.TenantId == tenantId && x.ImportJobId == importJobId).OrderBy(x => x.RowNumber).ToListAsync(ct);
    }

    // =========================================================================
    // Product MDM V3 (Waves PROD-1..PROD-4 — 13 Relational Tables)
    // =========================================================================
    public Task SaveProductTypeAsync(ProductTypeRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductTypes, rec.TenantId, rec.Id, ct);
    public async Task<ProductTypeRecord?> GetProductTypeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductTypes.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }
    public async Task<IReadOnlyList<ProductTypeRecord>> ListProductTypesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductTypes.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task SaveProductUomAsync(ProductUomRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductUoms, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductUomRecord>> ListProductUomsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductUoms.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.IsBase).ToListAsync(ct);
    }

    public Task SavePackagingAsync(ProductPackagingRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductPackagings, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductPackagingRecord>> ListPackagingAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductPackagings.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).ToListAsync(ct);
    }

    public Task SaveAttributeAsync(ProductAttributeRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductAttributes, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductAttributeRecord>> ListAttributesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductAttributes.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public Task SaveAttributeValueAsync(ProductAttributeValueRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductAttributeValues, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductAttributeValueRecord>> ListAttributeValuesAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductAttributeValues.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).ToListAsync(ct);
    }

    public Task SaveImageAsync(ProductImageRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductImages, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductImageRecord>> ListImagesAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductImages.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ToListAsync(ct);
    }

    public Task SaveDocumentAsync(ProductDocumentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductDocuments, rec.TenantId, rec.Id, ct);
    async Task<IReadOnlyList<ProductDocumentRecord>> IProductMdmRepository.ListDocumentsAsync(Guid tenantId, Guid productId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductDocuments.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).ToListAsync(ct);
    }

    public Task SaveProductSupplierAsync(ProductSupplierRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductSuppliers, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductSupplierRecord>> ListProductSuppliersAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductSuppliers.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.IsPreferred).ToListAsync(ct);
    }

    public Task SaveWarehouseSettingAsync(ProductWarehouseSettingRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductWarehouseSettings, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductWarehouseSettingRecord>> ListWarehouseSettingsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductWarehouseSettings.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).ToListAsync(ct);
    }

    public Task SaveStatusHistoryAsync(ProductStatusHistoryRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductStatusHistories, rec.TenantId, rec.Id, ct);
    async Task<IReadOnlyList<ProductStatusHistoryRecord>> IProductMdmRepository.ListStatusHistoryAsync(Guid tenantId, Guid productId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductStatusHistories.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);
    }

    public Task SaveChangeLogAsync(ProductChangeLogRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductChangeLogs, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<ProductChangeLogRecord>> ListChangeLogsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductChangeLogs.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId).OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);
    }

    public Task SaveImportJobAsync(ProductImportJobRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductImportJobs, rec.TenantId, rec.Id, ct);
    async Task<ProductImportJobRecord?> IProductMdmRepository.GetImportJobByIdAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductImportJobs.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }
    public async Task<ProductImportJobRecord?> GetImportJobByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductImportJobs.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey, ct);
    }

    public Task SaveImportRowAsync(ProductImportRowRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.ProductImportRows, rec.TenantId, rec.Id, ct);
    async Task<IReadOnlyList<ProductImportRowRecord>> IProductMdmRepository.ListImportRowsAsync(Guid tenantId, Guid importJobId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProductImportRows.AsNoTracking().Where(x => x.TenantId == tenantId && x.ImportJobId == importJobId).OrderBy(x => x.RowNumber).ToListAsync(ct);
    }
}
