using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

/// <summary>
/// Wave HR-2 Desktop WPF ViewModel for HRMS &amp; Multi-Territory Payroll (Alt+H — Phase 1: 4 Sub-Tabs).
/// 100% API-client-only and Zero-GUID (all foreign keys bound via Lookup ComboBoxes).
/// </summary>
public sealed class HrmsTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly string _companyName;
    private Guid? _activeLegalEntityId;
    private Guid? _activeBranchId;

    private string _statusMessage = "Siap — tekan F5 untuk memuat data HRMS.";
    private string _newTerritoryCode = "ID-DKI";
    private string _newTerritoryName = "DKI Jakarta";
    private decimal _newTerritoryUmp = 5_396_761m;

    private string _newDeptCode = "OPS";
    private string _newDeptName = "Operations";
    private string _newPosCode = "STF-OPS";
    private string _newPosTitle = "Operations Staff";
    private decimal _newPosMinSalary = 5_500_000m;
    private decimal _newPosMaxSalary = 12_000_000m;

    private string _newEmpCode = "EMP-001";
    private string _newEmpName = string.Empty;
    private string _newEmpEmail = string.Empty;
    private decimal _newEmpSalary = 8_000_000m;

    private string _newBenefitCode = "HEALTH-PLUS";
    private string _newBenefitName = "Asuransi Kesehatan Rawat Inap";
    private decimal _newBenefitEmployer = 350_000m;
    private decimal _newBenefitEmployee = 100_000m;

    private string _newPolicyCode = "POL-ID-2026";
    private string _newPolicyName = "Indonesia Statutory BPJS + PPh 21 TER";
    private string _payrollPeriodCode = DateTime.UtcNow.ToString("yyyy-MM");
    private string _payslipPreviewText = string.Empty;

    private HrTerritoryDto? _selectedTerritory;
    private HrDepartmentDto? _selectedDepartment;
    private HrJobPositionDto? _selectedPosition;
    private HrEmployeeDto? _selectedEmployee;
    private HrBenefitPlanDto? _selectedBenefitPlan;
    private HrPayrollPolicyDto? _selectedPayrollPolicy;
    private HrPayrollRunDto? _selectedPayrollRun;
    private HrPayrollItemDto? _selectedPayrollItem;
    private HrLifecycleCaseDto? _selectedLifecycleCase;
    private string _newReqCode = "REQ-2026-01";
    private string _newReqTitle = "Logistics Specialist";
    private string _newCourseCode = "K3-2026";
    private string _newCourseTitle = "Pelatihan K3 & SOP Gudang";
    private string _newIdpSummary = "Leadership & Cloud Architecture Track";
    private string _newPulseComment = "Tim solid dan beban kerja seimbang";

    public HrmsTabViewModel(
        NerpDesktopApiClient api,
        string companyName,
        bool canRunPayroll,
        bool canApprovePayroll)
        : base("hrms", "HRMS & Payroll")
    {
        _api = api;
        _companyName = string.IsNullOrWhiteSpace(companyName) ? "NERP Enterprise V3" : companyName;
        CanRunPayroll = canRunPayroll;
        CanApprovePayroll = canApprovePayroll;

        RefreshCommand = new AsyncRelayCommand(RefreshTabAsync);
        CreateTerritoryCommand = new AsyncRelayCommand(CreateTerritoryAsync);
        CreateDepartmentCommand = new AsyncRelayCommand(CreateDepartmentAsync);
        CreatePositionCommand = new AsyncRelayCommand(CreatePositionAsync);
        CreateEmployeeCommand = new AsyncRelayCommand(CreateEmployeeAsync);
        CheckInCommand = new AsyncRelayCommand(CheckInSelectedEmployeeAsync);
        CheckOutCommand = new AsyncRelayCommand(CheckOutSelectedEmployeeAsync);
        CreateBenefitPlanCommand = new AsyncRelayCommand(CreateBenefitPlanAsync);
        EnrollBenefitCommand = new AsyncRelayCommand(EnrollSelectedEmployeeBenefitAsync);
        CreatePayrollPolicyCommand = new AsyncRelayCommand(CreatePayrollPolicyAsync);
        CalculatePayrollCommand = new AsyncRelayCommand(CalculatePayrollRunAsync);
        ApproveAndPostPayrollCommand = new AsyncRelayCommand(ApproveAndPostSelectedRunAsync);
        PreviewPayslipCommand = new RelayCommand(GeneratePayslipPreview);
        CreateRequisitionCommand = new AsyncRelayCommand(CreateRequisitionAsync);
        StartOffboardingCommand = new AsyncRelayCommand(StartOffboardingAsync);
        CompleteLifecycleCaseCommand = new AsyncRelayCommand(CompleteSelectedLifecycleCaseAsync);
        CreateCourseCommand = new AsyncRelayCommand(CreateCourseAsync);
        SaveTalentProfileCommand = new AsyncRelayCommand(SaveTalentProfileAsync);
        SubmitAnonymousPulseCommand = new AsyncRelayCommand(SubmitAnonymousPulseAsync);
        GenerateAnalyticsSnapshotCommand = new AsyncRelayCommand(GenerateAnalyticsSnapshotAsync);
    }

    public bool CanRunPayroll { get; }
    public bool CanApprovePayroll { get; }

    public ObservableCollection<HrTerritoryDto> Territories { get; } = [];
    public ObservableCollection<HrDepartmentDto> Departments { get; } = [];
    public ObservableCollection<HrJobPositionDto> Positions { get; } = [];
    public ObservableCollection<HrEmployeeDto> Employees { get; } = [];
    public ObservableCollection<HrLeaveRequestDto> LeaveRequests { get; } = [];
    public ObservableCollection<HrBenefitPlanDto> BenefitPlans { get; } = [];
    public ObservableCollection<HrPayrollPolicyDto> PayrollPolicies { get; } = [];
    public ObservableCollection<HrPayrollRunDto> PayrollRuns { get; } = [];
    public ObservableCollection<HrPayrollItemDto> PayrollItems { get; } = [];
    public ObservableCollection<HrJobRequisitionDto> JobRequisitions { get; } = [];
    public ObservableCollection<HrLifecycleCaseDto> LifecycleCases { get; } = [];
    public ObservableCollection<HrTrainingCourseDto> TrainingCourses { get; } = [];
    public ObservableCollection<HrTalentProfileDto> TalentProfiles { get; } = [];
    public ObservableCollection<HrKeyPositionPlanDto> SuccessionPlans { get; } = [];
    public ObservableCollection<HrAnalyticsSnapshotDto> AnalyticsSnapshots { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CreateTerritoryCommand { get; }
    public AsyncRelayCommand CreateDepartmentCommand { get; }
    public AsyncRelayCommand CreatePositionCommand { get; }
    public AsyncRelayCommand CreateEmployeeCommand { get; }
    public AsyncRelayCommand CheckInCommand { get; }
    public AsyncRelayCommand CheckOutCommand { get; }
    public AsyncRelayCommand CreateBenefitPlanCommand { get; }
    public AsyncRelayCommand EnrollBenefitCommand { get; }
    public AsyncRelayCommand CreatePayrollPolicyCommand { get; }
    public AsyncRelayCommand CalculatePayrollCommand { get; }
    public AsyncRelayCommand ApproveAndPostPayrollCommand { get; }
    public RelayCommand PreviewPayslipCommand { get; }
    public AsyncRelayCommand CreateRequisitionCommand { get; }
    public AsyncRelayCommand StartOffboardingCommand { get; }
    public AsyncRelayCommand CompleteLifecycleCaseCommand { get; }
    public AsyncRelayCommand CreateCourseCommand { get; }
    public AsyncRelayCommand SaveTalentProfileCommand { get; }
    public AsyncRelayCommand SubmitAnonymousPulseCommand { get; }
    public AsyncRelayCommand GenerateAnalyticsSnapshotCommand { get; }

    public string NewReqCode { get => _newReqCode; set => SetProperty(ref _newReqCode, value); }
    public string NewReqTitle { get => _newReqTitle; set => SetProperty(ref _newReqTitle, value); }
    public string NewCourseCode { get => _newCourseCode; set => SetProperty(ref _newCourseCode, value); }
    public string NewCourseTitle { get => _newCourseTitle; set => SetProperty(ref _newCourseTitle, value); }
    public string NewIdpSummary { get => _newIdpSummary; set => SetProperty(ref _newIdpSummary, value); }
    public string NewPulseComment { get => _newPulseComment; set => SetProperty(ref _newPulseComment, value); }
    public HrLifecycleCaseDto? SelectedLifecycleCase { get => _selectedLifecycleCase; set => SetProperty(ref _selectedLifecycleCase, value); }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string NewTerritoryCode { get => _newTerritoryCode; set => SetProperty(ref _newTerritoryCode, value); }
    public string NewTerritoryName { get => _newTerritoryName; set => SetProperty(ref _newTerritoryName, value); }
    public decimal NewTerritoryUmp { get => _newTerritoryUmp; set => SetProperty(ref _newTerritoryUmp, value); }
    public string NewDeptCode { get => _newDeptCode; set => SetProperty(ref _newDeptCode, value); }
    public string NewDeptName { get => _newDeptName; set => SetProperty(ref _newDeptName, value); }
    public string NewPosCode { get => _newPosCode; set => SetProperty(ref _newPosCode, value); }
    public string NewPosTitle { get => _newPosTitle; set => SetProperty(ref _newPosTitle, value); }
    public decimal NewPosMinSalary { get => _newPosMinSalary; set => SetProperty(ref _newPosMinSalary, value); }
    public decimal NewPosMaxSalary { get => _newPosMaxSalary; set => SetProperty(ref _newPosMaxSalary, value); }
    public string NewEmpCode { get => _newEmpCode; set => SetProperty(ref _newEmpCode, value); }
    public string NewEmpName { get => _newEmpName; set => SetProperty(ref _newEmpName, value); }
    public string NewEmpEmail { get => _newEmpEmail; set => SetProperty(ref _newEmpEmail, value); }
    public decimal NewEmpSalary { get => _newEmpSalary; set => SetProperty(ref _newEmpSalary, value); }
    public string NewBenefitCode { get => _newBenefitCode; set => SetProperty(ref _newBenefitCode, value); }
    public string NewBenefitName { get => _newBenefitName; set => SetProperty(ref _newBenefitName, value); }
    public decimal NewBenefitEmployer { get => _newBenefitEmployer; set => SetProperty(ref _newBenefitEmployer, value); }
    public decimal NewBenefitEmployee { get => _newBenefitEmployee; set => SetProperty(ref _newBenefitEmployee, value); }
    public string NewPolicyCode { get => _newPolicyCode; set => SetProperty(ref _newPolicyCode, value); }
    public string NewPolicyName { get => _newPolicyName; set => SetProperty(ref _newPolicyName, value); }
    public string PayrollPeriodCode { get => _payrollPeriodCode; set => SetProperty(ref _payrollPeriodCode, value); }
    public string PayslipPreviewText { get => _payslipPreviewText; private set => SetProperty(ref _payslipPreviewText, value); }

    public HrTerritoryDto? SelectedTerritory { get => _selectedTerritory; set => SetProperty(ref _selectedTerritory, value); }
    public HrDepartmentDto? SelectedDepartment { get => _selectedDepartment; set => SetProperty(ref _selectedDepartment, value); }
    public HrJobPositionDto? SelectedPosition { get => _selectedPosition; set => SetProperty(ref _selectedPosition, value); }
    public HrEmployeeDto? SelectedEmployee { get => _selectedEmployee; set => SetProperty(ref _selectedEmployee, value); }
    public HrBenefitPlanDto? SelectedBenefitPlan { get => _selectedBenefitPlan; set => SetProperty(ref _selectedBenefitPlan, value); }
    public HrPayrollPolicyDto? SelectedPayrollPolicy { get => _selectedPayrollPolicy; set => SetProperty(ref _selectedPayrollPolicy, value); }
    public HrPayrollItemDto? SelectedPayrollItem { get => _selectedPayrollItem; set => SetProperty(ref _selectedPayrollItem, value); }

    public HrPayrollRunDto? SelectedPayrollRun
    {
        get => _selectedPayrollRun;
        set
        {
            if (SetProperty(ref _selectedPayrollRun, value) && value is not null)
                _ = LoadPayrollRunItemsAsync(value.Id);
        }
    }

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        _activeLegalEntityId = legalEntityId;
        _activeBranchId = branchId;
    }

    public override async Task RefreshTabAsync()
    {
        var tRes = await _api.ListHrTerritoriesAsync();
        if (tRes.IsSuccess && tRes.Value is not null)
        {
            Territories.Clear();
            foreach (var item in tRes.Value) Territories.Add(item);
            SelectedTerritory ??= Territories.FirstOrDefault();
        }

        var dRes = await _api.ListHrDepartmentsAsync();
        if (dRes.IsSuccess && dRes.Value is not null)
        {
            Departments.Clear();
            foreach (var item in dRes.Value) Departments.Add(item);
            SelectedDepartment ??= Departments.FirstOrDefault();
        }

        var pRes = await _api.ListHrPositionsAsync();
        if (pRes.IsSuccess && pRes.Value is not null)
        {
            Positions.Clear();
            foreach (var item in pRes.Value) Positions.Add(item);
            SelectedPosition ??= Positions.FirstOrDefault();
        }

        var eRes = await _api.ListHrEmployeesAsync();
        if (eRes.IsSuccess && eRes.Value is not null)
        {
            Employees.Clear();
            foreach (var item in eRes.Value) Employees.Add(item);
            SelectedEmployee ??= Employees.FirstOrDefault();
        }

        var lRes = await _api.ListHrLeaveRequestsAsync();
        if (lRes.IsSuccess && lRes.Value is not null)
        {
            LeaveRequests.Clear();
            foreach (var item in lRes.Value) LeaveRequests.Add(item);
        }

        var bRes = await _api.ListHrBenefitPlansAsync();
        if (bRes.IsSuccess && bRes.Value is not null)
        {
            BenefitPlans.Clear();
            foreach (var item in bRes.Value) BenefitPlans.Add(item);
            SelectedBenefitPlan ??= BenefitPlans.FirstOrDefault();
        }

        var polRes = await _api.ListHrPayrollPoliciesAsync();
        if (polRes.IsSuccess && polRes.Value is not null)
        {
            PayrollPolicies.Clear();
            foreach (var item in polRes.Value) PayrollPolicies.Add(item);
            SelectedPayrollPolicy ??= PayrollPolicies.FirstOrDefault();
        }

        var runRes = await _api.ListHrPayrollRunsAsync();
        if (runRes.IsSuccess && runRes.Value is not null)
        {
            PayrollRuns.Clear();
            foreach (var item in runRes.Value) PayrollRuns.Add(item);
            SelectedPayrollRun ??= PayrollRuns.FirstOrDefault();
        }

        var reqRes = await _api.ListHrRequisitionsAsync();
        if (reqRes.IsSuccess && reqRes.Value is not null)
        {
            JobRequisitions.Clear();
            foreach (var item in reqRes.Value) JobRequisitions.Add(item);
        }

        var lcRes = await _api.ListHrLifecycleCasesAsync();
        if (lcRes.IsSuccess && lcRes.Value is not null)
        {
            LifecycleCases.Clear();
            foreach (var item in lcRes.Value) LifecycleCases.Add(item);
            SelectedLifecycleCase ??= LifecycleCases.FirstOrDefault();
        }

        var crsRes = await _api.ListHrCoursesAsync();
        if (crsRes.IsSuccess && crsRes.Value is not null)
        {
            TrainingCourses.Clear();
            foreach (var item in crsRes.Value) TrainingCourses.Add(item);
        }

        var tpRes = await _api.ListHrTalentProfilesAsync();
        if (tpRes.IsSuccess && tpRes.Value is not null)
        {
            TalentProfiles.Clear();
            foreach (var item in tpRes.Value) TalentProfiles.Add(item);
        }

        var spRes = await _api.ListHrSuccessionPlansAsync();
        if (spRes.IsSuccess && spRes.Value is not null)
        {
            SuccessionPlans.Clear();
            foreach (var item in spRes.Value) SuccessionPlans.Add(item);
        }

        var snRes = await _api.ListHrAnalyticsSnapshotsAsync();
        if (snRes.IsSuccess && snRes.Value is not null)
        {
            AnalyticsSnapshots.Clear();
            foreach (var item in snRes.Value) AnalyticsSnapshots.Add(item);
        }

        StatusMessage = $"HRMS dimuat: {Territories.Count} wilayah, {Employees.Count} karyawan, {PayrollRuns.Count} payroll run, {TalentProfiles.Count} profil talenta, {AnalyticsSnapshots.Count} snapshot analitik.";
    }

    public async Task CreateTerritoryAsync()
    {
        var res = await _api.CreateHrTerritoryAsync(NewTerritoryCode, NewTerritoryName, "ID", NewTerritoryName, "IDR", NewTerritoryUmp);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat wilayah."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Wilayah '{NewTerritoryCode}' berhasil dibuat.";
    }

    public async Task CreateDepartmentAsync()
    {
        var res = await _api.CreateHrDepartmentAsync(NewDeptCode, NewDeptName, $"CC-{NewDeptCode}", _activeLegalEntityId);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat departemen."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Departemen '{NewDeptCode}' berhasil dibuat.";
    }

    public async Task CreatePositionAsync()
    {
        if (SelectedDepartment is null) { StatusMessage = "Pilih Departemen terlebih dahulu."; return; }
        var res = await _api.CreateHrPositionAsync(SelectedDepartment.Id, NewPosCode, NewPosTitle, "G2", NewPosMinSalary, NewPosMaxSalary, false);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat jabatan."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Jabatan '{NewPosCode}' berhasil dibuat.";
    }

    public async Task CreateEmployeeAsync()
    {
        if (SelectedTerritory is null || SelectedDepartment is null || SelectedPosition is null)
        {
            StatusMessage = "Pilih Wilayah, Departemen, dan Jabatan terlebih dahulu.";
            return;
        }
        var res = await _api.CreateHrEmployeeAsync(
            _activeLegalEntityId, _activeBranchId, SelectedTerritory.Id, SelectedDepartment.Id, SelectedPosition.Id,
            NewEmpCode, NewEmpName, NewEmpEmail, NewEmpSalary);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal menambahkan karyawan."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Karyawan '{NewEmpCode}' berhasil disimpan.";
    }

    public async Task CheckInSelectedEmployeeAsync()
    {
        if (SelectedEmployee is null) { StatusMessage = "Pilih karyawan terlebih dahulu."; return; }
        var res = await _api.HrCheckInAsync(SelectedEmployee.Id, DateOnly.FromDateTime(DateTime.UtcNow));
        StatusMessage = res.IsSuccess ? $"Check-In berhasil untuk {SelectedEmployee.DisplayLabel}." : (res.Problem?.Detail ?? "Gagal Check-In.");
    }

    public async Task CheckOutSelectedEmployeeAsync()
    {
        if (SelectedEmployee is null) { StatusMessage = "Pilih karyawan terlebih dahulu."; return; }
        var res = await _api.HrCheckOutAsync(SelectedEmployee.Id, DateOnly.FromDateTime(DateTime.UtcNow));
        StatusMessage = res.IsSuccess ? $"Check-Out berhasil untuk {SelectedEmployee.DisplayLabel}." : (res.Problem?.Detail ?? "Gagal Check-Out.");
    }

    public async Task CreateBenefitPlanAsync()
    {
        var res = await _api.CreateHrBenefitPlanAsync(NewBenefitCode, NewBenefitName, 1, NewBenefitEmployer, NewBenefitEmployee, true);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat paket benefit."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Paket benefit '{NewBenefitCode}' berhasil dibuat.";
    }

    public async Task EnrollSelectedEmployeeBenefitAsync()
    {
        if (SelectedEmployee is null || SelectedBenefitPlan is null)
        {
            StatusMessage = "Pilih Karyawan dan Paket Benefit terlebih dahulu.";
            return;
        }
        var res = await _api.EnrollHrBenefitAsync(SelectedEmployee.Id, SelectedBenefitPlan.Id, 0);
        StatusMessage = res.IsSuccess ? $"Karyawan {SelectedEmployee.EmployeeCode} terdaftar pada {SelectedBenefitPlan.Code}." : (res.Problem?.Detail ?? "Gagal mendaftarkan benefit.");
    }

    public async Task CreatePayrollPolicyAsync()
    {
        if (SelectedTerritory is null) { StatusMessage = "Pilih Wilayah terlebih dahulu."; return; }
        var res = await _api.CreateHrPayrollPolicyAsync(SelectedTerritory.Id, NewPolicyCode, NewPolicyName);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat kebijakan payroll."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Kebijakan payroll '{NewPolicyCode}' berhasil dibuat.";
    }

    public async Task CalculatePayrollRunAsync()
    {
        if (_activeLegalEntityId is null || SelectedTerritory is null || SelectedPayrollPolicy is null)
        {
            StatusMessage = "Pilih Perusahaan (sidebar), Wilayah, dan Kebijakan Payroll terlebih dahulu.";
            return;
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var start = new DateOnly(today.Year, today.Month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var res = await _api.CalculateHrPayrollRunAsync(_activeLegalEntityId.Value, SelectedTerritory.Id, SelectedPayrollPolicy.Id, PayrollPeriodCode, start, end);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal menghitung payroll."; return; }

        PayrollItems.Clear();
        foreach (var item in res.Value.Items) PayrollItems.Add(item);
        SelectedPayrollItem = PayrollItems.FirstOrDefault();
        await RefreshTabAsync();
        StatusMessage = $"Payroll '{PayrollPeriodCode}' terhitung ({res.Value.Run.EmployeeCount} karyawan, Total Net: {res.Value.Run.CurrencyCode} {res.Value.Run.TotalNetPay:N0}).";
    }

    public async Task ApproveAndPostSelectedRunAsync()
    {
        if (SelectedPayrollRun is null) { StatusMessage = "Pilih Payroll Run terlebih dahulu."; return; }
        var res = await _api.ApproveAndPostHrPayrollRunAsync(SelectedPayrollRun.Id);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal approve & post jurnal GL payroll."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Payroll '{SelectedPayrollRun.PeriodCode}' APPROVED & AUTO-POSTED ke Finance GL!";
    }

    private async Task LoadPayrollRunItemsAsync(Guid runId)
    {
        var res = await _api.GetHrPayrollRunDetailAsync(runId);
        if (!res.IsSuccess) return;
        PayrollItems.Clear();
        foreach (var item in res.Value.Items) PayrollItems.Add(item);
        SelectedPayrollItem = PayrollItems.FirstOrDefault();
    }

    public void GeneratePayslipPreview()
    {
        if (SelectedPayrollRun is null || SelectedPayrollItem is null)
        {
            StatusMessage = "Pilih Payroll Run dan baris karyawan untuk mencetak Slip Gaji A4.";
            return;
        }
        var doc = A4DocumentBuilder.BuildPayslipA4(
            _companyName,
            SelectedPayrollRun.PeriodCode,
            SelectedPayrollItem.EmployeeCode,
            SelectedPayrollItem.EmployeeName,
            SelectedPayrollItem.PtkpStatus,
            SelectedPayrollRun.CurrencyCode,
            SelectedPayrollItem.BaseSalary,
            SelectedPayrollItem.OvertimePay,
            SelectedPayrollItem.GrossPay,
            SelectedPayrollItem.BpjsKesEmployee + SelectedPayrollItem.BpjsTkEmployee,
            SelectedPayrollItem.BenefitEmployee,
            SelectedPayrollItem.Pph21Tax,
            SelectedPayrollItem.Pph21TerCategory,
            SelectedPayrollItem.Pph21TerRatePercent,
            SelectedPayrollItem.NetTakeHomePay);
        PayslipPreviewText = A4DocumentBuilder.RenderPlainPreview(doc);
        StatusMessage = $"Preview Slip Gaji A4 dibuat untuk {SelectedPayrollItem.EmployeeCode} — {SelectedPayrollItem.EmployeeName}.";
    }

    public async Task CreateRequisitionAsync()
    {
        if (SelectedDepartment is null || SelectedTerritory is null || SelectedPosition is null)
        {
            StatusMessage = "Pilih Wilayah, Departemen, dan Jabatan terlebih dahulu.";
            return;
        }
        var res = await _api.CreateHrRequisitionAsync(SelectedDepartment.Id, SelectedTerritory.Id, SelectedPosition.Id, DateTime.UtcNow.Year, NewReqCode, NewReqTitle, 1);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuka lowongan."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Lowongan '{NewReqCode}' berhasil dibuka.";
    }

    public async Task StartOffboardingAsync()
    {
        if (SelectedEmployee is null) { StatusMessage = "Pilih karyawan terlebih dahulu."; return; }
        var res = await _api.CreateHrLifecycleCaseAsync(SelectedEmployee.Id, 2, DateOnly.FromDateTime(DateTime.UtcNow), "Offboarding via Desktop WPF");
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat case offboarding."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Case offboarding (PP 35/2021) dibuat untuk {SelectedEmployee.EmployeeCode}.";
    }

    public async Task CompleteSelectedLifecycleCaseAsync()
    {
        if (SelectedLifecycleCase is null) { StatusMessage = "Pilih lifecycle case terlebih dahulu."; return; }
        var res = await _api.CompleteHrLifecycleCaseAsync(SelectedLifecycleCase.Id);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal menyelesaikan lifecycle case."; return; }
        await RefreshTabAsync();
        StatusMessage = "Lifecycle case selesai (akses IAM otomatis dicabut jika offboarding).";
    }

    public async Task CreateCourseAsync()
    {
        var res = await _api.CreateHrCourseAsync(NewCourseCode, NewCourseTitle, "COMPLIANCE", true, 4m);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat kursus LMS."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Kursus LMS '{NewCourseCode}' berhasil ditambahkan.";
    }

    public async Task SaveTalentProfileAsync()
    {
        if (SelectedEmployee is null) { StatusMessage = "Pilih karyawan terlebih dahulu."; return; }
        var res = await _api.UpsertHrTalentProfileAsync(SelectedEmployee.Id, 3, 3, 1, NewIdpSummary);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan profil talenta 9-Box."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Profil 9-Box Star (HiPo) tersimpan untuk {SelectedEmployee.EmployeeCode}.";
    }

    public async Task SubmitAnonymousPulseAsync()
    {
        var deptCode = SelectedDepartment?.Code ?? "OPS";
        var terrCode = SelectedTerritory?.Code ?? "ID-DKI";
        var res = await _api.SubmitHrAnonymousPulseAsync(PayrollPeriodCode, deptCode, terrCode, 5, 4, NewPulseComment);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal mengirim survei pulse anonim."; return; }
        StatusMessage = $"Survei pulse anonim periode '{PayrollPeriodCode}' terkirim (100% tanpa EmployeeId/UserId).";
    }

    public async Task GenerateAnalyticsSnapshotAsync()
    {
        var now = DateTime.UtcNow;
        var res = await _api.GenerateHrAnalyticsSnapshotAsync(PayrollPeriodCode, SelectedTerritory?.Id, now.Year, now.Month);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal membuat snapshot analitik HR."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Governed HR Analytics Snapshot '{PayrollPeriodCode}' (SHA-256) berhasil dibuat.";
    }
}
