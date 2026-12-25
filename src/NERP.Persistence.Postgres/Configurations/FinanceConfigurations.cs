using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Finance.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class JournalEntryRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public string JournalNumber { get; set; } = string.Empty;
    public DateTimeOffset PostingDateUtc { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public string Description { get; set; } = string.Empty;
    public string SourceDocType { get; set; } = string.Empty;
    public string SourceDocId { get; set; } = string.Empty;
    public Guid? ReversesJournalId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public string PostedBy { get; set; } = string.Empty;
    public DateTimeOffset PostedAtUtc { get; set; }
}

public sealed class JournalLineRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid JournalEntryId { get; set; }
    public Guid AccountId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? CostCenterId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Memo { get; set; }
    public int LineOrder { get; set; }
}

public sealed class AccountRecordConfiguration : IEntityTypeConfiguration<AccountRecord>
{
    public void Configure(EntityTypeBuilder<AccountRecord> b)
    {
        b.ToTable("accounts", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        b.Property(x => x.AccountType).HasColumnName("account_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ParentAccountId).HasColumnName("parent_account_id");
        b.Property(x => x.IsPostable).HasColumnName("is_postable");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class CostCenterRecordConfiguration : IEntityTypeConfiguration<CostCenterRecord>
{
    public void Configure(EntityTypeBuilder<CostCenterRecord> b)
    {
        b.ToTable("cost_centers", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class FiscalPeriodRecordConfiguration : IEntityTypeConfiguration<FiscalPeriodRecord>
{
    public void Configure(EntityTypeBuilder<FiscalPeriodRecord> b)
    {
        b.ToTable("fiscal_periods", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.StartDateUtc).HasColumnName("start_date_utc");
        b.Property(x => x.EndDateUtc).HasColumnName("end_date_utc");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ReopenReason).HasColumnName("reopen_reason");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class JournalEntryRowConfiguration : IEntityTypeConfiguration<JournalEntryRow>
{
    public void Configure(EntityTypeBuilder<JournalEntryRow> b)
    {
        b.ToTable("journal_entries", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.FiscalPeriodId).HasColumnName("fiscal_period_id");
        b.Property(x => x.JournalNumber).HasColumnName("journal_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.PostingDateUtc).HasColumnName("posting_date_utc");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").IsRequired();
        b.Property(x => x.SourceDocType).HasColumnName("source_doc_type").HasMaxLength(64).IsRequired();
        b.Property(x => x.SourceDocId).HasColumnName("source_doc_id").HasMaxLength(128).IsRequired();
        b.Property(x => x.ReversesJournalId).HasColumnName("reverses_journal_id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128).IsRequired();
        b.Property(x => x.PostedBy).HasColumnName("posted_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.PostedAtUtc).HasColumnName("posted_at_utc");
    }
}

public sealed class JournalLineRowConfiguration : IEntityTypeConfiguration<JournalLineRow>
{
    public void Configure(EntityTypeBuilder<JournalLineRow> b)
    {
        b.ToTable("journal_lines", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.AccountId).HasColumnName("account_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.CostCenterId).HasColumnName("cost_center_id");
        b.Property(x => x.DebitAmount).HasColumnName("debit_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.CreditAmount).HasColumnName("credit_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.Memo).HasColumnName("memo");
        b.Property(x => x.LineOrder).HasColumnName("line_order");
    }
}

public sealed class CashBankAccountRecordConfiguration : IEntityTypeConfiguration<CashBankAccountRecord>
{
    public void Configure(EntityTypeBuilder<CashBankAccountRecord> b)
    {
        b.ToTable("cash_bank_accounts", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.GlAccountId).HasColumnName("gl_account_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.CurrentBalance).HasColumnName("current_balance").HasColumnType("numeric(18,4)");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class SubledgerDocumentRecordConfiguration : IEntityTypeConfiguration<SubledgerDocumentRecord>
{
    public void Configure(EntityTypeBuilder<SubledgerDocumentRecord> b)
    {
        b.ToTable("subledger_documents", "finance");
        b.HasKey(x => x.Id);
        b.Ignore(x => x.OpenAmount);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Kind).HasColumnName("doc_kind").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.PartyId).HasColumnName("party_id");
        b.Property(x => x.ControlAccountId).HasColumnName("control_account_id");
        b.Property(x => x.SourceDocNo).HasColumnName("source_doc_no").HasMaxLength(64).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.SettledAmount).HasColumnName("settled_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.PostedAtUtc).HasColumnName("posted_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.DueDate).HasColumnName("due_date");
    }
}

public sealed class SubledgerSettlementRecordConfiguration : IEntityTypeConfiguration<SubledgerSettlementRecord>
{
    public void Configure(EntityTypeBuilder<SubledgerSettlementRecord> b)
    {
        b.ToTable("subledger_settlements", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.SubledgerDocumentId).HasColumnName("subledger_document_id");
        b.Property(x => x.CashBankAccountId).HasColumnName("cash_bank_account_id");
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.SettledBy).HasColumnName("settled_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.SettledAtUtc).HasColumnName("settled_at_utc");
    }
}
