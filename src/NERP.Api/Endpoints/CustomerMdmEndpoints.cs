using System.Text.Json;
using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record CreateCustomerLookupRequest(string Code, string Name, string? Description = null, int SortOrder = 0);
public sealed record CreateCustomerV3Request(
    string? Code, string Name, string? LegalName = null,
    Guid? CustomerTypeId = null, Guid? CustomerGroupId = null, Guid? CustomerChannelId = null, Guid? ParentCustomerId = null,
    string? PrimaryPhone = null, string? PrimaryEmail = null, string? Website = null,
    decimal CreditLimitAmount = 0m, string CurrencyCode = "IDR", int PaymentTermsDays = 0, bool StartAsDraft = false);
public sealed record UpdateCustomerV3Request(
    long ExpectedVersion, string Name, string? LegalName = null,
    Guid? CustomerTypeId = null, Guid? CustomerGroupId = null, Guid? CustomerChannelId = null, Guid? ParentCustomerId = null,
    string? PrimaryPhone = null, string? PrimaryEmail = null, string? Website = null);
public sealed record CustomerLifecycleActionRequest(string ReasonCode = "MANUAL", string Reason = "Status transition");
public sealed record AddCustomerAddressRequest(
    string AddressType, string? Label, string AddressLine1,
    string? City = null, string? Province = null, string? PostalCode = null,
    decimal? Latitude = null, decimal? Longitude = null, bool IsPrimary = false);
public sealed record AddCustomerContactRequest(
    string ContactName, string? PositionTitle = null, string? Phone = null, string? Email = null,
    bool IsPrimary = false, bool IsDecisionMaker = false);
public sealed record AddCustomerIdentifierRequest(string IdentifierType, string RawValue, string IssuingCountry = "ID");
public sealed record AddCustomerDocumentRequest(
    string DocumentType, string? DocumentNumberMasked, Guid FileObjectId,
    string FileName, string ContentType, long FileSizeBytes, string ChecksumSha256);
public sealed record AddCustomerRelationshipRequest(Guid ToCustomerId, string RelationshipType);
public sealed record AssignCustomerBranchRequest(Guid BranchId, string AssignmentType = "Serving", bool IsPrimary = true, DateOnly? EffectiveFrom = null, DateOnly? EffectiveTo = null);
public sealed record AssignCustomerSalesmanRequest(Guid SalesmanId, Guid BranchId, string AssignmentRole = "primary", DateOnly? EffectiveFrom = null, DateOnly? EffectiveTo = null);
public sealed record SubmitCustomerChangeRequest(Guid? CustomerId, string RequestType, string RequestedChangesJson, string Reason);
public sealed record ReviewCustomerChangeRequest(bool Approve, string? DecisionNote = null);
public sealed record DuplicateCheckRequest(string? CustomerName = null, string? PrimaryPhone = null, string? RawIdentifier = null);
public sealed record MergeCustomerRequest(Guid MergedCustomerId, string MergeReason);
public sealed record BatchCustomerImportRequest(string FileName, IReadOnlyList<ImportCustomerRowInput> Rows);
public sealed record SfaCustomerChangeProposalRequest(Guid CustomerId, string ProposedChangesJson, string Reason);

public static class CustomerMdmEndpoints
{
    public static void MapCustomerMdmEndpoints(this RouteGroupBuilder v1)
    {
        var grp = v1.MapGroup("/customers");

        // =========================================================================
        // Wave CUST-1: Classifications, Paginated Search, CRUD, Lifecycle, Addr/Contact
        // =========================================================================
        grp.MapGet("/types", async (HttpContext http, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListCustomerTypesAsync(p.TenantId, ct))));

        grp.MapPost("/types", async (HttpContext http, CreateCustomerLookupRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerCreate, async p =>
            {
                var res = await svc.CreateCustomerTypeAsync(p.TenantId, req.Code, req.Name, req.Description, req.SortOrder, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_type.created", "CustomerType", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/types/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/groups", async (HttpContext http, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListCustomerGroupsAsync(p.TenantId, ct))));

        grp.MapPost("/groups", async (HttpContext http, CreateCustomerLookupRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerCreate, async p =>
            {
                var res = await svc.CreateCustomerGroupAsync(p.TenantId, req.Code, req.Name, req.Description, req.SortOrder, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_group.created", "CustomerGroup", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/groups/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/channels", async (HttpContext http, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListCustomerChannelsAsync(p.TenantId, ct))));

        grp.MapPost("/channels", async (HttpContext http, CreateCustomerLookupRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerCreate, async p =>
            {
                var res = await svc.CreateCustomerChannelAsync(p.TenantId, req.Code, req.Name, req.Description, req.SortOrder, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_channel.created", "CustomerChannel", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/channels/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("", async (
            HttpContext http, string? search, CustomerStatus? status, Guid? typeId, Guid? groupId, Guid? channelId, Guid? branchId,
            int page, int pageSize, string? sortBy, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.SearchCustomersAsync(p.TenantId, search, status, typeId, groupId, channelId, branchId, page <= 0 ? 1 : page, pageSize <= 0 ? 25 : pageSize, sortBy, ct))));

        grp.MapPost("", async (HttpContext http, CreateCustomerV3Request req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerCreate, async p =>
            {
                var res = await svc.CreateCustomerV3Async(
                    p.TenantId, req.Code, req.Name, req.LegalName, req.CustomerTypeId, req.CustomerGroupId, req.CustomerChannelId, req.ParentCustomerId,
                    req.PrimaryPhone, req.PrimaryEmail, req.Website, req.CreditLimitAmount, req.CurrencyCode, req.PaymentTermsDays, req.StartAsDraft, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.created", "Customer", res.Value!.Id.ToString(), new { res.Value.Id, res.Value.Code, res.Value.Name, res.Value.Status }, ct);
                return Results.Created($"/api/v1/customers/{res.Value.Id}", res.Value);
            }));

        grp.MapPut("/{id:guid}", async (HttpContext http, Guid id, UpdateCustomerV3Request req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.UpdateCustomerV3Async(
                    p.TenantId, id, req.ExpectedVersion, req.Name, req.LegalName,
                    req.CustomerTypeId, req.CustomerGroupId, req.CustomerChannelId, req.ParentCustomerId,
                    req.PrimaryPhone, req.PrimaryEmail, req.Website, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.updated", "Customer", id.ToString(), new { res.Value!.Id, res.Value.Code, res.Value.Version }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/activate", async (HttpContext http, Guid id, CustomerLifecycleActionRequest? req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerActivate, async p =>
            {
                var r = req ?? new CustomerLifecycleActionRequest();
                var res = await svc.TransitionStatusAsync(p.TenantId, id, CustomerStatus.Active, r.ReasonCode, r.Reason, p.Username, null, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.activated", "Customer", id.ToString(), new { id, status = "Active" }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/deactivate", async (HttpContext http, Guid id, CustomerLifecycleActionRequest? req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerBlock, async p =>
            {
                var r = req ?? new CustomerLifecycleActionRequest();
                var res = await svc.TransitionStatusAsync(p.TenantId, id, CustomerStatus.Inactive, r.ReasonCode, r.Reason, p.Username, null, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.deactivated", "Customer", id.ToString(), new { id, status = "Inactive" }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/block", async (HttpContext http, Guid id, CustomerLifecycleActionRequest? req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerBlock, async p =>
            {
                var r = req ?? new CustomerLifecycleActionRequest();
                var res = await svc.TransitionStatusAsync(p.TenantId, id, CustomerStatus.Blocked, r.ReasonCode, r.Reason, p.Username, null, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.blocked", "Customer", id.ToString(), new { id, status = "Blocked" }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/archive", async (HttpContext http, Guid id, CustomerLifecycleActionRequest? req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerArchive, async p =>
            {
                var r = req ?? new CustomerLifecycleActionRequest();
                var res = await svc.TransitionStatusAsync(p.TenantId, id, CustomerStatus.Archived, r.ReasonCode, r.Reason, p.Username, null, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.archived", "Customer", id.ToString(), new { id, status = "Archived" }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapGet("/{id:guid}/addresses", async (HttpContext http, Guid id, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListAddressesAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/addresses", async (HttpContext http, Guid id, AddCustomerAddressRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.AddAddressAsync(p.TenantId, id, req.AddressType, req.Label, req.AddressLine1, req.City, req.Province, req.PostalCode, req.Latitude, req.Longitude, req.IsPrimary, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_address.created", "CustomerAddress", res.Value!.Id.ToString(), new { addressId = res.Value.Id, customerId = id, res.Value.AddressType, res.Value.IsPrimary }, ct);
                return Results.Created($"/api/v1/customers/{id}/addresses/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/contacts", async (HttpContext http, Guid id, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListContactsAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/contacts", async (HttpContext http, Guid id, AddCustomerContactRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.AddContactAsync(p.TenantId, id, req.ContactName, req.PositionTitle, req.Phone, req.Email, req.IsPrimary, req.IsDecisionMaker, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_contact.created", "CustomerContact", res.Value!.Id.ToString(), new { contactId = res.Value.Id, customerId = id, res.Value.IsPrimary }, ct);
                return Results.Created($"/api/v1/customers/{id}/contacts/{res.Value.Id}", res.Value);
            }));

        // =========================================================================
        // Wave CUST-2: Sensitive Identifiers (Zero Raw PII Logged), Documents, Relationships & Assignments
        // =========================================================================
        grp.MapGet("/{id:guid}/identifiers", async (HttpContext http, Guid id, bool? unmask, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
            {
                var wantsUnmask = unmask == true;
                var canViewSensitive = wantsUnmask && ScopedAuthorizationEvaluator.IsAuthorized(p, PermissionCodes.MdmCustomerViewSensitive, p.TenantId, null);
                if (canViewSensitive)
                    await AuditAsync(http, p, platform, "mdm.customer_identifier.unmasked_view", "Customer", id.ToString(), new { id, viewedBy = p.Username }, ct);
                return Results.Ok(await svc.ListIdentifiersAsync(p.TenantId, id, canViewSensitive, ct));
            }));

        grp.MapPost("/{id:guid}/identifiers", async (HttpContext http, Guid id, AddCustomerIdentifierRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.AddIdentifierAsync(p.TenantId, id, req.IdentifierType, req.RawValue, req.IssuingCountry, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                // Audit strictly logs masked DTO — NEVER raw identifier value!
                await AuditAsync(http, p, platform, "mdm.customer_identifier.created", "CustomerIdentifier", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/{id}/identifiers/{res.Value.Id}", res.Value);
            }));

        grp.MapPost("/{id:guid}/documents", async (HttpContext http, Guid id, AddCustomerDocumentRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.AddDocumentAsync(p.TenantId, id, req.DocumentType, req.DocumentNumberMasked, req.FileObjectId, req.FileName, req.ContentType, req.FileSizeBytes, req.ChecksumSha256, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_document.created", "CustomerDocument", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/{id}/documents/{res.Value.Id}", res.Value);
            }));

        grp.MapPost("/{id:guid}/relationships", async (HttpContext http, Guid id, AddCustomerRelationshipRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.AddRelationshipAsync(p.TenantId, id, req.ToCustomerId, req.RelationshipType, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_relationship.created", "CustomerRelationship", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/{id}/relationships/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/assignments/branches", async (HttpContext http, Guid id, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListBranchAssignmentsAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/assignments/branches", async (HttpContext http, Guid id, AssignCustomerBranchRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerAssignBranch, async p =>
            {
                var effFrom = req.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
                var res = await svc.AssignBranchAsync(p.TenantId, id, req.BranchId, req.AssignmentType, req.IsPrimary, effFrom, req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_branch_assignment.created", "CustomerBranchAssignment", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/{id}/assignments/branches/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/assignments/salesmen", async (HttpContext http, Guid id, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListSalesAssignmentsAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/assignments/salesmen", async (HttpContext http, Guid id, AssignCustomerSalesmanRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerAssignSalesman, async p =>
            {
                var effFrom = req.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
                var res = await svc.AssignSalesmanAsync(p.TenantId, id, req.SalesmanId, req.BranchId, req.AssignmentRole, effFrom, req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_sales_assignment.created", "CustomerSalesAssignment", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/{id}/assignments/salesmen/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/history", async (HttpContext http, Guid id, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListStatusHistoryAsync(p.TenantId, id, ct))));

        // =========================================================================
        // Wave CUST-3: Change Requests (SoD), Duplicate Detection, Merge & Batch Import
        // =========================================================================
        grp.MapGet("/change-requests", async (HttpContext http, string? status, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.ListChangeRequestsAsync(p.TenantId, status, ct))));

        grp.MapPost("/change-requests", async (HttpContext http, SubmitCustomerChangeRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerUpdate, async p =>
            {
                var res = await svc.SubmitChangeRequestAsync(p.TenantId, req.CustomerId, req.RequestType, req.RequestedChangesJson, req.Reason, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_change_request.submitted", "CustomerChangeRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/change-requests/{res.Value.Id}", res.Value);
            }));

        grp.MapPost("/change-requests/{requestId:guid}/review", async (HttpContext http, Guid requestId, ReviewCustomerChangeRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerApprove, async p =>
            {
                var res = await svc.ReviewChangeRequestAsync(p.TenantId, requestId, req.Approve, req.DecisionNote, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_change_request.reviewed", "CustomerChangeRequest", requestId.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/duplicate-check", async (HttpContext http, DuplicateCheckRequest req, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
                Results.Ok(await svc.DetectDuplicatesAsync(p.TenantId, req.CustomerName, req.PrimaryPhone, req.RawIdentifier, ct))));

        grp.MapPost("/{survivingId:guid}/merge", async (HttpContext http, Guid survivingId, MergeCustomerRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerMerge, async p =>
            {
                var res = await svc.MergeCustomersAsync(p.TenantId, survivingId, req.MergedCustomerId, req.MergeReason, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer.merged", "CustomerMergeHistory", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        v1.MapPost("/customer-imports", async (HttpContext http, BatchCustomerImportRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerCreate, async p =>
            {
                var res = await svc.StageAndCommitImportAsync(p.TenantId, req.FileName, req.Rows, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.customer_import.committed", "CustomerImportJob", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customer-imports/{res.Value.Id}", res.Value);
            }));

        // =========================================================================
        // Wave CUST-5: SFA Android Assigned-Subset Provisioning & Offline Change Proposal
        // =========================================================================
        v1.MapGet("/sfa/customers/provision", async (HttpContext http, Guid? salesmanId, CustomerMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
            {
                var resolvedSalesmanId = salesmanId ?? p.UserId;
                return Results.Ok(await svc.BuildSfaProvisionPackageAsync(p.TenantId, resolvedSalesmanId, ct));
            }));

        v1.MapPost("/sfa/customers/change-proposal", async (HttpContext http, SfaCustomerChangeProposalRequest req, CustomerMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmCustomerRead, async p =>
            {
                var res = await svc.SubmitChangeRequestAsync(p.TenantId, req.CustomerId, "SFA_OFFLINE_UPDATE", req.ProposedChangesJson, req.Reason, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.sfa_customer_proposal.submitted", "CustomerChangeRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/customers/change-requests/{res.Value.Id}", res.Value);
            }));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId, null))
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing permission '{permission}'.");
        return await action(principal);
    }

    private static IResult MapError(HttpContext http, string code, string message) => code switch
    {
        "NOT_FOUND" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "MDM_SOD_VIOLATION" or "FORBIDDEN" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "MDM_CONCURRENCY_CONFLICT" or "MDM_HIERARCHY_CYCLE" or "MDM_ASSIGNMENT_OVERLAP"
            => Problem(http, StatusCodes.Status409Conflict, code, message),
        _ => Problem(http, StatusCodes.Status400BadRequest, code, message)
    };

    private static IResult Problem(HttpContext http, int status, string code, string detail) =>
        Results.Json(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status,
            detail,
            correlationId = http.TraceIdentifier
        }, statusCode: status, contentType: "application/problem+json");

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, CancellationToken ct) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action, entityType, entityId, null, JsonSerializer.Serialize(payload), null, ct);
}
