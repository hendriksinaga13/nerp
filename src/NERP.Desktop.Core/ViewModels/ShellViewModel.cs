using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public abstract class WorkspaceTabViewModel : ViewModelBase
{
    private bool _isDirty;

    protected WorkspaceTabViewModel(string moduleKey, string title)
    {
        ModuleKey = moduleKey;
        Title = title;
    }

    public string ModuleKey { get; }
    public string Title { get; }

    public bool IsDirty
    {
        get => _isDirty;
        protected set => SetProperty(ref _isDirty, value);
    }

    public virtual void OnBarcodeScanned(string barcode) { }
}

public sealed class NavigationItemViewModel : ViewModelBase
{
    private bool _isVisible;

    public NavigationItemViewModel(string moduleKey, string label, string requiredPermission, string shortcutHint)
    {
        ModuleKey = moduleKey;
        Label = label;
        RequiredPermission = requiredPermission;
        ShortcutHint = shortcutHint;
    }

    public string ModuleKey { get; }
    public string Label { get; }
    public string RequiredPermission { get; }
    public string ShortcutHint { get; }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }
}

public sealed class SensitiveActionModalState : ViewModelBase
{
    private bool _isOpen;
    private string _actionTitle = string.Empty;
    private string _reason = string.Empty;
    private string _validationMessage = string.Empty;
    private Func<string, Task>? _onConfirm;

    public bool IsOpen { get => _isOpen; private set => SetProperty(ref _isOpen, value); }
    public string ActionTitle { get => _actionTitle; private set => SetProperty(ref _actionTitle, value); }
    public string Reason { get => _reason; set => SetProperty(ref _reason, value); }
    public string ValidationMessage { get => _validationMessage; private set => SetProperty(ref _validationMessage, value); }

    public void Open(string title, Func<string, Task> onConfirm)
    {
        ActionTitle = title;
        Reason = string.Empty;
        ValidationMessage = string.Empty;
        _onConfirm = onConfirm;
        IsOpen = true;
    }

    public async Task<bool> ConfirmAsync()
    {
        if (string.IsNullOrWhiteSpace(Reason) || Reason.Trim().Length < 5)
        {
            ValidationMessage = "Alasan wajib diisi minimal 5 karakter untuk jejak audit.";
            return false;
        }

        var cb = _onConfirm;
        var capturedReason = Reason.Trim();
        IsOpen = false;
        ValidationMessage = string.Empty;
        if (cb is not null)
            await cb(capturedReason);
        return true;
    }

    public void Cancel()
    {
        IsOpen = false;
        ValidationMessage = string.Empty;
        _onConfirm = null;
    }
}

public sealed class ShellViewModel : ViewModelBase
{
    private readonly NerpDesktopApiClient _api;
    private readonly ITokenStore _tokenStore;
    private readonly HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _orgLoadLock = new(1, 1);

    private bool _isAuthenticated;
    private bool _isDarkTheme;
    private string _currentUsername = string.Empty;
    private string _databaseModeBadge = "DB: Belum terhubung";
    private string _selectedLegalEntity = string.Empty;
    private string _selectedBranch = string.Empty;
    private WorkspaceTabViewModel? _activeTab;
    private ProblemBannerState _problemBanner = ProblemBannerState.Hidden;

    public ShellViewModel(NerpDesktopApiClient api, ITokenStore tokenStore, IClientConfigStore? configStore = null)
    {
        _api = api;
        _tokenStore = tokenStore;
        var cfgStore = configStore ?? new InMemoryClientConfigStore();
        var savedCfg = cfgStore.Load();

        Login = new LoginViewModel(api);
        if (!string.IsNullOrWhiteSpace(savedCfg.DefaultServerUrl))
            Login.ServerUrl = savedCfg.DefaultServerUrl;
        if (!string.IsNullOrWhiteSpace(savedCfg.LastTenantCode))
            Login.TenantCode = savedCfg.LastTenantCode;
        Login.LoginSucceeded += OnLoginSucceeded;

        FirstRunSetup = new FirstRunSetupViewModel(api, cfgStore);
        FirstRunSetup.SetupCompleted += (_, info) =>
        {
            Login.TenantCode = info.CompanyCode;
            Login.Username = info.AdminUsername;
        };

        _api.ApiProblemOccurred += (_, p) =>
            ProblemBanner = new ProblemBannerState(true, p.StatusCode, p.Title, p.Detail, p.CorrelationId);
        _api.SessionExpiredReLoginRequired += (_, _) =>
        {
            // Keep OpenTabs intact and prompt Re-Login modal!
            Login.IsReLoginModal = true;
        };

        BarcodeBuffer = new BarcodeScannerBuffer();
        BarcodeBuffer.BarcodeScanned += (_, code) => ActiveTab?.OnBarcodeScanned(code);

        NavigationItems =
        [
            new("masterdata", "Master Data", "masterdata:read", "Alt+1"),
            new("inventory", "Inventory & Ledger", "inventory:read", "Alt+2"),
            new("procurement", "Procurement (P2P)", "procurement:read", "Alt+3"),
            new("sales", "Sales (O2C)", "sales:read", "Alt+4"),
            new("finance", "Finance & GL", "finance:read", "Alt+5"),
            new("tax", "Pajak & Coretax", "tax:manage", "Alt+6"),
            new("wms", "WMS & Picking", "wms:read", "Alt+7"),
            new("distribution", "Distribution & POD", "distribution:read", "Alt+8"),
            new("sfa", "SFA Sync & Conflicts", "sfa:sync:read", "Alt+9"),
            new("bi", "Executive BI", "bi:report:read", "Alt+0"),
            new("audit", "Audit & Diagnostik", "platform:audit:read", "Alt+A")
        ];

        OpenModuleCommand = new RelayCommand(p => { if (p is string key) OpenOrFocusTab(key); });
        CloseTabCommand = new RelayCommand(p => { if (p is WorkspaceTabViewModel tab) CloseTab(tab); });
        ToggleThemeCommand = new RelayCommand(() => IsDarkTheme = !IsDarkTheme);
        DismissProblemBannerCommand = new RelayCommand(() => ProblemBanner = ProblemBannerState.Hidden);
        LogoutCommand = new RelayCommand(Logout);
    }

    public LoginViewModel Login { get; }
    public FirstRunSetupViewModel FirstRunSetup { get; }
    public BarcodeScannerBuffer BarcodeBuffer { get; }
    public SensitiveActionModalState SensitiveActionModal { get; } = new();
    public IReadOnlyList<NavigationItemViewModel> NavigationItems { get; }
    public ObservableCollection<WorkspaceTabViewModel> OpenTabs { get; } = [];
    public ObservableCollection<string> LegalEntities { get; } = [];
    public ObservableCollection<string> Branches { get; } = [];

    public RelayCommand OpenModuleCommand { get; }
    public RelayCommand CloseTabCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand DismissProblemBannerCommand { get; }
    public RelayCommand LogoutCommand { get; }

    public bool IsAuthenticated { get => _isAuthenticated; private set => SetProperty(ref _isAuthenticated, value); }
    public bool IsDarkTheme { get => _isDarkTheme; set => SetProperty(ref _isDarkTheme, value); }
    public string CurrentUsername { get => _currentUsername; private set => SetProperty(ref _currentUsername, value); }
    public string DatabaseModeBadge { get => _databaseModeBadge; private set => SetProperty(ref _databaseModeBadge, value); }
    public string SelectedLegalEntity { get => _selectedLegalEntity; set => SetProperty(ref _selectedLegalEntity, value); }
    public string SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }
    public WorkspaceTabViewModel? ActiveTab { get => _activeTab; set => SetProperty(ref _activeTab, value); }
    public ProblemBannerState ProblemBanner { get => _problemBanner; private set => SetProperty(ref _problemBanner, value); }

    public bool HasPermission(string permission) => _permissions.Contains(permission);

    public WorkspaceTabViewModel? OpenOrFocusTab(string moduleKey)
    {
        var nav = NavigationItems.FirstOrDefault(n => n.ModuleKey.Equals(moduleKey, StringComparison.OrdinalIgnoreCase));
        if (nav is null || !nav.IsVisible)
            return null;

        var existing = OpenTabs.FirstOrDefault(t => t.ModuleKey.Equals(moduleKey, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            ActiveTab = existing;
            return existing;
        }

        WorkspaceTabViewModel created = moduleKey.ToLowerInvariant() switch
        {
            "masterdata" => new MasterDataTabViewModel(_api),
            "inventory" => new InventoryTabViewModel(_api, HasPermission("inventory:negative:override"), SensitiveActionModal),
            "procurement" => new ProcurementTabViewModel(_api, HasPermission("procurement:po:approve")),
            "sales" => new SalesO2cTabViewModel(_api, HasPermission("sales:credit:override"), SensitiveActionModal),
            "finance" => new FinanceGlTabViewModel(_api, HasPermission("finance:period:reopen"), SensitiveActionModal),
            "tax" => new IndonesiaTaxTabViewModel(_api, SelectedLegalEntity),
            "wms" => new WmsTabViewModel(),
            "distribution" => new DistributionTabViewModel(),
            "sfa" => new SfaConflictsTabViewModel(_api),
            "bi" => new ExecutiveBiTabViewModel(_api),
            "audit" => new AuditDiagnosticsTabViewModel(_api),
            _ => throw new ArgumentOutOfRangeException(nameof(moduleKey))
        };

        OpenTabs.Add(created);
        ActiveTab = created;
        if (created is AuditDiagnosticsTabViewModel auditTab)
            _ = auditTab.RefreshAllAsync();
        return created;
    }

    public void CloseTab(WorkspaceTabViewModel tab)
    {
        var idx = OpenTabs.IndexOf(tab);
        if (idx < 0) return;

        OpenTabs.RemoveAt(idx);
        if (ActiveTab == tab)
            ActiveTab = OpenTabs.Count > 0 ? OpenTabs[Math.Max(0, idx - 1)] : null;
    }

    public void SimulateSessionExpiry() => Login.IsReLoginModal = true;

    public void Logout()
    {
        _tokenStore.Clear();
        _permissions.Clear();
        OpenTabs.Clear();
        LegalEntities.Clear();
        Branches.Clear();
        SelectedLegalEntity = string.Empty;
        SelectedBranch = string.Empty;
        ActiveTab = null;
        CurrentUsername = string.Empty;
        DatabaseModeBadge = "DB: Belum terhubung";
        IsAuthenticated = false;
        Login.IsReLoginModal = false;
        RefreshNavVisibility();
    }

    public async Task LoadOrganizationContextAsync()
    {
        await _orgLoadLock.WaitAsync();
        try
        {
            var infoRes = await _api.CheckServerCompatibilityAsync();
            if (infoRes.IsSuccess && infoRes.Value is not null)
                DatabaseModeBadge = $"DB: {infoRes.Value.PersistenceMode}";

            var leRes = await _api.ListLegalEntitiesAsync();
            LegalEntities.Clear();
            if (leRes.IsSuccess && leRes.Value is not null && leRes.Value.Count > 0)
            {
                foreach (var le in leRes.Value)
                    LegalEntities.Add(le.Name);
                SelectedLegalEntity = LegalEntities.FirstOrDefault() ?? string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(Login.TenantCode))
            {
                LegalEntities.Add(Login.TenantCode.Trim().ToUpperInvariant());
                SelectedLegalEntity = LegalEntities.FirstOrDefault() ?? string.Empty;
            }

            var brRes = await _api.ListBranchesAsync();
            Branches.Clear();
            if (brRes.IsSuccess && brRes.Value is not null && brRes.Value.Count > 0)
            {
                foreach (var br in brRes.Value)
                    Branches.Add(br.Name);
                SelectedBranch = Branches.FirstOrDefault() ?? string.Empty;
            }
        }
        finally
        {
            _orgLoadLock.Release();
        }
    }

    private void OnLoginSucceeded(object? sender, AuthSessionDto session)
    {
        _permissions.Clear();
        foreach (var p in session.Permissions)
            _permissions.Add(p);

        CurrentUsername = session.Username;
        IsAuthenticated = true;
        ProblemBanner = ProblemBannerState.Hidden;
        RefreshNavVisibility();
        _ = LoadOrganizationContextAsync();

        if (OpenTabs.Count == 0 && NavigationItems.FirstOrDefault(n => n.IsVisible) is { } firstNav)
        {
            var tab = OpenOrFocusTab(firstNav.ModuleKey);
            if (tab is MasterDataTabViewModel md)
                _ = md.RefreshAsync();
        }
    }

    private void RefreshNavVisibility()
    {
        foreach (var item in NavigationItems)
            item.IsVisible = _permissions.Contains(item.RequiredPermission);
    }
}
