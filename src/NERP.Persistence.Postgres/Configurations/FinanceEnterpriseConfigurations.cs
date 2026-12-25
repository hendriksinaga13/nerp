using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Finance.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class ExchangeRateRecordConfiguration : IEntityTypeConfiguration<ExchangeRateRecord>
{
    public void Configure(EntityTypeBuilder<ExchangeRateRecord> b)
    {
        b.ToTable("exchange_rates", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.FromCurrency).HasColumnName("from_currency").HasMaxLength(3).IsRequired();
        b.Property(x => x.ToCurrency).HasColumnName("to_currency").HasMaxLength(3).IsRequired();
        b.Property(x => x.RateType).HasColumnName("rate_type").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.EffectiveDate).HasColumnName("effective_date");
        b.Property(x => x.Rate).HasColumnName("rate").HasColumnType("numeric(18,8)");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class FxRevaluationRunRecordConfiguration : IEntityTypeConfiguration<FxRevaluationRunRecord>
{
    public void Configure(EntityTypeBuilder<FxRevaluationRunRecord> b)
    {
        b.ToTable("fx_revaluation_runs", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.FiscalPeriodId).HasColumnName("fiscal_period_id");
        b.Property(x => x.TargetCurrency).HasColumnName("target_currency").HasMaxLength(3).IsRequired();
        b.Property(x => x.ClosingRate).HasColumnName("closing_rate").HasColumnType("numeric(18,8)");
        b.Property(x => x.TotalUnrealizedGainLoss).HasColumnName("total_unrealized_gain_loss").HasColumnType("numeric(18,4)");
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.ExecutedBy).HasColumnName("executed_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExecutedAtUtc).HasColumnName("executed_at_utc");
    }
}

public sealed class BankStatementRecordConfiguration : IEntityTypeConfiguration<BankStatementRecord>
{
    public void Configure(EntityTypeBuilder<BankStatementRecord> b)
    {
        b.ToTable("bank_statements", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.CashBankAccountId).HasColumnName("cash_bank_account_id");
        b.Property(x => x.StatementNo).HasColumnName("statement_no").HasMaxLength(64).IsRequired();
        b.Property(x => x.PeriodStart).HasColumnName("period_start");
        b.Property(x => x.PeriodEnd).HasColumnName("period_end");
        b.Property(x => x.OpeningBalance).HasColumnName("opening_balance").HasColumnType("numeric(18,4)");
        b.Property(x => x.ClosingBalance).HasColumnName("closing_balance").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ImportedAtUtc).HasColumnName("imported_at_utc");
    }
}

public sealed class BankStatementLineRecordConfiguration : IEntityTypeConfiguration<BankStatementLineRecord>
{
    public void Configure(EntityTypeBuilder<BankStatementLineRecord> b)
    {
        b.ToTable("bank_statement_lines", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.BankStatementId).HasColumnName("bank_statement_id");
        b.Property(x => x.ValueDate).HasColumnName("value_date");
        b.Property(x => x.ReferenceNo).HasColumnName("reference_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.MatchStatus).HasColumnName("match_status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.MatchedJournalLineId).HasColumnName("matched_journal_line_id");
    }
}

public sealed class CashTransferRecordConfiguration : IEntityTypeConfiguration<CashTransferRecord>
{
    public void Configure(EntityTypeBuilder<CashTransferRecord> b)
    {
        b.ToTable("cash_transfers", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.TransferNo).HasColumnName("transfer_no").HasMaxLength(64).IsRequired();
        b.Property(x => x.FromCashBankId).HasColumnName("from_cash_bank_id");
        b.Property(x => x.ToCashBankId).HasColumnName("to_cash_bank_id");
        b.Property(x => x.SourceAmount).HasColumnName("source_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TargetAmount).HasColumnName("target_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.FxRate).HasColumnName("fx_rate").HasColumnType("numeric(18,8)");
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class PettyCashVoucherRecordConfiguration : IEntityTypeConfiguration<PettyCashVoucherRecord>
{
    public void Configure(EntityTypeBuilder<PettyCashVoucherRecord> b)
    {
        b.ToTable("petty_cash_vouchers", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.CashBankAccountId).HasColumnName("cash_bank_account_id");
        b.Property(x => x.ExpenseAccountId).HasColumnName("expense_account_id");
        b.Property(x => x.CostCenterId).HasColumnName("cost_center_id");
        b.Property(x => x.VoucherNo).HasColumnName("voucher_no").HasMaxLength(64).IsRequired();
        b.Property(x => x.VoucherDate).HasColumnName("voucher_date");
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.Description).HasColumnName("description").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.RequestedBy).HasColumnName("requested_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ApprovedBy).HasColumnName("approved_by").HasMaxLength(128);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class AssetCategoryRecordConfiguration : IEntityTypeConfiguration<AssetCategoryRecord>
{
    public void Configure(EntityTypeBuilder<AssetCategoryRecord> b)
    {
        b.ToTable("asset_categories", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.DepreciationMethod).HasColumnName("depreciation_method").HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.UsefulLifeMonths).HasColumnName("useful_life_months");
        b.Property(x => x.AssetAccountId).HasColumnName("asset_account_id");
        b.Property(x => x.AccumDeprAccountId).HasColumnName("accum_depr_account_id");
        b.Property(x => x.DeprExpenseAccountId).HasColumnName("depr_expense_account_id");
    }
}

public sealed class FixedAssetRecordConfiguration : IEntityTypeConfiguration<FixedAssetRecord>
{
    public void Configure(EntityTypeBuilder<FixedAssetRecord> b)
    {
        b.ToTable("fixed_assets", "finance");
        b.HasKey(x => x.Id);
        b.Ignore(x => x.NetBookValue);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.CategoryId).HasColumnName("category_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.CostCenterId).HasColumnName("cost_center_id");
        b.Property(x => x.AssetCode).HasColumnName("asset_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        b.Property(x => x.AcquisitionDate).HasColumnName("acquisition_date");
        b.Property(x => x.AcquisitionCost).HasColumnName("acquisition_cost").HasColumnType("numeric(18,4)");
        b.Property(x => x.SalvageValue).HasColumnName("salvage_value").HasColumnType("numeric(18,4)");
        b.Property(x => x.AccumulatedDepreciation).HasColumnName("accumulated_depreciation").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class AssetDepreciationScheduleRecordConfiguration : IEntityTypeConfiguration<AssetDepreciationScheduleRecord>
{
    public void Configure(EntityTypeBuilder<AssetDepreciationScheduleRecord> b)
    {
        b.ToTable("asset_depreciation_schedules", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.FixedAssetId).HasColumnName("fixed_asset_id");
        b.Property(x => x.FiscalPeriodId).HasColumnName("fiscal_period_id");
        b.Property(x => x.DepreciationAmount).HasColumnName("depreciation_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.EndingBookValue).HasColumnName("ending_book_value").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.JournalEntryId).HasColumnName("journal_entry_id");
        b.Property(x => x.PostedAtUtc).HasColumnName("posted_at_utc");
    }
}

public sealed class BudgetRecordConfiguration : IEntityTypeConfiguration<BudgetRecord>
{
    public void Configure(EntityTypeBuilder<BudgetRecord> b)
    {
        b.ToTable("budgets", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.FiscalYear).HasColumnName("fiscal_year");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ApprovedBy).HasColumnName("approved_by").HasMaxLength(128);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class BudgetLineRecordConfiguration : IEntityTypeConfiguration<BudgetLineRecord>
{
    public void Configure(EntityTypeBuilder<BudgetLineRecord> b)
    {
        b.ToTable("budget_lines", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.BudgetId).HasColumnName("budget_id");
        b.Property(x => x.AccountId).HasColumnName("account_id");
        b.Property(x => x.CostCenterId).HasColumnName("cost_center_id");
        b.Property(x => x.FiscalPeriodId).HasColumnName("fiscal_period_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.BudgetAmount).HasColumnName("budget_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.EncumberedAmount).HasColumnName("encumbered_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.ActualAmount).HasColumnName("actual_amount").HasColumnType("numeric(18,4)");
    }
}

public sealed class PeriodClosingChecklistRecordConfiguration : IEntityTypeConfiguration<PeriodClosingChecklistRecord>
{
    public void Configure(EntityTypeBuilder<PeriodClosingChecklistRecord> b)
    {
        b.ToTable("period_closing_checklists", "finance");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.FiscalPeriodId).HasColumnName("fiscal_period_id");
        b.Property(x => x.SubledgerReconciled).HasColumnName("subledger_reconciled");
        b.Property(x => x.BankReconciled).HasColumnName("bank_reconciled");
        b.Property(x => x.DepreciationPosted).HasColumnName("depreciation_posted");
        b.Property(x => x.FxRevalued).HasColumnName("fx_revalued");
        b.Property(x => x.ClosingJournalEntryId).HasColumnName("closing_journal_entry_id");
        b.Property(x => x.FinancialStatementSha256).HasColumnName("financial_statement_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.ClosedBy).HasColumnName("closed_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ClosedAtUtc).HasColumnName("closed_at_utc");
    }
}
