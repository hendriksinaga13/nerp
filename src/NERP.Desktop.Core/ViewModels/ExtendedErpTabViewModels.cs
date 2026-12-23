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
