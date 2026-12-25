using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.MasterData.Domain;

namespace NERP.Modules.MasterData.Application;

public sealed record ImportProductRowInput(string? Sku, string? Name, string? BaseUomCode);

public sealed class ProductMdmService(
    IMasterDataRepository coreRepo,
    IProductMdmRepository repo,
    IClock clock)
{
    // =========================================================================
    // Wave PROD-1: Product Types, Core Product V3, Lifecycle, Paginated Search
    // =========================================================================
    public async Task<Result<ProductTypeRecord>> CreateProductTypeAsync(
        Guid tenantId, string code, string name, bool isStocked = true, bool isBundle = false, bool isReturnable = false,
        bool defaultAllowFraction = false, int sortOrder = 0, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<ProductTypeRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");
        var now = clock.UtcNow;
        var rec = new ProductTypeRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), isStocked, isBundle, isReturnable, defaultAllowFraction, true, sortOrder, now, now);
        await repo.SaveProductTypeAsync(rec, ct);
        return Result<ProductTypeRecord>.Success(rec);
    }

    public Task<IReadOnlyList<ProductTypeRecord>> ListProductTypesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListProductTypesAsync(tenantId, ct);

    public async Task<Result<ProductRecord>> CreateProductV3Async(
        Guid tenantId, string? sku, string name, Guid categoryId, Guid brandId, Guid baseUomId,
        Guid? productTypeId, ProductTrackingMode trackingMode, string? taxClassCode, string? description,
        bool startAsDraft, string actor, string? correlationId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result<ProductRecord>.Failure("VALIDATION_ERROR", "Product name is required.");
        var baseUom = await coreRepo.GetUomByIdAsync(tenantId, baseUomId, ct);
        if (baseUom is null) return Result<ProductRecord>.Failure("NOT_FOUND", "Base UOM not found.");
        if (await coreRepo.GetCategoryByIdAsync(tenantId, categoryId, ct) is null) return Result<ProductRecord>.Failure("NOT_FOUND", "Category not found.");
        if (await coreRepo.GetBrandByIdAsync(tenantId, brandId, ct) is null) return Result<ProductRecord>.Failure("NOT_FOUND", "Brand not found.");
        ProductTypeRecord? pType = null;
        if (productTypeId.HasValue)
        {
            pType = await repo.GetProductTypeByIdAsync(tenantId, productTypeId.Value, ct);
            if (pType is null) return Result<ProductRecord>.Failure("NOT_FOUND", "ProductType not found.");
        }

        var existing = await coreRepo.ListProductsAsync(tenantId, ct);
        var resolvedSku = string.IsNullOrWhiteSpace(sku) ? $"SKU-{(existing.Count + 1):D6}" : sku.Trim().ToUpperInvariant();
        if (existing.Any(p => p.Sku.Equals(resolvedSku, StringComparison.OrdinalIgnoreCase)))
            return Result<ProductRecord>.Failure("CONFLICT", $"SKU '{resolvedSku}' already exists.");

        var now = clock.UtcNow;
        var status = startAsDraft ? ProductStatus.Draft : ProductStatus.Active;
        var rec = new ProductRecord(
            Guid.NewGuid(), tenantId, resolvedSku, name.Trim(), categoryId, brandId, baseUomId,
            trackingMode, string.IsNullOrWhiteSpace(taxClassCode) ? "STANDARD" : taxClassCode.Trim().ToUpperInvariant(),
            status == ProductStatus.Active, 0, now, actor, now, actor,
            productTypeId, description?.Trim(), status, false, null);

        await coreRepo.SaveProductAsync(rec, ct);
        // Auto-register Base UOM in product_uoms
        await repo.SaveProductUomAsync(new ProductUomRecord(
            Guid.NewGuid(), tenantId, rec.Id, baseUomId, true, pType?.DefaultAllowFraction ?? false,
            (pType?.DefaultAllowFraction ?? false) ? 3 : 0, true, true, true, true, now, actor), ct);
        await repo.SaveStatusHistoryAsync(new ProductStatusHistoryRecord(
            Guid.NewGuid(), tenantId, rec.Id, null, status.ToString(), "INITIAL", "Product created", now, actor), ct);
        await repo.SaveChangeLogAsync(new ProductChangeLogRecord(
            Guid.NewGuid(), tenantId, rec.Id, "CREATED", correlationId, null,
            JsonSerializer.Serialize(new { rec.Sku, rec.Name, Status = rec.Status.ToString(), rec.TrackingMode }), now, actor), ct);

        return Result<ProductRecord>.Success(rec);
    }

    public async Task<Result<ProductRecord>> UpdateProductV3Async(
        Guid tenantId, Guid productId, long expectedVersion, string name, string? description,
        Guid? productTypeId, ProductTrackingMode? trackingMode, string actor, string? correlationId = null, CancellationToken ct = default)
    {
        var current = await coreRepo.GetProductByIdAsync(tenantId, productId, ct);
        if (current is null) return Result<ProductRecord>.Failure("NOT_FOUND", "Product not found.");
        if (current.Version != expectedVersion)
            return Result<ProductRecord>.Failure("MDM_CONCURRENCY_CONFLICT", $"Row version conflict: expected {expectedVersion}, actual {current.Version}.");

        if (trackingMode.HasValue && trackingMode.Value != current.TrackingMode && current.TrackingPolicyLocked)
            return Result<ProductRecord>.Failure("MDM_TRACKING_LOCKED", "Tracking policy is locked after first transaction.");

        var now = clock.UtcNow;
        var updated = current with
        {
            Name = string.IsNullOrWhiteSpace(name) ? current.Name : name.Trim(),
            Description = description?.Trim() ?? current.Description,
            ProductTypeId = productTypeId ?? current.ProductTypeId,
            TrackingMode = trackingMode ?? current.TrackingMode,
            Version = current.Version + 1,
            UpdatedAtUtc = now,
            UpdatedBy = actor
        };
        await coreRepo.SaveProductAsync(updated, ct);
        await repo.SaveChangeLogAsync(new ProductChangeLogRecord(
            Guid.NewGuid(), tenantId, productId, "UPDATED", correlationId,
            JsonSerializer.Serialize(new { current.Name, current.Description, current.TrackingMode, current.Version }),
            JsonSerializer.Serialize(new { updated.Name, updated.Description, updated.TrackingMode, updated.Version }), now, actor), ct);

        return Result<ProductRecord>.Success(updated);
    }

    public async Task<Result<ProductRecord>> LockTrackingPolicyAsync(Guid tenantId, Guid productId, string actor, string? correlationId = null, CancellationToken ct = default)
    {
        var current = await coreRepo.GetProductByIdAsync(tenantId, productId, ct);
        if (current is null) return Result<ProductRecord>.Failure("NOT_FOUND", "Product not found.");
        if (current.TrackingPolicyLocked) return Result<ProductRecord>.Success(current);
        var now = clock.UtcNow;
        var updated = current with { TrackingPolicyLocked = true, Version = current.Version + 1, UpdatedAtUtc = now, UpdatedBy = actor };
        await coreRepo.SaveProductAsync(updated, ct);
        await repo.SaveChangeLogAsync(new ProductChangeLogRecord(
            Guid.NewGuid(), tenantId, productId, "TRACKING_LOCKED", correlationId,
            "{\"trackingPolicyLocked\":false}", "{\"trackingPolicyLocked\":true}", now, actor), ct);
        return Result<ProductRecord>.Success(updated);
    }

    public async Task<Result<ProductRecord>> TransitionStatusAsync(
        Guid tenantId, Guid productId, ProductStatus newStatus, string reasonCode, string reason, string actor, string? correlationId = null, CancellationToken ct = default)
    {
        var current = await coreRepo.GetProductByIdAsync(tenantId, productId, ct);
        if (current is null) return Result<ProductRecord>.Failure("NOT_FOUND", "Product not found.");
        if (current.Status == ProductStatus.Archived && newStatus != ProductStatus.Archived)
            return Result<ProductRecord>.Failure("CONFLICT", "Archived products cannot be reactivated.");

        var now = clock.UtcNow;
        var updated = current with
        {
            Status = newStatus,
            IsActive = newStatus == ProductStatus.Active,
            Version = current.Version + 1,
            UpdatedAtUtc = now,
            UpdatedBy = actor
        };
        await coreRepo.SaveProductAsync(updated, ct);
        await repo.SaveStatusHistoryAsync(new ProductStatusHistoryRecord(
            Guid.NewGuid(), tenantId, productId, current.Status.ToString(), newStatus.ToString(), reasonCode, reason, now, actor), ct);
        await repo.SaveChangeLogAsync(new ProductChangeLogRecord(
            Guid.NewGuid(), tenantId, productId, $"STATUS_{newStatus.ToString().ToUpperInvariant()}", correlationId,
            JsonSerializer.Serialize(new { status = current.Status.ToString() }),
            JsonSerializer.Serialize(new { status = newStatus.ToString(), reason }), now, actor), ct);
        return Result<ProductRecord>.Success(updated);
    }

    public async Task<ProductPagedResultDto> SearchProductsAsync(
        Guid tenantId, string? search, ProductStatus? status, Guid? productTypeId, Guid? categoryId, Guid? brandId,
        int page = 1, int pageSize = 25, string? sortBy = "sku", CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        IEnumerable<ProductRecord> q = await coreRepo.ListProductsAsync(tenantId, ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            q = q.Where(p => p.Sku.Contains(term, StringComparison.OrdinalIgnoreCase)
                             || p.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (status.HasValue) q = q.Where(p => p.Status == status.Value);
        if (productTypeId.HasValue) q = q.Where(p => p.ProductTypeId == productTypeId.Value);
        if (categoryId.HasValue) q = q.Where(p => p.CategoryId == categoryId.Value);
        if (brandId.HasValue) q = q.Where(p => p.BrandId == brandId.Value);

        q = (sortBy ?? "sku").Trim().ToLowerInvariant() switch
        {
            "name" => q.OrderBy(p => p.Name),
            "status" => q.OrderBy(p => p.Status).ThenBy(p => p.Sku),
            "updated" => q.OrderByDescending(p => p.UpdatedAtUtc ?? p.CreatedAtUtc),
            _ => q.OrderBy(p => p.Sku)
        };

        var all = q.ToList();
        return new ProductPagedResultDto(page, pageSize, all.Count, all.Skip((page - 1) * pageSize).Take(pageSize).ToList());
    }

    // =========================================================================
    // Permitted UOMs, Cycle-Free Conversions, Packaging & Normalized Barcodes
    // =========================================================================
    public async Task<Result<ProductUomRecord>> AddProductUomAsync(
        Guid tenantId, Guid productId, Guid uomId, bool allowFraction, int decimalPrecision,
        bool isPurchaseUom, bool isSalesUom, bool isInventoryUom, string actor, CancellationToken ct = default)
    {
        var prod = await coreRepo.GetProductByIdAsync(tenantId, productId, ct);
        if (prod is null) return Result<ProductUomRecord>.Failure("NOT_FOUND", "Product not found.");
        if (await coreRepo.GetUomByIdAsync(tenantId, uomId, ct) is null) return Result<ProductUomRecord>.Failure("NOT_FOUND", "UOM not found.");
        if (decimalPrecision is < 0 or > 6) return Result<ProductUomRecord>.Failure("VALIDATION_ERROR", "DecimalPrecision must be 0..6.");
        if (!allowFraction && decimalPrecision > 0) return Result<ProductUomRecord>.Failure("VALIDATION_ERROR", "DecimalPrecision must be 0 when AllowFraction is false.");

        var existing = await repo.ListProductUomsAsync(tenantId, productId, ct);
        if (existing.Any(u => u.UomId == uomId))
            return Result<ProductUomRecord>.Failure("CONFLICT", "UOM is already assigned to this product.");

        var rec = new ProductUomRecord(Guid.NewGuid(), tenantId, productId, uomId, uomId == prod.BaseUomId, allowFraction, decimalPrecision, isPurchaseUom, isSalesUom, isInventoryUom, true, clock.UtcNow, actor);
        await repo.SaveProductUomAsync(rec, ct);
        return Result<ProductUomRecord>.Success(rec);
    }

    public Task<IReadOnlyList<ProductUomRecord>> ListProductUomsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
        => repo.ListProductUomsAsync(tenantId, productId, ct);

    public async Task<Result<ProductUomConversion>> AddUomConversionAsync(
        Guid tenantId, Guid productId, Guid fromUomId, Guid toUomId, decimal factor, DateOnly? effectiveFrom, DateOnly? effectiveTo, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductUomConversion>.Failure("NOT_FOUND", "Product not found.");
        if (fromUomId == toUomId) return Result<ProductUomConversion>.Failure("MDM_UOM_CYCLE", "FromUomId and ToUomId cannot be identical.");
        if (factor <= 0m) return Result<ProductUomConversion>.Failure("VALIDATION_ERROR", "Conversion factor must be > 0.");
        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveTo.Value < effectiveFrom.Value)
            return Result<ProductUomConversion>.Failure("VALIDATION_ERROR", "EffectiveTo must be >= EffectiveFrom.");

        // Cycle guard: check if toUomId can already reach fromUomId
        var existing = await coreRepo.ListConversionsAsync(tenantId, productId, ct);
        if (WouldCreateUomCycle(existing, fromUomId, toUomId))
            return Result<ProductUomConversion>.Failure("MDM_UOM_CYCLE", "UOM conversion would create a cycle.");

        var rec = new ProductUomConversion(
            Guid.NewGuid(), tenantId, productId, fromUomId, toUomId,
            decimal.Round(factor, 6, MidpointRounding.AwayFromZero),
            effectiveFrom ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), effectiveTo, "Active", clock.UtcNow, actor);
        await coreRepo.SaveConversionAsync(rec, ct);
        return Result<ProductUomConversion>.Success(rec);
    }

    public async Task<Result<ProductBarcode>> AddNormalizedBarcodeAsync(
        Guid tenantId, Guid productId, Guid uomId, string rawBarcode, string barcodeType, Guid? packagingId, bool isPrimary, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductBarcode>.Failure("NOT_FOUND", "Product not found.");
        var norm = new string((rawBarcode ?? string.Empty).Trim().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(norm)) return Result<ProductBarcode>.Failure("VALIDATION_ERROR", "Barcode is required.");

        var conflict = await coreRepo.GetBarcodeAsync(tenantId, norm, ct);
        if (conflict is not null && conflict.IsActive)
            return Result<ProductBarcode>.Failure("MDM_BARCODE_CONFLICT", $"Barcode '{norm}' is already assigned to another active product/UOM.");

        var rec = new ProductBarcode(Guid.NewGuid(), tenantId, productId, uomId, norm, isPrimary, string.IsNullOrWhiteSpace(barcodeType) ? "EAN13" : barcodeType.Trim().ToUpperInvariant(), packagingId, true, clock.UtcNow, actor);
        await coreRepo.SaveBarcodeAsync(rec, ct);
        return Result<ProductBarcode>.Success(rec);
    }

    public async Task<Result<ProductPackagingRecord>> AddPackagingAsync(
        Guid tenantId, Guid productId, Guid uomId, string packagingLevel, decimal? lengthCm, decimal? widthCm, decimal? heightCm,
        decimal? grossWeightKg, decimal? netWeightKg, bool isStackable, int? maxStackLayers, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductPackagingRecord>.Failure("NOT_FOUND", "Product not found.");
        decimal? cbm = (lengthCm.HasValue && widthCm.HasValue && heightCm.HasValue)
            ? decimal.Round((lengthCm.Value * widthCm.Value * heightCm.Value) / 1_000_000m, 6, MidpointRounding.AwayFromZero)
            : null;
        var rec = new ProductPackagingRecord(
            Guid.NewGuid(), tenantId, productId, uomId, string.IsNullOrWhiteSpace(packagingLevel) ? "UNIT" : packagingLevel.Trim().ToUpperInvariant(),
            lengthCm, widthCm, heightCm, grossWeightKg, netWeightKg, cbm, isStackable, maxStackLayers, true, clock.UtcNow, actor);
        await repo.SavePackagingAsync(rec, ct);
        return Result<ProductPackagingRecord>.Success(rec);
    }

    public Task<IReadOnlyList<ProductPackagingRecord>> ListPackagingAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
        => repo.ListPackagingAsync(tenantId, productId, ct);

    // =========================================================================
    // Wave PROD-2: Attributes, Media, Documents, Suppliers (No Price) & Warehouse Params (No Stock)
    // =========================================================================
    public async Task<Result<ProductAttributeRecord>> CreateAttributeAsync(Guid tenantId, string code, string name, string dataType = "TEXT", bool isRequired = false, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<ProductAttributeRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");
        var rec = new ProductAttributeRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), dataType.Trim().ToUpperInvariant(), isRequired, true);
        await repo.SaveAttributeAsync(rec, ct);
        return Result<ProductAttributeRecord>.Success(rec);
    }

    public async Task<Result<ProductAttributeValueRecord>> SetAttributeValueAsync(Guid tenantId, Guid productId, Guid attributeId, string value, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductAttributeValueRecord>.Failure("NOT_FOUND", "Product not found.");
        var rec = new ProductAttributeValueRecord(Guid.NewGuid(), tenantId, productId, attributeId, value.Trim(), clock.UtcNow, actor);
        await repo.SaveAttributeValueAsync(rec, ct);
        return Result<ProductAttributeValueRecord>.Success(rec);
    }

    public async Task<Result<ProductImageRecord>> AddImageAsync(Guid tenantId, Guid productId, Guid fileObjectId, string fileName, string contentType, long fileSizeBytes, string checksumSha256, bool isPrimary, int sortOrder, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductImageRecord>.Failure("NOT_FOUND", "Product not found.");
        if (fileSizeBytes <= 0 || string.IsNullOrWhiteSpace(checksumSha256) || checksumSha256.Trim().Length != 64)
            return Result<ProductImageRecord>.Failure("VALIDATION_ERROR", "Valid FileSizeBytes > 0 and 64-char SHA-256 checksum are required.");
        var rec = new ProductImageRecord(Guid.NewGuid(), tenantId, productId, fileObjectId, fileName.Trim(), contentType.Trim(), fileSizeBytes, checksumSha256.Trim().ToLowerInvariant(), isPrimary, sortOrder, clock.UtcNow, actor);
        await repo.SaveImageAsync(rec, ct);
        return Result<ProductImageRecord>.Success(rec);
    }

    public async Task<Result<ProductDocumentRecord>> AddDocumentAsync(Guid tenantId, Guid productId, string documentType, Guid fileObjectId, string fileName, string contentType, long fileSizeBytes, string checksumSha256, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductDocumentRecord>.Failure("NOT_FOUND", "Product not found.");
        if (fileSizeBytes <= 0 || string.IsNullOrWhiteSpace(checksumSha256) || checksumSha256.Trim().Length != 64)
            return Result<ProductDocumentRecord>.Failure("VALIDATION_ERROR", "Valid FileSizeBytes > 0 and 64-char SHA-256 checksum are required.");
        var rec = new ProductDocumentRecord(Guid.NewGuid(), tenantId, productId, documentType.Trim().ToUpperInvariant(), fileObjectId, fileName.Trim(), contentType.Trim(), fileSizeBytes, checksumSha256.Trim().ToLowerInvariant(), null, null, clock.UtcNow, actor);
        await repo.SaveDocumentAsync(rec, ct);
        return Result<ProductDocumentRecord>.Success(rec);
    }

    public async Task<Result<ProductSupplierRecord>> MapSupplierAsync(
        Guid tenantId, Guid productId, Guid supplierId, string? supplierProductCode, bool isPreferred, decimal minOrderQty, int leadTimeDays, Guid? purchaseUomId, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductSupplierRecord>.Failure("NOT_FOUND", "Product not found.");
        if (minOrderQty <= 0m || leadTimeDays < 0)
            return Result<ProductSupplierRecord>.Failure("VALIDATION_ERROR", "MinOrderQty must be > 0 and LeadTimeDays >= 0.");
        var rec = new ProductSupplierRecord(Guid.NewGuid(), tenantId, productId, supplierId, supplierProductCode?.Trim(), isPreferred, decimal.Round(minOrderQty, 4, MidpointRounding.AwayFromZero), leadTimeDays, purchaseUomId, "Active", clock.UtcNow, actor);
        await repo.SaveProductSupplierAsync(rec, ct);
        return Result<ProductSupplierRecord>.Success(rec);
    }

    public Task<IReadOnlyList<ProductSupplierRecord>> ListProductSuppliersAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
        => repo.ListProductSuppliersAsync(tenantId, productId, ct);

    public async Task<Result<ProductWarehouseSettingRecord>> UpsertWarehouseSettingAsync(
        Guid tenantId, Guid productId, Guid warehouseId, decimal minStockQty, decimal? maxStockQty, decimal reorderPointQty,
        string? putawayPreference, string? pickingPreference, string? storageConstraints, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetProductByIdAsync(tenantId, productId, ct) is null)
            return Result<ProductWarehouseSettingRecord>.Failure("NOT_FOUND", "Product not found.");
        if (minStockQty < 0m || reorderPointQty < 0m || (maxStockQty.HasValue && maxStockQty.Value < minStockQty))
            return Result<ProductWarehouseSettingRecord>.Failure("VALIDATION_ERROR", "Invalid min/max/reorder stock thresholds.");
        var rec = new ProductWarehouseSettingRecord(
            Guid.NewGuid(), tenantId, productId, warehouseId, minStockQty, maxStockQty, reorderPointQty,
            putawayPreference?.Trim(), pickingPreference?.Trim(), storageConstraints?.Trim(), "Active", clock.UtcNow, actor);
        await repo.SaveWarehouseSettingAsync(rec, ct);
        return Result<ProductWarehouseSettingRecord>.Success(rec);
    }

    public Task<IReadOnlyList<ProductWarehouseSettingRecord>> ListWarehouseSettingsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
        => repo.ListWarehouseSettingsAsync(tenantId, productId, ct);

    public Task<IReadOnlyList<ProductStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
        => repo.ListStatusHistoryAsync(tenantId, productId, ct);

    public Task<IReadOnlyList<ProductChangeLogRecord>> ListChangeLogsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
        => repo.ListChangeLogsAsync(tenantId, productId, ct);

    // =========================================================================
    // Wave PROD-3: Two-Phase Idempotent Import (Validate -> Commit)
    // =========================================================================
    public async Task<Result<ProductImportJobRecord>> ValidateImportAsync(
        Guid tenantId, string idempotencyKey, string fileName, IReadOnlyList<ImportProductRowInput> rows, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return Result<ProductImportJobRecord>.Failure("VALIDATION_ERROR", "IdempotencyKey is required.");
        var existingJob = await repo.GetImportJobByIdempotencyKeyAsync(tenantId, idempotencyKey.Trim(), ct);
        if (existingJob is not null) return Result<ProductImportJobRecord>.Success(existingJob);

        var jobId = Guid.NewGuid();
        var existingSkus = (await coreRepo.ListProductsAsync(tenantId, ct)).Select(p => p.Sku).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var uoms = (await coreRepo.ListUomsAsync(tenantId, ct)).Select(u => u.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int valid = 0, errors = 0;

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            string? err = null;
            if (string.IsNullOrWhiteSpace(r.Sku) || string.IsNullOrWhiteSpace(r.Name)) err = "SKU and Name are required.";
            else if (existingSkus.Contains(r.Sku.Trim())) err = $"Duplicate SKU '{r.Sku.Trim()}'.";
            else if (string.IsNullOrWhiteSpace(r.BaseUomCode) || !uoms.Contains(r.BaseUomCode.Trim())) err = $"Unknown BaseUomCode '{r.BaseUomCode}'.";

            if (err is not null)
            {
                errors++;
                await repo.SaveImportRowAsync(new ProductImportRowRecord(Guid.NewGuid(), tenantId, jobId, i + 1, r.Sku, r.Name, r.BaseUomCode, "Error", err), ct);
            }
            else
            {
                valid++;
                existingSkus.Add(r.Sku!.Trim());
                await repo.SaveImportRowAsync(new ProductImportRowRecord(Guid.NewGuid(), tenantId, jobId, i + 1, r.Sku.Trim().ToUpperInvariant(), r.Name!.Trim(), r.BaseUomCode!.Trim().ToUpperInvariant(), "Valid", null), ct);
            }
        }

        var job = new ProductImportJobRecord(jobId, tenantId, idempotencyKey.Trim(), fileName.Trim(), "Validated", rows.Count, valid, errors, actor, clock.UtcNow, null);
        await repo.SaveImportJobAsync(job, ct);
        return Result<ProductImportJobRecord>.Success(job);
    }

    public async Task<Result<ProductImportJobRecord>> CommitImportAsync(
        Guid tenantId, Guid jobId, Guid defaultCategoryId, Guid defaultBrandId, string actor, CancellationToken ct = default)
    {
        var job = await repo.GetImportJobByIdAsync(tenantId, jobId, ct);
        if (job is null) return Result<ProductImportJobRecord>.Failure("NOT_FOUND", "Import job not found.");
        if (job.Status.Equals("Committed", StringComparison.OrdinalIgnoreCase))
            return Result<ProductImportJobRecord>.Success(job); // Idempotent replay!

        var rows = await repo.ListImportRowsAsync(tenantId, jobId, ct);
        var uomsByCode = (await coreRepo.ListUomsAsync(tenantId, ct)).ToDictionary(u => u.Code, u => u.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var r in rows.Where(x => x.ValidationStatus == "Valid"))
        {
            if (r.RawBaseUomCode is not null && uomsByCode.TryGetValue(r.RawBaseUomCode, out var uomId))
            {
                await CreateProductV3Async(tenantId, r.RawSku, r.RawName!, defaultCategoryId, defaultBrandId, uomId, null, ProductTrackingMode.None, "STANDARD", null, false, actor, $"import:{jobId}", ct);
                await repo.SaveImportRowAsync(r with { ValidationStatus = "Committed" }, ct);
            }
        }

        var committed = job with { Status = "Committed", CommittedAtUtc = clock.UtcNow };
        await repo.SaveImportJobAsync(committed, ct);
        return Result<ProductImportJobRecord>.Success(committed);
    }

    // =========================================================================
    // SFA Edge Catalog Provisioning (Active Permitted Sales UOMs + SHA-256)
    // =========================================================================
    public async Task<SfaProductProvisionPackageDto> BuildSfaProductProvisionPackageAsync(Guid tenantId, CancellationToken ct = default)
    {
        var products = (await coreRepo.ListProductsAsync(tenantId, ct)).Where(p => p.IsActive && p.Status == ProductStatus.Active).OrderBy(p => p.Sku).ToList();
        var uomsById = (await coreRepo.ListUomsAsync(tenantId, ct)).ToDictionary(u => u.Id, u => u.Code);
        var allBarcodes = (await coreRepo.ListBarcodesAsync(tenantId, ct)).Where(b => b.IsActive).ToList();

        var items = new List<SfaProductCatalogItemDto>();
        foreach (var p in products)
        {
            var prodUoms = (await repo.ListProductUomsAsync(tenantId, p.Id, ct)).Where(u => u.IsActive && u.IsSalesUom).ToList();
            var convs = await coreRepo.ListConversionsAsync(tenantId, p.Id, ct);
            var uomSnapshots = prodUoms.Select(u =>
            {
                var factor = u.IsBase ? 1m : (convs.FirstOrDefault(c => c.FromUomId == u.UomId && c.ToUomId == p.BaseUomId)?.Factor ?? 1m);
                return new SfaProductUomSnapshotDto(u.UomId, uomsById.GetValueOrDefault(u.UomId, "PCS"), u.IsBase, factor, u.AllowFraction, u.DecimalPrecision);
            }).ToList();

            var bcs = allBarcodes.Where(b => b.ProductId == p.Id).Select(b => b.Barcode).OrderBy(x => x).ToList();
            items.Add(new SfaProductCatalogItemDto(p.Id, p.Sku, p.Name, p.Status.ToString(), uomsById.GetValueOrDefault(p.BaseUomId, "PCS"), bcs, uomSnapshots));
        }

        var canonical = string.Join("|", items.Select(x => $"{x.ProductId}:{x.Sku}:{x.Status}:{string.Join(",", x.Barcodes)}"));
        var sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}|sfa-products|v3|{canonical}"))).ToLowerInvariant();
        return new SfaProductProvisionPackageDto(tenantId, "3.3", clock.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture), sha, clock.UtcNow, items);
    }

    private static bool WouldCreateUomCycle(IReadOnlyList<ProductUomConversion> existing, Guid fromUomId, Guid toUomId)
    {
        var visited = new HashSet<Guid> { fromUomId };
        var queue = new Queue<Guid>();
        queue.Enqueue(toUomId);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (!visited.Add(cur)) return true;
            foreach (var edge in existing.Where(e => e.FromUomId == cur))
                queue.Enqueue(edge.ToUomId);
        }
        return false;
    }
}
