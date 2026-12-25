using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.MasterData.Domain;

namespace NERP.Modules.MasterData.Application;

public sealed record ImportCustomerRowInput(string? CustomerCode, string? CustomerName, string? PrimaryPhone);

public sealed class CustomerMdmService(
    IMasterDataRepository coreRepo,
    ICustomerMdmRepository repo,
    IClock clock)
{
    private static readonly byte[] AesKey = SHA256.HashData(Encoding.UTF8.GetBytes("NERP-MDM-PII-ENCRYPTION-V3-KEY-DERIVATION"));

    // =========================================================================
    // Wave CUST-1: Classifications, Paginated Search, Lifecycle & Hierarchy
    // =========================================================================
    public async Task<Result<CustomerTypeRecord>> CreateCustomerTypeAsync(Guid tenantId, string code, string name, string? description = null, int sortOrder = 0, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) return Result<CustomerTypeRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");
        var now = clock.UtcNow;
        var rec = new CustomerTypeRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), description?.Trim(), true, sortOrder, now, now);
        await repo.SaveCustomerTypeAsync(rec, ct);
        return Result<CustomerTypeRecord>.Success(rec);
    }

    public Task<IReadOnlyList<CustomerTypeRecord>> ListCustomerTypesAsync(Guid tenantId, CancellationToken ct = default) => repo.ListCustomerTypesAsync(tenantId, ct);

    public async Task<Result<CustomerGroupRecord>> CreateCustomerGroupAsync(Guid tenantId, string code, string name, string? description = null, int sortOrder = 0, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) return Result<CustomerGroupRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");
        var now = clock.UtcNow;
        var rec = new CustomerGroupRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), description?.Trim(), true, sortOrder, now, now);
        await repo.SaveCustomerGroupAsync(rec, ct);
        return Result<CustomerGroupRecord>.Success(rec);
    }

    public Task<IReadOnlyList<CustomerGroupRecord>> ListCustomerGroupsAsync(Guid tenantId, CancellationToken ct = default) => repo.ListCustomerGroupsAsync(tenantId, ct);

    public async Task<Result<CustomerChannelRecord>> CreateCustomerChannelAsync(Guid tenantId, string code, string name, string? description = null, int sortOrder = 0, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) return Result<CustomerChannelRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");
        var now = clock.UtcNow;
        var rec = new CustomerChannelRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), description?.Trim(), true, sortOrder, now, now);
        await repo.SaveCustomerChannelAsync(rec, ct);
        return Result<CustomerChannelRecord>.Success(rec);
    }

    public Task<IReadOnlyList<CustomerChannelRecord>> ListCustomerChannelsAsync(Guid tenantId, CancellationToken ct = default) => repo.ListCustomerChannelsAsync(tenantId, ct);

    public async Task<Result<CustomerRecord>> CreateCustomerV3Async(
        Guid tenantId, string? code, string name, string? legalName,
        Guid? customerTypeId, Guid? customerGroupId, Guid? customerChannelId, Guid? parentCustomerId,
        string? primaryPhone, string? primaryEmail, string? website,
        decimal creditLimitAmount, string currencyCode, int paymentTermsDays,
        bool startAsDraft, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result<CustomerRecord>.Failure("VALIDATION_ERROR", "Customer name is required.");
        if (creditLimitAmount < 0m || paymentTermsDays < 0) return Result<CustomerRecord>.Failure("VALIDATION_ERROR", "CreditLimit and PaymentTermsDays must be >= 0.");

        var existing = await coreRepo.ListCustomersAsync(tenantId, ct);
        var resolvedCode = string.IsNullOrWhiteSpace(code)
            ? $"CUST-{(existing.Count + 1):D6}"
            : code.Trim().ToUpperInvariant();
        if (existing.Any(c => c.Code.Equals(resolvedCode, StringComparison.OrdinalIgnoreCase)))
            return Result<CustomerRecord>.Failure("CONFLICT", $"Customer code '{resolvedCode}' already exists.");

        if (parentCustomerId.HasValue && await coreRepo.GetCustomerByIdAsync(tenantId, parentCustomerId.Value, ct) is null)
            return Result<CustomerRecord>.Failure("NOT_FOUND", "Parent customer not found.");

        var now = clock.UtcNow;
        var status = startAsDraft ? CustomerStatus.Draft : CustomerStatus.Active;
        var rec = new CustomerRecord(
            Guid.NewGuid(), tenantId, resolvedCode, name.Trim(), null, null,
            new Money(decimal.Round(creditLimitAmount, 2, MidpointRounding.AwayFromZero), string.IsNullOrWhiteSpace(currencyCode) ? "IDR" : currencyCode.Trim().ToUpperInvariant()),
            paymentTermsDays, status == CustomerStatus.Active, 0, now, actor,
            legalName?.Trim(), customerTypeId, customerGroupId, customerChannelId, parentCustomerId,
            primaryPhone?.Trim(), primaryEmail?.Trim(), website?.Trim(), status, null, null, now, actor);

        await coreRepo.SaveCustomerAsync(rec, ct);
        await repo.SaveStatusHistoryAsync(new CustomerStatusHistoryRecord(
            Guid.NewGuid(), tenantId, rec.Id, null, status.ToString(), "INITIAL", "Customer created", now, actor, null), ct);
        return Result<CustomerRecord>.Success(rec);
    }

    public async Task<Result<CustomerRecord>> UpdateCustomerV3Async(
        Guid tenantId, Guid customerId, long expectedVersion, string name, string? legalName,
        Guid? customerTypeId, Guid? customerGroupId, Guid? customerChannelId, Guid? parentCustomerId,
        string? primaryPhone, string? primaryEmail, string? website, string actor, CancellationToken ct = default)
    {
        var current = await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct);
        if (current is null) return Result<CustomerRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (current.Version != expectedVersion)
            return Result<CustomerRecord>.Failure("MDM_CONCURRENCY_CONFLICT", $"Row version conflict: expected {expectedVersion}, actual {current.Version}.");

        if (parentCustomerId.HasValue)
        {
            if (parentCustomerId.Value == customerId)
                return Result<CustomerRecord>.Failure("MDM_HIERARCHY_CYCLE", "Customer cannot be its own parent.");
            if (await WouldCreateCycleAsync(tenantId, customerId, parentCustomerId.Value, ct))
                return Result<CustomerRecord>.Failure("MDM_HIERARCHY_CYCLE", "Parent-child assignment would create a hierarchy cycle.");
        }

        var updated = current with
        {
            Name = string.IsNullOrWhiteSpace(name) ? current.Name : name.Trim(),
            LegalName = legalName?.Trim() ?? current.LegalName,
            CustomerTypeId = customerTypeId ?? current.CustomerTypeId,
            CustomerGroupId = customerGroupId ?? current.CustomerGroupId,
            CustomerChannelId = customerChannelId ?? current.CustomerChannelId,
            ParentCustomerId = parentCustomerId,
            PrimaryPhone = primaryPhone?.Trim() ?? current.PrimaryPhone,
            PrimaryEmail = primaryEmail?.Trim() ?? current.PrimaryEmail,
            Website = website?.Trim() ?? current.Website,
            Version = current.Version + 1,
            UpdatedAtUtc = clock.UtcNow,
            UpdatedBy = actor
        };
        await coreRepo.SaveCustomerAsync(updated, ct);
        return Result<CustomerRecord>.Success(updated);
    }

    public async Task<Result<CustomerRecord>> TransitionStatusAsync(
        Guid tenantId, Guid customerId, CustomerStatus newStatus, string reasonCode, string reason, string actor, Guid? approvalId = null, CancellationToken ct = default)
    {
        var current = await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct);
        if (current is null) return Result<CustomerRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (current.Status == CustomerStatus.Archived && newStatus != CustomerStatus.Archived)
            return Result<CustomerRecord>.Failure("CONFLICT", "Archived customers cannot be reactivated operationally.");

        var now = clock.UtcNow;
        var updated = current with
        {
            Status = newStatus,
            IsActive = newStatus == CustomerStatus.Active,
            Version = current.Version + 1,
            UpdatedAtUtc = now,
            UpdatedBy = actor
        };
        await coreRepo.SaveCustomerAsync(updated, ct);
        await repo.SaveStatusHistoryAsync(new CustomerStatusHistoryRecord(
            Guid.NewGuid(), tenantId, customerId, current.Status.ToString(), newStatus.ToString(), reasonCode, reason, now, actor, approvalId), ct);
        return Result<CustomerRecord>.Success(updated);
    }

    public async Task<CustomerPagedResultDto> SearchCustomersAsync(
        Guid tenantId, string? search, CustomerStatus? status, Guid? typeId, Guid? groupId, Guid? channelId,
        Guid? branchId, int page = 1, int pageSize = 25, string? sortBy = "code", CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        IEnumerable<CustomerRecord> q = await coreRepo.ListCustomersAsync(tenantId, ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            q = q.Where(c => c.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                             || c.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                             || (c.PrimaryPhone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (status.HasValue) q = q.Where(c => c.Status == status.Value);
        if (typeId.HasValue) q = q.Where(c => c.CustomerTypeId == typeId.Value);
        if (groupId.HasValue) q = q.Where(c => c.CustomerGroupId == groupId.Value);
        if (channelId.HasValue) q = q.Where(c => c.CustomerChannelId == channelId.Value);

        if (branchId.HasValue)
        {
            var assignedIds = (await repo.ListBranchAssignmentsAsync(tenantId, null, branchId.Value, ct))
                .Where(a => a.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                .Select(a => a.CustomerId).ToHashSet();
            q = q.Where(c => assignedIds.Contains(c.Id));
        }

        // Strict allowlist sorting
        q = (sortBy ?? "code").Trim().ToLowerInvariant() switch
        {
            "name" => q.OrderBy(c => c.Name),
            "status" => q.OrderBy(c => c.Status).ThenBy(c => c.Code),
            "updated" => q.OrderByDescending(c => c.UpdatedAtUtc ?? c.CreatedAtUtc),
            _ => q.OrderBy(c => c.Code)
        };

        var materialized = q.ToList();
        var items = materialized.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new CustomerPagedResultDto(page, pageSize, materialized.Count, items);
    }

    // =========================================================================
    // Multi-Address & Multi-Contact
    // =========================================================================
    public async Task<Result<CustomerAddressRecord>> AddAddressAsync(
        Guid tenantId, Guid customerId, string addressType, string? label, string addressLine1,
        string? city, string? province, string? postalCode, decimal? latitude, decimal? longitude,
        bool isPrimary, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct) is null)
            return Result<CustomerAddressRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (string.IsNullOrWhiteSpace(addressLine1))
            return Result<CustomerAddressRecord>.Failure("VALIDATION_ERROR", "AddressLine1 is required.");
        if (latitude.HasValue && (latitude.Value < -90m || latitude.Value > 90m))
            return Result<CustomerAddressRecord>.Failure("VALIDATION_ERROR", "Latitude must be between -90 and 90.");
        if (longitude.HasValue && (longitude.Value < -180m || longitude.Value > 180m))
            return Result<CustomerAddressRecord>.Failure("VALIDATION_ERROR", "Longitude must be between -180 and 180.");

        var normType = string.IsNullOrWhiteSpace(addressType) ? "shipping" : addressType.Trim().ToLowerInvariant();
        if (isPrimary)
        {
            var existing = await repo.ListAddressesAsync(tenantId, customerId, ct);
            foreach (var ex in existing.Where(a => a.AddressType.Equals(normType, StringComparison.OrdinalIgnoreCase) && a.IsPrimary && a.IsActive))
                await repo.SaveAddressAsync(ex with { IsPrimary = false, UpdatedAtUtc = clock.UtcNow, UpdatedBy = actor }, ct);
        }

        var now = clock.UtcNow;
        var rec = new CustomerAddressRecord(
            Guid.NewGuid(), tenantId, customerId, null, normType, label?.Trim(), null, addressLine1.Trim(), null,
            null, null, city?.Trim(), province?.Trim(), postalCode?.Trim(), "ID",
            latitude.HasValue ? decimal.Round(latitude.Value, 7, MidpointRounding.AwayFromZero) : null,
            longitude.HasValue ? decimal.Round(longitude.Value, 7, MidpointRounding.AwayFromZero) : null,
            null, isPrimary, true, DateOnly.FromDateTime(now.UtcDateTime), null, now, actor, now, actor);
        await repo.SaveAddressAsync(rec, ct);
        return Result<CustomerAddressRecord>.Success(rec);
    }

    public Task<IReadOnlyList<CustomerAddressRecord>> ListAddressesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
        => repo.ListAddressesAsync(tenantId, customerId, ct);

    public async Task<Result<CustomerContactRecord>> AddContactAsync(
        Guid tenantId, Guid customerId, string contactName, string? positionTitle, string? phone, string? email,
        bool isPrimary, bool isDecisionMaker, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct) is null)
            return Result<CustomerContactRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (string.IsNullOrWhiteSpace(contactName))
            return Result<CustomerContactRecord>.Failure("VALIDATION_ERROR", "ContactName is required.");

        var now = clock.UtcNow;
        var rec = new CustomerContactRecord(
            Guid.NewGuid(), tenantId, customerId, contactName.Trim(), positionTitle?.Trim(), null,
            phone?.Trim(), phone?.Trim(), email?.Trim(), isPrimary, isDecisionMaker, true, null, now, actor, now, actor);
        await repo.SaveContactAsync(rec, ct);
        return Result<CustomerContactRecord>.Success(rec);
    }

    public Task<IReadOnlyList<CustomerContactRecord>> ListContactsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
        => repo.ListContactsAsync(tenantId, customerId, ct);

    // =========================================================================
    // Wave CUST-2: Encrypted/Masked Identifiers, Documents, Relationships & Assignments
    // =========================================================================
    public async Task<Result<CustomerIdentifierViewDto>> AddIdentifierAsync(
        Guid tenantId, Guid customerId, string identifierType, string rawValue, string issuingCountry, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct) is null)
            return Result<CustomerIdentifierViewDto>.Failure("NOT_FOUND", "Customer not found.");
        if (string.IsNullOrWhiteSpace(identifierType) || string.IsNullOrWhiteSpace(rawValue))
            return Result<CustomerIdentifierViewDto>.Failure("VALIDATION_ERROR", "IdentifierType and Value are required.");

        var clean = rawValue.Trim();
        var normalized = new string(clean.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}:{normalized}"))).ToLowerInvariant();
        var encrypted = EncryptPii(clean);
        var masked = MaskPii(clean);

        var rec = new CustomerIdentifierRecord(
            Guid.NewGuid(), tenantId, customerId, identifierType.Trim().ToUpperInvariant(),
            encrypted, hash, masked, string.IsNullOrWhiteSpace(issuingCountry) ? "ID" : issuingCountry.Trim().ToUpperInvariant(),
            null, null, true, "Pending", clock.UtcNow, actor);
        await repo.SaveIdentifierAsync(rec, ct);
        return Result<CustomerIdentifierViewDto>.Success(new CustomerIdentifierViewDto(rec.Id, rec.CustomerId, rec.IdentifierType, rec.MaskedDisplay, false, rec.IssuingCountry, rec.ExpiresAt, rec.VerificationStatus));
    }

    public async Task<IReadOnlyList<CustomerIdentifierViewDto>> ListIdentifiersAsync(Guid tenantId, Guid customerId, bool canViewSensitive, CancellationToken ct = default)
    {
        var items = await repo.ListIdentifiersAsync(tenantId, customerId, ct);
        return items.Select(i => new CustomerIdentifierViewDto(
            i.Id, i.CustomerId, i.IdentifierType,
            canViewSensitive ? DecryptPii(i.IdentifierValueEncrypted) : i.MaskedDisplay,
            canViewSensitive, i.IssuingCountry, i.ExpiresAt, i.VerificationStatus)).ToList();
    }

    public async Task<Result<CustomerDocumentRecord>> AddDocumentAsync(
        Guid tenantId, Guid customerId, string documentType, string? documentNumberMasked, Guid fileObjectId,
        string fileName, string contentType, long fileSizeBytes, string checksumSha256, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct) is null)
            return Result<CustomerDocumentRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (fileSizeBytes <= 0 || string.IsNullOrWhiteSpace(checksumSha256) || checksumSha256.Trim().Length != 64)
            return Result<CustomerDocumentRecord>.Failure("VALIDATION_ERROR", "Valid FileSizeBytes > 0 and 64-char SHA-256 checksum are required.");

        var rec = new CustomerDocumentRecord(
            Guid.NewGuid(), tenantId, customerId, documentType.Trim().ToUpperInvariant(), documentNumberMasked?.Trim(),
            fileObjectId, fileName.Trim(), contentType.Trim(), fileSizeBytes, checksumSha256.Trim().ToLowerInvariant(),
            null, null, "Pending", clock.UtcNow, actor);
        await repo.SaveDocumentAsync(rec, ct);
        return Result<CustomerDocumentRecord>.Success(rec);
    }

    public async Task<Result<CustomerRelationshipRecord>> AddRelationshipAsync(
        Guid tenantId, Guid fromCustomerId, Guid toCustomerId, string relationshipType, string actor, CancellationToken ct = default)
    {
        if (fromCustomerId == toCustomerId)
            return Result<CustomerRelationshipRecord>.Failure("VALIDATION_ERROR", "Customer cannot have a relationship with itself.");
        var rec = new CustomerRelationshipRecord(Guid.NewGuid(), tenantId, fromCustomerId, toCustomerId, relationshipType.Trim().ToUpperInvariant(), DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), null, null, clock.UtcNow, actor);
        await repo.SaveRelationshipAsync(rec, ct);
        return Result<CustomerRelationshipRecord>.Success(rec);
    }

    public async Task<Result<CustomerBranchAssignmentRecord>> AssignBranchAsync(
        Guid tenantId, Guid customerId, Guid branchId, string assignmentType, bool isPrimary,
        DateOnly effectiveFrom, DateOnly? effectiveTo, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct) is null)
            return Result<CustomerBranchAssignmentRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            return Result<CustomerBranchAssignmentRecord>.Failure("VALIDATION_ERROR", "EffectiveTo must be >= EffectiveFrom.");

        var existing = await repo.ListBranchAssignmentsAsync(tenantId, customerId, null, ct);
        if (existing.Any(a => a.BranchId == branchId && a.Status == "Active" && DatesOverlap(a.EffectiveFrom, a.EffectiveTo, effectiveFrom, effectiveTo)))
            return Result<CustomerBranchAssignmentRecord>.Failure("MDM_ASSIGNMENT_OVERLAP", "Overlapping branch assignment for this customer and branch.");

        var now = clock.UtcNow;
        var rec = new CustomerBranchAssignmentRecord(Guid.NewGuid(), tenantId, customerId, branchId, assignmentType, isPrimary, effectiveFrom, effectiveTo, "Active", now, actor, now, actor);
        await repo.SaveBranchAssignmentAsync(rec, ct);
        return Result<CustomerBranchAssignmentRecord>.Success(rec);
    }

    public async Task<Result<CustomerSalesAssignmentRecord>> AssignSalesmanAsync(
        Guid tenantId, Guid customerId, Guid salesmanId, Guid branchId, string assignmentRole,
        DateOnly effectiveFrom, DateOnly? effectiveTo, string actor, CancellationToken ct = default)
    {
        if (await coreRepo.GetCustomerByIdAsync(tenantId, customerId, ct) is null)
            return Result<CustomerSalesAssignmentRecord>.Failure("NOT_FOUND", "Customer not found.");
        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            return Result<CustomerSalesAssignmentRecord>.Failure("VALIDATION_ERROR", "EffectiveTo must be >= EffectiveFrom.");

        var role = string.IsNullOrWhiteSpace(assignmentRole) ? "primary" : assignmentRole.Trim().ToLowerInvariant();
        var existing = await repo.ListSalesAssignmentsAsync(tenantId, customerId, null, ct);
        if (existing.Any(a => a.SalesmanId == salesmanId && a.AssignmentRole == role && a.Status == "Active" && DatesOverlap(a.EffectiveFrom, a.EffectiveTo, effectiveFrom, effectiveTo)))
            return Result<CustomerSalesAssignmentRecord>.Failure("MDM_ASSIGNMENT_OVERLAP", "Overlapping salesman assignment for this customer.");

        var now = clock.UtcNow;
        var rec = new CustomerSalesAssignmentRecord(Guid.NewGuid(), tenantId, customerId, salesmanId, branchId, role, effectiveFrom, effectiveTo, "Active", now, actor, now, actor);
        await repo.SaveSalesAssignmentAsync(rec, ct);
        return Result<CustomerSalesAssignmentRecord>.Success(rec);
    }

    public Task<IReadOnlyList<CustomerBranchAssignmentRecord>> ListBranchAssignmentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
        => repo.ListBranchAssignmentsAsync(tenantId, customerId, null, ct);
    public Task<IReadOnlyList<CustomerSalesAssignmentRecord>> ListSalesAssignmentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
        => repo.ListSalesAssignmentsAsync(tenantId, customerId, null, ct);

    // =========================================================================
    // Wave CUST-3: Change Requests (SoD), Duplicate Detection, Merge & Batch Import
    // =========================================================================
    public async Task<Result<CustomerChangeRequestRecord>> SubmitChangeRequestAsync(
        Guid tenantId, Guid? customerId, string requestType, string requestedChangesJson, string reason, string requestedBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(requestType) || string.IsNullOrWhiteSpace(reason))
            return Result<CustomerChangeRequestRecord>.Failure("VALIDATION_ERROR", "RequestType and Reason are required.");

        var rec = new CustomerChangeRequestRecord(
            Guid.NewGuid(), tenantId, customerId, requestType.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(requestedChangesJson) ? "{}" : requestedChangesJson,
            reason.Trim(), "Pending", requestedBy, clock.UtcNow, null, null, null);
        await repo.SaveChangeRequestAsync(rec, ct);
        return Result<CustomerChangeRequestRecord>.Success(rec);
    }

    public async Task<Result<CustomerChangeRequestRecord>> ReviewChangeRequestAsync(
        Guid tenantId, Guid requestId, bool approve, string? decisionNote, string reviewedBy, CancellationToken ct = default)
    {
        var req = await repo.GetChangeRequestByIdAsync(tenantId, requestId, ct);
        if (req is null) return Result<CustomerChangeRequestRecord>.Failure("NOT_FOUND", "Change request not found.");
        if (!req.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            return Result<CustomerChangeRequestRecord>.Failure("CONFLICT", $"Change request is already '{req.Status}'.");
        if (string.Equals(req.RequestedBy, reviewedBy, StringComparison.OrdinalIgnoreCase))
            return Result<CustomerChangeRequestRecord>.Failure("MDM_SOD_VIOLATION", "Segregation of Duties: requester cannot approve their own change request.");

        var updated = req with
        {
            Status = approve ? "Approved" : "Rejected",
            ReviewedBy = reviewedBy,
            ReviewedAtUtc = clock.UtcNow,
            DecisionNote = decisionNote?.Trim()
        };
        await repo.SaveChangeRequestAsync(updated, ct);
        return Result<CustomerChangeRequestRecord>.Success(updated);
    }

    public Task<IReadOnlyList<CustomerChangeRequestRecord>> ListChangeRequestsAsync(Guid tenantId, string? status = null, CancellationToken ct = default)
        => repo.ListChangeRequestsAsync(tenantId, status, ct);

    public async Task<IReadOnlyList<CustomerDuplicateCandidateDto>> DetectDuplicatesAsync(
        Guid tenantId, string? customerName, string? primaryPhone, string? rawIdentifier, CancellationToken ct = default)
    {
        var candidates = new Dictionary<Guid, CustomerDuplicateCandidateDto>();
        if (!string.IsNullOrWhiteSpace(rawIdentifier))
        {
            var norm = new string(rawIdentifier.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}:{norm}"))).ToLowerInvariant();
            var idMatches = await repo.FindIdentifiersByHashAsync(tenantId, hash, ct);
            foreach (var m in idMatches)
            {
                var c = await coreRepo.GetCustomerByIdAsync(tenantId, m.CustomerId, ct);
                if (c is not null)
                    candidates[c.Id] = new CustomerDuplicateCandidateDto(c.Id, c.Code, c.Name, 100, $"Exact normalized {m.IdentifierType} hash match");
            }
        }

        var all = await coreRepo.ListCustomersAsync(tenantId, ct);
        foreach (var c in all.Where(x => x.Status != CustomerStatus.Archived))
        {
            if (candidates.ContainsKey(c.Id)) continue;
            var nameMatch = !string.IsNullOrWhiteSpace(customerName) && c.Name.Equals(customerName.Trim(), StringComparison.OrdinalIgnoreCase);
            var phoneMatch = !string.IsNullOrWhiteSpace(primaryPhone) && !string.IsNullOrWhiteSpace(c.PrimaryPhone)
                             && c.PrimaryPhone.Trim().Equals(primaryPhone.Trim(), StringComparison.OrdinalIgnoreCase);
            if (nameMatch && phoneMatch)
                candidates[c.Id] = new CustomerDuplicateCandidateDto(c.Id, c.Code, c.Name, 85, "Exact Name + Phone match");
            else if (nameMatch)
                candidates[c.Id] = new CustomerDuplicateCandidateDto(c.Id, c.Code, c.Name, 60, "Exact Name match");
        }

        return candidates.Values.OrderByDescending(x => x.Score).ToList();
    }

    public async Task<Result<CustomerMergeHistoryRecord>> MergeCustomersAsync(
        Guid tenantId, Guid survivingCustomerId, Guid mergedCustomerId, string mergeReason, string actor, CancellationToken ct = default)
    {
        if (survivingCustomerId == mergedCustomerId)
            return Result<CustomerMergeHistoryRecord>.Failure("VALIDATION_ERROR", "SurvivingCustomerId and MergedCustomerId must be different.");
        var survivor = await coreRepo.GetCustomerByIdAsync(tenantId, survivingCustomerId, ct);
        var duplicate = await coreRepo.GetCustomerByIdAsync(tenantId, mergedCustomerId, ct);
        if (survivor is null || duplicate is null)
            return Result<CustomerMergeHistoryRecord>.Failure("NOT_FOUND", "Surviving or merged customer not found.");
        if (duplicate.Status == CustomerStatus.Archived)
            return Result<CustomerMergeHistoryRecord>.Failure("CONFLICT", "Merged customer is already archived.");

        var snapshot = JsonSerializer.Serialize(new { duplicate.Id, duplicate.Code, duplicate.Name, duplicate.Status, duplicate.Version });
        await TransitionStatusAsync(tenantId, mergedCustomerId, CustomerStatus.Archived, "MERGED", $"Merged into {survivor.Code}: {mergeReason}", actor, null, ct);

        var hist = new CustomerMergeHistoryRecord(
            Guid.NewGuid(), tenantId, survivingCustomerId, mergedCustomerId, mergeReason.Trim(),
            clock.UtcNow, actor, null, snapshot);
        await repo.SaveMergeHistoryAsync(hist, ct);
        return Result<CustomerMergeHistoryRecord>.Success(hist);
    }

    public Task<IReadOnlyList<CustomerStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
        => repo.ListStatusHistoryAsync(tenantId, customerId, ct);

    public async Task<Result<CustomerImportJobRecord>> StageAndCommitImportAsync(
        Guid tenantId, string fileName, IReadOnlyList<ImportCustomerRowInput> rows, string actor, CancellationToken ct = default)
    {
        var jobId = Guid.NewGuid();
        var now = clock.UtcNow;
        int valid = 0, errors = 0;

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (string.IsNullOrWhiteSpace(r.CustomerName))
            {
                errors++;
                await repo.SaveImportRowAsync(new CustomerImportRowRecord(Guid.NewGuid(), tenantId, jobId, i + 1, r.CustomerCode, r.CustomerName, r.PrimaryPhone, "Error", "CustomerName is required."), ct);
                continue;
            }
            var createRes = await CreateCustomerV3Async(tenantId, r.CustomerCode, r.CustomerName, null, null, null, null, null, r.PrimaryPhone, null, null, 0m, "IDR", 0, false, actor, ct);
            if (!createRes.IsSuccess)
            {
                errors++;
                await repo.SaveImportRowAsync(new CustomerImportRowRecord(Guid.NewGuid(), tenantId, jobId, i + 1, r.CustomerCode, r.CustomerName, r.PrimaryPhone, "Error", createRes.Error!.Message), ct);
            }
            else
            {
                valid++;
                await repo.SaveImportRowAsync(new CustomerImportRowRecord(Guid.NewGuid(), tenantId, jobId, i + 1, createRes.Value!.Code, r.CustomerName, r.PrimaryPhone, "Committed", null), ct);
            }
        }

        var job = new CustomerImportJobRecord(jobId, tenantId, fileName.Trim(), "Committed", rows.Count, valid, errors, actor, now, clock.UtcNow);
        await repo.SaveImportJobAsync(job, ct);
        return Result<CustomerImportJobRecord>.Success(job);
    }

    // =========================================================================
    // Wave CUST-5: SFA Android Assigned-Subset Provisioning (Zero Sensitive Leak)
    // =========================================================================
    public async Task<SfaCustomerProvisionPackageDto> BuildSfaProvisionPackageAsync(Guid tenantId, Guid salesmanId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var assignments = (await repo.ListSalesAssignmentsAsync(tenantId, null, salesmanId, ct))
            .Where(a => a.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                        && a.EffectiveFrom <= today
                        && (!a.EffectiveTo.HasValue || a.EffectiveTo.Value >= today))
            .ToList();

        var items = new List<SfaCustomerSubsetItemDto>();
        foreach (var a in assignments)
        {
            var c = await coreRepo.GetCustomerByIdAsync(tenantId, a.CustomerId, ct);
            if (c is null || c.Status != CustomerStatus.Active) continue;
            var addrs = await repo.ListAddressesAsync(tenantId, c.Id, ct);
            var primaryAddr = addrs.FirstOrDefault(x => x.IsPrimary && x.IsActive) ?? addrs.FirstOrDefault(x => x.IsActive);
            items.Add(new SfaCustomerSubsetItemDto(c.Id, c.Code, c.Name, c.Status.ToString(), c.PrimaryPhone, primaryAddr?.City, primaryAddr?.Latitude, primaryAddr?.Longitude, a.AssignmentRole));
        }

        var ordered = items.OrderBy(x => x.CustomerCode).ToList();
        var canonical = string.Join("|", ordered.Select(x => $"{x.CustomerId}:{x.CustomerCode}:{x.Status}:{x.AssignmentRole}"));
        var sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}|{salesmanId}|v3|{canonical}"))).ToLowerInvariant();
        return new SfaCustomerProvisionPackageDto(tenantId, salesmanId, "3.2", clock.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture), sha, clock.UtcNow, ordered);
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private async Task<bool> WouldCreateCycleAsync(Guid tenantId, Guid customerId, Guid proposedParentId, CancellationToken ct)
    {
        var visited = new HashSet<Guid> { customerId };
        var cursor = (Guid?)proposedParentId;
        while (cursor.HasValue)
        {
            if (!visited.Add(cursor.Value)) return true;
            var parent = await coreRepo.GetCustomerByIdAsync(tenantId, cursor.Value, ct);
            cursor = parent?.ParentCustomerId;
        }
        return false;
    }

    private static bool DatesOverlap(DateOnly s1, DateOnly? e1, DateOnly s2, DateOnly? e2)
        => s1 <= (e2 ?? DateOnly.MaxValue) && s2 <= (e1 ?? DateOnly.MaxValue);

    private static string EncryptPii(string plain)
    {
        var plainBytes = Encoding.UTF8.GetBytes(plain);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(AesKey, 16);
        aes.Encrypt(nonce, plainBytes, cipher, tag);
        return $"{Convert.ToBase64String(nonce)}.{Convert.ToBase64String(tag)}.{Convert.ToBase64String(cipher)}";
    }

    private static string DecryptPii(string encrypted)
    {
        var parts = encrypted.Split('.');
        if (parts.Length != 3) return "[ENCRYPTED]";
        var nonce = Convert.FromBase64String(parts[0]);
        var tag = Convert.FromBase64String(parts[1]);
        var cipher = Convert.FromBase64String(parts[2]);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(AesKey, 16);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }

    private static string MaskPii(string value)
    {
        if (value.Length <= 4) return "****";
        return new string('*', Math.Min(12, value.Length - 4)) + value[^4..];
    }
}
