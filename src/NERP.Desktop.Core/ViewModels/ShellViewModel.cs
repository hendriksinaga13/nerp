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

    public void MarkDirty() => IsDirty = true;

    public void ClearDirty() => IsDirty = false;

    public virtual void OnBarcodeScanned(string barcode) { }

    public virtual void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId) { }

    public virtual Task RefreshTabAsync() => Task.CompletedTask;

    public virtual Task PrimarySaveAsync() => Task.CompletedTask;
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

    public event EventHandler? Cancelled;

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
        Cancelled?.Invoke(this, EventArgs.Empty);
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
    private LookupItemDto? _selectedLegalEntityItem;
    private LookupItemDto? _selectedBranchItem;
    private LookupItemDto? _selectedWarehouseItem;
    private WorkspaceTabViewModel? _activeTab;
    private WorkspaceTabViewModel? _pendingDirtyCloseTab;
    private ProblemBannerState _problemBanner = ProblemBannerState.Hidden;

    public ShellViewModel(NerpDesktopApiClient api, ITokenStore tokenStore, IClientConfigStore? configStore = null)
    {
        _api = api;
        _tokenStore = tokenStore;
        var cfgStore = configStore ?? new InMemoryClientConfigStore();
        var savedCfg = cfgStore.Load();
        if (!string.IsNullOrWhiteSpace(cfgStore.LastError))
            _problemBanner = new ProblemBannerState(true, 0, "CLIENT_CONFIG_WARNING", cfgStore.LastError, string.Empty);

        SensitiveActionModal.Cancelled += (_, _) => PendingDirtyCloseTab = null;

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
            new("audit", "Audit & Diagnostik", "platform:audit:read", "Alt+A"),
            new("admin", "Admin & Approval", "platform:org:read", "Alt+M"),
            new("hrms", "HRMS & Payroll", "hr:read", "Alt+H"),
            new("pricing-promo", "Pricing & Promo V3", "pricing:read", "Alt+P")
        ];

        OpenModuleCommand = new RelayCommand(p => { if (p is string key) OpenOrFocusTab(key); });
        CloseTabCommand = new RelayCommand(p => { if (p is WorkspaceTabViewModel tab) TryCloseTab(tab); });
        ToggleThemeCommand = new RelayCommand(() => IsDarkTheme = !IsDarkTheme);
        DismissProblemBannerCommand = new RelayCommand(() => ProblemBanner = ProblemBannerState.Hidden);
        LogoutCommand = new RelayCommand(Logout);
        RefreshActiveTabCommand = new AsyncRelayCommand(RefreshActiveTabAsync);
        SaveActiveTabCommand = new AsyncRelayCommand(SaveActiveTabAsync);
    }

    public LoginViewModel Login { get; }
    public FirstRunSetupViewModel FirstRunSetup { get; }
    public BarcodeScannerBuffer BarcodeBuffer { get; }
    public SensitiveActionModalState SensitiveActionModal { get; } = new();
    public IReadOnlyList<NavigationItemViewModel> NavigationItems { get; }
    public ObservableCollection<WorkspaceTabViewModel> OpenTabs { get; } = [];
    public ObservableCollection<string> LegalEntities { get; } = [];
    public ObservableCollection<string> Branches { get; } = [];
    public ObservableCollection<LookupItemDto> LegalEntityLookups { get; } = [];
    public ObservableCollection<LookupItemDto> BranchLookups { get; } = [];
    public ObservableCollection<LookupItemDto> WarehouseLookups { get; } = [];

    public RelayCommand OpenModuleCommand { get; }
    public RelayCommand CloseTabCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand DismissProblemBannerCommand { get; }
    public RelayCommand LogoutCommand { get; }
    public AsyncRelayCommand RefreshActiveTabCommand { get; }
    public AsyncRelayCommand SaveActiveTabCommand { get; }

    public bool IsAuthenticated { get => _isAuthenticated; private set => SetProperty(ref _isAuthenticated, value); }
    public bool IsDarkTheme { get => _isDarkTheme; set => SetProperty(ref _isDarkTheme, value); }
    public string CurrentUsername { get => _currentUsername; private set => SetProperty(ref _currentUsername, value); }
    public string DatabaseModeBadge { get => _databaseModeBadge; private set => SetProperty(ref _databaseModeBadge, value); }

    public Guid? SelectedLegalEntityId => SelectedLegalEntityItem?.Id;
    public Guid? SelectedBranchId => SelectedBranchItem?.Id;
    public Guid? SelectedWarehouseId => SelectedWarehouseItem?.Id;

    public LookupItemDto? SelectedLegalEntityItem
    {
        get => _selectedLegalEntityItem;
        set
        {
            if (SetProperty(ref _selectedLegalEntityItem, value))
            {
                if (value is not null && !string.Equals(_selectedLegalEntity, value.Name, StringComparison.Ordinal))
                {
                    _selectedLegalEntity = value.Name;
                    OnPropertyChanged(nameof(SelectedLegalEntity));
                }
                OnPropertyChanged(nameof(SelectedLegalEntityId));
                PropagateOrgContextToOpenTabs();
            }
        }
    }

    public LookupItemDto? SelectedBranchItem
    {
        get => _selectedBranchItem;
        set
        {
            if (SetProperty(ref _selectedBranchItem, value))
            {
                if (value is not null && !string.Equals(_selectedBranch, value.Name, StringComparison.Ordinal))
                {
                    _selectedBranch = value.Name;
                    OnPropertyChanged(nameof(SelectedBranch));
                }
                OnPropertyChanged(nameof(SelectedBranchId));
                PropagateOrgContextToOpenTabs();
            }
        }
    }

    public LookupItemDto? SelectedWarehouseItem
    {
        get => _selectedWarehouseItem;
        set
        {
            if (SetProperty(ref _selectedWarehouseItem, value))
            {
                OnPropertyChanged(nameof(SelectedWarehouseId));
                PropagateOrgContextToOpenTabs();
            }
        }
    }

    public string SelectedLegalEntity
    {
        get => _selectedLegalEntity;
        set
        {
            if (SetProperty(ref _selectedLegalEntity, value))
            {
                var match = LegalEntityLookups.FirstOrDefault(x => string.Equals(x.Name, value, StringComparison.Ordinal));
                if (match is not null && !Equals(_selectedLegalEntityItem, match))
                {
                    _selectedLegalEntityItem = match;
                    OnPropertyChanged(nameof(SelectedLegalEntityItem));
                    OnPropertyChanged(nameof(SelectedLegalEntityId));
                    PropagateOrgContextToOpenTabs();
                }
            }
        }
    }

    public string SelectedBranch
    {
        get => _selectedBranch;
        set
        {
            if (SetProperty(ref _selectedBranch, value))
            {
                var match = BranchLookups.FirstOrDefault(x => string.Equals(x.Name, value, StringComparison.Ordinal));
                if (match is not null && !Equals(_selectedBranchItem, match))
                {
                    _selectedBranchItem = match;
                    OnPropertyChanged(nameof(SelectedBranchItem));
                    OnPropertyChanged(nameof(SelectedBranchId));
                    PropagateOrgContextToOpenTabs();
                }
            }
        }
    }

    public WorkspaceTabViewModel? ActiveTab { get => _activeTab; set => SetProperty(ref _activeTab, value); }
    public WorkspaceTabViewModel? PendingDirtyCloseTab { get => _pendingDirtyCloseTab; private set => SetProperty(ref _pendingDirtyCloseTab, value); }
    public ProblemBannerState ProblemBanner { get => _problemBanner; private set => SetProperty(ref _problemBanner, value); }

    public bool HasPermission(string permission) => _permissions.Contains(permission);

    public void ShowUnexpectedError(Exception ex)
    {
        ProblemBanner = new ProblemBannerState(true, 0, "UNEXPECTED_UI_ERROR", ex.Message, string.Empty);
    }

    public async Task<bool> TryRestoreSessionAsync()
    {
        var saved = _tokenStore.Load();
        if (saved is null || string.IsNullOrWhiteSpace(saved.AccessToken))
            return false;

        _api.BaseUrl = Login.ServerUrl;
        var meRes = await _api.GetMeAsync(suppressProblemBanner: true);
        if (!meRes.IsSuccess || meRes.Value is null)
        {
            _tokenStore.Clear();
            return false;
        }

        var me = meRes.Value;
        ActivateAuthenticatedSession(me.Username, me.Permissions);
        await LoadOrganizationContextAsync();
        return true;
    }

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
            "wms" => new WmsTabViewModel(_api),
            "distribution" => new DistributionTabViewModel(_api),
            "sfa" => new SfaConflictsTabViewModel(_api, HasPermission("sfa:conflict:resolve")),
            "bi" => new ExecutiveBiTabViewModel(_api),
            "audit" => new AuditDiagnosticsTabViewModel(_api),
            "admin" => CreateAdminTab(),
            "hrms" => new HrmsTabViewModel(_api, SelectedLegalEntity, HasPermission("hr:payroll:run"), HasPermission("hr:payroll:approve")),
            "pricing-promo" => new PricingPromoTabViewModel(_api),
            _ => throw new ArgumentOutOfRangeException(nameof(moduleKey))
        };

        created.ApplyOrganizationContext(SelectedLegalEntityId, SelectedBranchId, SelectedWarehouseId);
        OpenTabs.Add(created);
        ActiveTab = created;
        _ = created.RefreshTabAsync();
        return created;
    }

    private AdminApprovalTabViewModel CreateAdminTab()
    {
        var tab = new AdminApprovalTabViewModel(
            _api,
            SensitiveActionModal,
            canWriteOrg: HasPermission("platform:org:write"),
            canManageUsers: HasPermission("iam:user:write"),
            canRevokeDevices: HasPermission("iam:device:revoke"),
            canApprovePo: HasPermission("procurement:po:approve"),
            canApproveDiscount: HasPermission("sales:discount:approve"),
            canOverrideCredit: HasPermission("sales:credit:override"));
        tab.OrganizationChanged += (_, _) => _ = LoadOrganizationContextAsync();
        return tab;
    }

    public bool TryCloseTab(WorkspaceTabViewModel tab, bool force = false)
    {
        var idx = OpenTabs.IndexOf(tab);
        if (idx < 0) return false;

        if (tab.IsDirty && !force)
        {
            PendingDirtyCloseTab = tab;
            SensitiveActionModal.Open(
                $"Tutup tab '{tab.Title}' tanpa menyimpan perubahan?",
                _ =>
                {
                    ForceRemoveTab(tab);
                    return Task.CompletedTask;
                });
            return false;
        }

        ForceRemoveTab(tab);
        return true;
    }

    public void CloseTab(WorkspaceTabViewModel tab) => TryCloseTab(tab, force: false);

    public bool ConfirmCloseDirtyTab()
    {
        var tab = PendingDirtyCloseTab;
        if (tab is null) return false;
        SensitiveActionModal.Cancel();
        ForceRemoveTab(tab);
        return true;
    }

    public void CancelCloseDirtyTab()
    {
        PendingDirtyCloseTab = null;
        SensitiveActionModal.Cancel();
    }

    private void ForceRemoveTab(WorkspaceTabViewModel tab)
    {
        if (PendingDirtyCloseTab == tab)
            PendingDirtyCloseTab = null;

        var idx = OpenTabs.IndexOf(tab);
        if (idx < 0) return;

        OpenTabs.RemoveAt(idx);
        if (ActiveTab == tab)
            ActiveTab = OpenTabs.Count > 0 ? OpenTabs[Math.Max(0, idx - 1)] : null;
    }

    public void SimulateSessionExpiry() => Login.IsReLoginModal = true;

    public async Task RefreshActiveTabAsync()
    {
        if (ActiveTab is not null)
            await ActiveTab.RefreshTabAsync();
    }

    public async Task SaveActiveTabAsync()
    {
        if (ActiveTab is not null)
            await ActiveTab.PrimarySaveAsync();
    }

    public void Logout()
    {
        _tokenStore.Clear();
        _permissions.Clear();
        OpenTabs.Clear();
        PendingDirtyCloseTab = null;
        SensitiveActionModal.Cancel();
        LegalEntities.Clear();
        Branches.Clear();
        LegalEntityLookups.Clear();
        BranchLookups.Clear();
        WarehouseLookups.Clear();
        _selectedLegalEntityItem = null;
        _selectedBranchItem = null;
        _selectedWarehouseItem = null;
        SelectedLegalEntity = string.Empty;
        SelectedBranch = string.Empty;
        OnPropertyChanged(nameof(SelectedLegalEntityItem));
        OnPropertyChanged(nameof(SelectedBranchItem));
        OnPropertyChanged(nameof(SelectedWarehouseItem));
        OnPropertyChanged(nameof(SelectedLegalEntityId));
        OnPropertyChanged(nameof(SelectedBranchId));
        OnPropertyChanged(nameof(SelectedWarehouseId));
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

            var leRes = await _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
            LegalEntities.Clear();
            LegalEntityLookups.Clear();
            if (leRes.IsSuccess && leRes.Value is not null && leRes.Value.Count > 0)
            {
                foreach (var le in leRes.Value)
                {
                    LegalEntityLookups.Add(le);
                    LegalEntities.Add(le.Name);
                }
                SelectedLegalEntityItem = LegalEntityLookups.FirstOrDefault(x => x.Id == _selectedLegalEntityItem?.Id)
                                          ?? LegalEntityLookups.FirstOrDefault();
            }
            else if (!string.IsNullOrWhiteSpace(Login.TenantCode))
            {
                var fallbackName = Login.TenantCode.Trim().ToUpperInvariant();
                LegalEntities.Add(fallbackName);
                SelectedLegalEntity = fallbackName;
            }

            var brRes = await _api.ListBranchesAsync(suppressProblemBanner: true);
            Branches.Clear();
            BranchLookups.Clear();
            if (brRes.IsSuccess && brRes.Value is not null && brRes.Value.Count > 0)
            {
                foreach (var br in brRes.Value)
                {
                    BranchLookups.Add(br);
                    Branches.Add(br.Name);
                }
                SelectedBranchItem = BranchLookups.FirstOrDefault(x => x.Id == _selectedBranchItem?.Id)
                                     ?? BranchLookups.FirstOrDefault();
            }

            var whRes = await _api.ListWarehousesAsync(suppressProblemBanner: true);
            WarehouseLookups.Clear();
            if (whRes.IsSuccess && whRes.Value is not null && whRes.Value.Count > 0)
            {
                foreach (var wh in whRes.Value)
                    WarehouseLookups.Add(wh);
                SelectedWarehouseItem = WarehouseLookups.FirstOrDefault(x => x.Id == _selectedWarehouseItem?.Id)
                                        ?? WarehouseLookups.FirstOrDefault();
            }

            PropagateOrgContextToOpenTabs();
        }
        finally
        {
            _orgLoadLock.Release();
        }
    }

    private void PropagateOrgContextToOpenTabs()
    {
        foreach (var tab in OpenTabs)
            tab.ApplyOrganizationContext(SelectedLegalEntityId, SelectedBranchId, SelectedWarehouseId);
    }

    private void OnLoginSucceeded(object? sender, AuthSessionDto session)
    {
        ActivateAuthenticatedSession(session.Username, session.Permissions);
        _ = LoadOrganizationContextAsync();
    }

    private void ActivateAuthenticatedSession(string username, IReadOnlyList<string> permissions)
    {
        _permissions.Clear();
        foreach (var p in permissions)
            _permissions.Add(p);

        CurrentUsername = username;
        IsAuthenticated = true;
        ProblemBanner = ProblemBannerState.Hidden;
        RefreshNavVisibility();

        if (OpenTabs.Count == 0 && NavigationItems.FirstOrDefault(n => n.IsVisible) is { } firstNav)
        {
            OpenOrFocusTab(firstNav.ModuleKey);
        }
    }

    private void RefreshNavVisibility()
    {
        foreach (var item in NavigationItems)
            item.IsVisible = _permissions.Contains(item.RequiredPermission);
    }
}
