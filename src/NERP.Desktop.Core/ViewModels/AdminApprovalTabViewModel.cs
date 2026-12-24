using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

/// <summary>
/// Admin & Approval Console (BUG-P1-34):
///   1) Organization Hierarchy CRUD (Legal Entities -> Branches -> Warehouses)
///   2) IAM Users, Scoped Role Creation, Device Revocation & Self-Service Change Password
///   3) Centralized Approval Inbox (PO Pending Approval, Sales Discount Approval, Credit Hold Release)
/// </summary>
public sealed class AdminApprovalTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    // Org Hierarchy form
    private string _newLeCode = string.Empty;
    private string _newLeName = string.Empty;
    private string _newLeTaxId = string.Empty;
    private LookupItemDto? _selectedLegalEntity;
    private string _newBranchCode = string.Empty;
    private string _newBranchName = string.Empty;
    private LookupItemDto? _selectedBranch;
    private string _newWarehouseCode = string.Empty;
    private string _newWarehouseName = string.Empty;

    // IAM form
    private string _newUsername = string.Empty;
    private string _newUserEmail = string.Empty;
    private string _newUserPassword = string.Empty;
    private string _newRoleCode = "OPERATOR";
    private string _newPermissionsCsv = "masterdata:read,inventory:read,sales:read";
    private IamDeviceDto? _selectedDevice;

    // Change password
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmNewPassword = string.Empty;

    // Approval inbox
    private PurchaseOrderSummaryDto? _selectedPendingPo;
    private SalesOrderSummaryDto? _selectedPendingSales;
    private string _statusMessage = "Admin & Approval Console siap digunakan.";

    public AdminApprovalTabViewModel(
        NerpDesktopApiClient api,
        SensitiveActionModalState reasonModal,
        bool canWriteOrg = true,
        bool canManageUsers = true,
        bool canRevokeDevices = true,
        bool canApprovePo = true,
        bool canApproveDiscount = true,
        bool canOverrideCredit = false) : base("admin", "Admin & Approval")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanWriteOrg = canWriteOrg;
        CanManageUsers = canManageUsers;
        CanRevokeDevices = canRevokeDevices;
        CanApprovePo = canApprovePo;
        CanApproveDiscount = canApproveDiscount;
        CanOverrideCredit = canOverrideCredit;

        RefreshAllCommand = new AsyncRelayCommand(RefreshAllAsync);
        CreateLegalEntityCommand = new AsyncRelayCommand(() => CreateLegalEntityAsync(), () => CanWriteOrg);
        CreateBranchCommand = new AsyncRelayCommand(() => CreateBranchAsync(), () => CanWriteOrg);
        CreateWarehouseCommand = new AsyncRelayCommand(() => CreateWarehouseAsync(), () => CanWriteOrg);
        CreateUserCommand = new AsyncRelayCommand(() => CreateUserAsync(), () => CanManageUsers);
        RevokeSelectedDeviceCommand = new RelayCommand(RequestRevokeSelectedDevice, () => CanRevokeDevices && SelectedDevice is not null && !SelectedDevice.IsRevoked);
        ChangePasswordCommand = new AsyncRelayCommand(() => ChangePasswordAsync());
        ApproveSelectedPoCommand = new AsyncRelayCommand(() => ApproveSelectedPoAsync(), () => CanApprovePo && SelectedPendingPo is not null);
        ApproveSelectedDiscountCommand = new AsyncRelayCommand(() => ApproveSelectedDiscountAsync(), () => CanApproveDiscount && SelectedPendingSales is not null && SelectedPendingSales.Status == "PendingDiscountApproval");
        ReleaseSelectedCreditHoldCommand = new RelayCommand(RequestReleaseSelectedCreditHold, () => CanOverrideCredit && SelectedPendingSales is not null && SelectedPendingSales.Status == "CreditHold");
    }

    public event EventHandler? OrganizationChanged;

    public bool CanWriteOrg { get; }
    public bool CanManageUsers { get; }
    public bool CanRevokeDevices { get; }
    public bool CanApprovePo { get; }
    public bool CanApproveDiscount { get; }
    public bool CanOverrideCredit { get; }

    public ObservableCollection<LookupItemDto> LegalEntities { get; } = [];
    public ObservableCollection<LookupItemDto> Branches { get; } = [];
    public ObservableCollection<LookupItemDto> Warehouses { get; } = [];
    public ObservableCollection<IamUserDto> Users { get; } = [];
    public ObservableCollection<IamDeviceDto> Devices { get; } = [];
    public ObservableCollection<PurchaseOrderSummaryDto> PendingPurchaseOrders { get; } = [];
    public ObservableCollection<SalesOrderSummaryDto> PendingSalesOrders { get; } = [];

    public string NewLeCode { get => _newLeCode; set => SetProperty(ref _newLeCode, value); }
    public string NewLeName { get => _newLeName; set => SetProperty(ref _newLeName, value); }
    public string NewLeTaxId { get => _newLeTaxId; set => SetProperty(ref _newLeTaxId, value); }
    public LookupItemDto? SelectedLegalEntity { get => _selectedLegalEntity; set => SetProperty(ref _selectedLegalEntity, value); }
    public string NewBranchCode { get => _newBranchCode; set => SetProperty(ref _newBranchCode, value); }
    public string NewBranchName { get => _newBranchName; set => SetProperty(ref _newBranchName, value); }
    public LookupItemDto? SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }
    public string NewWarehouseCode { get => _newWarehouseCode; set => SetProperty(ref _newWarehouseCode, value); }
    public string NewWarehouseName { get => _newWarehouseName; set => SetProperty(ref _newWarehouseName, value); }

    public string NewUsername { get => _newUsername; set => SetProperty(ref _newUsername, value); }
    public string NewUserEmail { get => _newUserEmail; set => SetProperty(ref _newUserEmail, value); }
    public string NewUserPassword { get => _newUserPassword; set => SetProperty(ref _newUserPassword, value); }
    public string NewRoleCode { get => _newRoleCode; set => SetProperty(ref _newRoleCode, value); }
    public string NewPermissionsCsv { get => _newPermissionsCsv; set => SetProperty(ref _newPermissionsCsv, value); }

    public IamDeviceDto? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (SetProperty(ref _selectedDevice, value))
                RevokeSelectedDeviceCommand.RaiseCanExecuteChanged();
        }
    }

    public string CurrentPassword { get => _currentPassword; set => SetProperty(ref _currentPassword, value); }
    public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }
    public string ConfirmNewPassword { get => _confirmNewPassword; set => SetProperty(ref _confirmNewPassword, value); }

    public PurchaseOrderSummaryDto? SelectedPendingPo
    {
        get => _selectedPendingPo;
        set
        {
            if (SetProperty(ref _selectedPendingPo, value))
                ApproveSelectedPoCommand.RaiseCanExecuteChanged();
        }
    }

    public SalesOrderSummaryDto? SelectedPendingSales
    {
        get => _selectedPendingSales;
        set
        {
            if (SetProperty(ref _selectedPendingSales, value))
            {
                ApproveSelectedDiscountCommand.RaiseCanExecuteChanged();
                ReleaseSelectedCreditHoldCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public AsyncRelayCommand RefreshAllCommand { get; }
    public AsyncRelayCommand CreateLegalEntityCommand { get; }
    public AsyncRelayCommand CreateBranchCommand { get; }
    public AsyncRelayCommand CreateWarehouseCommand { get; }
    public AsyncRelayCommand CreateUserCommand { get; }
    public RelayCommand RevokeSelectedDeviceCommand { get; }
    public AsyncRelayCommand ChangePasswordCommand { get; }
    public AsyncRelayCommand ApproveSelectedPoCommand { get; }
    public AsyncRelayCommand ApproveSelectedDiscountCommand { get; }
    public RelayCommand ReleaseSelectedCreditHoldCommand { get; }

    public override Task RefreshTabAsync() => RefreshAllAsync();

    public async Task RefreshAllAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var leTask = _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
            var brTask = _api.ListBranchesAsync(suppressProblemBanner: true);
            var whTask = _api.ListWarehousesAsync(suppressProblemBanner: true);
            var usrTask = _api.ListUsersAsync();
            var devTask = _api.ListDevicesAsync();
            var poTask = _api.ListPurchaseOrdersAsync();
            var soTask = _api.ListSalesOrdersAsync();
            await Task.WhenAll(leTask, brTask, whTask, usrTask, devTask, poTask, soTask);

            var errors = new List<string>();
            if (!leTask.Result.IsSuccess) errors.Add($"PT: {leTask.Result.Problem?.Detail ?? "gagal"}");
            MasterDataTabViewModel.ReplaceCollection(LegalEntities, leTask.Result.Value);
            SelectedLegalEntity = LegalEntities.FirstOrDefault(x => x.Id == SelectedLegalEntity?.Id) ?? LegalEntities.FirstOrDefault();

            if (!brTask.Result.IsSuccess) errors.Add($"Cabang: {brTask.Result.Problem?.Detail ?? "gagal"}");
            MasterDataTabViewModel.ReplaceCollection(Branches, brTask.Result.Value);
            SelectedBranch = Branches.FirstOrDefault(x => x.Id == SelectedBranch?.Id) ?? Branches.FirstOrDefault();

            if (!whTask.Result.IsSuccess) errors.Add($"Gudang: {whTask.Result.Problem?.Detail ?? "gagal"}");
            MasterDataTabViewModel.ReplaceCollection(Warehouses, whTask.Result.Value);

            if (usrTask.Result.IsSuccess && usrTask.Result.Value is not null)
            {
                Users.Clear();
                foreach (var u in usrTask.Result.Value) Users.Add(u);
            }
            else if (!usrTask.Result.IsSuccess)
            {
                errors.Add($"Users: {usrTask.Result.Problem?.Detail ?? "gagal"}");
            }

            if (devTask.Result.IsSuccess && devTask.Result.Value is not null)
            {
                Devices.Clear();
                foreach (var d in devTask.Result.Value) Devices.Add(d);
                SelectedDevice = Devices.FirstOrDefault(d => !d.IsRevoked) ?? Devices.FirstOrDefault();
            }
            else if (!devTask.Result.IsSuccess)
            {
                errors.Add($"Devices: {devTask.Result.Problem?.Detail ?? "gagal"}");
            }

            if (poTask.Result.IsSuccess && poTask.Result.Value is not null)
            {
                PendingPurchaseOrders.Clear();
                foreach (var po in poTask.Result.Value.Where(p => p.Status.Equals("PendingApproval", StringComparison.OrdinalIgnoreCase)))
                    PendingPurchaseOrders.Add(po);
                SelectedPendingPo = PendingPurchaseOrders.FirstOrDefault();
            }
            else if (!poTask.Result.IsSuccess)
            {
                errors.Add($"PO: {poTask.Result.Problem?.Detail ?? "gagal"}");
            }

            if (soTask.Result.IsSuccess && soTask.Result.Value is not null)
            {
                PendingSalesOrders.Clear();
                foreach (var so in soTask.Result.Value.Where(s =>
                    s.Status.Equals("PendingDiscountApproval", StringComparison.OrdinalIgnoreCase)
                    || s.Status.Equals("CreditHold", StringComparison.OrdinalIgnoreCase)))
                {
                    PendingSalesOrders.Add(so);
                }
                SelectedPendingSales = PendingSalesOrders.FirstOrDefault();
            }
            else if (!soTask.Result.IsSuccess)
            {
                errors.Add($"SO: {soTask.Result.Problem?.Detail ?? "gagal"}");
            }

            StatusMessage = errors.Count > 0
                ? $"Admin dimuat sebagian (error: {string.Join("; ", errors)})"
                : $"Admin dimuat: {LegalEntities.Count} PT, {Branches.Count} Cabang, {Warehouses.Count} Gudang | {Users.Count} user, {Devices.Count} device | {PendingPurchaseOrders.Count} PO & {PendingSalesOrders.Count} SO menunggu approval.";
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> CreateLegalEntityAsync()
    {
        if (string.IsNullOrWhiteSpace(NewLeCode) || string.IsNullOrWhiteSpace(NewLeName))
        {
            StatusMessage = "Kode dan Nama Perusahaan (Legal Entity) wajib diisi.";
            return false;
        }
        var res = await _api.CreateLegalEntityAsync(NewLeCode.Trim(), NewLeName.Trim(), string.IsNullOrWhiteSpace(NewLeTaxId) ? null : NewLeTaxId.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat Legal Entity: {res.Problem?.Detail}";
            return false;
        }
        NewLeCode = string.Empty;
        NewLeName = string.Empty;
        NewLeTaxId = string.Empty;
        await RefreshAllAsync();
        OrganizationChanged?.Invoke(this, EventArgs.Empty);
        StatusMessage = "Perusahaan (Legal Entity) baru berhasil dibuat.";
        return true;
    }

    public async Task<bool> CreateBranchAsync()
    {
        if (SelectedLegalEntity is null || string.IsNullOrWhiteSpace(NewBranchCode) || string.IsNullOrWhiteSpace(NewBranchName))
        {
            StatusMessage = "Pilih Perusahaan serta isi Kode dan Nama Cabang.";
            return false;
        }
        var res = await _api.CreateBranchAsync(SelectedLegalEntity.Id, NewBranchCode.Trim(), NewBranchName.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat Cabang: {res.Problem?.Detail}";
            return false;
        }
        NewBranchCode = string.Empty;
        NewBranchName = string.Empty;
        await RefreshAllAsync();
        OrganizationChanged?.Invoke(this, EventArgs.Empty);
        StatusMessage = "Cabang baru berhasil dibuat.";
        return true;
    }

    public async Task<bool> CreateWarehouseAsync()
    {
        if (SelectedBranch is null || string.IsNullOrWhiteSpace(NewWarehouseCode) || string.IsNullOrWhiteSpace(NewWarehouseName))
        {
            StatusMessage = "Pilih Cabang serta isi Kode dan Nama Gudang.";
            return false;
        }
        var res = await _api.CreateWarehouseAsync(SelectedBranch.Id, NewWarehouseCode.Trim(), NewWarehouseName.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat Gudang: {res.Problem?.Detail}";
            return false;
        }
        NewWarehouseCode = string.Empty;
        NewWarehouseName = string.Empty;
        await RefreshAllAsync();
        OrganizationChanged?.Invoke(this, EventArgs.Empty);
        StatusMessage = "Gudang baru berhasil dibuat.";
        return true;
    }

    public async Task<bool> CreateUserAsync()
    {
        if (string.IsNullOrWhiteSpace(NewUsername) || string.IsNullOrWhiteSpace(NewUserEmail) || string.IsNullOrWhiteSpace(NewUserPassword))
        {
            StatusMessage = "Username, Email, dan Password user baru wajib diisi.";
            return false;
        }

        var perms = (NewPermissionsCsv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var res = await _api.CreateScopedUserAsync(
            NewUsername.Trim(),
            NewUserEmail.Trim(),
            NewUserPassword,
            string.IsNullOrWhiteSpace(NewRoleCode) ? "OPERATOR" : NewRoleCode.Trim().ToUpperInvariant(),
            perms);

        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat user: {res.Problem?.Detail}";
            return false;
        }

        var savedUser = NewUsername.Trim();
        NewUsername = string.Empty;
        NewUserEmail = string.Empty;
        NewUserPassword = string.Empty;
        await RefreshAllAsync();
        StatusMessage = $"User '{savedUser}' berhasil dibuat.";
        return true;
    }

    public void RequestRevokeSelectedDevice()
    {
        if (!CanRevokeDevices || SelectedDevice is null || SelectedDevice.IsRevoked) return;
        var targetId = SelectedDevice.Id;
        var targetName = SelectedDevice.DeviceName;
        _reasonModal.Open($"Cabut Akses Device '{targetName}' (iam:device:revoke)", async reason =>
        {
            var res = await _api.RevokeDeviceAsync(targetId, reason);
            if (!res.IsSuccess)
            {
                StatusMessage = $"Gagal cabut device: {res.Problem?.Detail}";
                return;
            }
            await RefreshAllAsync();
            StatusMessage = $"Device '{targetName}' berhasil dicabut (revoked).";
        });
    }

    public async Task<bool> ChangePasswordAsync()
    {
        if (string.IsNullOrWhiteSpace(CurrentPassword) || string.IsNullOrWhiteSpace(NewPassword))
        {
            StatusMessage = "Password saat ini dan password baru wajib diisi.";
            return false;
        }
        if (NewPassword != ConfirmNewPassword)
        {
            StatusMessage = "Konfirmasi password baru tidak cocok.";
            return false;
        }

        var res = await _api.ChangePasswordAsync(CurrentPassword, NewPassword);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal ganti password: {res.Problem?.Detail}";
            return false;
        }

        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        ConfirmNewPassword = string.Empty;
        StatusMessage = "Password berhasil diubah (seluruh refresh token lama otomatis dicabut).";
        return true;
    }

    public async Task<bool> ApproveSelectedPoAsync()
    {
        if (!CanApprovePo || SelectedPendingPo is null) return false;
        var docNo = SelectedPendingPo.DocNumber;
        var res = await _api.ApprovePurchaseOrderAsync(SelectedPendingPo.Id);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Approve PO ditolak ({res.Problem?.StatusCode}): {res.Problem?.Detail}";
            return false;
        }
        await RefreshAllAsync();
        StatusMessage = $"PO {docNo} berhasil disetujui (SoD verified).";
        return true;
    }

    public async Task<bool> ApproveSelectedDiscountAsync()
    {
        if (!CanApproveDiscount || SelectedPendingSales is null) return false;
        var docNo = SelectedPendingSales.DocNumber;
        var res = await _api.ApproveSalesDiscountAsync(SelectedPendingSales.Id);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Approve Diskon SO ditolak ({res.Problem?.StatusCode}): {res.Problem?.Detail}";
            return false;
        }
        await RefreshAllAsync();
        StatusMessage = $"Diskon SO {docNo} berhasil disetujui (SoD verified).";
        return true;
    }

    public void RequestReleaseSelectedCreditHold()
    {
        if (!CanOverrideCredit || SelectedPendingSales is null) return;
        var targetId = SelectedPendingSales.Id;
        var docNo = SelectedPendingSales.DocNumber;
        _reasonModal.Open($"Release Credit Hold SO {docNo} (sales:credit:override)", async reason =>
        {
            var res = await _api.ReleaseCreditHoldAsync(targetId, reason);
            if (!res.IsSuccess)
            {
                StatusMessage = $"Release Credit Hold ditolak: {res.Problem?.Detail}";
                return;
            }
            await RefreshAllAsync();
            StatusMessage = $"Credit Hold SO {docNo} berhasil dilepas.";
        });
    }
}
