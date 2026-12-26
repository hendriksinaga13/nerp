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
    private ProductTypeLookupDto? _selectedProductType;

    // UOM / Category / Brand forms
    private string _newUomCode = string.Empty;
    private string _newUomName = string.Empty;
    private string _newCategoryCode = string.Empty;
    private string _newCategoryName = string.Empty;
    private string _newBrandCode = string.Empty;
    private string _newBrandName = string.Empty;

    // Customer form & MDM V3
    private string _newCustomerCode = string.Empty;
    private string _newCustomerName = string.Empty;
    private decimal _newCustomerCreditLimit = 10_000_000m;
    private int _newCustomerTermsDays = 30;
    private string _customerSearchTerm = string.Empty;
    private CustomerMdmLookupDto? _selectedCustomerType;
    private CustomerMdmLookupDto? _selectedCustomerGroup;
    private CustomerMdmLookupDto? _selectedCustomerChannel;

    // Supplier form
    private string _newSupplierCode = string.Empty;
    private string _newSupplierName = string.Empty;
    private int _newSupplierTermsDays = 30;

    // Price List & Price Item form + Pricing Engine V3 Simulator
    private string _newPriceListCode = string.Empty;
    private string _newPriceListName = string.Empty;
    private LookupItemDto? _selectedPriceList;
    private LookupItemDto? _selectedPriceProduct;
    private LookupItemDto? _selectedPriceUom;
    private decimal _newItemUnitPrice = 25_000m;
    private decimal _simulateQty = 1m;
    private string _simulatedPriceResult = "Pilih produk & satuan, lalu klik Simulasi Harga V3.";
    private string _simulatedPromoResult = "Klik Simulasi Promo V3 untuk menguji diskon & bonus keranjang.";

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
        SearchCustomersV3Command = new AsyncRelayCommand(() => SearchCustomersV3Async());
        SeedCustomerClassificationsCommand = new AsyncRelayCommand(() => SeedCustomerClassificationsAsync());
        CheckCustomerDuplicatesCommand = new AsyncRelayCommand(() => CheckCustomerDuplicatesAsync());
        SeedProductTypesCommand = new AsyncRelayCommand(() => SeedProductTypesAsync());
        SearchProductsV3Command = new AsyncRelayCommand(() => SearchProductsV3Async());
        SimulatePricingV3Command = new AsyncRelayCommand(() => SimulatePricingV3Async());
        SimulatePromoV3Command = new AsyncRelayCommand(() => SimulatePromoV3Async());
        SyncLegacyPriceListToV3Command = new AsyncRelayCommand(() => SyncLegacyPriceListToV3Async());
    }

    public ObservableCollection<ProductSummaryDto> Products { get; } = [];
    public ObservableCollection<ProductTypeLookupDto> ProductTypes { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];
    public ObservableCollection<LookupItemDto> Uoms { get; } = [];
    public ObservableCollection<LookupItemDto> Categories { get; } = [];
    public ObservableCollection<LookupItemDto> Brands { get; } = [];
    public ObservableCollection<CustomerSummaryDto> Customers { get; } = [];
    public ObservableCollection<CustomerMdmLookupDto> CustomerTypes { get; } = [];
    public ObservableCollection<CustomerMdmLookupDto> CustomerGroups { get; } = [];
    public ObservableCollection<CustomerMdmLookupDto> CustomerChannels { get; } = [];
    public ObservableCollection<CustomerChangeRequestSummaryDto> CustomerChangeRequests { get; } = [];
    public ObservableCollection<CustomerDuplicateDto> DuplicateCandidates { get; } = [];
    public ObservableCollection<SupplierSummaryDto> Suppliers { get; } = [];
    public ObservableCollection<LookupItemDto> PriceLists { get; } = [];
    public ObservableCollection<PricingV3PriceListDto> PricingV3PriceLists { get; } = [];
    public ObservableCollection<PromoCampaignLookupDto> PromoCampaigns { get; } = [];

    public string SearchQuery { get => _searchQuery; set => SetProperty(ref _searchQuery, value); }
    public string LastScannedBarcode { get => _lastScannedBarcode; private set => SetProperty(ref _lastScannedBarcode, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public decimal SimulateQty { get => _simulateQty; set => SetProperty(ref _simulateQty, value); }
    public string SimulatedPriceResult { get => _simulatedPriceResult; private set => SetProperty(ref _simulatedPriceResult, value); }
    public string SimulatedPromoResult { get => _simulatedPromoResult; private set => SetProperty(ref _simulatedPromoResult, value); }
    public AsyncRelayCommand SimulatePricingV3Command { get; }
    public AsyncRelayCommand SimulatePromoV3Command { get; }
    public AsyncRelayCommand SyncLegacyPriceListToV3Command { get; }

    public string NewProductSku { get => _newProductSku; set { if (SetProperty(ref _newProductSku, value)) UpdateDirtyState(); } }
    public string NewProductName { get => _newProductName; set { if (SetProperty(ref _newProductName, value)) UpdateDirtyState(); } }
    public string NewProductBarcode { get => _newProductBarcode; set { if (SetProperty(ref _newProductBarcode, value)) UpdateDirtyState(); } }
    public LookupItemDto? SelectedUom { get => _selectedUom; set => SetProperty(ref _selectedUom, value); }
    public LookupItemDto? SelectedCategory { get => _selectedCategory; set => SetProperty(ref _selectedCategory, value); }
    public LookupItemDto? SelectedBrand { get => _selectedBrand; set => SetProperty(ref _selectedBrand, value); }
    public ProductTypeLookupDto? SelectedProductType { get => _selectedProductType; set => SetProperty(ref _selectedProductType, value); }

    public string NewUomCode { get => _newUomCode; set { if (SetProperty(ref _newUomCode, value)) UpdateDirtyState(); } }
    public string NewUomName { get => _newUomName; set { if (SetProperty(ref _newUomName, value)) UpdateDirtyState(); } }
    public string NewCategoryCode { get => _newCategoryCode; set { if (SetProperty(ref _newCategoryCode, value)) UpdateDirtyState(); } }
    public string NewCategoryName { get => _newCategoryName; set { if (SetProperty(ref _newCategoryName, value)) UpdateDirtyState(); } }
    public string NewBrandCode { get => _newBrandCode; set { if (SetProperty(ref _newBrandCode, value)) UpdateDirtyState(); } }
    public string NewBrandName { get => _newBrandName; set { if (SetProperty(ref _newBrandName, value)) UpdateDirtyState(); } }

    public string NewCustomerCode { get => _newCustomerCode; set { if (SetProperty(ref _newCustomerCode, value)) UpdateDirtyState(); } }
    public string NewCustomerName { get => _newCustomerName; set { if (SetProperty(ref _newCustomerName, value)) UpdateDirtyState(); } }
    public decimal NewCustomerCreditLimit { get => _newCustomerCreditLimit; set => SetProperty(ref _newCustomerCreditLimit, value); }
    public int NewCustomerTermsDays { get => _newCustomerTermsDays; set => SetProperty(ref _newCustomerTermsDays, value); }
    public string CustomerSearchTerm { get => _customerSearchTerm; set => SetProperty(ref _customerSearchTerm, value); }
    public CustomerMdmLookupDto? SelectedCustomerType { get => _selectedCustomerType; set => SetProperty(ref _selectedCustomerType, value); }
    public CustomerMdmLookupDto? SelectedCustomerGroup { get => _selectedCustomerGroup; set => SetProperty(ref _selectedCustomerGroup, value); }
    public CustomerMdmLookupDto? SelectedCustomerChannel { get => _selectedCustomerChannel; set => SetProperty(ref _selectedCustomerChannel, value); }

    public string NewSupplierCode { get => _newSupplierCode; set { if (SetProperty(ref _newSupplierCode, value)) UpdateDirtyState(); } }
    public string NewSupplierName { get => _newSupplierName; set { if (SetProperty(ref _newSupplierName, value)) UpdateDirtyState(); } }
    public int NewSupplierTermsDays { get => _newSupplierTermsDays; set => SetProperty(ref _newSupplierTermsDays, value); }

    public string NewPriceListCode { get => _newPriceListCode; set { if (SetProperty(ref _newPriceListCode, value)) UpdateDirtyState(); } }
    public string NewPriceListName { get => _newPriceListName; set { if (SetProperty(ref _newPriceListName, value)) UpdateDirtyState(); } }
    public LookupItemDto? SelectedPriceList { get => _selectedPriceList; set => SetProperty(ref _selectedPriceList, value); }
    public LookupItemDto? SelectedPriceProduct { get => _selectedPriceProduct; set => SetProperty(ref _selectedPriceProduct, value); }
    public LookupItemDto? SelectedPriceUom { get => _selectedPriceUom; set => SetProperty(ref _selectedPriceUom, value); }
    public decimal NewItemUnitPrice { get => _newItemUnitPrice; set => SetProperty(ref _newItemUnitPrice, value); }

    private void UpdateDirtyState()
    {
        IsDirty = !string.IsNullOrWhiteSpace(_newProductSku)
                  || !string.IsNullOrWhiteSpace(_newProductName)
                  || !string.IsNullOrWhiteSpace(_newProductBarcode)
                  || !string.IsNullOrWhiteSpace(_newUomCode)
                  || !string.IsNullOrWhiteSpace(_newUomName)
                  || !string.IsNullOrWhiteSpace(_newCategoryCode)
                  || !string.IsNullOrWhiteSpace(_newCategoryName)
                  || !string.IsNullOrWhiteSpace(_newBrandCode)
                  || !string.IsNullOrWhiteSpace(_newBrandName)
                  || !string.IsNullOrWhiteSpace(_newCustomerCode)
                  || !string.IsNullOrWhiteSpace(_newCustomerName)
                  || !string.IsNullOrWhiteSpace(_newSupplierCode)
                  || !string.IsNullOrWhiteSpace(_newSupplierName)
                  || !string.IsNullOrWhiteSpace(_newPriceListCode)
                  || !string.IsNullOrWhiteSpace(_newPriceListName);
    }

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
    public AsyncRelayCommand SearchCustomersV3Command { get; }
    public AsyncRelayCommand SeedCustomerClassificationsCommand { get; }
    public AsyncRelayCommand CheckCustomerDuplicatesCommand { get; }
    public AsyncRelayCommand SeedProductTypesCommand { get; }
    public AsyncRelayCommand SearchProductsV3Command { get; }

    public override Task RefreshTabAsync() => RefreshAsync();
    public override Task PrimarySaveAsync() => CreateProductAsync();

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
            var custTask = _api.ListCustomersDetailedAsync();
            var supTask = _api.ListSuppliersDetailedAsync();
            var plTask = _api.ListPriceListLookupsAsync();
            await Task.WhenAll(prodTask, uomTask, catTask, brdTask, custTask, supTask, plTask);

            var errors = new List<string>();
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
                SelectedPriceProduct = ProductLookups.FirstOrDefault(x => x.Id == SelectedPriceProduct?.Id)
                                       ?? ProductLookups.FirstOrDefault();
            }
            else if (!prodTask.Result.IsSuccess)
            {
                errors.Add($"Produk: {prodTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            }

            if (!uomTask.Result.IsSuccess) errors.Add($"Satuan: {uomTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            ReplaceCollection(Uoms, uomTask.Result.Value);
            SelectedUom = Uoms.FirstOrDefault(x => x.Id == SelectedUom?.Id) ?? Uoms.FirstOrDefault();
            SelectedPriceUom = Uoms.FirstOrDefault(x => x.Id == SelectedPriceUom?.Id) ?? Uoms.FirstOrDefault();

            if (!catTask.Result.IsSuccess) errors.Add($"Kategori: {catTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            ReplaceCollection(Categories, catTask.Result.Value);
            SelectedCategory = Categories.FirstOrDefault(x => x.Id == SelectedCategory?.Id) ?? Categories.FirstOrDefault();

            if (!brdTask.Result.IsSuccess) errors.Add($"Brand: {brdTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            ReplaceCollection(Brands, brdTask.Result.Value);
            SelectedBrand = Brands.FirstOrDefault(x => x.Id == SelectedBrand?.Id) ?? Brands.FirstOrDefault();

            if (custTask.Result.IsSuccess && custTask.Result.Value is not null)
            {
                Customers.Clear();
                foreach (var c in custTask.Result.Value) Customers.Add(c);
            }
            else if (!custTask.Result.IsSuccess)
            {
                errors.Add($"Customer: {custTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            }

            if (supTask.Result.IsSuccess && supTask.Result.Value is not null)
            {
                Suppliers.Clear();
                foreach (var s in supTask.Result.Value) Suppliers.Add(s);
            }
            else if (!supTask.Result.IsSuccess)
            {
                errors.Add($"Supplier: {supTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            }

            if (!plTask.Result.IsSuccess) errors.Add($"Daftar Harga: {plTask.Result.Problem?.Detail ?? "gagal dimuat"}");
            ReplaceCollection(PriceLists, plTask.Result.Value);
            SelectedPriceList = PriceLists.FirstOrDefault(x => x.Id == SelectedPriceList?.Id) ?? PriceLists.FirstOrDefault();

            var ctTask = _api.ListCustomerTypesAsync();
            var cgTask = _api.ListCustomerGroupsAsync();
            var ccTask = _api.ListCustomerChannelsAsync();
            var crTask = _api.ListCustomerChangeRequestsAsync();
            await Task.WhenAll(ctTask, cgTask, ccTask, crTask);
            if (ctTask.Result.IsSuccess && ctTask.Result.Value is not null)
            {
                CustomerTypes.Clear();
                foreach (var item in ctTask.Result.Value) CustomerTypes.Add(item);
                SelectedCustomerType = CustomerTypes.FirstOrDefault(x => x.Id == SelectedCustomerType?.Id) ?? CustomerTypes.FirstOrDefault();
            }
            if (cgTask.Result.IsSuccess && cgTask.Result.Value is not null)
            {
                CustomerGroups.Clear();
                foreach (var item in cgTask.Result.Value) CustomerGroups.Add(item);
                SelectedCustomerGroup = CustomerGroups.FirstOrDefault(x => x.Id == SelectedCustomerGroup?.Id) ?? CustomerGroups.FirstOrDefault();
            }
            if (ccTask.Result.IsSuccess && ccTask.Result.Value is not null)
            {
                CustomerChannels.Clear();
                foreach (var item in ccTask.Result.Value) CustomerChannels.Add(item);
                SelectedCustomerChannel = CustomerChannels.FirstOrDefault(x => x.Id == SelectedCustomerChannel?.Id) ?? CustomerChannels.FirstOrDefault();
            }
            if (crTask.Result.IsSuccess && crTask.Result.Value is not null)
            {
                CustomerChangeRequests.Clear();
                foreach (var item in crTask.Result.Value) CustomerChangeRequests.Add(item);
            }
            var ptRes = await _api.ListProductTypesAsync();
            if (ptRes.IsSuccess && ptRes.Value is not null)
            {
                ProductTypes.Clear();
                foreach (var item in ptRes.Value) ProductTypes.Add(item);
                SelectedProductType = ProductTypes.FirstOrDefault(x => x.Id == SelectedProductType?.Id) ?? ProductTypes.FirstOrDefault();
            }
            var pv3Res = await _api.ListPricingV3PriceListsAsync();
            if (pv3Res.IsSuccess && pv3Res.Value is not null)
            {
                PricingV3PriceLists.Clear();
                foreach (var item in pv3Res.Value) PricingV3PriceLists.Add(item);
            }
            var campRes = await _api.ListPromoCampaignsAsync();
            if (campRes.IsSuccess && campRes.Value is not null)
            {
                PromoCampaigns.Clear();
                foreach (var item in campRes.Value) PromoCampaigns.Add(item);
            }

            StatusMessage = errors.Count > 0
                ? $"Gagal memuat sebagian Master Data — {string.Join("; ", errors)}"
                : $"Dimuat: {Products.Count} produk, {Uoms.Count} satuan, {Customers.Count} customer, {Suppliers.Count} supplier, {PriceLists.Count} daftar harga.";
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
        SelectedPriceUom = Uoms.FirstOrDefault();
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

    public async Task<bool> SearchCustomersV3Async()
    {
        var res = await _api.SearchCustomersV3Async(CustomerSearchTerm);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal mencari pelanggan V3.";
            return false;
        }
        Customers.Clear();
        foreach (var c in res.Value) Customers.Add(c);
        StatusMessage = $"Pencarian Pelanggan V3: {Customers.Count} hasil.";
        return true;
    }

    public async Task<bool> SeedCustomerClassificationsAsync()
    {
        if (!CustomerTypes.Any(x => x.Code.Equals("RETAIL", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateCustomerTypeAsync("RETAIL", "Retail Outlet");
        if (!CustomerGroups.Any(x => x.Code.Equals("GENERAL", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateCustomerGroupAsync("GENERAL", "General Trade");
        if (!CustomerChannels.Any(x => x.Code.Equals("GT", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateCustomerChannelAsync("GT", "General Trade Channel");
        await RefreshAsync();
        StatusMessage = $"Klasifikasi MDM siap: {CustomerTypes.Count} tipe, {CustomerGroups.Count} grup, {CustomerChannels.Count} channel.";
        return CustomerTypes.Count > 0 && CustomerGroups.Count > 0 && CustomerChannels.Count > 0;
    }

    public async Task<bool> CheckCustomerDuplicatesAsync()
    {
        var res = await _api.CheckCustomerDuplicatesAsync(NewCustomerName, null);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal mengecek duplikat.";
            return false;
        }
        DuplicateCandidates.Clear();
        foreach (var d in res.Value) DuplicateCandidates.Add(d);
        StatusMessage = DuplicateCandidates.Count == 0
            ? "Tidak ditemukan kandidat duplikat."
            : $"Peringatan: ditemukan {DuplicateCandidates.Count} kandidat duplikat.";
        return true;
    }

    public async Task<bool> SeedProductTypesAsync()
    {
        if (!ProductTypes.Any(x => x.Code.Equals("STOCKED", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateProductTypeAsync("STOCKED", "Stocked Inventory Item", true, false);
        if (!ProductTypes.Any(x => x.Code.Equals("SERVICE", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateProductTypeAsync("SERVICE", "Service / Jasa", false, false);
        if (!ProductTypes.Any(x => x.Code.Equals("BUNDLE_KIT", StringComparison.OrdinalIgnoreCase)))
            await _api.CreateProductTypeAsync("BUNDLE_KIT", "Bundle / Kit", true, true);
        await RefreshAsync();
        StatusMessage = $"Tipe Produk MDM siap: {ProductTypes.Count} tipe.";
        return ProductTypes.Count > 0;
    }

    public async Task<bool> SearchProductsV3Async()
    {
        var res = await _api.SearchProductsV3Async(SearchQuery);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal mencari produk V3.";
            return false;
        }
        Products.Clear();
        foreach (var p in res.Value) Products.Add(p);
        StatusMessage = $"Pencarian Produk V3: {Products.Count} hasil.";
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

        var prodMatch = Products.FirstOrDefault(p => p.Id == SelectedPriceProduct.Id);
        var uomId = SelectedPriceUom?.Id
                    ?? (prodMatch is not null && prodMatch.BaseUomId != Guid.Empty ? prodMatch.BaseUomId : SelectedUom?.Id);

        var res = await _api.AddPriceListItemAsync(SelectedPriceList.Id, SelectedPriceProduct.Id, NewItemUnitPrice, uomId: uomId);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan harga produk.";
            return false;
        }

        var prodName = SelectedPriceProduct.Name;
        var plName = SelectedPriceList.Name;
        await RefreshAsync();
        StatusMessage = $"Harga {prodName} ditetapkan Rp {NewItemUnitPrice:N2} pada {plName}.";
        return true;
    }

    public async Task<bool> SyncLegacyPriceListToV3Async()
    {
        if (SelectedPriceList is null)
        {
            StatusMessage = "Pilih Daftar Harga terlebih dahulu untuk disinkronkan ke Pricing Engine V3.";
            return false;
        }
        var leRes = await _api.ListLegalEntitiesAsync();
        var legalEntityId = leRes.IsSuccess ? leRes.Value?.FirstOrDefault()?.Id ?? Guid.Empty : Guid.Empty;
        var brRes = await _api.ListBranchesAsync();
        var branchId = brRes.IsSuccess ? brRes.Value?.FirstOrDefault()?.Id : null;
        if (legalEntityId == Guid.Empty)
        {
            StatusMessage = "Perusahaan (Legal Entity) belum tersedia.";
            return false;
        }
        var fallbackUomId = SelectedPriceUom?.Id ?? SelectedUom?.Id ?? Uoms.FirstOrDefault()?.Id ?? Guid.Empty;
        var res = await _api.SyncLegacyPriceListToV3Async(
            legalEntityId, branchId, SelectedPriceList.Id, SelectedPriceList.Code, SelectedPriceList.Name,
            Products.ToList(), fallbackUomId);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menyinkronkan Daftar Harga ke Pricing Engine V3.";
            return false;
        }
        StatusMessage = $"Sukses! {res.Value.SyncedItemCount} harga produk pada '{SelectedPriceList.Code}' telah di-PUBLISH ke Pricing Engine V3 (siap untuk Evaluasi Sales O2C & Simulator V3).";
        return true;
    }

    public async Task<bool> SimulatePricingV3Async()
    {
        if (SelectedPriceProduct is null || SimulateQty <= 0m)
        {
            SimulatedPriceResult = "Pilih Produk dan masukkan Qty Simulasi > 0.";
            return false;
        }

        var prodMatch = Products.FirstOrDefault(p => p.Id == SelectedPriceProduct.Id);
        var uomId = SelectedPriceUom?.Id
                    ?? (prodMatch is not null && prodMatch.BaseUomId != Guid.Empty ? prodMatch.BaseUomId : SelectedUom?.Id);
        if (!uomId.HasValue || uomId.Value == Guid.Empty)
        {
            SimulatedPriceResult = "Pilih Satuan (UOM) terlebih dahulu.";
            return false;
        }

        var leRes = await _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
        var leId = leRes.IsSuccess ? leRes.Value?.FirstOrDefault()?.Id : null;
        var brRes = leId.HasValue ? await _api.ListBranchesAsync(legalEntityId: leId.Value, suppressProblemBanner: true) : null;
        var brId = brRes is { IsSuccess: true } ? brRes.Value?.FirstOrDefault()?.Id : null;
        if (!leId.HasValue || !brId.HasValue)
        {
            SimulatedPriceResult = "Entitas/Cabang belum tersedia untuk simulasi harga V3.";
            return false;
        }

        var sim = await _api.SimulatePricingV3Async(leId.Value, brId.Value, null, SelectedPriceProduct.Id, uomId.Value, SimulateQty);
        if (!sim.IsSuccess || sim.Value is null)
        {
            SimulatedPriceResult = sim.Problem?.Detail ?? "Belum ada daftar harga V3 Published untuk produk ini.";
            StatusMessage = SimulatedPriceResult;
            return false;
        }

        var r = sim.Value;
        SimulatedPriceResult = $"[{r.SourceType}] Unit: {r.CurrencyCode} {r.UnitPrice:N0} | Diskon: {r.DiscountAmount:N0} | PPN: {r.TaxAmount:N0} | Net: {r.CurrencyCode} {r.NetAmount:N0}";
        StatusMessage = $"Simulasi Pricing V3 berhasil: {SimulatedPriceResult}";
        return true;
    }

    public async Task<bool> SimulatePromoV3Async()
    {
        if (SelectedPriceProduct is null || SimulateQty <= 0m)
        {
            SimulatedPromoResult = "Pilih Produk dan masukkan Qty Simulasi > 0.";
            return false;
        }

        var prodMatch = Products.FirstOrDefault(p => p.Id == SelectedPriceProduct.Id);
        var uomId = SelectedPriceUom?.Id
                    ?? (prodMatch is not null && prodMatch.BaseUomId != Guid.Empty ? prodMatch.BaseUomId : SelectedUom?.Id);
        if (!uomId.HasValue || uomId.Value == Guid.Empty)
        {
            SimulatedPromoResult = "Pilih Satuan (UOM) terlebih dahulu.";
            return false;
        }

        var leRes = await _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
        var leId = leRes.IsSuccess ? leRes.Value?.FirstOrDefault()?.Id : null;
        var brRes = leId.HasValue ? await _api.ListBranchesAsync(legalEntityId: leId.Value, suppressProblemBanner: true) : null;
        var brId = brRes is { IsSuccess: true } ? brRes.Value?.FirstOrDefault()?.Id : null;
        if (!leId.HasValue || !brId.HasValue)
        {
            SimulatedPromoResult = "Entitas/Cabang belum tersedia untuk simulasi promosi V3.";
            return false;
        }

        var unitPrice = NewItemUnitPrice > 0m ? NewItemUnitPrice : 25_000m;
        var sim = await _api.SimulatePromoCartV3Async(leId.Value, brId.Value, SelectedPriceProduct.Id, uomId.Value, SimulateQty, unitPrice);
        if (!sim.IsSuccess || sim.Value is null)
        {
            SimulatedPromoResult = sim.Problem?.Detail ?? "Simulasi Promo V3 gagal.";
            StatusMessage = SimulatedPromoResult;
            return false;
        }

        var r = sim.Value;
        SimulatedPromoResult = $"[PROMO-V3] Gross: {r.CurrencyCode} {r.GrossSubtotal:N0} | Diskon Promo: {r.TotalDiscount:N0} | Bonus Qty: {r.TotalBonusQty:N0} | Net: {r.CurrencyCode} {r.NetSubtotalBeforeTax:N0}";
        StatusMessage = $"Simulasi Promo V3 berhasil: {SimulatedPromoResult}";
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

    internal static void ReplaceCollection(ObservableCollection<LookupItemDto> target, IReadOnlyList<LookupItemDto>? source)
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
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private Guid _warehouseId;
    private Guid _productId;
    private LookupItemDto? _selectedWarehouse;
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
        RefreshBalancesCommand = new AsyncRelayCommand(RefreshTabAsync);
        LoadLookupsCommand = new AsyncRelayCommand(LoadLookupsAsync);
    }

    public bool CanOverrideNegativeStock { get; }
    public ObservableCollection<InventoryBalanceDto> Balances { get; } = [];
    public ObservableCollection<LookupItemDto> WarehouseLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];

    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }
    public Guid ProductId { get => _productId; set => SetProperty(ref _productId, value); }

    public LookupItemDto? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set
        {
            if (SetProperty(ref _selectedWarehouse, value) && value is not null)
                WarehouseId = value.Id;
        }
    }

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

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        if (warehouseId.HasValue && warehouseId.Value != Guid.Empty && WarehouseId == Guid.Empty)
        {
            WarehouseId = warehouseId.Value;
            SelectedWarehouse = WarehouseLookups.FirstOrDefault(w => w.Id == warehouseId.Value);
        }
    }

    public override async Task RefreshTabAsync()
    {
        await LoadLookupsAsync();
        await RefreshBalancesAsync();
    }

    public override Task PrimarySaveAsync() => PostReceiptAsync();

    public async Task LoadLookupsAsync()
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
                if (WarehouseId != Guid.Empty)
                    _selectedWarehouse = WarehouseLookups.FirstOrDefault(w => w.Id == WarehouseId);
                else if (WarehouseLookups.Count > 0)
                    SelectedWarehouse = WarehouseLookups[0];
                OnPropertyChanged(nameof(SelectedWarehouse));
            }

            if (prodTask.Result.IsSuccess && prodTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(ProductLookups, prodTask.Result.Value);
                if (ProductId != Guid.Empty)
                    _selectedProduct = ProductLookups.FirstOrDefault(p => p.Id == ProductId);
                else if (ProductLookups.Count > 0)
                    SelectedProduct = ProductLookups[0];
                OnPropertyChanged(nameof(SelectedProduct));
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> PostReceiptAsync()
    {
        if (WarehouseId == Guid.Empty || ProductId == Guid.Empty || Quantity <= 0m || UnitCost < 0m)
        {
            LastActionStatus = "Validasi gagal: Pilih Gudang, Produk, Quantity (>0), dan UnitCost (>=0).";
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
        await _syncLock.WaitAsync();
        IsLoading = true;
        try
        {
            var res = await _api.ListInventoryBalancesAsync(
                WarehouseId == Guid.Empty ? null : WarehouseId,
                ProductId == Guid.Empty ? null : ProductId);

            if (!res.IsSuccess || res.Value is null)
            {
                LastActionStatus = $"Gagal memuat saldo stok: {res.Problem?.Detail ?? "Unknown error"}";
                return;
            }

            var whMap = WarehouseLookups.ToDictionary(w => w.Id, w => w.DisplayLabel);
            var prodMap = ProductLookups.ToDictionary(p => p.Id, p => p.DisplayLabel);

            Balances.Clear();
            foreach (var b in res.Value)
            {
                whMap.TryGetValue(b.WarehouseId, out var whLabel);
                prodMap.TryGetValue(b.ProductId, out var prodLabel);
                Balances.Add(b with { WarehouseLabel = whLabel ?? "", ProductLabel = prodLabel ?? "" });
            }
            LastActionStatus = Balances.Count == 0 ? "Belum ada saldo stok." : $"Dimuat {Balances.Count} baris saldo stok.";
        }
        finally
        {
            IsLoading = false;
            _syncLock.Release();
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
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private Guid _legalEntityId;
    private Guid _branchId;
    private Guid _warehouseId;
    private Guid _supplierId;
    private Guid _productId;
    private decimal _quantity = 5m;
    private decimal _unitPrice = 100_000m;
    private PurchaseOrderSummaryDto? _selectedOrder;
    private LookupItemDto? _selectedLegalEntity;
    private LookupItemDto? _selectedBranch;
    private LookupItemDto? _selectedWarehouse;
    private LookupItemDto? _selectedSupplier;
    private LookupItemDto? _selectedProduct;
    private bool _isLoading;
    private string _statusMessage = "Siap membuat Purchase Order.";

    public ProcurementTabViewModel(NerpDesktopApiClient api, bool canApprovePo) : base("procurement", "Procurement (P2P)")
    {
        _api = api;
        CanApprovePo = canApprovePo;
        CreatePoCommand = new AsyncRelayCommand(() => CreatePoAsync());
        ApproveSelectedPoCommand = new AsyncRelayCommand(() => ApproveSelectedPoAsync(), () => CanApprovePo && SelectedOrder is not null);
        RefreshCommand = new AsyncRelayCommand(RefreshTabAsync);
    }

    public bool CanApprovePo { get; }
    public ObservableCollection<PurchaseOrderSummaryDto> PurchaseOrders { get; } = [];
    public ObservableCollection<LookupItemDto> LegalEntityLookups { get; } = [];
    public ObservableCollection<LookupItemDto> BranchLookups { get; } = [];
    public ObservableCollection<LookupItemDto> WarehouseLookups { get; } = [];
    public ObservableCollection<LookupItemDto> SupplierLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];

    public Guid LegalEntityId { get => _legalEntityId; set => SetProperty(ref _legalEntityId, value); }
    public Guid BranchId { get => _branchId; set => SetProperty(ref _branchId, value); }
    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }
    public Guid SupplierId { get => _supplierId; set => SetProperty(ref _supplierId, value); }
    public Guid ProductId { get => _productId; set => SetProperty(ref _productId, value); }

    public LookupItemDto? SelectedLegalEntity
    {
        get => _selectedLegalEntity;
        set { if (SetProperty(ref _selectedLegalEntity, value) && value is not null) LegalEntityId = value.Id; }
    }
    public LookupItemDto? SelectedBranch
    {
        get => _selectedBranch;
        set { if (SetProperty(ref _selectedBranch, value) && value is not null) BranchId = value.Id; }
    }
    public LookupItemDto? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set { if (SetProperty(ref _selectedWarehouse, value) && value is not null) WarehouseId = value.Id; }
    }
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

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        if (legalEntityId.HasValue && legalEntityId.Value != Guid.Empty && LegalEntityId == Guid.Empty)
        {
            LegalEntityId = legalEntityId.Value;
            SelectedLegalEntity = LegalEntityLookups.FirstOrDefault(x => x.Id == legalEntityId.Value);
        }
        if (branchId.HasValue && branchId.Value != Guid.Empty && BranchId == Guid.Empty)
        {
            BranchId = branchId.Value;
            SelectedBranch = BranchLookups.FirstOrDefault(x => x.Id == branchId.Value);
        }
        if (warehouseId.HasValue && warehouseId.Value != Guid.Empty && WarehouseId == Guid.Empty)
        {
            WarehouseId = warehouseId.Value;
            SelectedWarehouse = WarehouseLookups.FirstOrDefault(x => x.Id == warehouseId.Value);
        }
    }

    public override async Task RefreshTabAsync()
    {
        await LoadLookupsAsync();
        await RefreshAsync();
    }

    public override Task PrimarySaveAsync() => CreatePoAsync();

    public async Task LoadLookupsAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var leTask = _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
            var brTask = _api.ListBranchesAsync(suppressProblemBanner: true);
            var whTask = _api.ListWarehousesAsync(suppressProblemBanner: true);
            var supTask = _api.ListSupplierLookupsAsync();
            var prodTask = _api.ListProductLookupsAsync();
            await Task.WhenAll(leTask, brTask, whTask, supTask, prodTask);

            if (leTask.Result.IsSuccess && leTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(LegalEntityLookups, leTask.Result.Value);
                if (LegalEntityId != Guid.Empty) _selectedLegalEntity = LegalEntityLookups.FirstOrDefault(x => x.Id == LegalEntityId);
                else if (LegalEntityLookups.Count > 0) SelectedLegalEntity = LegalEntityLookups[0];
                OnPropertyChanged(nameof(SelectedLegalEntity));
            }
            if (brTask.Result.IsSuccess && brTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(BranchLookups, brTask.Result.Value);
                if (BranchId != Guid.Empty) _selectedBranch = BranchLookups.FirstOrDefault(x => x.Id == BranchId);
                else if (BranchLookups.Count > 0) SelectedBranch = BranchLookups[0];
                OnPropertyChanged(nameof(SelectedBranch));
            }
            if (whTask.Result.IsSuccess && whTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(WarehouseLookups, whTask.Result.Value);
                if (WarehouseId != Guid.Empty) _selectedWarehouse = WarehouseLookups.FirstOrDefault(x => x.Id == WarehouseId);
                else if (WarehouseLookups.Count > 0) SelectedWarehouse = WarehouseLookups[0];
                OnPropertyChanged(nameof(SelectedWarehouse));
            }
            if (supTask.Result.IsSuccess && supTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(SupplierLookups, supTask.Result.Value);
                if (SupplierId != Guid.Empty) _selectedSupplier = SupplierLookups.FirstOrDefault(x => x.Id == SupplierId);
                else if (SupplierLookups.Count > 0) SelectedSupplier = SupplierLookups[0];
                OnPropertyChanged(nameof(SelectedSupplier));
            }
            if (prodTask.Result.IsSuccess && prodTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(ProductLookups, prodTask.Result.Value);
                if (ProductId != Guid.Empty) _selectedProduct = ProductLookups.FirstOrDefault(x => x.Id == ProductId);
                else if (ProductLookups.Count > 0) SelectedProduct = ProductLookups[0];
                OnPropertyChanged(nameof(SelectedProduct));
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> CreatePoAsync()
    {
        if (LegalEntityId == Guid.Empty || BranchId == Guid.Empty || WarehouseId == Guid.Empty || SupplierId == Guid.Empty || ProductId == Guid.Empty || Quantity <= 0m)
        {
            StatusMessage = "Validasi gagal: Pilih Perusahaan, Cabang, Gudang, Supplier, Produk, dan Qty (>0).";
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

            var docNo = SelectedOrder.DocNumber;
            await RefreshAsync();
            StatusMessage = $"PO {docNo} berhasil di-approve.";
            return true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task RefreshAsync()
    {
        await _syncLock.WaitAsync();
        IsLoading = true;
        try
        {
            var res = await _api.ListPurchaseOrdersAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat daftar PO: {res.Problem?.Detail ?? "Unknown error"}";
                return;
            }

            var supMap = SupplierLookups.ToDictionary(s => s.Id, s => s.DisplayLabel);
            PurchaseOrders.Clear();
            foreach (var po in res.Value)
            {
                supMap.TryGetValue(po.SupplierId, out var supLabel);
                PurchaseOrders.Add(po with { SupplierLabel = supLabel ?? "" });
            }

            SelectedOrder = PurchaseOrders.FirstOrDefault();
            StatusMessage = PurchaseOrders.Count == 0 ? "Belum ada Purchase Order." : $"Dimuat {PurchaseOrders.Count} PO.";
        }
        finally
        {
            IsLoading = false;
            _syncLock.Release();
        }
    }
}

public sealed partial class SalesO2cTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private Guid _legalEntityId;
    private Guid _branchId;
    private Guid _warehouseId;
    private Guid _customerId;
    private Guid _priceListId;
    private Guid _productId;
    private decimal _quantity = 2m;
    private SalesOrderSummaryDto? _selectedOrder;
    private PaperFormat _selectedPaperFormat = PaperFormat.A4;
    private LookupItemDto? _selectedLegalEntity;
    private LookupItemDto? _selectedBranch;
    private LookupItemDto? _selectedWarehouse;
    private LookupItemDto? _selectedCustomer;
    private LookupItemDto? _selectedPriceList;
    private LookupItemDto? _selectedProduct;
    private bool _isLoading;
    private string _statusMessage = "Siap membuat Sales Order.";
    private string _lastPrintPreview = string.Empty;
    private string _commercialEvalSummary = "Orkestrasi V3: Pilih Perusahaan, Cabang, Produk, & Qty lalu klik Evaluasi Harga+Promo+PPN V3.";

    public SalesO2cTabViewModel(NerpDesktopApiClient api, bool canOverrideCredit, SensitiveActionModalState reasonModal)
        : base("sales", "Sales (O2C)")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanOverrideCredit = canOverrideCredit;
        CreateOrderCommand = new AsyncRelayCommand(() => CreateOrderAsync());
        EvaluateCommercialCartCommand = new AsyncRelayCommand(() => EvaluateCommercialCartV3Async());
        RefreshCommand = new AsyncRelayCommand(RefreshTabAsync);
        PreviewSelectedInvoiceCommand = new RelayCommand(PreviewSelectedOrderInvoice, () => SelectedOrder is not null);
        ReleaseCreditHoldCommand = new RelayCommand(() => { if (SelectedOrder is not null) RequestCreditOverride(SelectedOrder.Id); }, () => CanOverrideCredit && SelectedOrder is not null);
        InitializeEnterpriseO2cCommands();
    }

    public bool CanOverrideCredit { get; }
    public ObservableCollection<SalesOrderSummaryDto> SalesOrders { get; } = [];
    public ObservableCollection<LookupItemDto> LegalEntityLookups { get; } = [];
    public ObservableCollection<LookupItemDto> BranchLookups { get; } = [];
    public ObservableCollection<LookupItemDto> WarehouseLookups { get; } = [];
    public ObservableCollection<LookupItemDto> CustomerLookups { get; } = [];
    public ObservableCollection<LookupItemDto> PriceListLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];
    public IReadOnlyList<PaperFormat> PaperFormats { get; } = [PaperFormat.A4, PaperFormat.HalfA4];

    public Guid LegalEntityId { get => _legalEntityId; set => SetProperty(ref _legalEntityId, value); }
    public Guid BranchId { get => _branchId; set => SetProperty(ref _branchId, value); }
    public Guid WarehouseId { get => _warehouseId; set => SetProperty(ref _warehouseId, value); }
    public Guid CustomerId { get => _customerId; set => SetProperty(ref _customerId, value); }
    public Guid PriceListId { get => _priceListId; set => SetProperty(ref _priceListId, value); }
    public Guid ProductId { get => _productId; set => SetProperty(ref _productId, value); }

    public LookupItemDto? SelectedLegalEntity
    {
        get => _selectedLegalEntity;
        set { if (SetProperty(ref _selectedLegalEntity, value) && value is not null) LegalEntityId = value.Id; }
    }
    public LookupItemDto? SelectedBranch
    {
        get => _selectedBranch;
        set { if (SetProperty(ref _selectedBranch, value) && value is not null) BranchId = value.Id; }
    }
    public LookupItemDto? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set { if (SetProperty(ref _selectedWarehouse, value) && value is not null) WarehouseId = value.Id; }
    }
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

    public decimal Quantity { get => _quantity; set => SetProperty(ref _quantity, value); }
    public PaperFormat SelectedPaperFormat { get => _selectedPaperFormat; set => SetProperty(ref _selectedPaperFormat, value); }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string LastPrintPreview { get => _lastPrintPreview; private set => SetProperty(ref _lastPrintPreview, value); }
    public string CommercialEvalSummary { get => _commercialEvalSummary; private set => SetProperty(ref _commercialEvalSummary, value); }

    public SalesOrderSummaryDto? SelectedOrder
    {
        get => _selectedOrder;
        set
        {
            if (SetProperty(ref _selectedOrder, value))
            {
                PreviewSelectedInvoiceCommand.RaiseCanExecuteChanged();
                ReleaseCreditHoldCommand.RaiseCanExecuteChanged();
                RaiseEnterpriseSelectionChanged();
            }
        }
    }

    public AsyncRelayCommand CreateOrderCommand { get; }
    public AsyncRelayCommand EvaluateCommercialCartCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand PreviewSelectedInvoiceCommand { get; }
    public RelayCommand ReleaseCreditHoldCommand { get; }

    public async Task<bool> EvaluateCommercialCartV3Async()
    {
        var draftLines = await ResolveActiveCartDraftLinesAsync();
        if (LegalEntityId == Guid.Empty || BranchId == Guid.Empty || draftLines.Count == 0)
        {
            CommercialEvalSummary = "Validasi: Pilih Perusahaan, Cabang, Produk, dan Qty (>0) untuk evaluasi V3.";
            return false;
        }

        var eval = await _api.EvaluateSalesCartMultiLineV3Async(LegalEntityId, BranchId, CustomerId == Guid.Empty ? null : CustomerId, draftLines);
        if (!eval.IsSuccess || eval.Value is null)
        {
            var isNotFound = string.Equals(eval.Problem?.Title, "SALES_PRICE_NOT_FOUND", StringComparison.OrdinalIgnoreCase)
                             || (eval.Problem?.Detail?.Contains("No published price list", StringComparison.OrdinalIgnoreCase) ?? false);
            CommercialEvalSummary = isNotFound
                ? "SALES_PRICE_NOT_FOUND: Harga produk belum dipublikasikan di Pricing Engine V3. Buka Master Data -> Daftar Harga lalu klik '1-Klik Sinkron & Publish ke Pricing V3', atau atur di menu Pricing & Promo V3 (Alt+P)."
                : (eval.Problem?.Detail ?? "Evaluasi Harga+Promo+PPN V3 gagal.");
            StatusMessage = CommercialEvalSummary;
            return false;
        }

        var r = eval.Value;
        LastEvaluatedCartId = r.CartId;
        LastEvaluatedCartRevision = r.CartRevision;
        CommercialEvalSummary = $"[SPI-V3 Rev {r.CartRevision} | {draftLines.Count} Item] Gross: {r.CurrencyCode} {r.GrossSubtotal:N0} | Promo: -{r.TotalDiscount:N0} | DPP: {r.TaxableBase:N0} | PPN: +{r.TotalTax:N0} | Net Payable: {r.CurrencyCode} {r.NetPayable:N0} | Bonus: {r.TotalBonusQty:N0}";
        StatusMessage = CommercialEvalSummary;
        return true;
    }

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        if (legalEntityId.HasValue && legalEntityId.Value != Guid.Empty && LegalEntityId == Guid.Empty)
        {
            LegalEntityId = legalEntityId.Value;
            SelectedLegalEntity = LegalEntityLookups.FirstOrDefault(x => x.Id == legalEntityId.Value);
        }
        if (branchId.HasValue && branchId.Value != Guid.Empty && BranchId == Guid.Empty)
        {
            BranchId = branchId.Value;
            SelectedBranch = BranchLookups.FirstOrDefault(x => x.Id == branchId.Value);
        }
        if (warehouseId.HasValue && warehouseId.Value != Guid.Empty && WarehouseId == Guid.Empty)
        {
            WarehouseId = warehouseId.Value;
            SelectedWarehouse = WarehouseLookups.FirstOrDefault(x => x.Id == warehouseId.Value);
        }
    }

    public override async Task RefreshTabAsync()
    {
        await LoadLookupsAsync();
        await RefreshAsync();
    }

    public override Task PrimarySaveAsync() => CreateOrderAsync();

    public async Task LoadLookupsAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var leTask = _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
            var brTask = _api.ListBranchesAsync(suppressProblemBanner: true);
            var whTask = _api.ListWarehousesAsync(suppressProblemBanner: true);
            var custTask = _api.ListCustomerLookupsAsync();
            var plTask = _api.ListPriceListLookupsAsync();
            var prodTask = _api.ListProductLookupsAsync();
            await Task.WhenAll(leTask, brTask, whTask, custTask, plTask, prodTask);

            if (leTask.Result.IsSuccess && leTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(LegalEntityLookups, leTask.Result.Value);
                if (LegalEntityId != Guid.Empty) _selectedLegalEntity = LegalEntityLookups.FirstOrDefault(x => x.Id == LegalEntityId);
                else if (LegalEntityLookups.Count > 0) SelectedLegalEntity = LegalEntityLookups[0];
                OnPropertyChanged(nameof(SelectedLegalEntity));
            }
            if (brTask.Result.IsSuccess && brTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(BranchLookups, brTask.Result.Value);
                if (BranchId != Guid.Empty) _selectedBranch = BranchLookups.FirstOrDefault(x => x.Id == BranchId);
                else if (BranchLookups.Count > 0) SelectedBranch = BranchLookups[0];
                OnPropertyChanged(nameof(SelectedBranch));
            }
            if (whTask.Result.IsSuccess && whTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(WarehouseLookups, whTask.Result.Value);
                if (WarehouseId != Guid.Empty) _selectedWarehouse = WarehouseLookups.FirstOrDefault(x => x.Id == WarehouseId);
                else if (WarehouseLookups.Count > 0) SelectedWarehouse = WarehouseLookups[0];
                OnPropertyChanged(nameof(SelectedWarehouse));
            }
            if (custTask.Result.IsSuccess && custTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(CustomerLookups, custTask.Result.Value);
                if (CustomerId != Guid.Empty) _selectedCustomer = CustomerLookups.FirstOrDefault(x => x.Id == CustomerId);
                else if (CustomerLookups.Count > 0) SelectedCustomer = CustomerLookups[0];
                OnPropertyChanged(nameof(SelectedCustomer));
            }
            if (plTask.Result.IsSuccess && plTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(PriceListLookups, plTask.Result.Value);
                if (PriceListId != Guid.Empty) _selectedPriceList = PriceListLookups.FirstOrDefault(x => x.Id == PriceListId);
                else if (PriceListLookups.Count > 0) SelectedPriceList = PriceListLookups[0];
                OnPropertyChanged(nameof(SelectedPriceList));
            }
            if (prodTask.Result.IsSuccess && prodTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(ProductLookups, prodTask.Result.Value);
                if (ProductId != Guid.Empty) _selectedProduct = ProductLookups.FirstOrDefault(x => x.Id == ProductId);
                else if (ProductLookups.Count > 0) SelectedProduct = ProductLookups[0];
                OnPropertyChanged(nameof(SelectedProduct));
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> CreateOrderAsync()
    {
        var hasCart = CartLines.Count > 0;
        if (LegalEntityId == Guid.Empty || BranchId == Guid.Empty || WarehouseId == Guid.Empty || CustomerId == Guid.Empty || PriceListId == Guid.Empty || (!hasCart && (ProductId == Guid.Empty || Quantity <= 0m)))
        {
            StatusMessage = "Validasi gagal: Pilih Perusahaan, Cabang, Gudang, Customer, Price List, Produk, dan Qty (>0).";
            return false;
        }

        IsLoading = true;
        try
        {
            bool ok;
            string? errDetail;
            if (hasCart)
            {
                var multiRes = await _api.CreateSalesOrderMultiLineAsync(LegalEntityId, BranchId, WarehouseId, CustomerId, PriceListId,
                    CartLines.Select(c => new SalesCartDraftLineInput(c.ProductId, c.UomId, c.Quantity, c.DiscountPercent)).ToList());
                ok = multiRes.IsSuccess;
                errDetail = multiRes.Problem?.Detail;
            }
            else
            {
                var singleRes = await _api.CreateSalesOrderAsync(LegalEntityId, BranchId, WarehouseId, CustomerId, PriceListId, ProductId, Quantity);
                ok = singleRes.IsSuccess;
                errDetail = singleRes.Problem?.Detail;
            }
            if (!ok)
            {
                StatusMessage = $"Gagal buat Sales Order: {errDetail}";
                return false;
            }

            if (hasCart) CartLines.Clear();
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
        await _syncLock.WaitAsync();
        IsLoading = true;
        try
        {
            var res = await _api.ListSalesOrdersAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat daftar Sales Order: {res.Problem?.Detail ?? "Unknown error"}";
                return;
            }

            var custMap = CustomerLookups.ToDictionary(c => c.Id, c => c.DisplayLabel);
            SalesOrders.Clear();
            foreach (var so in res.Value)
            {
                custMap.TryGetValue(so.CustomerId, out var custLabel);
                SalesOrders.Add(so with { CustomerLabel = custLabel ?? "" });
            }

            SelectedOrder = SalesOrders.FirstOrDefault();
            await RefreshEnterpriseO2cCoreAsync(custMap);
            StatusMessage = SalesOrders.Count == 0
                ? "Belum ada Sales Order."
                : $"Dimuat {SalesOrders.Count} SO, {Quotations.Count} Quotation, {Deliveries.Count} DO, {Invoices.Count} Invoice, {Returns.Count} Retur.";
        }
        finally
        {
            IsLoading = false;
            _syncLock.Release();
        }
    }

    public void PreviewSelectedOrderInvoice()
    {
        if (SelectedOrder is null) return;
        var net = SelectedOrder.TotalAmount;
        var ppn = Math.Round(net * 0.11m, 2, MidpointRounding.AwayFromZero);
        var companyLabel = SelectedLegalEntity?.Name ?? "NERP Enterprise V3 Distributor";
        var customerLabel = SelectedOrder.CustomerDisplay;
        BuildA4InvoicePreview(
            companyLabel,
            SelectedOrder.DocNumber,
            customerLabel,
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
    private readonly SemaphoreSlim _syncLock = new(1, 1);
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
    private LookupItemDto? _selectedLegalEntity;
    private LookupItemDto? _selectedDebitAccount;
    private LookupItemDto? _selectedCreditAccount;
    private FiscalPeriodDto? _selectedFiscalPeriod;

    public FinanceGlTabViewModel(NerpDesktopApiClient api, bool canReopenPeriod, SensitiveActionModalState reasonModal)
        : base("finance", "Finance & GL")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanReopenPeriod = canReopenPeriod;
        PostJournalCommand = new AsyncRelayCommand(() => PostJournalAsync());
        LoadTrialBalanceCommand = new AsyncRelayCommand(RefreshTabAsync);
        ReopenSelectedPeriodCommand = new RelayCommand(
            () => { if (SelectedFiscalPeriod is not null) RequestPeriodReopen(SelectedFiscalPeriod.Id); },
            () => CanReopenPeriod && SelectedFiscalPeriod is not null);
        SaveUsdRateCommand = new AsyncRelayCommand(SaveUsdRateAsync);
        RunDepreciationCommand = new AsyncRelayCommand(RunMonthlyDepreciationAsync);
    }

    public bool CanReopenPeriod { get; }
    public ObservableCollection<TrialBalanceRowDto> TrialBalanceRows { get; } = [];
    public ObservableCollection<LookupItemDto> LegalEntityLookups { get; } = [];
    public ObservableCollection<LookupItemDto> AccountLookups { get; } = [];
    public ObservableCollection<FiscalPeriodDto> FiscalPeriods { get; } = [];
    public ObservableCollection<FinExchangeRateDto> ExchangeRates { get; } = [];
    public ObservableCollection<FinBankStatementDto> BankStatements { get; } = [];
    public ObservableCollection<FinPettyCashDto> PettyCashVouchers { get; } = [];
    public ObservableCollection<FinFixedAssetDto> FixedAssets { get; } = [];
    public ObservableCollection<FinBudgetDto> Budgets { get; } = [];
    public ObservableCollection<FinClosingChecklistDto> ClosingChecklists { get; } = [];

    private decimal _newUsdRate = 16_250m;
    private string _cashFlowSummaryText = "Arus Kas (PSAK 2): Tekan F5 untuk memuat ringkasan Operating / Investing / Financing.";
    public decimal NewUsdRate { get => _newUsdRate; set => SetProperty(ref _newUsdRate, value); }
    public string CashFlowSummaryText { get => _cashFlowSummaryText; private set => SetProperty(ref _cashFlowSummaryText, value); }

    public Guid LegalEntityId { get => _legalEntityId; set => SetProperty(ref _legalEntityId, value); }
    public Guid DebitAccountId { get => _debitAccountId; set => SetProperty(ref _debitAccountId, value); }
    public Guid CreditAccountId { get => _creditAccountId; set => SetProperty(ref _creditAccountId, value); }

    public LookupItemDto? SelectedLegalEntity
    {
        get => _selectedLegalEntity;
        set
        {
            if (SetProperty(ref _selectedLegalEntity, value) && value is not null)
            {
                LegalEntityId = value.Id;
                _ = LoadAccountsAndPeriodsAsync();
            }
        }
    }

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

    public FiscalPeriodDto? SelectedFiscalPeriod
    {
        get => _selectedFiscalPeriod;
        set
        {
            if (SetProperty(ref _selectedFiscalPeriod, value))
                ReopenSelectedPeriodCommand.RaiseCanExecuteChanged();
        }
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
    public RelayCommand ReopenSelectedPeriodCommand { get; }
    public AsyncRelayCommand SaveUsdRateCommand { get; }
    public AsyncRelayCommand RunDepreciationCommand { get; }

    public override void ApplyOrganizationContext(Guid? legalEntityId, Guid? branchId, Guid? warehouseId)
    {
        if (legalEntityId.HasValue && legalEntityId.Value != Guid.Empty && LegalEntityId == Guid.Empty)
        {
            LegalEntityId = legalEntityId.Value;
            _selectedLegalEntity = LegalEntityLookups.FirstOrDefault(x => x.Id == legalEntityId.Value);
            OnPropertyChanged(nameof(SelectedLegalEntity));
        }
    }

    public override async Task RefreshTabAsync()
    {
        await LoadLookupsAsync();
        await LoadTrialBalanceAsync();
        await RefreshEnterpriseFinanceAsync();
    }

    public override Task PrimarySaveAsync() => PostJournalAsync();

    public async Task LoadLookupsAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var leRes = await _api.ListLegalEntitiesAsync(suppressProblemBanner: true);
            if (leRes.IsSuccess && leRes.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(LegalEntityLookups, leRes.Value);
                if (LegalEntityId != Guid.Empty)
                    _selectedLegalEntity = LegalEntityLookups.FirstOrDefault(x => x.Id == LegalEntityId);
                else if (LegalEntityLookups.Count > 0)
                {
                    _selectedLegalEntity = LegalEntityLookups[0];
                    LegalEntityId = _selectedLegalEntity.Id;
                }
                OnPropertyChanged(nameof(SelectedLegalEntity));
            }
        }
        finally
        {
            _syncLock.Release();
        }

        await LoadAccountsAndPeriodsAsync();
    }

    private async Task LoadAccountsAndPeriodsAsync()
    {
        if (LegalEntityId == Guid.Empty) return;

        await _syncLock.WaitAsync();
        try
        {
            var accTask = _api.ListAccountLookupsAsync(LegalEntityId);
            var perTask = _api.ListFiscalPeriodsAsync(LegalEntityId);
            await Task.WhenAll(accTask, perTask);

            if (accTask.Result.IsSuccess && accTask.Result.Value is not null)
            {
                MasterDataTabViewModel.ReplaceCollection(AccountLookups, accTask.Result.Value);
                if (DebitAccountId != Guid.Empty) _selectedDebitAccount = AccountLookups.FirstOrDefault(a => a.Id == DebitAccountId);
                else if (AccountLookups.Count > 0) SelectedDebitAccount = AccountLookups[0];
                OnPropertyChanged(nameof(SelectedDebitAccount));

                if (CreditAccountId != Guid.Empty) _selectedCreditAccount = AccountLookups.FirstOrDefault(a => a.Id == CreditAccountId);
                else if (AccountLookups.Count > 1) SelectedCreditAccount = AccountLookups[1];
                OnPropertyChanged(nameof(SelectedCreditAccount));
            }

            if (perTask.Result.IsSuccess && perTask.Result.Value is not null)
            {
                FiscalPeriods.Clear();
                foreach (var p in perTask.Result.Value) FiscalPeriods.Add(p);
                SelectedFiscalPeriod = FiscalPeriods.FirstOrDefault();
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> PostJournalAsync(DateTimeOffset? postingDateUtc = null)
    {
        if (LegalEntityId == Guid.Empty || DebitAccountId == Guid.Empty || CreditAccountId == Guid.Empty)
        {
            StatusMessage = "Validasi gagal: Pilih Perusahaan, Akun Debit, dan Akun Kredit.";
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

        await _syncLock.WaitAsync();
        IsLoading = true;
        try
        {
            var res = await _api.GetTrialBalanceAsync(LegalEntityId);
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = $"Gagal memuat Trial Balance: {res.Problem?.Detail ?? "Unknown error"}";
                return;
            }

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
            _syncLock.Release();
        }
    }

    public void RequestPeriodReopen(Guid periodId)
    {
        if (!CanReopenPeriod) return;
        _reasonModal.Open("Konfirmasi Reopen Fiscal Period (finance:period:reopen)", async reason =>
        {
            await _api.ReopenFiscalPeriodAsync(periodId, reason);
            await LoadAccountsAndPeriodsAsync();
        });
    }

    public async Task RefreshEnterpriseFinanceAsync()
    {
        var fxRes = await _api.ListFinanceExchangeRatesAsync();
        if (fxRes.IsSuccess && fxRes.Value is not null)
        {
            ExchangeRates.Clear();
            foreach (var r in fxRes.Value) ExchangeRates.Add(r);
        }

        if (LegalEntityId == Guid.Empty) return;

        var cfRes = await _api.GetFinanceCashFlowAsync(LegalEntityId);
        if (cfRes.IsSuccess && cfRes.Value is not null)
        {
            var cf = cfRes.Value;
            CashFlowSummaryText = $"Arus Kas (PSAK 2) — Operating: {cf.OperatingCashFlow:N0} | Investing: {cf.InvestingCashFlow:N0} | Financing: {cf.FinancingCashFlow:N0} | Ending Cash: {cf.EndingCashBalance:N0}";
        }

        var bsRes = await _api.ListFinanceBankStatementsAsync(LegalEntityId);
        if (bsRes.IsSuccess && bsRes.Value is not null) { BankStatements.Clear(); foreach (var s in bsRes.Value) BankStatements.Add(s); }

        var pcRes = await _api.ListFinancePettyCashAsync(LegalEntityId);
        if (pcRes.IsSuccess && pcRes.Value is not null) { PettyCashVouchers.Clear(); foreach (var v in pcRes.Value) PettyCashVouchers.Add(v); }

        var faRes = await _api.ListFinanceFixedAssetsAsync(LegalEntityId);
        if (faRes.IsSuccess && faRes.Value is not null) { FixedAssets.Clear(); foreach (var a in faRes.Value) FixedAssets.Add(a); }

        var bgRes = await _api.ListFinanceBudgetsAsync(LegalEntityId);
        if (bgRes.IsSuccess && bgRes.Value is not null) { Budgets.Clear(); foreach (var b in bgRes.Value) Budgets.Add(b); }

        var clRes = await _api.ListFinancePeriodClosingsAsync(LegalEntityId);
        if (clRes.IsSuccess && clRes.Value is not null) { ClosingChecklists.Clear(); foreach (var c in clRes.Value) ClosingChecklists.Add(c); }
    }

    public async Task SaveUsdRateAsync()
    {
        var res = await _api.UpsertFinanceExchangeRateAsync("USD", "IDR", 1, DateOnly.FromDateTime(DateTime.UtcNow), NewUsdRate);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal menyimpan kurs USD/IDR."; return; }
        await RefreshEnterpriseFinanceAsync();
        StatusMessage = $"Kurs BI USD -> IDR ({NewUsdRate:N2}) berhasil disimpan.";
    }

    public async Task RunMonthlyDepreciationAsync()
    {
        if (LegalEntityId == Guid.Empty || SelectedFiscalPeriod is null)
        {
            StatusMessage = "Pilih Perusahaan dan Periode Fiskal terlebih dahulu.";
            return;
        }
        var res = await _api.RunFinanceMonthlyDepreciationAsync(LegalEntityId, SelectedFiscalPeriod.Id);
        if (!res.IsSuccess) { StatusMessage = res.Problem?.Detail ?? "Gagal menjalankan penyusutan bulanan."; return; }
        await RefreshTabAsync();
        StatusMessage = $"Penyusutan bulanan (PSAK 16) untuk periode '{SelectedFiscalPeriod.Code}' selesai diposting ke GL.";
    }
}

public sealed class IndonesiaTaxTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private string _companyName;
    private string _lastCoretaxCsv = string.Empty;
    private string _lastCoretaxXml = string.Empty;
    private string _lastA4Preview = string.Empty;
    private string _statusMessage = "Siap mengelola Aturan Pajak PPN/PPh, menerbitkan Faktur Pajak & ekspor Coretax.";

    // Tax rule form
    private string _ruleCode = "PPN-12-DPP";
    private string _ruleName = "PPN 12% DPP Nilai Lain (11/12)";
    private string _selectedTaxRuleType = "PpnDppNilaiLain";
    private decimal _ruleRatePercent = 12m;
    private decimal _ruleDppNumerator = 11m;
    private decimal _ruleDppDenominator = 12m;

    // Faktur Pajak form
    private string _nsfpNumber = "010.001-26.00000001";
    private string _sourceInvoiceNumber = "INV-2026-0001";
    private string _sellerNpwp = "01.111.222.3-444.000";
    private string _buyerNpwp = "02.555.666.7-888.000";
    private string _buyerName = string.Empty;
    private decimal _taxBaseAmount = 12_000_000m;
    private string _pphRuleCode = string.Empty;

    public IndonesiaTaxTabViewModel(NerpDesktopApiClient api, string companyName) : base("tax", "Pajak & Coretax")
    {
        _api = api;
        _companyName = string.IsNullOrWhiteSpace(companyName) ? "NERP Enterprise V3" : companyName;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        CreateTaxRuleCommand = new AsyncRelayCommand(() => CreateTaxRuleFromFormAsync());
        SeedDefaultTaxRulesCommand = new AsyncRelayCommand(() => SeedDefaultTaxRulesAsync());
        IssueFakturCommand = new AsyncRelayCommand(() => IssueFakturFromFormAsync());
        ExportCoretaxCommand = new AsyncRelayCommand(() => ExportCoretaxAsync());
    }

    public ObservableCollection<TaxRuleDto> TaxRules { get; } = [];
    public ObservableCollection<TaxInvoiceDto> IssuedInvoices { get; } = [];
    public IReadOnlyList<string> TaxRuleTypes { get; } = ["PpnStandard", "PpnDppNilaiLain", "Pph22", "Pph23"];

    public string LastCoretaxCsv { get => _lastCoretaxCsv; private set => SetProperty(ref _lastCoretaxCsv, value); }
    public string LastCoretaxXml { get => _lastCoretaxXml; private set => SetProperty(ref _lastCoretaxXml, value); }
    public string LastA4Preview { get => _lastA4Preview; private set => SetProperty(ref _lastA4Preview, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public string RuleCode { get => _ruleCode; set => SetProperty(ref _ruleCode, value); }
    public string RuleName { get => _ruleName; set => SetProperty(ref _ruleName, value); }
    public string SelectedTaxRuleType { get => _selectedTaxRuleType; set => SetProperty(ref _selectedTaxRuleType, value); }
    public decimal RuleRatePercent { get => _ruleRatePercent; set => SetProperty(ref _ruleRatePercent, value); }
    public decimal RuleDppNumerator { get => _ruleDppNumerator; set => SetProperty(ref _ruleDppNumerator, value); }
    public decimal RuleDppDenominator { get => _ruleDppDenominator; set => SetProperty(ref _ruleDppDenominator, value); }

    public string NsfpNumber { get => _nsfpNumber; set => SetProperty(ref _nsfpNumber, value); }
    public string SourceInvoiceNumber { get => _sourceInvoiceNumber; set => SetProperty(ref _sourceInvoiceNumber, value); }
    public string SellerNpwp { get => _sellerNpwp; set => SetProperty(ref _sellerNpwp, value); }
    public string BuyerNpwp { get => _buyerNpwp; set => SetProperty(ref _buyerNpwp, value); }
    public string BuyerName { get => _buyerName; set => SetProperty(ref _buyerName, value); }
    public decimal TaxBaseAmount { get => _taxBaseAmount; set => SetProperty(ref _taxBaseAmount, value); }
    public string PphRuleCode { get => _pphRuleCode; set => SetProperty(ref _pphRuleCode, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CreateTaxRuleCommand { get; }
    public AsyncRelayCommand SeedDefaultTaxRulesCommand { get; }
    public AsyncRelayCommand IssueFakturCommand { get; }
    public AsyncRelayCommand ExportCoretaxCommand { get; }

    public override Task RefreshTabAsync() => RefreshAsync();
    public override Task PrimarySaveAsync() => IssueFakturFromFormAsync();

    public async Task RefreshAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            var ruleTask = _api.ListTaxRulesAsync();
            var invTask = _api.ListTaxInvoicesAsync();
            await Task.WhenAll(ruleTask, invTask);

            var errors = new List<string>();
            if (ruleTask.Result.IsSuccess && ruleTask.Result.Value is not null)
            {
                TaxRules.Clear();
                foreach (var r in ruleTask.Result.Value) TaxRules.Add(r);
            }
            else if (!ruleTask.Result.IsSuccess) errors.Add($"Aturan Pajak: {ruleTask.Result.Problem?.Detail ?? "gagal"}");

            if (invTask.Result.IsSuccess && invTask.Result.Value is not null)
            {
                IssuedInvoices.Clear();
                foreach (var inv in invTask.Result.Value) IssuedInvoices.Add(inv);
            }
            else if (!invTask.Result.IsSuccess) errors.Add($"Faktur Pajak: {invTask.Result.Problem?.Detail ?? "gagal"}");

            StatusMessage = errors.Count > 0
                ? $"Data Pajak dimuat sebagian (error: {string.Join("; ", errors)})"
                : $"Dimuat {TaxRules.Count} aturan pajak dan {IssuedInvoices.Count} Faktur Pajak.";
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<bool> SeedDefaultTaxRulesAsync()
    {
        var r1 = await _api.CreateTaxRuleAsync("PPN-12-DPP", "PPN 12% DPP Nilai Lain (11/12)", 1, 12m, 11m, 12m, new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), null);
        var r2 = await _api.CreateTaxRuleAsync("PPH-23", "PPh 23 Jasa 2%", 3, 2m, 1m, 1m, new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), null);
        await RefreshAsync();
        StatusMessage = r1.IsSuccess || r2.IsSuccess
            ? "Aturan pajak default Indonesia (PPN 12% DPP 11/12 & PPh 23 2%) siap digunakan."
            : $"Gagal membuat aturan pajak default: {r1.Problem?.Detail ?? r2.Problem?.Detail}";
        return r1.IsSuccess || r2.IsSuccess;
    }

    public async Task<bool> CreateTaxRuleFromFormAsync()
    {
        if (string.IsNullOrWhiteSpace(RuleCode) || string.IsNullOrWhiteSpace(RuleName))
        {
            StatusMessage = "Kode dan Nama aturan pajak wajib diisi.";
            return false;
        }

        var taxTypeInt = SelectedTaxRuleType switch
        {
            "PpnStandard" => 0,
            "PpnDppNilaiLain" => 1,
            "Pph22" => 2,
            "Pph23" => 3,
            _ => 1
        };

        var res = await _api.CreateTaxRuleAsync(
            RuleCode.Trim(),
            RuleName.Trim(),
            taxTypeInt,
            RuleRatePercent,
            RuleDppNumerator,
            RuleDppDenominator,
            new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            null);

        if (!res.IsSuccess)
        {
            StatusMessage = $"Gagal simpan aturan pajak: {res.Problem?.Detail}";
            return false;
        }

        await RefreshAsync();
        StatusMessage = $"Aturan pajak '{RuleCode.Trim()}' berhasil disimpan.";
        return true;
    }

    public async Task<bool> IssueFakturFromFormAsync()
    {
        if (string.IsNullOrWhiteSpace(NsfpNumber) || string.IsNullOrWhiteSpace(SourceInvoiceNumber) || string.IsNullOrWhiteSpace(BuyerName) || TaxBaseAmount <= 0m)
        {
            StatusMessage = "Validasi gagal: NSFP, No. Invoice, Nama Pembeli, dan DPP (>0) wajib diisi.";
            return false;
        }

        var issued = await IssueAndPreviewFakturPajakAsync(
            NsfpNumber.Trim(),
            SourceInvoiceNumber.Trim(),
            SellerNpwp.Trim(),
            BuyerNpwp.Trim(),
            BuyerName.Trim(),
            TaxBaseAmount,
            DateTimeOffset.UtcNow,
            string.IsNullOrWhiteSpace(PphRuleCode) ? null : PphRuleCode.Trim());

        if (issued is null)
        {
            StatusMessage = "Gagal menerbitkan Faktur Pajak. Pastikan aturan PPN aktif telah dibuat (klik 1-Klik Aturan Default).";
            return false;
        }

        StatusMessage = $"Faktur Pajak {issued.NsfpNumber} terbit: DPP Nilai Lain {issued.DppNilaiLainAmount:N0}, PPN {issued.PpnAmount:N0}, Total {issued.TotalPayableAmount:N0}.";
        return true;
    }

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
        {
            StatusMessage = $"Gagal ekspor Coretax: {csv.Problem?.Detail ?? xml.Problem?.Detail}";
            return false;
        }

        LastCoretaxCsv = csv.Value ?? string.Empty;
        LastCoretaxXml = xml.Value ?? string.Empty;
        LastA4Preview = $"=== CORETAX CSV ===\n{LastCoretaxCsv}\n=== CORETAX XML ===\n{LastCoretaxXml}";
        StatusMessage = "Ekspor Coretax CSV & XML berhasil dibuat.";
        return true;
    }
}
