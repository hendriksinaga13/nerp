using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class MasterDataTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string _searchQuery = string.Empty;
    private string _lastScannedBarcode = string.Empty;
    private string _statusMessage = "Siap mengelola Master Data.";

    // Product form
    private string _newProductSku = string.Empty;
    private string _newProductName = string.Empty;
    private string _newProductBarcode = string.Empty;
    private LookupItemDto? _selectedUom;
    private LookupItemDto? _selectedCategory;
    private LookupItemDto? _selectedBrand;

    // UOM / Category / Brand forms
    private string _newUomCode = string.Empty;
    private string _newUomName = string.Empty;
    private string _newCategoryCode = string.Empty;
    private string _newCategoryName = string.Empty;
    private string _newBrandCode = string.Empty;
    private string _newBrandName = string.Empty;

    // Customer form
    private string _newCustomerCode = string.Empty;
    private string _newCustomerName = string.Empty;
    private decimal _newCustomerCreditLimit = 10_000_000m;
    private int _newCustomerTermsDays = 30;

    // Supplier form
    private string _newSupplierCode = string.Empty;
    private string _newSupplierName = string.Empty;
    private int _newSupplierTermsDays = 30;

    // Price List & Price Item form
    private string _newPriceListCode = string.Empty;
    private string _newPriceListName = string.Empty;
    private LookupItemDto? _selectedPriceList;
    private LookupItemDto? _selectedPriceProduct;
    private decimal _newItemUnitPrice = 25_000m;

    public MasterDataTabViewModel(NerpDesktopApiClient api) : base("masterdata", "Master Data")
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        SeedDefaultMastersCommand = new AsyncRelayCommand(() => SeedDefaultMastersAsync());
        CreateProductCommand = new AsyncRelayCommand(() => CreateProductAsync());
        CreateUomCommand = new AsyncRelayCommand(() => CreateUomAsync());
        CreateCategoryCommand = new AsyncRelayCommand(() => CreateCategoryAsync());
        CreateBrandCommand = new AsyncRelayCommand(() => CreateBrandAsync());
        CreateCustomerCommand = new AsyncRelayCommand(() => CreateCustomerAsync());
        CreateSupplierCommand = new AsyncRelayCommand(() => CreateSupplierAsync());
        CreatePriceListCommand = new AsyncRelayCommand(() => CreatePriceListAsync());
        AddPriceListItemCommand = new AsyncRelayCommand(() => AddPriceListItemAsync());
    }

    public ObservableCollection<ProductSummaryDto> Products { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];
    public ObservableCollection<LookupItemDto> Uoms { get; } = [];
    public ObservableCollection<LookupItemDto> Categories { get; } = [];
    public ObservableCollection<LookupItemDto> Brands { get; } = [];
    public ObservableCollection<LookupItemDto> Customers { get; } = [];
    public ObservableCollection<LookupItemDto> Suppliers { get; } = [];
    public ObservableCollection<LookupItemDto> PriceLists { get; } = [];

    public string SearchQuery { get => _searchQuery; set => SetProperty(ref _searchQuery, value); }
    public string LastScannedBarcode { get => _lastScannedBarcode; private set => SetProperty(ref _lastScannedBarcode, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public string NewProductSku { get => _newProductSku; set => SetProperty(ref _newProductSku, value); }
    public string NewProductName { get => _newProductName; set => SetProperty(ref _newProductName, value); }
    public string NewProductBarcode { get => _newProductBarcode; set => SetProperty(ref _newProductBarcode, value); }
    public LookupItemDto? SelectedUom { get => _selectedUom; set => SetProperty(ref _selectedUom, value); }
    public LookupItemDto? SelectedCategory { get => _selectedCategory; set => SetProperty(ref _selectedCategory, value); }
    public LookupItemDto? SelectedBrand { get => _selectedBrand; set => SetProperty(ref _selectedBrand, value); }

    public string NewUomCode { get => _newUomCode; set => SetProperty(ref _newUomCode, value); }
    public string NewUomName { get => _newUomName; set => SetProperty(ref _newUomName, value); }
    public string NewCategoryCode { get => _newCategoryCode; set => SetProperty(ref _newCategoryCode, value); }
    public string NewCategoryName { get => _newCategoryName; set => SetProperty(ref _newCategoryName, value); }
    public string NewBrandCode { get => _newBrandCode; set => SetProperty(ref _newBrandCode, value); }
    public string NewBrandName { get => _newBrandName; set => SetProperty(ref _newBrandName, value); }

    public string NewCustomerCode { get => _newCustomerCode; set => SetProperty(ref _newCustomerCode, value); }
    public string NewCustomerName { get => _newCustomerName; set => SetProperty(ref _newCustomerName, value); }
    public decimal NewCustomerCreditLimit { get => _newCustomerCreditLimit; set => SetProperty(ref _newCustomerCreditLimit, value); }
    public int NewCustomerTermsDays { get => _newCustomerTermsDays; set => SetProperty(ref _newCustomerTermsDays, value); }

    public string NewSupplierCode { get => _newSupplierCode; set => SetProperty(ref _newSupplierCode, value); }
    public string NewSupplierName { get => _newSupplierName; set => SetProperty(ref _newSupplierName, value); }
    public int NewSupplierTermsDays { get => _newSupplierTermsDays; set => SetProperty(ref _newSupplierTermsDays, value); }

    public string NewPriceListCode { get => _newPriceListCode; set => SetProperty(ref _newPriceListCode, value); }
    public string NewPriceListName { get => _newPriceListName; set => SetProperty(ref _newPriceListName, value); }
    public LookupItemDto? SelectedPriceList { get => _selectedPriceList; set => SetProperty(ref _selectedPriceList, value); }
    public LookupItemDto? SelectedPriceProduct { get => _selectedPriceProduct; set => SetProperty(ref _selectedPriceProduct, value); }
    public decimal NewItemUnitPrice { get => _newItemUnitPrice; set => SetProperty(ref _newItemUnitPrice, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand SeedDefaultMastersCommand { get; }
    public AsyncRelayCommand CreateProductCommand { get; }
    public AsyncRelayCommand CreateUomCommand { get; }
    public AsyncRelayCommand CreateCategoryCommand { get; }
    public AsyncRelayCommand CreateBrandCommand { get; }
    public AsyncRelayCommand CreateCustomerCommand { get; }
    public AsyncRelayCommand CreateSupplierCommand { get; }
    public AsyncRelayCommand CreatePriceListCommand { get; }
    public AsyncRelayCommand AddPriceListItemCommand { get; }

    public override void OnBarcodeScanned(string barcode)
    {
        LastScannedBarcode = barcode;
        SearchQuery = barcode;
        if (string.IsNullOrWhiteSpace(NewProductBarcode))
            NewProductBarcode = barcode;
    }

    public async Task RefreshAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            var prodTask = _api.ListProductsAsync();
            var uomTask = _api.ListUomsAsync();
            var catTask = _api.ListCategoriesAsync();
            var brdTask = _api.ListBrandsAsync();
            var custTask = _api.ListCustomerLookupsAsync();
            var supTask = _api.ListSupplierLookupsAsync();
            var plTask = _api.ListPriceListLookupsAsync();
            await Task.WhenAll(prodTask, uomTask, catTask, brdTask, custTask, supTask, plTask);

            if (prodTask.Result.IsSuccess && prodTask.Result.Value is not null)
            {
                Products.Clear();
                ProductLookups.Clear();
                foreach (var p in prodTask.Result.Value)
                {
                    if (string.IsNullOrWhiteSpace(SearchQuery)
                        || p.Sku.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)
                        || p.Name.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)
                        || (p.Barcode?.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ?? false))
                    {
                        Products.Add(p);
                    }
                    ProductLookups.Add(new LookupItemDto(p.Id, p.Sku, p.Name));
                }
                SelectedPriceProduct ??= ProductLookups.FirstOrDefault();
            }

            ReplaceCollection(Uoms, uomTask.Result.Value);
            SelectedUom ??= Uoms.FirstOrDefault();

            ReplaceCollection(Categories, catTask.Result.Value);
            SelectedCategory ??= Categories.FirstOrDefault();

            ReplaceCollection(Brands, brdTask.Result.Value);
            SelectedBrand ??= Brands.FirstOrDefault();

            ReplaceCollection(Customers, custTask.Result.Value);
            ReplaceCollection(Suppliers, supTask.Result.Value);

            ReplaceCollection(PriceLists, plTask.Result.Value);
            SelectedPriceList ??= PriceLists.FirstOrDefault();

            StatusMessage = $"Dimuat: {Products.Count} produk, {Uoms.Count} satuan, {Customers.Count} customer, {Suppliers.Count} supplier, {PriceLists.Count} daftar harga.";
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task<bool> SeedDefaultMastersAsync()
    {
        await RefreshAsync();
        if (!Uoms.Any(u => u.Code.Equals("PCS", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateUomAsync("PCS", "Pieces");
        if (!Categories.Any(c => c.Code.Equals("UMUM", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateCategoryAsync("UMUM", "Kategori Umum");
        if (!Brands.Any(b => b.Code.Equals("STANDARD", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateBrandAsync("STANDARD", "Brand Standar");

        await RefreshAsync();
        SelectedUom = Uoms.FirstOrDefault();
        SelectedCategory = Categories.FirstOrDefault();
        SelectedBrand = Brands.FirstOrDefault();
        StatusMessage = "Master default (PCS / UMUM / STANDARD) siap dipakai untuk membuat produk!";
        return Uoms.Count > 0 && Categories.Count > 0 && Brands.Count > 0;
    }

    public async Task<bool> CreateUomAsync()
    {
        if (string.IsNullOrWhiteSpace(NewUomCode) || string.IsNullOrWhiteSpace(NewUomName))
        {
            StatusMessage = "Kode dan Nama Satuan wajib diisi.";
            return false;
        }
        var res = await _api.CreateUomAsync(NewUomCode.Trim(), NewUomName.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat satuan.";
            return false;
        }
        NewUomCode = string.Empty;
        NewUomName = string.Empty;
        await RefreshAsync();
        StatusMessage = "Satuan (UOM) berhasil disimpan.";
        return true;
    }

    public async Task<bool> CreateCategoryAsync()
    {
        if (string.IsNullOrWhiteSpace(NewCategoryCode) || string.IsNullOrWhiteSpace(NewCategoryName))
        {
            StatusMessage = "Kode dan Nama Kategori wajib diisi.";
            return false;
        }
        var res = await _api.CreateCategoryAsync(NewCategoryCode.Trim(), NewCategoryName.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat kategori.";
            return false;
        }
        NewCategoryCode = string.Empty;
        NewCategoryName = string.Empty;
        await RefreshAsync();
        StatusMessage = "Kategori produk berhasil disimpan.";
        return true;
    }

    public async Task<bool> CreateBrandAsync()
    {
        if (string.IsNullOrWhiteSpace(NewBrandCode) || string.IsNullOrWhiteSpace(NewBrandName))
        {
            StatusMessage = "Kode dan Nama Brand wajib diisi.";
            return false;
        }
        var res = await _api.CreateBrandAsync(NewBrandCode.Trim(), NewBrandName.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat brand.";
            return false;
        }
        NewBrandCode = string.Empty;
        NewBrandName = string.Empty;
        await RefreshAsync();
        StatusMessage = "Brand produk berhasil disimpan.";
        return true;
    }

    public async Task<bool> CreateProductAsync()
    {
        if (string.IsNullOrWhiteSpace(NewProductSku) || string.IsNullOrWhiteSpace(NewProductName))
        {
            StatusMessage = "SKU dan Nama Produk wajib diisi.";
            return false;
        }
        if (SelectedUom is null || SelectedCategory is null || SelectedBrand is null)
        {
            StatusMessage = "Pilih Satuan, Kategori, dan Brand dulu (atau klik '1-Klik Default PCS/UMUM/STANDARD').";
            return false;
        }

        var res = await _api.CreateProductAsync(
            NewProductSku.Trim(),
            NewProductName.Trim(),
            SelectedUom.Id,
            SelectedCategory.Id,
            SelectedBrand.Id,
            string.IsNullOrWhiteSpace(NewProductBarcode) ? null : NewProductBarcode.Trim());

        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan produk.";
            return false;
        }

        var savedName = NewProductName.Trim();
        NewProductSku = string.Empty;
        NewProductName = string.Empty;
        NewProductBarcode = string.Empty;
        await RefreshAsync();
        StatusMessage = $"Produk '{savedName}' berhasil dibuat!";
        return true;
    }

    public async Task<bool> CreateCustomerAsync()
    {
        if (string.IsNullOrWhiteSpace(NewCustomerCode) || string.IsNullOrWhiteSpace(NewCustomerName))
        {
            StatusMessage = "Kode dan Nama Customer wajib diisi.";
            return false;
        }
        var res = await _api.CreateCustomerAsync(NewCustomerCode.Trim(), NewCustomerName.Trim(), NewCustomerCreditLimit, NewCustomerTermsDays);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan customer.";
            return false;
        }
        var saved = NewCustomerName.Trim();
        NewCustomerCode = string.Empty;
        NewCustomerName = string.Empty;
        await RefreshAsync();
        StatusMessage = $"Customer '{saved}' berhasil disimpan.";
        return true;
    }

    public async Task<bool> CreateSupplierAsync()
    {
        if (string.IsNullOrWhiteSpace(NewSupplierCode) || string.IsNullOrWhiteSpace(NewSupplierName))
        {
            StatusMessage = "Kode dan Nama Supplier wajib diisi.";
            return false;
        }
        var res = await _api.CreateSupplierAsync(NewSupplierCode.Trim(), NewSupplierName.Trim(), NewSupplierTermsDays);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan supplier.";
            return false;
        }
        var saved = NewSupplierName.Trim();
        NewSupplierCode = string.Empty;
        NewSupplierName = string.Empty;
        await RefreshAsync();
        StatusMessage = $"Supplier '{saved}' berhasil disimpan.";
        return true;
    }

    public async Task<bool> CreatePriceListAsync()
    {
        if (string.IsNullOrWhiteSpace(NewPriceListCode) || string.IsNullOrWhiteSpace(NewPriceListName))
        {
            StatusMessage = "Kode dan Nama Daftar Harga wajib diisi.";
            return false;
        }
        var res = await _api.CreatePriceListAsync(NewPriceListCode.Trim(), NewPriceListName.Trim(), "IDR", true);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat daftar harga.";
            return false;
        }
        NewPriceListCode = string.Empty;
        NewPriceListName = string.Empty;
        await RefreshAsync();
        StatusMessage = "Daftar harga (Price List) berhasil dibuat.";
        return true;
    }

    public async Task<bool> AddPriceListItemAsync()
    {
        if (SelectedPriceList is null || SelectedPriceProduct is null || NewItemUnitPrice <= 0m)
        {
            StatusMessage = "Pilih Daftar Harga, Produk, dan masukkan Harga Jual > 0.";
            return false;
        }
        var res = await _api.AddPriceListItemAsync(SelectedPriceList.Id, SelectedPriceProduct.Id, NewItemUnitPrice);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan harga produk.";
            return false;
        }
        StatusMessage = $"Harga {SelectedPriceProduct.Name} ditetapkan Rp {NewItemUnitPrice:N2} pada {SelectedPriceList.Name}.";
        return true;
    }

    public async Task<bool> CreateSampleProductAsync(string sku, string name, string barcode)
    {
        var uom = await _api.CreateUomAsync("PCS", "Pieces");
        var cat = await _api.CreateCategoryAsync("GEN", "General");
        var brd = await _api.CreateBrandAsync("NERP", "NERP Brand");
        if (!uom.IsSuccess || !cat.IsSuccess || !brd.IsSuccess)
            return false;

        var uomId = uom.Value.GetProperty("id").GetGuid();
        var catId = cat.Value.GetProperty("id").GetGuid();
        var brdId = brd.Value.GetProperty("id").GetGuid();

        var created = await _api.CreateProductAsync(sku, name, uomId, catId, brdId, barcode);
        if (!created.IsSuccess)
            return false;

        await RefreshAsync();
        return true;
    }

    private static void ReplaceCollection(ObservableCollection<LookupItemDto> target, IReadOnlyList<LookupItemDto>? source)
    {
        if (source is null) return;
        target.Clear();
        foreach (var item in source)
            target.Add(item);
    }
}

public sealed class InventoryTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private Guid _warehouseId;
    private Guid _productId;
    private LookupItemDto? _selectedProduct;
    private decimal _quantity = 10m;
    private decimal _unitCost = 50_000m;
    private bool _isLoading;
    private string _lastActionStatus = "Siap menerima transaksi stok.";

    public InventoryTabViewModel(NerpDesktopApiClient api, bool canOverrideNegativeStock, SensitiveActionModalState reasonModal)
        : base("inventory", "Inventory & Ledger")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanOverrideNegativeStock = canOverrideNegativeStock;
        PostReceiptCommand = new AsyncRelayCommand(() => PostReceiptAsync());
        RefreshBalancesCommand = new AsyncRelayCommand(RefreshBalancesAsync);
        LoadLookupsCommand = new AsyncRelayCommand(LoadLookupsAsync);
    }

    public bool CanOverrideNegativeStock { get; }
    public ObservableCollection<InventoryBalanceDto> Balances { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];

    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }
    public Guid ProductId { get => _productId; set => SetProperty(ref _productId, value); }
    public LookupItemDto? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            if (SetProperty(ref _selectedProduct, value) && value is not null)
                ProductId = value.Id;
        }
    }
    public decimal Quantity { get => _quantity; set => SetProperty(ref _quantity, value); }
    public decimal UnitCost { get => _unitCost; set => SetProperty(ref _unitCost, value); }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string LastActionStatus { get => _lastActionStatus; private set => SetProperty(ref _lastActionStatus, value); }

    public AsyncRelayCommand PostReceiptCommand { get; }
    public AsyncRelayCommand RefreshBalancesCommand { get; }
    public AsyncRelayCommand LoadLookupsCommand { get; }

    public async Task LoadLookupsAsync()
    {
        var res = await _api.ListProductLookupsAsync();
        if (!res.IsSuccess || res.Value is null) return;
        ProductLookups.Clear();
        foreach (var item in res.Value) ProductLookups.Add(item);
        if (SelectedProduct is null && ProductLookups.Count > 0) SelectedProduct = ProductLookups[0];
    }

    public async Task<bool> PostReceiptAsync()
    {
        if (WarehouseId == Guid.Empty || ProductId == Guid.Empty || Quantity <= 0m || UnitCost < 0m)
        {
            LastActionStatus = "Validasi gagal: WarehouseId, ProductId, Quantity (>0), dan UnitCost (>=0) wajib valid.";
            return false;
        }

        IsLoading = true;
        try
        {
            var res = await _api.PostInventoryReceiptAsync(WarehouseId, ProductId, Quantity, UnitCost);
            if (!res.IsSuccess)
            {
                LastActionStatus = $"Gagal post receipt: {res.Problem?.Detail}";
                return false;
            }

            await RefreshBalancesAsync();
            LastActionStatus = $"Receipt {Quantity:0.##} unit berhasil diposting ke ledger.";
            return true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task RefreshBalancesAsync()
    {
        IsLoading = true;
        try
        {
            var res = await _api.ListInventoryBalancesAsync(
                WarehouseId == Guid.Empty ? null : WarehouseId,
                ProductId == Guid.Empty ? null : ProductId);

            if (!res.IsSuccess || res.Value is null) return;

            Balances.Clear();
            foreach (var b in res.Value)
                Balances.Add(b);
            LastActionStatus = Balances.Count == 0 ? "Belum ada saldo stok." : $"Dimuat {Balances.Count} baris saldo stok.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void RequestNegativeStockOverride(Func<string, Task> executeOverride)
    {
        if (!CanOverrideNegativeStock)
        {
            LastActionStatus = "Akses ditolak: butuh permission inventory:negative:override.";
            return;
        }

        _reasonModal.Open("Konfirmasi Negative Stock Override", async reason =>
        {
            await executeOverride(reason);
            LastActionStatus = $"Override diproses dengan alasan: {reason}";
        });
    }
}

public sealed class ProcurementTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private Guid _legalEntityId;
    private Guid _branchId;
    private Guid _warehouseId;
    private Guid _supplierId;
    private Guid _productId;
    private decimal _quantity = 5m;
    private decimal _unitPrice = 100_000m;
    private PurchaseOrderSummaryDto? _selectedOrder;
    private bool _isLoading;
    private string _statusMessage = "Siap membuat Purchase Order.";

    public ProcurementTabViewModel(NerpDesktopApiClient api, bool canApprovePo) : base("procurement", "Procurement (P2P)")
    {
        _api = api;
        CanApprovePo = canApprovePo;
        CreatePoCommand = new AsyncRelayCommand(() => CreatePoAsync());
        ApproveSelectedPoCommand = new AsyncRelayCommand(() => ApproveSelectedPoAsync(), () => CanApprovePo && SelectedOrder is not null);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
    }

    public bool CanApprovePo { get; }
    public ObservableCollection<PurchaseOrderSummaryDto> PurchaseOrders { get; } = [];
    public ObservableCollection<LookupItemDto> SupplierLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];

    private LookupItemDto? _selectedSupplier;
    private LookupItemDto? _selectedProduct;

    public Guid LegalEntityId { get => _legalEntityId; set => SetProperty(ref _legalEntityId, value); }
    public Guid BranchId { get => _branchId; set => SetProperty(ref _branchId, value); }
    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }
    public Guid SupplierId { get => _supplierId; set => SetProperty(ref _supplierId, value); }
    public Guid ProductId { get => _productId; set => SetProperty(ref _productId, value); }
    public LookupItemDto? SelectedSupplier
    {
        get => _selectedSupplier;
        set { if (SetProperty(ref _selectedSupplier, value) && value is not null) SupplierId = value.Id; }
    }
    public LookupItemDto? SelectedProduct
    {
        get => _selectedProduct;
        set { if (SetProperty(ref _selectedProduct, value) && value is not null) ProductId = value.Id; }
    }

    public async Task LoadLookupsAsync()
    {
        var sup = await _api.ListSupplierLookupsAsync();
        if (sup.IsSuccess && sup.Value is not null)
        {
            SupplierLookups.Clear();
            foreach (var s in sup.Value) SupplierLookups.Add(s);
            if (SelectedSupplier is null && SupplierLookups.Count > 0) SelectedSupplier = SupplierLookups[0];
        }
        var prod = await _api.ListProductLookupsAsync();
        if (prod.IsSuccess && prod.Value is not null)
        {
            ProductLookups.Clear();
            foreach (var p in prod.Value) ProductLookups.Add(p);
            if (SelectedProduct is null && ProductLookups.Count > 0) SelectedProduct = ProductLookups[0];
        }
    }
    public decimal Quantity { get => _quantity; set => SetProperty(ref _quantity, value); }
    public decimal UnitPrice { get => _unitPrice; set => SetProperty(ref _unitPrice, value); }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public PurchaseOrderSummaryDto? SelectedOrder
    {
        get => _selectedOrder;
        set
        {
            if (SetProperty(ref _selectedOrder, value))
                ApproveSelectedPoCommand.RaiseCanExecuteChanged();
        }
    }

    public AsyncRelayCommand CreatePoCommand { get; }
    public AsyncRelayCommand ApproveSelectedPoCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }

    public async Task<bool> CreatePoAsync()
    {
        if (LegalEntityId == Guid.Empty || BranchId == Guid.Empty || WarehouseId == Guid.Empty || SupplierId == Guid.Empty || ProductId == Guid.Empty || Quantity <= 0m)
        {
            StatusMessage = "Validasi gagal: LegalEntity, Branch, Warehouse, Supplier, Product, dan Qty (>0) wajib diisi.";
            return false;
        }

        IsLoading = true;
        try
        {
            var res = await _api.CreatePurchaseOrderAsync(LegalEntityId, BranchId, WarehouseId, SupplierId, ProductId, Quantity, UnitPrice);
            if (!res.IsSuccess)
            {
                StatusMessage = $"Gagal buat PO: {res.Problem?.Detail}";
                return false;
            }

            await RefreshAsync();
            StatusMessage = "Purchase Order berhasil dibuat.";
            return true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<bool> ApproveSelectedPoAsync()
    {
        if (!CanApprovePo || SelectedOrder is null) return false;

        IsLoading = true;
        try
        {
            var res = await _api.ApprovePurchaseOrderAsync(SelectedOrder.Id);
            if (!res.IsSuccess)
            {
                StatusMessage = $"Approval ditolak ({res.Problem?.StatusCode}): {res.Problem?.Detail}";
                return false;
            }

            await RefreshAsync();
            StatusMessage = $"PO {SelectedOrder.DocNumber} berhasil di-approve.";
            return true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            var res = await _api.ListPurchaseOrdersAsync();
            if (!res.IsSuccess || res.Value is null) return;

            PurchaseOrders.Clear();
            foreach (var po in res.Value)
                PurchaseOrders.Add(po);

            SelectedOrder = PurchaseOrders.FirstOrDefault();
            StatusMessage = PurchaseOrders.Count == 0 ? "Belum ada Purchase Order." : $"Dimuat {PurchaseOrders.Count} PO.";
        }
        finally
        {
            IsLoading = false;
        }
    }
}

public sealed class SalesO2cTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private Guid _legalEntityId;
    private Guid _branchId;
    private Guid _warehouseId;
    private Guid _customerId;
    private Guid _priceListId;
    private Guid _productId;
    private decimal _quantity = 2m;
    private SalesOrderSummaryDto? _selectedOrder;
    private PaperFormat _selectedPaperFormat = PaperFormat.A4;
    private bool _isLoading;
    private string _statusMessage = "Siap membuat Sales Order.";
    private string _lastPrintPreview = string.Empty;

    public SalesO2cTabViewModel(NerpDesktopApiClient api, bool canOverrideCredit, SensitiveActionModalState reasonModal)
        : base("sales", "Sales (O2C)")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanOverrideCredit = canOverrideCredit;
        CreateOrderCommand = new AsyncRelayCommand(() => CreateOrderAsync());
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        PreviewSelectedInvoiceCommand = new RelayCommand(PreviewSelectedOrderInvoice, () => SelectedOrder is not null);
        ReleaseCreditHoldCommand = new RelayCommand(() => { if (SelectedOrder is not null) RequestCreditOverride(SelectedOrder.Id); }, () => CanOverrideCredit && SelectedOrder is not null);
    }

    public bool CanOverrideCredit { get; }
    public ObservableCollection<SalesOrderSummaryDto> SalesOrders { get; } = [];
    public ObservableCollection<LookupItemDto> CustomerLookups { get; } = [];
    public ObservableCollection<LookupItemDto> PriceListLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];
    public IReadOnlyList<PaperFormat> PaperFormats { get; } = [PaperFormat.A4, PaperFormat.HalfA4];

    private LookupItemDto? _selectedCustomer;
    private LookupItemDto? _selectedPriceList;
    private LookupItemDto? _selectedProduct;

    public Guid LegalEntityId { get => _legalEntityId; set => SetProperty(ref _legalEntityId, value); }
    public Guid BranchId { get => _branchId; set => SetProperty(ref _branchId, value); }
    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }
    public Guid CustomerId { get => _customerId; set => SetProperty(ref _customerId, value); }
    public Guid PriceListId { get => _priceListId; set => SetProperty(ref _priceListId, value); }
    public Guid ProductId { get => _productId; set => SetProperty(ref _productId, value); }
    public LookupItemDto? SelectedCustomer
    {
        get => _selectedCustomer;
        set { if (SetProperty(ref _selectedCustomer, value) && value is not null) CustomerId = value.Id; }
    }
    public LookupItemDto? SelectedPriceList
    {
        get => _selectedPriceList;
        set { if (SetProperty(ref _selectedPriceList, value) && value is not null) PriceListId = value.Id; }
    }
    public LookupItemDto? SelectedProduct
    {
        get => _selectedProduct;
        set { if (SetProperty(ref _selectedProduct, value) && value is not null) ProductId = value.Id; }
    }

    public async Task LoadLookupsAsync()
    {
        var custs = await _api.ListCustomerLookupsAsync();
        if (custs.IsSuccess && custs.Value is not null)
        {
            CustomerLookups.Clear();
            foreach (var c in custs.Value) CustomerLookups.Add(c);
            if (SelectedCustomer is null && CustomerLookups.Count > 0) SelectedCustomer = CustomerLookups[0];
        }
        var pls = await _api.ListPriceListLookupsAsync();
        if (pls.IsSuccess && pls.Value is not null)
        {
            PriceListLookups.Clear();
            foreach (var pl in pls.Value) PriceListLookups.Add(pl);
            if (SelectedPriceList is null && PriceListLookups.Count > 0) SelectedPriceList = PriceListLookups[0];
        }
        var prods = await _api.ListProductLookupsAsync();
        if (prods.IsSuccess && prods.Value is not null)
        {
            ProductLookups.Clear();
            foreach (var p in prods.Value) ProductLookups.Add(p);
            if (SelectedProduct is null && ProductLookups.Count > 0) SelectedProduct = ProductLookups[0];
        }
    }
    public decimal Quantity { get => _quantity; set => SetProperty(ref _quantity, value); }
    public PaperFormat SelectedPaperFormat { get => _selectedPaperFormat; set => SetProperty(ref _selectedPaperFormat, value); }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string LastPrintPreview { get => _lastPrintPreview; private set => SetProperty(ref _lastPrintPreview, value); }

    public SalesOrderSummaryDto? SelectedOrder
    {
        get => _selectedOrder;
        set
        {
            if (SetProperty(ref _selectedOrder, value))
            {
                PreviewSelectedInvoiceCommand.RaiseCanExecuteChanged();
                ReleaseCreditHoldCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand CreateOrderCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand PreviewSelectedInvoiceCommand { get; }
    public RelayCommand ReleaseCreditHoldCommand { get; }

    public async Task<bool> CreateOrderAsync()
    {
        if (LegalEntityId == Guid.Empty || BranchId == Guid.Empty || WarehouseId == Guid.Empty || CustomerId == Guid.Empty || PriceListId == Guid.Empty || ProductId == Guid.Empty || Quantity <= 0m)
        {
            StatusMessage = "Validasi gagal: LegalEntity, Branch, Warehouse, Customer, PriceList, Product, dan Qty (>0) wajib diisi.";
            return false;
        }

        IsLoading = true;
        try
        {
            var res = await _api.CreateSalesOrderAsync(LegalEntityId, BranchId, WarehouseId, CustomerId, PriceListId, ProductId, Quantity);
            if (!res.IsSuccess)
            {
                StatusMessage = $"Gagal buat Sales Order: {res.Problem?.Detail}";
                return false;
            }

            await RefreshAsync();
            PreviewSelectedOrderInvoice();
            StatusMessage = "Sales Order berhasil dibuat.";
            return true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            var res = await _api.ListSalesOrdersAsync();
            if (!res.IsSuccess || res.Value is null) return;

            SalesOrders.Clear();
            foreach (var so in res.Value)
                SalesOrders.Add(so);

            SelectedOrder = SalesOrders.FirstOrDefault();
            StatusMessage = SalesOrders.Count == 0 ? "Belum ada Sales Order." : $"Dimuat {SalesOrders.Count} Sales Order.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void PreviewSelectedOrderInvoice()
    {
        if (SelectedOrder is null) return;
        var net = SelectedOrder.TotalAmount;
        var ppn = Math.Round(net * 0.11m, 2, MidpointRounding.AwayFromZero);
        BuildA4InvoicePreview(
            "NERP Enterprise V3 Distributor",
            SelectedOrder.DocNumber,
            $"Customer {SelectedOrder.CustomerId:N}"[..18],
            SelectedPaperFormat,
            [new PrintableDocumentLine(1, "SO-LINE", $"Order {SelectedOrder.DocNumber}", 1m, "LOT", net, net)],
            ppn);
    }

    public void RequestCreditOverride(Guid salesOrderId)
    {
        if (!CanOverrideCredit) return;
        _reasonModal.Open("Konfirmasi Release Credit Hold (sales:credit:override)", async reason =>
        {
            await _api.ReleaseCreditHoldAsync(salesOrderId, reason);
            await RefreshAsync();
        });
    }

    public string BuildA4InvoicePreview(string companyName, string invoiceNo, string customerName, PaperFormat format, IReadOnlyList<PrintableDocumentLine> lines, decimal taxAmount)
    {
        var doc = A4DocumentBuilder.BuildB2BInvoice(companyName, invoiceNo, customerName, DateTimeOffset.UtcNow, format, lines, taxAmount);
        LastPrintPreview = A4DocumentBuilder.RenderPlainPreview(doc);
        return LastPrintPreview;
    }
}

public sealed class FinanceGlTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private Guid _legalEntityId;
    private Guid _debitAccountId;
    private Guid _creditAccountId;
    private decimal _debitAmount = 1_000_000m;
    private decimal _creditAmount = 1_000_000m;
    private string _description = "Jurnal Operasional WPF";
    private bool _isLoading;
    private string _statusMessage = "Siap memposting jurnal GL seimbang (Dr == Cr).";
    private decimal _trialBalanceTotalDebit;
    private decimal _trialBalanceTotalCredit;
    private bool _trialBalanceIsBalanced;

    public FinanceGlTabViewModel(NerpDesktopApiClient api, bool canReopenPeriod, SensitiveActionModalState reasonModal)
        : base("finance", "Finance & GL")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanReopenPeriod = canReopenPeriod;
        PostJournalCommand = new AsyncRelayCommand(() => PostJournalAsync());
        LoadTrialBalanceCommand = new AsyncRelayCommand(LoadTrialBalanceAsync);
    }

    public bool CanReopenPeriod { get; }
    public ObservableCollection<TrialBalanceRowDto> TrialBalanceRows { get; } = [];
    public ObservableCollection<LookupItemDto> AccountLookups { get; } = [];

    private LookupItemDto? _selectedDebitAccount;
    private LookupItemDto? _selectedCreditAccount;

    public Guid LegalEntityId { get => _legalEntityId; set => SetProperty(ref _legalEntityId, value); }
    public Guid DebitAccountId { get => _debitAccountId; set => SetProperty(ref _debitAccountId, value); }
    public Guid CreditAccountId { get => _creditAccountId; set => SetProperty(ref _creditAccountId, value); }
    public LookupItemDto? SelectedDebitAccount
    {
        get => _selectedDebitAccount;
        set { if (SetProperty(ref _selectedDebitAccount, value) && value is not null) DebitAccountId = value.Id; }
    }
    public LookupItemDto? SelectedCreditAccount
    {
        get => _selectedCreditAccount;
        set { if (SetProperty(ref _selectedCreditAccount, value) && value is not null) CreditAccountId = value.Id; }
    }

    public async Task LoadLookupsAsync()
    {
        if (LegalEntityId == Guid.Empty) return;
        var res = await _api.ListAccountLookupsAsync(LegalEntityId);
        if (!res.IsSuccess || res.Value is null) return;
        AccountLookups.Clear();
        foreach (var a in res.Value) AccountLookups.Add(a);
        if (SelectedDebitAccount is null && AccountLookups.Count > 0) SelectedDebitAccount = AccountLookups[0];
        if (SelectedCreditAccount is null && AccountLookups.Count > 1) SelectedCreditAccount = AccountLookups[1];
    }
    public decimal DebitAmount { get => _debitAmount; set => SetProperty(ref _debitAmount, value); }
    public decimal CreditAmount { get => _creditAmount; set => SetProperty(ref _creditAmount, value); }
    public string Description { get => _description; set => SetProperty(ref _description, value); }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public decimal TrialBalanceTotalDebit { get => _trialBalanceTotalDebit; private set => SetProperty(ref _trialBalanceTotalDebit, value); }
    public decimal TrialBalanceTotalCredit { get => _trialBalanceTotalCredit; private set => SetProperty(ref _trialBalanceTotalCredit, value); }
    public bool TrialBalanceIsBalanced { get => _trialBalanceIsBalanced; private set => SetProperty(ref _trialBalanceIsBalanced, value); }

    public AsyncRelayCommand PostJournalCommand { get; }
    public AsyncRelayCommand LoadTrialBalanceCommand { get; }

    public async Task<bool> PostJournalAsync(DateTimeOffset? postingDateUtc = null)
    {
        if (LegalEntityId == Guid.Empty || DebitAccountId == Guid.Empty || CreditAccountId == Guid.Empty)
        {
            StatusMessage = "Validasi gagal: LegalEntity, Akun Debit, dan Akun Kredit wajib diisi.";
            return false;
        }

        if (DebitAmount <= 0m || DebitAmount != CreditAmount)
        {
            StatusMessage = $"Validasi gagal: Jurnal tidak seimbang (Debit {DebitAmount:N2} != Kredit {CreditAmount:N2}).";
            return false;
        }

        IsLoading = true;
        try
        {
            var res = await _api.PostJournalAsync(
                LegalEntityId,
                postingDateUtc ?? DateTimeOffset.UtcNow,
                Description.Trim(),
                DebitAccountId,
                CreditAccountId,
                DebitAmount);

            if (!res.IsSuccess)
            {
                StatusMessage = $"Gagal post jurnal: {res.Problem?.Detail}";
                return false;
            }

            await LoadTrialBalanceAsync();
            StatusMessage = $"Jurnal GL seimbang ({DebitAmount:N2}) berhasil diposting.";
            return true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task LoadTrialBalanceAsync()
    {
        if (LegalEntityId == Guid.Empty) return;

        IsLoading = true;
        try
        {
            var res = await _api.GetTrialBalanceAsync(LegalEntityId);
            if (!res.IsSuccess || res.Value is null) return;

            TrialBalanceRows.Clear();
            foreach (var row in res.Value.Lines)
                TrialBalanceRows.Add(row);

            TrialBalanceTotalDebit = res.Value.TotalDebit;
            TrialBalanceTotalCredit = res.Value.TotalCredit;
            TrialBalanceIsBalanced = res.Value.IsBalanced;
            StatusMessage = $"Trial Balance dimuat: Dr {TrialBalanceTotalDebit:N2} == Cr {TrialBalanceTotalCredit:N2} (Balanced: {TrialBalanceIsBalanced}).";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void RequestPeriodReopen(Guid periodId)
    {
        if (!CanReopenPeriod) return;
        _reasonModal.Open("Konfirmasi Reopen Fiscal Period (finance:period:reopen)", async reason =>
        {
            await _api.ReopenFiscalPeriodAsync(periodId, reason);
        });
    }
}

public sealed class IndonesiaTaxTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly string _companyName;
    private string _lastCoretaxCsv = string.Empty;
    private string _lastCoretaxXml = string.Empty;
    private string _lastA4Preview = string.Empty;

    public IndonesiaTaxTabViewModel(NerpDesktopApiClient api, string companyName) : base("tax", "Pajak & Coretax")
    {
        _api = api;
        _companyName = companyName;
    }

    public ObservableCollection<TaxInvoiceDto> IssuedInvoices { get; } = [];
    public string LastCoretaxCsv { get => _lastCoretaxCsv; private set => SetProperty(ref _lastCoretaxCsv, value); }
    public string LastCoretaxXml { get => _lastCoretaxXml; private set => SetProperty(ref _lastCoretaxXml, value); }
    public string LastA4Preview { get => _lastA4Preview; private set => SetProperty(ref _lastA4Preview, value); }

    public async Task<TaxInvoiceDto?> IssueAndPreviewFakturPajakAsync(
        string nsfpNumber,
        string sourceInvoiceNumber,
        string sellerNpwp,
        string buyerNpwp,
        string buyerName,
        decimal taxBaseAmount,
        DateTimeOffset txDateUtc,
        string? pphRuleCode = null)
    {
        var res = await _api.IssueFakturPajakAsync(nsfpNumber, sourceInvoiceNumber, sellerNpwp, buyerNpwp, buyerName, taxBaseAmount, txDateUtc, pphRuleCode);
        if (!res.IsSuccess || res.Value is null)
            return null;

        IssuedInvoices.Add(res.Value);
        var doc = A4DocumentBuilder.BuildFakturPajak(
            _companyName,
            res.Value.NsfpNumber,
            res.Value.BuyerName,
            res.Value.BuyerNpwp,
            txDateUtc,
            res.Value.TaxBaseAmount,
            res.Value.DppNilaiLainAmount,
            res.Value.PpnAmount,
            res.Value.PphAmount,
            res.Value.TotalPayableAmount);
        LastA4Preview = A4DocumentBuilder.RenderPlainPreview(doc);
        return res.Value;
    }

    public async Task<bool> ExportCoretaxAsync()
    {
        var csv = await _api.ExportCoretaxCsvAsync();
        var xml = await _api.ExportCoretaxXmlAsync();
        if (!csv.IsSuccess || !xml.IsSuccess)
            return false;

        LastCoretaxCsv = csv.Value ?? string.Empty;
        LastCoretaxXml = xml.Value ?? string.Empty;
        return true;
    }
}
