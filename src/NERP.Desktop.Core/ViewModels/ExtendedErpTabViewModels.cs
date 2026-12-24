using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class WmsTabViewModel : WorkspaceTabViewModel
{
    private string _statusMessage = "WMS FEFO/FIFO Picking, Bin Putaway & Cycle Count siap digunakan.";

    public WmsTabViewModel() : base("wms", "WMS & Picking")
    {
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
}

public sealed class DistributionTabViewModel : WorkspaceTabViewModel
{
    private string _statusMessage = "Distribution Fleet Capacity Guard, Dispatch Manifest & POD siap digunakan.";

    public DistributionTabViewModel() : base("distribution", "Distribution & POD")
    {
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
}

public sealed class SfaConflictsTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private string _statusMessage = "Antrean ConflictReview non-LWW (SFA Offline Sync).";

    public SfaConflictsTabViewModel(NerpDesktopApiClient api) : base("sfa", "SFA Sync & Conflicts")
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
    }

    public ObservableCollection<SfaConflictDto> OpenConflicts { get; } = [];
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public AsyncRelayCommand RefreshCommand { get; }

    public async Task RefreshAsync()
    {
        var res = await _api.ListOpenSfaConflictsAsync();
        if (!res.IsSuccess || res.Value is null) return;

        OpenConflicts.Clear();
        foreach (var c in res.Value)
            OpenConflicts.Add(c);

        StatusMessage = OpenConflicts.Count == 0
            ? "Tidak ada konflik sinkronisasi SFA yang terbuka."
            : $"Ditemukan {OpenConflicts.Count} tiket konflik menunggu resolusi supervisor.";
    }
}

public sealed class ExecutiveBiTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private decimal _salesRevenue = 500_000_000m;
    private decimal _costOfGoodsSold = 350_000_000m;
    private ExecutiveKpiSnapshotDto? _lastSnapshot;
    private string _statusMessage = "Siap menghasilkan Governed Executive KPI Snapshot dengan Data Lineage SHA-256.";

    public ExecutiveBiTabViewModel(NerpDesktopApiClient api) : base("bi", "Executive BI")
    {
        _api = api;
        GenerateSnapshotCommand = new AsyncRelayCommand(() => GenerateSnapshotAsync());
    }

    public decimal SalesRevenue { get => _salesRevenue; set => SetProperty(ref _salesRevenue, value); }
    public decimal CostOfGoodsSold { get => _costOfGoodsSold; set => SetProperty(ref _costOfGoodsSold, value); }
    public ExecutiveKpiSnapshotDto? LastSnapshot { get => _lastSnapshot; private set => SetProperty(ref _lastSnapshot, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public AsyncRelayCommand GenerateSnapshotCommand { get; }

    public async Task<bool> GenerateSnapshotAsync()
    {
        var res = await _api.GenerateExecutiveKpiAsync(SalesRevenue, CostOfGoodsSold);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = $"Gagal generate BI snapshot: {res.Problem?.Detail}";
            return false;
        }

        LastSnapshot = res.Value;
        StatusMessage = $"KPI Snapshot selesai: Gross Margin {res.Value.GrossMarginPercent:N2}% | SHA-256: {res.Value.ContentSha256[..16]}...";
        return true;
    }
}

public sealed class AuditDiagnosticsTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string _actionFilter = string.Empty;
    private string _entityTypeFilter = string.Empty;
    private string _searchText = string.Empty;
    private string _persistenceModeLabel = "Memeriksa...";
    private string _overallStatusLabel = "-";
    private string _organizationSummary = "-";
    private string _openSfaConflictsLabel = "0";
    private string _lastCheckedText = "-";
    private string _statusMessage = "Siap memuat diagnostik sistem & jejak audit (append-only).";
    private AuditLogRowDto? _selectedAuditLog;

    public AuditDiagnosticsTabViewModel(NerpDesktopApiClient api) : base("audit", "Audit & Diagnostik")
    {
        _api = api;
        RefreshDiagnosticsCommand = new AsyncRelayCommand(() => RefreshDiagnosticsAsync());
        RefreshAuditLogsCommand = new AsyncRelayCommand(() => RefreshAuditLogsAsync());
        RefreshAllCommand = new AsyncRelayCommand(() => RefreshAllAsync());
    }

    public ObservableCollection<DiagnosticCheckRowDto> DiagnosticChecks { get; } = [];
    public ObservableCollection<AuditLogRowDto> AuditLogs { get; } = [];

    public string ActionFilter { get => _actionFilter; set => SetProperty(ref _actionFilter, value); }
    public string EntityTypeFilter { get => _entityTypeFilter; set => SetProperty(ref _entityTypeFilter, value); }
    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }

    public string PersistenceModeLabel { get => _persistenceModeLabel; private set => SetProperty(ref _persistenceModeLabel, value); }
    public string OverallStatusLabel { get => _overallStatusLabel; private set => SetProperty(ref _overallStatusLabel, value); }
    public string OrganizationSummary { get => _organizationSummary; private set => SetProperty(ref _organizationSummary, value); }
    public string OpenSfaConflictsLabel { get => _openSfaConflictsLabel; private set => SetProperty(ref _openSfaConflictsLabel, value); }
    public string LastCheckedText { get => _lastCheckedText; private set => SetProperty(ref _lastCheckedText, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public AuditLogRowDto? SelectedAuditLog
    {
        get => _selectedAuditLog;
        set
        {
            if (SetProperty(ref _selectedAuditLog, value))
            {
                OnPropertyChanged(nameof(SelectedAuditAfterJson));
            }
        }
    }

    public string SelectedAuditAfterJson => string.IsNullOrWhiteSpace(SelectedAuditLog?.AfterJson)
        ? "(Pilih salah satu baris jejak audit untuk melihat snapshot JSON ter-redact.)"
        : SelectedAuditLog.AfterJson;

    public AsyncRelayCommand RefreshDiagnosticsCommand { get; }
    public AsyncRelayCommand RefreshAuditLogsCommand { get; }
    public AsyncRelayCommand RefreshAllCommand { get; }

    public async Task<bool> RefreshDiagnosticsAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            var res = await _api.GetSystemDiagnosticsAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat diagnostik sistem: {res.Problem?.Detail ?? "Unknown error"}";
                return false;
            }

            var d = res.Value;
            PersistenceModeLabel = d.PersistenceMode;
            OverallStatusLabel = $"{d.OverallStatus} ({d.Environment} v{d.Version})";
            OrganizationSummary = $"{d.LegalEntityCount} PT / {d.BranchCount} Cabang / {d.WarehouseCount} Gudang";
            OpenSfaConflictsLabel = d.OpenSfaConflictCount.ToString();
            LastCheckedText = d.CheckedAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'");

            DiagnosticChecks.Clear();
            foreach (var check in d.Checks)
                DiagnosticChecks.Add(check);

            StatusMessage = $"Diagnostik selesai ({d.OverallStatus}): {DiagnosticChecks.Count} pemeriksaan, {d.RecentAuditLogCount} entri audit terbaru.";
            return true;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task<bool> RefreshAuditLogsAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            var res = await _api.ListAuditLogsAsync(ActionFilter, EntityTypeFilter, SearchText, 100);
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat jejak audit: {res.Problem?.Detail ?? "Unknown error"}";
                return false;
            }

            AuditLogs.Clear();
            foreach (var item in res.Value)
                AuditLogs.Add(item);

            SelectedAuditLog = AuditLogs.FirstOrDefault();
            StatusMessage = $"Menampilkan {AuditLogs.Count} entri jejak audit (append-only, data sensitif ter-redact).";
            return true;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task<bool> RefreshAllAsync()
    {
        var diagOk = await RefreshDiagnosticsAsync();
        var auditOk = await RefreshAuditLogsAsync();
        return diagOk && auditOk;
    }
}
