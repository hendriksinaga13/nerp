using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class WmsTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private Guid _warehouseId;
    private LookupItemDto? _selectedWarehouse;
    private LookupItemDto? _selectedProduct;
    private WmsBinDto? _selectedBin;
    private WmsPutawayTaskDto? _selectedPutawayTask;
    private WmsPickTaskDto? _selectedPickTask;

    // Bin creation
    private string _newZoneCode = "ZONE-A";
    private string _newBinCode = "A-01-01";
    private string _selectedBinType = "Storage";

    // Putaway & Pick & Cycle Count
    private string _putawayLotNo = "LOT-2026-01";
    private decimal _putawayQty = 10m;
    private string _scanBinCode = string.Empty;
    private string _pickSourceDocId = "DO-2026-001";
    private decimal _pickRequestedQty = 5m;
    private decimal _cycleCountedQty = 10m;
    private string _statusMessage = "WMS Bin Putaway, FEFO Picking & Cycle Count siap digunakan.";

    public WmsTabViewModel(NerpDesktopApiClient api) : base("wms", "WMS & Picking")
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        CreateBinCommand = new AsyncRelayCommand(() => CreateBinAsync());
        CreatePutawayCommand = new AsyncRelayCommand(() => CreatePutawayAsync());
        ConfirmSelectedPutawayCommand = new AsyncRelayCommand(() => ConfirmSelectedPutawayAsync(), () => SelectedPutawayTask is not null);
        CreatePickCommand = new AsyncRelayCommand(() => CreatePickAsync());
        ConfirmSelectedPickCommand = new AsyncRelayCommand(() => ConfirmSelectedPickAsync(), () => SelectedPickTask is not null);
        RecordCycleCountCommand = new AsyncRelayCommand(() => RecordCycleCountAsync());
    }

    public ObservableCollection<LookupItemDto> WarehouseLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];
    public ObservableCollection<WmsBinDto> Bins { get; } = [];
    public ObservableCollection<WmsPutawayTaskDto> PutawayTasks { get; } = [];
    public ObservableCollection<WmsPickTaskDto> PickTasks { get; } = [];
    public ObservableCollection<WmsBinStockDto> BinStocks { get; } = [];
    public IReadOnlyList<string> BinTypes { get; } = ["Receiving", "Storage", "Picking", "Packing", "Quarantine"];

    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }

    public LookupItemDto? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set
        {
            if (SetProperty(ref _selectedWarehouse, value) && value is not null)
                WarehouseId = value.Id;
        }
    }

    public LookupItemDto? SelectedProduct { get => _selectedProduct; set => SetProperty(ref _selectedProduct, value); }
    public WmsBinDto? SelectedBin { get => _selectedBin; set => SetProperty(ref _selectedBin, value); }

    public WmsPutawayTaskDto? SelectedPutawayTask
    {
        get => _selectedPutawayTask;
        set
        {
            if (SetProperty(ref _selectedPutawayTask, value))
            {
                if (value is not null && string.IsNullOrWhiteSpace(ScanBinCode))
                    ScanBinCode = value.TargetBinCode;
                ConfirmSelectedPutawayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public WmsPickTaskDto? SelectedPickTask
    {
        get => _selectedPickTask;
        set
        {
            if (SetProperty(ref _selectedPickTask, value))
                ConfirmSelectedPickCommand.RaiseCanExecuteChanged();
        }
    }

    public string NewZoneCode { get => _newZoneCode; set => SetProperty(ref _newZoneCode, value); }
    public string NewBinCode { get => _newBinCode; set => SetProperty(ref _newBinCode, value); }
    public string SelectedBinType { get => _selectedBinType; set => SetProperty(ref _selectedBinType, value); }
    public string PutawayLotNo { get => _putawayLotNo; set => SetProperty(ref _putawayLotNo, value); }
    public decimal PutawayQty { get => _putawayQty; set => SetProperty(ref _putawayQty, value); }
    public string ScanBinCode { get => _scanBinCode; set => SetProperty(ref _scanBinCode, value); }
    public string PickSourceDocId { get => _pickSourceDocId; set => SetProperty(ref _pickSourceDocId, value); }
    public decimal PickRequestedQty { get => _pickRequestedQty; set => SetProperty(ref _pickRequestedQty, value); }
    public decimal CycleCountedQty { get => _cycleCountedQty; set => SetProperty(ref _cycleCountedQty, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CreateBinCommand { get; }
    public AsyncRelayCommand CreatePutawayCommand { get; }
    public AsyncRelayCommand ConfirmSelectedPutawayCommand { get; }
    public AsyncRelayCommand CreatePickCommand { get; }
    public AsyncRelayCommand ConfirmSelectedPickCommand { get; }
    public AsyncRelayCommand RecordCycleCountCommand { get; }

    public override void OnBarcodeScanned(string barcode) => ScanBinCode = barcode;

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        if (warehouseId.HasValue && warehouseId.Value != Guid.Empty && WarehouseId == Guid.Empty)
        {
            WarehouseId = warehouseId.Value;
            SelectedWarehouse = WarehouseLookups.FirstOrDefault(w => w.Id == warehouseId.Value);
        }
    }

    public override Task RefreshTabAsync() => RefreshAsync();

    public async Task RefreshAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var whTask = _api.ListWarehousesAsync(suppressProblemBanner: true);
            var prodTask = _api.ListProductLookupsAsync();
            await Task.WhenAll(whTask, prodTask);

            if (whTask.Result.IsSuccess && whTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(WarehouseLookups, whTask.Result.Value);
                if (WarehouseId != Guid.Empty) _selectedWarehouse = WarehouseLookups.FirstOrDefault(w => w.Id == WarehouseId);
                else if (WarehouseLookups.Count > 0) SelectedWarehouse = WarehouseLookups[0];
                OnPropertyChanged(nameof(SelectedWarehouse));
            }
            if (prodTask.Result.IsSuccess && prodTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(ProductLookups, prodTask.Result.Value);
                SelectedProduct = ProductLookups.FirstOrDefault(p => p.Id == SelectedProduct?.Id) ?? ProductLookups.FirstOrDefault();
            }

            var filterWh = WarehouseId == Guid.Empty ? (Guid?)null : WarehouseId;
            var binTask = _api.ListWmsBinsAsync(filterWh);
            var putTask = _api.ListWmsPutawayTasksAsync(filterWh);
            var pickTask = _api.ListWmsPickTasksAsync(filterWh);
            await Task.WhenAll(binTask, putTask, pickTask);

            var errors = new List<string>();
            if (binTask.Result.IsSuccess && binTask.Result.Value is not null)
            {
                Bins.Clear();
                foreach (var b in binTask.Result.Value) Bins.Add(b);
                SelectedBin = Bins.FirstOrDefault(b => b.Id == SelectedBin?.Id) ?? Bins.FirstOrDefault();
            }
            else if (!binTask.Result.IsSuccess) errors.Add($"Bin: {binTask.Result.Problem?.Detail ?? "gagal"}");

            if (putTask.Result.IsSuccess && putTask.Result.Value is not null)
            {
                PutawayTasks.Clear();
                foreach (var t in putTask.Result.Value) PutawayTasks.Add(t);
                SelectedPutawayTask = PutawayTasks.FirstOrDefault(t => t.Status == "Open") ?? PutawayTasks.FirstOrDefault();
            }
            else if (!putTask.Result.IsSuccess) errors.Add($"Putaway: {putTask.Result.Problem?.Detail ?? "gagal"}");

            if (pickTask.Result.IsSuccess && pickTask.Result.Value is not null)
            {
                PickTasks.Clear();
                foreach (var p in pickTask.Result.Value) PickTasks.Add(p);
                SelectedPickTask = PickTasks.FirstOrDefault(p => p.Status == "Open") ?? PickTasks.FirstOrDefault();
            }
            else if (!pickTask.Result.IsSuccess) errors.Add($"Pick: {pickTask.Result.Problem?.Detail ?? "gagal"}");

            if (WarehouseId != Guid.Empty && SelectedProduct is not null)
            {
                var stockRes = await _api.ListWmsBinStocksAsync(WarehouseId, SelectedProduct.Id);
                if (stockRes.IsSuccess && stockRes.Value is not null)
                {
                    BinStocks.Clear();
                    foreach (var s in stockRes.Value) BinStocks.Add(s);
                }
                else if (!stockRes.IsSuccess) errors.Add($"Saldo Bin: {stockRes.Problem?.Detail ?? "gagal"}");
            }

            StatusMessage = errors.Count > 0
                ? $"WMS dimuat sebagian (error: {string.Join("; ", errors)})"
                : $"WMS dimuat: {Bins.Count} bin, {PutawayTasks.Count} putaway, {PickTasks.Count} FEFO pick, {BinStocks.Count} saldo bin.";
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> CreateBinAsync()
    {
        if (WarehouseId == Guid.Empty || string.IsNullOrWhiteSpace(NewZoneCode) || string.IsNullOrWhiteSpace(NewBinCode))
        {
            StatusMessage = "Pilih Gudang serta isi Zone Code dan Bin Code.";
            return false;
        }

        var binTypeInt = SelectedBinType switch
        {
            "Receiving" => 0,
            "Storage" => 1,
            "Picking" => 2,
            "Packing" => 3,
            "Quarantine" => 4,
            _ => 1
        };

        var res = await _api.CreateWmsBinAsync(WarehouseId, NewZoneCode.Trim(), NewBinCode.Trim(), binTypeInt);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat bin: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Bin '{NewBinCode.Trim().ToUpperInvariant()}' berhasil dibuat.";
        return true;
    }

    public async Task<bool> CreatePutawayAsync()
    {
        if (WarehouseId == Guid.Empty || SelectedBin is null || SelectedProduct is null || PutawayQty <= 0m)
        {
            StatusMessage = "Pilih Gudang, Target Bin, Produk, dan Qty (>0) untuk Putaway.";
            return false;
        }

        var res = await _api.CreateWmsPutawayAsync(WarehouseId, SelectedBin.Id, SelectedProduct.Id, PutawayLotNo.Trim(), DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6)), PutawayQty);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat Putaway task: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Putaway task {PutawayQty:0.##} unit ke bin {SelectedBin.BinCode} berhasil dibuat.";
        return true;
    }

    public async Task<bool> ConfirmSelectedPutawayAsync()
    {
        if (SelectedPutawayTask is null) return false;
        var scan = string.IsNullOrWhiteSpace(ScanBinCode) ? SelectedPutawayTask.TargetBinCode : ScanBinCode.Trim();
        var res = await _api.ConfirmWmsPutawayAsync(SelectedPutawayTask.Id, scan);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Konfirmasi Putaway ditolak: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Putaway terkonfirmasi ke bin {scan}.";
        return true;
    }

    public async Task<bool> CreatePickAsync()
    {
        if (WarehouseId == Guid.Empty || SelectedProduct is null || PickRequestedQty <= 0m || string.IsNullOrWhiteSpace(PickSourceDocId))
        {
            StatusMessage = "Pilih Gudang, Produk, Source Doc, dan Qty (>0) untuk FEFO Pick.";
            return false;
        }

        var res = await _api.CreateWmsPickAsync(WarehouseId, PickSourceDocId.Trim(), SelectedProduct.Id, PickRequestedQty);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal buat FEFO Pick task: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"FEFO Pick task untuk {PickSourceDocId.Trim()} ({PickRequestedQty:0.##} unit) berhasil dibuat.";
        return true;
    }

    public async Task<bool> ConfirmSelectedPickAsync()
    {
        if (SelectedPickTask is null) return false;
        var scans = SelectedPickTask.AllocatedBinCodes.Count > 0
            ? SelectedPickTask.AllocatedBinCodes
            : (string.IsNullOrWhiteSpace(ScanBinCode) ? [] : new[] { ScanBinCode.Trim() });

        var res = await _api.ConfirmWmsPickAsync(SelectedPickTask.Id, scans);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Konfirmasi Pick ditolak: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"FEFO Pick task {SelectedPickTask.SourceDocId} selesai dikonfirmasi.";
        return true;
    }

    public async Task<bool> RecordCycleCountAsync()
    {
        if (WarehouseId == Guid.Empty || SelectedBin is null || SelectedProduct is null || CycleCountedQty < 0m)
        {
            StatusMessage = "Pilih Gudang, Bin, Produk, dan Counted Qty (>=0).";
            return false;
        }

        var res = await _api.RecordWmsCycleCountAsync(WarehouseId, SelectedBin.Id, SelectedProduct.Id, PutawayLotNo.Trim(), CycleCountedQty);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal catat Cycle Count: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Cycle Count bin {SelectedBin.BinCode} tercatat (Counted: {CycleCountedQty:0.##}).";
        return true;
    }
}

public sealed class DistributionTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private Guid _warehouseId;
    private LookupItemDto? _selectedWarehouse;
    private DistributionVehicleDto? _selectedVehicle;
    private DistributionRouteDto? _selectedRoute;
    private DistributionManifestDto? _selectedManifest;

    // Vehicle form
    private string _newPlateNumber = "B-9001-NRP";
    private string _newVehicleType = "CDD Box 4T";
    private decimal _newMaxWeightKg = 4_000m;
    private decimal _newMaxVolumeM3 = 18m;

    // Route form
    private string _newRouteCode = "RT-JKT-01";
    private string _newRouteName = "Rute Jakarta Utara";
    private string _newRouteTerritory = "JKT-UTARA";

    // Manifest & POD form
    private string _driverName = "Budi Santoso";
    private string _stopCustomerName = "Toko Utama";
    private decimal _stopWeightKg = 250m;
    private decimal _stopVolumeM3 = 1.5m;
    private string _podRecipientName = "Penerima Gudang";
    private string _podRejectionReason = string.Empty;
    private string _selectedPodStatus = "Delivered";
    private string _statusMessage = "Distribution Fleet Capacity Guard, Dispatch Manifest & POD siap digunakan.";

    public DistributionTabViewModel(NerpDesktopApiClient api) : base("distribution", "Distribution & POD")
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        CreateVehicleCommand = new AsyncRelayCommand(() => CreateVehicleAsync());
        CreateRouteCommand = new AsyncRelayCommand(() => CreateRouteAsync());
        CreateManifestCommand = new AsyncRelayCommand(() => CreateManifestAsync());
        RecordPodCommand = new AsyncRelayCommand(() => RecordPodAsync(), () => SelectedManifest is not null);
    }

    public ObservableCollection<LookupItemDto> WarehouseLookups { get; } = [];
    public ObservableCollection<DistributionVehicleDto> Vehicles { get; } = [];
    public ObservableCollection<DistributionRouteDto> Routes { get; } = [];
    public ObservableCollection<DistributionManifestDto> Manifests { get; } = [];
    public IReadOnlyList<string> PodStatuses { get; } = ["Delivered", "PartialRejected", "Failed"];

    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }

    public LookupItemDto? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set { if (SetProperty(ref _selectedWarehouse, value) && value is not null) WarehouseId = value.Id; }
    }

    public DistributionVehicleDto? SelectedVehicle { get => _selectedVehicle; set => SetProperty(ref _selectedVehicle, value); }
    public DistributionRouteDto? SelectedRoute { get => _selectedRoute; set => SetProperty(ref _selectedRoute, value); }

    public DistributionManifestDto? SelectedManifest
    {
        get => _selectedManifest;
        set
        {
            if (SetProperty(ref _selectedManifest, value))
                RecordPodCommand.RaiseCanExecuteChanged();
        }
    }

    public string NewPlateNumber { get => _newPlateNumber; set => SetProperty(ref _newPlateNumber, value); }
    public string NewVehicleType { get => _newVehicleType; set => SetProperty(ref _newVehicleType, value); }
    public decimal NewMaxWeightKg { get => _newMaxWeightKg; set => SetProperty(ref _newMaxWeightKg, value); }
    public decimal NewMaxVolumeM3 { get => _newMaxVolumeM3; set => SetProperty(ref _newMaxVolumeM3, value); }
    public string NewRouteCode { get => _newRouteCode; set => SetProperty(ref _newRouteCode, value); }
    public string NewRouteName { get => _newRouteName; set => SetProperty(ref _newRouteName, value); }
    public string NewRouteTerritory { get => _newRouteTerritory; set => SetProperty(ref _newRouteTerritory, value); }
    public string DriverName { get => _driverName; set => SetProperty(ref _driverName, value); }
    public string StopCustomerName { get => _stopCustomerName; set => SetProperty(ref _stopCustomerName, value); }
    public decimal StopWeightKg { get => _stopWeightKg; set => SetProperty(ref _stopWeightKg, value); }
    public decimal StopVolumeM3 { get => _stopVolumeM3; set => SetProperty(ref _stopVolumeM3, value); }
    public string PodRecipientName { get => _podRecipientName; set => SetProperty(ref _podRecipientName, value); }
    public string PodRejectionReason { get => _podRejectionReason; set => SetProperty(ref _podRejectionReason, value); }
    public string SelectedPodStatus { get => _selectedPodStatus; set => SetProperty(ref _selectedPodStatus, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CreateVehicleCommand { get; }
    public AsyncRelayCommand CreateRouteCommand { get; }
    public AsyncRelayCommand CreateManifestCommand { get; }
    public AsyncRelayCommand RecordPodCommand { get; }

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        if (warehouseId.HasValue && warehouseId.Value != Guid.Empty && WarehouseId == Guid.Empty)
        {
            WarehouseId = warehouseId.Value;
            SelectedWarehouse = WarehouseLookups.FirstOrDefault(w => w.Id == warehouseId.Value);
        }
    }

    public override Task RefreshTabAsync() => RefreshAsync();

    public async Task RefreshAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var whTask = _api.ListWarehousesAsync(suppressProblemBanner: true);
            var vehTask = _api.ListVehiclesAsync();
            var rtTask = _api.ListRoutesAsync();
            var manTask = _api.ListManifestsAsync();
            await Task.WhenAll(whTask, vehTask, rtTask, manTask);

            var errors = new List<string>();
            if (whTask.Result.IsSuccess && whTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(WarehouseLookups, whTask.Result.Value);
                if (WarehouseId != Guid.Empty) _selectedWarehouse = WarehouseLookups.FirstOrDefault(w => w.Id == WarehouseId);
                else if (WarehouseLookups.Count > 0) SelectedWarehouse = WarehouseLookups[0];
                OnPropertyChanged(nameof(SelectedWarehouse));
            }
            if (vehTask.Result.IsSuccess && vehTask.Result.Value is not null)
            {
                Vehicles.Clear();
                foreach (var v in vehTask.Result.Value) Vehicles.Add(v);
                SelectedVehicle = Vehicles.FirstOrDefault(v => v.Id == SelectedVehicle?.Id) ?? Vehicles.FirstOrDefault();
            }
            else if (!vehTask.Result.IsSuccess) errors.Add($"Armada: {vehTask.Result.Problem?.Detail ?? "gagal"}");

            if (rtTask.Result.IsSuccess && rtTask.Result.Value is not null)
            {
                Routes.Clear();
                foreach (var r in rtTask.Result.Value) Routes.Add(r);
                SelectedRoute = Routes.FirstOrDefault(r => r.Id == SelectedRoute?.Id) ?? Routes.FirstOrDefault();
            }
            else if (!rtTask.Result.IsSuccess) errors.Add($"Rute: {rtTask.Result.Problem?.Detail ?? "gagal"}");

            if (manTask.Result.IsSuccess && manTask.Result.Value is not null)
            {
                Manifests.Clear();
                foreach (var m in manTask.Result.Value) Manifests.Add(m);
                SelectedManifest = Manifests.FirstOrDefault(m => m.Id == SelectedManifest?.Id) ?? Manifests.FirstOrDefault();
            }
            else if (!manTask.Result.IsSuccess) errors.Add($"Manifest: {manTask.Result.Problem?.Detail ?? "gagal"}");

            StatusMessage = errors.Count > 0
                ? $"Distribution dimuat sebagian (error: {string.Join("; ", errors)})"
                : $"Distribution dimuat: {Vehicles.Count} armada, {Routes.Count} rute, {Manifests.Count} dispatch manifest.";
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> CreateVehicleAsync()
    {
        if (string.IsNullOrWhiteSpace(NewPlateNumber) || string.IsNullOrWhiteSpace(NewVehicleType) || NewMaxWeightKg <= 0m || NewMaxVolumeM3 <= 0m)
        {
            StatusMessage = "Plat nomor, tipe kendaraan, dan kapasitas berat/volume (>0) wajib diisi.";
            return false;
        }

        var res = await _api.CreateVehicleAsync(NewPlateNumber.Trim(), NewVehicleType.Trim(), NewMaxWeightKg, NewMaxVolumeM3);
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal tambah armada: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Armada '{NewPlateNumber.Trim().ToUpperInvariant()}' berhasil ditambahkan.";
        return true;
    }

    public async Task<bool> CreateRouteAsync()
    {
        if (string.IsNullOrWhiteSpace(NewRouteCode) || string.IsNullOrWhiteSpace(NewRouteName))
        {
            StatusMessage = "Kode dan Nama Rute wajib diisi.";
            return false;
        }

        var res = await _api.CreateRouteAsync(NewRouteCode.Trim(), NewRouteName.Trim(), string.IsNullOrWhiteSpace(NewRouteTerritory) ? null : NewRouteTerritory.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal tambah rute: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Rute '{NewRouteCode.Trim().ToUpperInvariant()}' berhasil ditambahkan.";
        return true;
    }

    public async Task<bool> CreateManifestAsync()
    {
        if (WarehouseId == Guid.Empty || SelectedVehicle is null || SelectedRoute is null || string.IsNullOrWhiteSpace(DriverName) || string.IsNullOrWhiteSpace(StopCustomerName))
        {
            StatusMessage = "Pilih Gudang, Armada, Rute, serta isi Nama Driver dan Nama Tujuan.";
            return false;
        }

        var res = await _api.CreateManifestAsync(
            WarehouseId,
            SelectedVehicle.Id,
            SelectedRoute.Id,
            DriverName.Trim(),
            Guid.NewGuid(),
            StopCustomerName.Trim(),
            StopWeightKg,
            StopVolumeM3);

        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal dispatch manifest: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Dispatch Manifest berhasil dibuat untuk driver {DriverName.Trim()}.";
        return true;
    }

    public async Task<bool> RecordPodAsync()
    {
        if (SelectedManifest is null || SelectedManifest.FirstDeliveryOrderId == Guid.Empty)
        {
            StatusMessage = "Pilih Manifest terlebih dahulu untuk mencatat Proof of Delivery.";
            return false;
        }

        var podStatusInt = SelectedPodStatus switch
        {
            "Delivered" => 0,
            "PartialRejected" => 1,
            "Failed" => 2,
            _ => 0
        };

        var res = await _api.RecordPodAsync(
            SelectedManifest.Id,
            SelectedManifest.FirstDeliveryOrderId,
            podStatusInt,
            string.IsNullOrWhiteSpace(PodRecipientName) ? null : PodRecipientName.Trim(),
            string.IsNullOrWhiteSpace(PodRejectionReason) ? null : PodRejectionReason.Trim());

        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal catat POD: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Proof of Delivery ({SelectedPodStatus}) berhasil dicatat.";
        return true;
    }
}

public sealed class SfaConflictsTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private SfaConflictDto? _selectedConflict;
    private string _selectedResolutionAction = "AcceptServerRejectClient";
    private string _resolutionReason = string.Empty;
    private string _statusMessage = "Antrean ConflictReview non-LWW (SFA Offline Sync).";

    public SfaConflictsTabViewModel(NerpDesktopApiClient api, bool canResolveConflict = true) : base("sfa", "SFA Sync & Conflicts")
    {
        _api = api;
        CanResolveConflict = canResolveConflict;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ResolveConflictCommand = new AsyncRelayCommand(() => ResolveSelectedConflictAsync(), () => CanResolveConflict && SelectedConflict is not null);
    }

    public bool CanResolveConflict { get; }
    public ObservableCollection<SfaConflictDto> OpenConflicts { get; } = [];
    public IReadOnlyList<string> ResolutionActions { get; } = ["AcceptServerRejectClient", "AcceptClientWithOverride", "DiscardEvent"];

    public SfaConflictDto? SelectedConflict
    {
        get => _selectedConflict;
        set
        {
            if (SetProperty(ref _selectedConflict, value))
                ResolveConflictCommand.RaiseCanExecuteChanged();
        }
    }

    public string SelectedResolutionAction { get => _selectedResolutionAction; set => SetProperty(ref _selectedResolutionAction, value); }
    public string ResolutionReason { get => _resolutionReason; set => SetProperty(ref _resolutionReason, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ResolveConflictCommand { get; }

    public override Task RefreshTabAsync() => RefreshAsync();

    public async Task RefreshAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var res = await _api.ListOpenSfaConflictsAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat antrean konflik SFA: {res.Problem?.Detail ?? "Unknown error"}";
                return;
            }

            OpenConflicts.Clear();
            foreach (var c in res.Value)
                OpenConflicts.Add(c);

            SelectedConflict = OpenConflicts.FirstOrDefault();
            StatusMessage = OpenConflicts.Count == 0
                ? "Tidak ada konflik sinkronisasi SFA yang terbuka."
                : $"Ditemukan {OpenConflicts.Count} tiket konflik menunggu resolusi supervisor.";
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> ResolveSelectedConflictAsync()
    {
        if (!CanResolveConflict || SelectedConflict is null) return false;
        if (string.IsNullOrWhiteSpace(ResolutionReason) || ResolutionReason.Trim().Length < 5)
        {
            StatusMessage = "Alasan resolusi konflik wajib diisi minimal 5 karakter untuk jejak audit.";
            return false;
        }

        var actionInt = SelectedResolutionAction switch
        {
            "AcceptServerRejectClient" => 0,
            "AcceptClientWithOverride" => 1,
            "DiscardEvent" => 2,
            _ => 0
        };

        var res = await _api.ResolveSfaConflictAsync(SelectedConflict.Id, actionInt, ResolutionReason.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal resolusi konflik: {res.Problem?.Detail}";
            return false;
        }

        ResolutionReason = string.Empty;
        await RefreshAsync();
        StatusMessage = $"Konflik berhasil diselesaikan ({SelectedResolutionAction}).";
        return true;
    }
}

public sealed class ExecutiveBiTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private decimal _salesRevenue = 500_000_000m;
    private decimal _costOfGoodsSold = 350_000_000m;
    private decimal _stock0To30 = 100_000_000m;
    private decimal _stock31To60 = 25_000_000m;
    private decimal _stock61To90 = 5_000_000m;
    private decimal _stockOver90 = 0m;
    private decimal _ar0To30 = 75_000_000m;
    private decimal _ar31To60 = 15_000_000m;
    private decimal _ar61To90 = 0m;
    private decimal _arOver90 = 0m;
    private decimal _ap0To30 = 50_000_000m;
    private decimal _ap31To60 = 10_000_000m;
    private decimal _ap61To90 = 0m;
    private decimal _apOver90 = 0m;
    private int _sourceRowCount = 100;
    private ExecutiveKpiSnapshotDto? _lastSnapshot;
    private string _statusMessage = "Siap menghasilkan Governed Executive KPI Snapshot dengan Data Lineage SHA-256.";

    public ExecutiveBiTabViewModel(NerpDesktopApiClient api) : base("bi", "Executive BI")
    {
        _api = api;
        GenerateSnapshotCommand = new AsyncRelayCommand(() => GenerateSnapshotAsync());
        RefreshLineagesCommand = new AsyncRelayCommand(RefreshLineagesAsync);
    }

    public ObservableCollection<BiReportLineageDto> ReportLineages { get; } = [];

    public decimal SalesRevenue { get => _salesRevenue; set => SetProperty(ref _salesRevenue, value); }
    public decimal CostOfGoodsSold { get => _costOfGoodsSold; set => SetProperty(ref _costOfGoodsSold, value); }
    public decimal Stock0To30 { get => _stock0To30; set => SetProperty(ref _stock0To30, value); }
    public decimal Stock31To60 { get => _stock31To60; set => SetProperty(ref _stock31To60, value); }
    public decimal Stock61To90 { get => _stock61To90; set => SetProperty(ref _stock61To90, value); }
    public decimal StockOver90 { get => _stockOver90; set => SetProperty(ref _stockOver90, value); }
    public decimal Ar0To30 { get => _ar0To30; set => SetProperty(ref _ar0To30, value); }
    public decimal Ar31To60 { get => _ar31To60; set => SetProperty(ref _ar31To60, value); }
    public decimal Ar61To90 { get => _ar61To90; set => SetProperty(ref _ar61To90, value); }
    public decimal ArOver90 { get => _arOver90; set => SetProperty(ref _arOver90, value); }
    public decimal Ap0To30 { get => _ap0To30; set => SetProperty(ref _ap0To30, value); }
    public decimal Ap31To60 { get => _ap31To60; set => SetProperty(ref _ap31To60, value); }
    public decimal Ap61To90 { get => _ap61To90; set => SetProperty(ref _ap61To90, value); }
    public decimal ApOver90 { get => _apOver90; set => SetProperty(ref _apOver90, value); }
    public int SourceRowCount { get => _sourceRowCount; set => SetProperty(ref _sourceRowCount, value); }

    public ExecutiveKpiSnapshotDto? LastSnapshot { get => _lastSnapshot; private set => SetProperty(ref _lastSnapshot, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public AsyncRelayCommand GenerateSnapshotCommand { get; }
    public AsyncRelayCommand RefreshLineagesCommand { get; }

    public override Task RefreshTabAsync() => RefreshLineagesAsync();
    public override Task PrimarySaveAsync() => GenerateSnapshotAsync();

    public async Task RefreshLineagesAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var res = await _api.ListBiReportLineagesAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat BI Report Lineage: {res.Problem?.Detail ?? "Unknown error"}";
                return;
            }

            ReportLineages.Clear();
            foreach (var l in res.Value) ReportLineages.Add(l);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> GenerateSnapshotAsync()
    {
        var res = await _api.GenerateExecutiveKpiAsync(
            SalesRevenue,
            CostOfGoodsSold,
            new BiAgingBucketInput(Stock0To30, Stock31To60, Stock61To90, StockOver90),
            new BiAgingBucketInput(Ar0To30, Ar31To60, Ar61To90, ArOver90),
            new BiAgingBucketInput(Ap0To30, Ap31To60, Ap61To90, ApOver90),
            null,
            SourceRowCount);

        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = $"Gagal generate BI snapshot: {res.Problem?.Detail}";
            return false;
        }

        LastSnapshot = res.Value;
        await RefreshLineagesAsync();
        var shaPrefix = res.Value.ContentSha256.Length >= 16 ? res.Value.ContentSha256[..16] : res.Value.ContentSha256;
        StatusMessage = $"KPI Snapshot selesai: Gross Margin {res.Value.GrossMarginPercent:N2}% | SHA-256: {shaPrefix}... ({ReportLineages.Count} lineage)";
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

    public override Task RefreshTabAsync() => RefreshAllAsync();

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
