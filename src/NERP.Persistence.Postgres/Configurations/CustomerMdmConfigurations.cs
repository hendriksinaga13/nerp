using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.MasterData.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class CustomerTypeConfiguration : IEntityTypeConfiguration<CustomerTypeRecord>
{
    public void Configure(EntityTypeBuilder<CustomerTypeRecord> b)
    {
        b.ToTable("customer_types", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class CustomerGroupConfiguration : IEntityTypeConfiguration<CustomerGroupRecord>
{
    public void Configure(EntityTypeBuilder<CustomerGroupRecord> b)
    {
        b.ToTable("customer_groups", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class CustomerChannelConfiguration : IEntityTypeConfiguration<CustomerChannelRecord>
{
    public void Configure(EntityTypeBuilder<CustomerChannelRecord> b)
    {
        b.ToTable("customer_channels", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class CustomerClassificationTypeConfiguration : IEntityTypeConfiguration<CustomerClassificationTypeRecord>
{
    public void Configure(EntityTypeBuilder<CustomerClassificationTypeRecord> b)
    {
        b.ToTable("customer_classification_types", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class CustomerClassificationConfiguration : IEntityTypeConfiguration<CustomerClassificationRecord>
{
    public void Configure(EntityTypeBuilder<CustomerClassificationRecord> b)
    {
        b.ToTable("customer_classifications", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.ClassificationTypeId).HasColumnName("classification_type_id");
        b.Property(x => x.ClassificationValue).HasColumnName("classification_value").HasMaxLength(100).IsRequired();
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddressRecord>
{
    public void Configure(EntityTypeBuilder<CustomerAddressRecord> b)
    {
        b.ToTable("customer_addresses", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.AddressCode).HasColumnName("address_code").HasMaxLength(40);
        b.Property(x => x.AddressType).HasColumnName("address_type").HasMaxLength(30).IsRequired();
        b.Property(x => x.Label).HasColumnName("label").HasMaxLength(100);
        b.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(200);
        b.Property(x => x.AddressLine1).HasColumnName("address_line1").HasMaxLength(250).IsRequired();
        b.Property(x => x.AddressLine2).HasColumnName("address_line2").HasMaxLength(250);
        b.Property(x => x.Village).HasColumnName("village").HasMaxLength(100);
        b.Property(x => x.District).HasColumnName("district").HasMaxLength(100);
        b.Property(x => x.City).HasColumnName("city").HasMaxLength(100);
        b.Property(x => x.Province).HasColumnName("province").HasMaxLength(100);
        b.Property(x => x.PostalCode).HasColumnName("postal_code").HasMaxLength(20);
        b.Property(x => x.CountryCode).HasColumnName("country_code").HasMaxLength(2).IsRequired();
        b.Property(x => x.Latitude).HasColumnName("latitude").HasColumnType("numeric(10,7)");
        b.Property(x => x.Longitude).HasColumnName("longitude").HasColumnType("numeric(10,7)");
        b.Property(x => x.DeliveryInstruction).HasColumnName("delivery_instruction");
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerContactConfiguration : IEntityTypeConfiguration<CustomerContactRecord>
{
    public void Configure(EntityTypeBuilder<CustomerContactRecord> b)
    {
        b.ToTable("customer_contacts", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.ContactName).HasColumnName("contact_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.PositionTitle).HasColumnName("position_title").HasMaxLength(100);
        b.Property(x => x.Department).HasColumnName("department").HasMaxLength(100);
        b.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(40);
        b.Property(x => x.MobilePhone).HasColumnName("mobile_phone").HasMaxLength(40);
        b.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
        b.Property(x => x.IsDecisionMaker).HasColumnName("is_decision_maker");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerContactChannelConfiguration : IEntityTypeConfiguration<CustomerContactChannelRecord>
{
    public void Configure(EntityTypeBuilder<CustomerContactChannelRecord> b)
    {
        b.ToTable("customer_contact_channels", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerContactId).HasColumnName("customer_contact_id");
        b.Property(x => x.ChannelType).HasColumnName("channel_type").HasMaxLength(30).IsRequired();
        b.Property(x => x.ChannelValue).HasColumnName("channel_value").HasMaxLength(255).IsRequired();
        b.Property(x => x.IsVerified).HasColumnName("is_verified");
        b.Property(x => x.VerifiedAtUtc).HasColumnName("verified_at_utc");
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
    }
}

public sealed class CustomerIdentifierConfiguration : IEntityTypeConfiguration<CustomerIdentifierRecord>
{
    public void Configure(EntityTypeBuilder<CustomerIdentifierRecord> b)
    {
        b.ToTable("customer_identifiers", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.IdentifierType).HasColumnName("identifier_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.IdentifierValueEncrypted).HasColumnName("identifier_value_encrypted").IsRequired();
        b.Property(x => x.IdentifierSearchHash).HasColumnName("identifier_search_hash").HasMaxLength(128).IsRequired();
        b.Property(x => x.MaskedDisplay).HasColumnName("masked_display").HasMaxLength(100).IsRequired();
        b.Property(x => x.IssuingCountry).HasColumnName("issuing_country").HasMaxLength(2).IsRequired();
        b.Property(x => x.IssuedAt).HasColumnName("issued_at");
        b.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
        b.Property(x => x.VerificationStatus).HasColumnName("verification_status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerDocumentConfiguration : IEntityTypeConfiguration<CustomerDocumentRecord>
{
    public void Configure(EntityTypeBuilder<CustomerDocumentRecord> b)
    {
        b.ToTable("customer_documents", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.DocumentType).HasColumnName("document_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.DocumentNumberMasked).HasColumnName("document_number_masked").HasMaxLength(100);
        b.Property(x => x.FileObjectId).HasColumnName("file_object_id");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        b.Property(x => x.FileSizeBytes).HasColumnName("file_size_bytes");
        b.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.IssuedAt).HasColumnName("issued_at");
        b.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        b.Property(x => x.VerificationStatus).HasColumnName("verification_status").HasMaxLength(20).IsRequired();
        b.Property(x => x.UploadedAtUtc).HasColumnName("uploaded_at_utc");
        b.Property(x => x.UploadedBy).HasColumnName("uploaded_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerRelationshipConfiguration : IEntityTypeConfiguration<CustomerRelationshipRecord>
{
    public void Configure(EntityTypeBuilder<CustomerRelationshipRecord> b)
    {
        b.ToTable("customer_relationships", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.FromCustomerId).HasColumnName("from_customer_id");
        b.Property(x => x.ToCustomerId).HasColumnName("to_customer_id");
        b.Property(x => x.RelationshipType).HasColumnName("relationship_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerBranchAssignmentConfiguration : IEntityTypeConfiguration<CustomerBranchAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<CustomerBranchAssignmentRecord> b)
    {
        b.ToTable("customer_branch_assignments", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.AssignmentType).HasColumnName("assignment_type").HasMaxLength(30).IsRequired();
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerSalesAssignmentConfiguration : IEntityTypeConfiguration<CustomerSalesAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<CustomerSalesAssignmentRecord> b)
    {
        b.ToTable("customer_sales_assignments", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.SalesmanId).HasColumnName("salesman_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.AssignmentRole).HasColumnName("assignment_role").HasMaxLength(30).IsRequired();
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerTerritoryAssignmentConfiguration : IEntityTypeConfiguration<CustomerTerritoryAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<CustomerTerritoryAssignmentRecord> b)
    {
        b.ToTable("customer_territory_assignments", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerNoteConfiguration : IEntityTypeConfiguration<CustomerNoteRecord>
{
    public void Configure(EntityTypeBuilder<CustomerNoteRecord> b)
    {
        b.ToTable("customer_notes", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.NoteType).HasColumnName("note_type").HasMaxLength(30).IsRequired();
        b.Property(x => x.NoteText).HasColumnName("note_text").IsRequired();
        b.Property(x => x.VisibilityScope).HasColumnName("visibility_scope").HasMaxLength(30).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class CustomerStatusHistoryConfiguration : IEntityTypeConfiguration<CustomerStatusHistoryRecord>
{
    public void Configure(EntityTypeBuilder<CustomerStatusHistoryRecord> b)
    {
        b.ToTable("customer_status_history", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.OldStatus).HasColumnName("old_status").HasMaxLength(20);
        b.Property(x => x.NewStatus).HasColumnName("new_status").HasMaxLength(20).IsRequired();
        b.Property(x => x.ReasonCode).HasColumnName("reason_code").HasMaxLength(40);
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.ChangedAtUtc).HasColumnName("changed_at_utc");
        b.Property(x => x.ChangedBy).HasColumnName("changed_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ApprovalId).HasColumnName("approval_id");
    }
}

public sealed class CustomerChangeRequestConfiguration : IEntityTypeConfiguration<CustomerChangeRequestRecord>
{
    public void Configure(EntityTypeBuilder<CustomerChangeRequestRecord> b)
    {
        b.ToTable("customer_change_requests", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.RequestType).HasColumnName("request_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.RequestedChangesJson).HasColumnName("requested_changes").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.RequestedBy).HasColumnName("requested_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.RequestedAtUtc).HasColumnName("requested_at_utc");
        b.Property(x => x.ReviewedBy).HasColumnName("reviewed_by").HasMaxLength(128);
        b.Property(x => x.ReviewedAtUtc).HasColumnName("reviewed_at_utc");
        b.Property(x => x.DecisionNote).HasColumnName("decision_note");
    }
}

public sealed class CustomerMergeHistoryConfiguration : IEntityTypeConfiguration<CustomerMergeHistoryRecord>
{
    public void Configure(EntityTypeBuilder<CustomerMergeHistoryRecord> b)
    {
        b.ToTable("customer_merge_history", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SurvivingCustomerId).HasColumnName("surviving_customer_id");
        b.Property(x => x.MergedCustomerId).HasColumnName("merged_customer_id");
        b.Property(x => x.MergeReason).HasColumnName("merge_reason").IsRequired();
        b.Property(x => x.MergedAtUtc).HasColumnName("merged_at_utc");
        b.Property(x => x.MergedBy).HasColumnName("merged_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ApprovalId).HasColumnName("approval_id");
        b.Property(x => x.BeforeSnapshotJson).HasColumnName("before_snapshot").HasColumnType("jsonb");
    }
}

public sealed class CustomerImportJobConfiguration : IEntityTypeConfiguration<CustomerImportJobRecord>
{
    public void Configure(EntityTypeBuilder<CustomerImportJobRecord> b)
    {
        b.ToTable("customer_import_jobs", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.TotalRows).HasColumnName("total_rows");
        b.Property(x => x.ValidRows).HasColumnName("valid_rows");
        b.Property(x => x.ErrorRows).HasColumnName("error_rows");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CommittedAtUtc).HasColumnName("committed_at_utc");
    }
}

public sealed class CustomerImportRowConfiguration : IEntityTypeConfiguration<CustomerImportRowRecord>
{
    public void Configure(EntityTypeBuilder<CustomerImportRowRecord> b)
    {
        b.ToTable("customer_import_rows", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ImportJobId).HasColumnName("import_job_id");
        b.Property(x => x.RowNumber).HasColumnName("row_number");
        b.Property(x => x.RawCustomerCode).HasColumnName("raw_customer_code").HasMaxLength(64);
        b.Property(x => x.RawCustomerName).HasColumnName("raw_customer_name").HasMaxLength(240);
        b.Property(x => x.RawPhone).HasColumnName("raw_phone").HasMaxLength(40);
        b.Property(x => x.ValidationStatus).HasColumnName("validation_status").HasMaxLength(20).IsRequired();
        b.Property(x => x.ErrorMessage).HasColumnName("error_message");
    }
}
