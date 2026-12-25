using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class PricingPromoTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    private LookupItemDto? _selectedLegalEntity;
    private LookupItemDto? _selectedBranch;
    private LookupItemDto? _selectedCustomer;
    private LookupItemDto? _selectedProduct;
    private LookupItemDto? _selectedUom;

    private PricingV3PriceListSummaryDto? _selectedPriceListV3;
    private Guid _activeDraftVersionId;
    private string _newPlCode = string.Empty;
    private string _newPlName = string.Empty;
    private decimal _newLineUnitPrice = 25_000m;
    private decimal _newLineMinQty = 1m;
    private string _selectedAssignScope = "GENERAL";

    private PromoCampaignSummaryDto? _selectedCampaign;
    private PromoV3SummaryDto? _selectedPromotion;
    private Guid _activePromoDraftVersionId;
    private string _newCampaignCode = string.Empty;
    private string _newCampaignName = string.Empty;
    private string _newPromoCode = string.Empty;
    private string _newPromoName = string.Empty;
    private string _selectedPromoType = "PERCENTAGE";
    private decimal _promoDiscountPercent = 10m;
    private decimal _promoDiscountAmount;
    private bool _promoIsStackable;
    private string _promoReviewReason = "Disetujui untuk rilis komersial";

    private decimal _budgetMaxAmount = 10_000_000m;
    private int _budgetMaxRedemptions = 500;
    private int _budgetPerCustomerLimit = 5;

    private decimal _simulateQty = 2m;
    private string _simPriceResult = "Pilih Produk & Qty lalu klik Simulasi Harga V3.";
    private string _simPromoResult = "Pilih Produk & Qty lalu klik Simulasi Promo V3.";
    private string _statusMessage = "Siap mengelola Pricing Engine V3 & Promotion Engine V3.";
    private bool _isLoading;

    public PricingPromoTabViewModel(NerpDesktopApiClient api)
        : base("pricing-promo", "Pricing & Promo V3")
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        CreatePriceListV3Command = new AsyncRelayCommand(() => CreatePriceListV3Async());
        AddPricingLineCommand = new AsyncRelayCommand(() => AddPricingLineAsync());
        AssignPriceListCommand = new AsyncRelayCommand(() => AssignPriceListAsync());
        PublishPriceListCommand = new AsyncRelayCommand(() => PublishPriceListAsync());
        CreateCampaignCommand = new AsyncRelayCommand(() => CreateCampaignAsync());
        CreatePromoDraftCommand = new AsyncRelayCommand(() => CreatePromoDraftAsync());
        AddPromoRuleAndBenefitCommand = new AsyncRelayCommand(() => AddPromoRuleAndBenefitAsync());
        SubmitPromoCommand = new AsyncRelayCommand(() => SubmitPromoAsync());
        ApprovePromoCommand = new AsyncRelayCommand(() => ReviewPromoAsync(true));
        PublishPromoCommand = new AsyncRelayCommand(() => PublishPromoAsync(false));
        EmergencyPublishPromoCommand = new AsyncRelayCommand(() => PublishPromoAsync(true));
        SavePromoBudgetCommand = new AsyncRelayCommand(() => SavePromoBudgetAsync());
        SimulatePricingCommand = new AsyncRelayCommand(() => SimulatePricingAsync());
        SimulatePromoCommand = new AsyncRelayCommand(() => SimulatePromoAsync());
    }

    public ObservableCollection<LookupItemDto> LegalEntityLookups { get; } = [];
    public ObservableCollection<LookupItemDto> BranchLookups { get; } = [];
    public ObservableCollection<LookupItemDto> CustomerLookups { get; } = [];
    public ObservableCollection<LookupItemDto> ProductLookups { get; } = [];
    public ObservableCollection<ProductSummaryDto> Products { get; } = [];
    public ObservableCollection<LookupItemDto> UomLookups { get; } = [];

    public ObservableCollection<PricingV3PriceListSummaryDto> PriceListsV3 { get; } = [];
    public ObservableCollection<PromoCampaignSummaryDto> Campaigns { get; } = [];
    public ObservableCollection<PromoV3SummaryDto> Promotions { get; } = [];

    public IReadOnlyList<string> AssignScopes { get; } = ["GENERAL", "BRANCH", "CUSTOMER"];
    public IReadOnlyList<string> PromoTypes { get; } = ["PERCENTAGE", "FIXED_AMOUNT"];

    public LookupItemDto? SelectedLegalEntity { get => _selectedLegalEntity; set => SetProperty(ref _selectedLegalEntity, value); }
    public LookupItemDto? SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }
    public LookupItemDto? SelectedCustomer { get => _selectedCustomer; set => SetProperty(ref _selectedCustomer, value); }
    public LookupItemDto? SelectedProduct { get => _selectedProduct; set => SetProperty(ref _selectedProduct, value); }
    public LookupItemDto? SelectedUom { get => _selectedUom; set => SetProperty(ref _selectedUom, value); }

    public PricingV3PriceListSummaryDto? SelectedPriceListV3 { get => _selectedPriceListV3; set => SetProperty(ref _selectedPriceListV3, value); }
    public Guid ActiveDraftVersionId { get => _activeDraftVersionId; set => SetProperty(ref _activeDraftVersionId, value); }
    public string NewPlCode { get => _newPlCode; set => SetProperty(ref _newPlCode, value); }
    public string NewPlName { get => _newPlName; set => SetProperty(ref _newPlName, value); }
    public decimal NewLineUnitPrice { get => _newLineUnitPrice; set => SetProperty(ref _newLineUnitPrice, value); }
    public decimal NewLineMinQty { get => _newLineMinQty; set => SetProperty(ref _newLineMinQty, value); }
    public string SelectedAssignScope { get => _selectedAssignScope; set => SetProperty(ref _selectedAssignScope, value); }

    public PromoCampaignSummaryDto? SelectedCampaign { get => _selectedCampaign; set => SetProperty(ref _selectedCampaign, value); }
    public PromoV3SummaryDto? SelectedPromotion { get => _selectedPromotion; set => SetProperty(ref _selectedPromotion, value); }
    public Guid ActivePromoDraftVersionId { get => _activePromoDraftVersionId; set => SetProperty(ref _activePromoDraftVersionId, value); }
    public string NewCampaignCode { get => _newCampaignCode; set => SetProperty(ref _newCampaignCode, value); }
    public string NewCampaignName { get => _newCampaignName; set => SetProperty(ref _newCampaignName, value); }
    public string NewPromoCode { get => _newPromoCode; set => SetProperty(ref _newPromoCode, value); }
    public string NewPromoName { get => _newPromoName; set => SetProperty(ref _newPromoName, value); }
    public string SelectedPromoType { get => _selectedPromoType; set => SetProperty(ref _selectedPromoType, value); }
    public decimal PromoDiscountPercent { get => _promoDiscountPercent; set => SetProperty(ref _promoDiscountPercent, value); }
    public decimal PromoDiscountAmount { get => _promoDiscountAmount; set => SetProperty(ref _promoDiscountAmount, value); }
    public bool PromoIsStackable { get => _promoIsStackable; set => SetProperty(ref _promoIsStackable, value); }
    public string PromoReviewReason { get => _promoReviewReason; set => SetProperty(ref _promoReviewReason, value); }

    public decimal BudgetMaxAmount { get => _budgetMaxAmount; set => SetProperty(ref _budgetMaxAmount, value); }
    public int BudgetMaxRedemptions { get => _budgetMaxRedemptions; set => SetProperty(ref _budgetMaxRedemptions, value); }
    public int BudgetPerCustomerLimit { get => _budgetPerCustomerLimit; set => SetProperty(ref _budgetPerCustomerLimit, value); }

    public decimal SimulateQty { get => _simulateQty; set => SetProperty(ref _simulateQty, value); }
    public string SimPriceResult { get => _simPriceResult; private set => SetProperty(ref _simPriceResult, value); }
    public string SimPromoResult { get => _simPromoResult; private set => SetProperty(ref _simPromoResult, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CreatePriceListV3Command { get; }
    public AsyncRelayCommand AddPricingLineCommand { get; }
    public AsyncRelayCommand AssignPriceListCommand { get; }
    public AsyncRelayCommand PublishPriceListCommand { get; }
    public AsyncRelayCommand CreateCampaignCommand { get; }
    public AsyncRelayCommand CreatePromoDraftCommand { get; }
    public AsyncRelayCommand AddPromoRuleAndBenefitCommand { get; }
    public AsyncRelayCommand SubmitPromoCommand { get; }
    public AsyncRelayCommand ApprovePromoCommand { get; }
    public AsyncRelayCommand PublishPromoCommand { get; }
    public AsyncRelayCommand EmergencyPublishPromoCommand { get; }
    public AsyncRelayCommand SavePromoBudgetCommand { get; }
    public AsyncRelayCommand SimulatePricingCommand { get; }
    public AsyncRelayCommand SimulatePromoCommand { get; }

    public override Task RefreshTabAsync() => RefreshAsync();

    public async Task RefreshAsync()
    {
        if (!await _syncLock.WaitAsync(0)) return;
        try
        {
            IsLoading = true;
            var leRes = await _api.ListLegalEntitiesAsync();
            if (leRes.IsSuccess && leRes.Value is not null)
            {
                ReplaceCollection(LegalEntityLookups, leRes.Value);
                SelectedLegalEntity ??= LegalEntityLookups.FirstOrDefault();
            }

            var brRes = await _api.ListBranchesAsync();
            if (brRes.IsSuccess && brRes.Value is not null)
            {
                ReplaceCollection(BranchLookups, brRes.Value);
                SelectedBranch ??= BranchLookups.FirstOrDefault();
            }

            var custRes = await _api.ListCustomerLookupsAsync();
            if (custRes.IsSuccess && custRes.Value is not null)
            {
                ReplaceCollection(CustomerLookups, custRes.Value);
                SelectedCustomer ??= CustomerLookups.FirstOrDefault();
            }

            var prodRes = await _api.ListProductsAsync();
            if (prodRes.IsSuccess && prodRes.Value is not null)
            {
                ReplaceCollection(Products, prodRes.Value);
                ReplaceCollection(ProductLookups, prodRes.Value.Select(p => new LookupItemDto(p.Id, p.Sku, p.Name)).ToList());
                SelectedProduct ??= ProductLookups.FirstOrDefault();
            }

            var uomRes = await _api.ListUomsAsync();
            if (uomRes.IsSuccess && uomRes.Value is not null)
            {
                ReplaceCollection(UomLookups, uomRes.Value);
                SelectedUom ??= UomLookups.FirstOrDefault();
            }

            var plRes = await _api.ListPricingV3PriceListSummariesAsync();
            if (plRes.IsSuccess && plRes.Value is not null)
            {
                ReplaceCollection(PriceListsV3, plRes.Value);
                SelectedPriceListV3 ??= PriceListsV3.FirstOrDefault();
            }
            else if (plRes.Problem?.StatusCode == 403)
            {
                StatusMessage = "Akses Pricing V3 terbatas (403 — butuh izin pricing:read).";
                return;
            }

            var campRes = await _api.ListPromoCampaignSummariesAsync();
            if (campRes.IsSuccess && campRes.Value is not null)
            {
                ReplaceCollection(Campaigns, campRes.Value);
                SelectedCampaign ??= Campaigns.FirstOrDefault();
            }

            var promoRes = await _api.ListPromotionsV3Async();
            if (promoRes.IsSuccess && promoRes.Value is not null)
            {
                ReplaceCollection(Promotions, promoRes.Value);
                SelectedPromotion ??= Promotions.FirstOrDefault();
            }

            StatusMessage = $"Dimuat {PriceListsV3.Count} Price List V3, {Campaigns.Count} Campaign, dan {Promotions.Count} Promo V3.";
        }
        finally
        {
            IsLoading = false;
            _syncLock.Release();
        }
    }

    public async Task<bool> CreatePriceListV3Async()
    {
        if (SelectedLegalEntity is null || string.IsNullOrWhiteSpace(NewPlCode) || string.IsNullOrWhiteSpace(NewPlName))
        {
            StatusMessage = "Pilih Perusahaan serta isi Kode & Nama Price List V3.";
            return false;
        }
        var res = await _api.CreatePricingV3PriceListAsync(SelectedLegalEntity.Id, NewPlCode, NewPlName);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat Price List V3.";
            return false;
        }
        ActiveDraftVersionId = res.Value.InitialVersionId;
        var createdId = res.Value.PriceListId;
        NewPlCode = string.Empty;
        NewPlName = string.Empty;
        await RefreshAsync();
        SelectedPriceListV3 = PriceListsV3.FirstOrDefault(x => x.Id == createdId) ?? SelectedPriceListV3;
        StatusMessage = $"Price List V3 '{SelectedPriceListV3?.Code}' dibuat (Draft siap diisi item harga & di-Publish).";
        return true;
    }

    public async Task<bool> AddPricingLineAsync()
    {
        if (SelectedPriceListV3 is null || SelectedProduct is null || NewLineUnitPrice <= 0m)
        {
            StatusMessage = "Pilih Price List V3, Produk, dan Harga Jual > 0.";
            return false;
        }
        var uomId = ResolveSelectedProductUomId();
        if (uomId == Guid.Empty)
        {
            StatusMessage = "Pilih Satuan (UOM) terlebih dahulu.";
            return false;
        }
        if (ActiveDraftVersionId == Guid.Empty)
        {
            var newVer = await _api.CreatePricingV3DraftVersionAsync(SelectedPriceListV3.Id);
            if (!newVer.IsSuccess)
            {
                StatusMessage = newVer.Problem?.Detail ?? "Gagal membuat versi draft Price List V3.";
                return false;
            }
            ActiveDraftVersionId = newVer.Value;
        }

        var addRes = await _api.AddPricingV3LineAsync(ActiveDraftVersionId, SelectedProduct.Id, uomId, NewLineUnitPrice, Math.Max(1m, NewLineMinQty));
        if (!addRes.IsSuccess)
        {
            // If previous draft was already published, open a fresh draft version automatically
            var retryVer = await _api.CreatePricingV3DraftVersionAsync(SelectedPriceListV3.Id);
            if (!retryVer.IsSuccess)
            {
                StatusMessage = addRes.Problem?.Detail ?? "Gagal menambah baris harga V3.";
                return false;
            }
            ActiveDraftVersionId = retryVer.Value;
            addRes = await _api.AddPricingV3LineAsync(ActiveDraftVersionId, SelectedProduct.Id, uomId, NewLineUnitPrice, Math.Max(1m, NewLineMinQty));
            if (!addRes.IsSuccess)
            {
                StatusMessage = addRes.Problem?.Detail ?? "Gagal menambah baris harga V3.";
                return false;
            }
        }
        StatusMessage = $"Baris harga {SelectedProduct.Name} = Rp {NewLineUnitPrice:N2} (Min Qty {NewLineMinQty}) ditambahkan ke draft.";
        return true;
    }

    public async Task<bool> AssignPriceListAsync()
    {
        if (SelectedPriceListV3 is null)
        {
            StatusMessage = "Pilih Price List V3 terlebih dahulu.";
            return false;
        }
        Guid? scopeId = SelectedAssignScope switch
        {
            "BRANCH" => SelectedBranch?.Id,
            "CUSTOMER" => SelectedCustomer?.Id,
            _ => null
        };
        if (SelectedAssignScope != "GENERAL" && (!scopeId.HasValue || scopeId == Guid.Empty))
        {
            StatusMessage = $"Pilih {SelectedAssignScope} terlebih dahulu untuk assignment.";
            return false;
        }
        var res = await _api.AssignPricingV3PriceListAsync(SelectedPriceListV3.Id, SelectedAssignScope, scopeId);
        StatusMessage = res.IsSuccess
            ? $"Assignment scope '{SelectedAssignScope}' berhasil dipasang pada {SelectedPriceListV3.Code}."
            : res.Problem?.Detail ?? "Gagal menyimpan assignment.";
        return res.IsSuccess;
    }

    public async Task<bool> PublishPriceListAsync()
    {
        if (SelectedPriceListV3 is null)
        {
            StatusMessage = "Pilih Price List V3 terlebih dahulu.";
            return false;
        }
        var res = await _api.PublishPricingV3VersionAsync(SelectedPriceListV3.Id, ActiveDraftVersionId == Guid.Empty ? null : ActiveDraftVersionId);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal memublikasikan Price List V3.";
            return false;
        }
        ActiveDraftVersionId = Guid.Empty;
        await RefreshAsync();
        StatusMessage = $"Price List V3 berhasil di-PUBLISH! Harga kini aktif di Evaluasi Sales (O2C) & Simulator.";
        return true;
    }

    public async Task<bool> CreateCampaignAsync()
    {
        if (string.IsNullOrWhiteSpace(NewCampaignCode) || string.IsNullOrWhiteSpace(NewCampaignName))
        {
            StatusMessage = "Isi Kode & Nama Campaign Promo V3.";
            return false;
        }
        var res = await _api.CreatePromoCampaignAsync(NewCampaignCode, NewCampaignName);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat Campaign Promo.";
            return false;
        }
        var createdId = res.Value.Id;
        NewCampaignCode = string.Empty;
        NewCampaignName = string.Empty;
        await RefreshAsync();
        SelectedCampaign = Campaigns.FirstOrDefault(c => c.Id == createdId) ?? SelectedCampaign;
        StatusMessage = $"Campaign Promo '{SelectedCampaign?.Code}' dibuat.";
        return true;
    }

    public async Task<bool> CreatePromoDraftAsync()
    {
        if (SelectedCampaign is null || string.IsNullOrWhiteSpace(NewPromoCode) || string.IsNullOrWhiteSpace(NewPromoName))
        {
            StatusMessage = "Pilih Campaign serta isi Kode & Nama Promosi.";
            return false;
        }
        var res = await _api.CreatePromotionDraftV3Async(SelectedCampaign.Id, NewPromoCode, NewPromoName, SelectedPromoType, 10, PromoIsStackable);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat draft Promosi V3.";
            return false;
        }
        ActivePromoDraftVersionId = res.Value.InitialVersionId;
        var createdId = res.Value.PromotionId;
        NewPromoCode = string.Empty;
        NewPromoName = string.Empty;
        await RefreshAsync();
        SelectedPromotion = Promotions.FirstOrDefault(p => p.Id == createdId) ?? SelectedPromotion;
        StatusMessage = $"Draft Promosi '{SelectedPromotion?.Code}' dibuat. Lanjutkan tambah Target/Benefit lalu Submit & Publish.";
        return true;
    }

    public async Task<bool> AddPromoRuleAndBenefitAsync()
    {
        if (ActivePromoDraftVersionId == Guid.Empty)
        {
            StatusMessage = "Buat draft promosi baru terlebih dahulu sebelum menambah Target & Benefit.";
            return false;
        }
        var targetType = SelectedProduct is not null ? "PRODUCT" : "ALL";
        var tRes = await _api.AddPromoTargetV3Async(ActivePromoDraftVersionId, targetType, SelectedProduct?.Id);
        if (!tRes.IsSuccess)
        {
            StatusMessage = tRes.Problem?.Detail ?? "Gagal menambah target promosi.";
            return false;
        }
        var bRes = SelectedPromoType == "FIXED_AMOUNT"
            ? await _api.AddPromoBenefitV3Async(ActivePromoDraftVersionId, "FIXED_AMOUNT", discountAmount: PromoDiscountAmount > 0 ? PromoDiscountAmount : 5_000m)
            : await _api.AddPromoBenefitV3Async(ActivePromoDraftVersionId, "PERCENTAGE", discountPercent: PromoDiscountPercent > 0 ? PromoDiscountPercent : 10m);
        if (!bRes.IsSuccess)
        {
            StatusMessage = bRes.Problem?.Detail ?? "Gagal menambah benefit promosi.";
            return false;
        }
        StatusMessage = $"Target ({targetType}) & Benefit ({SelectedPromoType}) berhasil ditambahkan ke draft promosi.";
        return true;
    }

    public async Task<bool> SubmitPromoAsync()
    {
        if (ActivePromoDraftVersionId == Guid.Empty)
        {
            StatusMessage = "Tidak ada versi draft promosi aktif untuk diajukan.";
            return false;
        }
        var res = await _api.SubmitPromoVersionV3Async(ActivePromoDraftVersionId, PromoReviewReason);
        StatusMessage = res.IsSuccess
            ? "Promosi diajukan untuk persetujuan Maker-Checker (SoD). Peer approver dapat menekan Approve."
            : res.Problem?.Detail ?? "Gagal submit promosi.";
        return res.IsSuccess;
    }

    public async Task<bool> ReviewPromoAsync(bool approve)
    {
        if (ActivePromoDraftVersionId == Guid.Empty)
        {
            StatusMessage = "Tidak ada versi promosi aktif untuk direview.";
            return false;
        }
        var res = await _api.ReviewPromoVersionV3Async(ActivePromoDraftVersionId, approve, PromoReviewReason);
        StatusMessage = res.IsSuccess
            ? (approve ? "Promosi DISETUJUI (SoD OK). Klik Publish Promo untuk mengaktifkan." : "Promosi ditolak.")
            : res.Problem?.Detail ?? "Gagal review promosi (pastikan bukan self-approval SoD).";
        return res.IsSuccess;
    }

    public async Task<bool> PublishPromoAsync(bool isEmergency)
    {
        if (SelectedPromotion is null)
        {
            StatusMessage = "Pilih Promosi terlebih dahulu.";
            return false;
        }
        var res = await _api.PublishPromotionV3Async(
            SelectedPromotion.Id,
            ActivePromoDraftVersionId == Guid.Empty ? null : ActivePromoDraftVersionId,
            isEmergency,
            isEmergency ? "Emergency publish dari Desktop WPF" : null);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal memublikasikan promosi.";
            return false;
        }
        ActivePromoDraftVersionId = Guid.Empty;
        await RefreshAsync();
        StatusMessage = isEmergency
            ? $"Promosi '{SelectedPromotion?.Code}' aktif melalui Emergency Publish!"
            : $"Promosi '{SelectedPromotion?.Code}' berhasil di-PUBLISH!";
        return true;
    }

    public async Task<bool> SavePromoBudgetAsync()
    {
        if (SelectedPromotion is null)
        {
            StatusMessage = "Pilih Promosi terlebih dahulu untuk mengatur Budget & Kuota.";
            return false;
        }
        var res = await _api.ConfigurePromoBudgetV3Async(
            SelectedPromotion.Id,
            BudgetMaxAmount > 0 ? BudgetMaxAmount : null,
            BudgetMaxRedemptions > 0 ? BudgetMaxRedemptions : null,
            BudgetPerCustomerLimit > 0 ? BudgetPerCustomerLimit : null);
        StatusMessage = res.IsSuccess
            ? $"Budget & Kuota '{SelectedPromotion.Code}' tersimpan (Max Rp {BudgetMaxAmount:N0}, Max {BudgetMaxRedemptions}x, Per-Customer {BudgetPerCustomerLimit}x)."
            : res.Problem?.Detail ?? "Gagal menyimpan Budget & Kuota promo.";
        return res.IsSuccess;
    }

    public async Task<bool> SimulatePricingAsync()
    {
        if (SelectedLegalEntity is null || SelectedBranch is null || SelectedProduct is null || SimulateQty <= 0m)
        {
            SimPriceResult = "Pilih Perusahaan, Cabang, Produk, dan Qty > 0.";
            return false;
        }
        var uomId = ResolveSelectedProductUomId();
        var res = await _api.SimulatePricingV3Async(SelectedLegalEntity.Id, SelectedBranch.Id, SelectedCustomer?.Id, SelectedProduct.Id, uomId, SimulateQty);
        if (!res.IsSuccess || res.Value is null)
        {
            SimPriceResult = res.Problem?.Detail ?? "Harga belum terpublikasi di Pricing V3.";
            return false;
        }
        var d = res.Value;
        SimPriceResult = $"Harga V3: {d.CurrencyCode} {d.UnitPrice:N2} × {SimulateQty:N2} = {d.CurrencyCode} {d.GrossAmount:N2} | Net: {d.CurrencyCode} {d.NetAmount:N2} | Sumber: {d.SourceType}";
        return true;
    }

    public async Task<bool> SimulatePromoAsync()
    {
        if (SelectedLegalEntity is null || SelectedBranch is null || SelectedProduct is null || SimulateQty <= 0m)
        {
            SimPromoResult = "Pilih Perusahaan, Cabang, Produk, dan Qty > 0.";
            return false;
        }
        var uomId = ResolveSelectedProductUomId();
        var priceRes = await _api.SimulatePricingV3Async(SelectedLegalEntity.Id, SelectedBranch.Id, SelectedCustomer?.Id, SelectedProduct.Id, uomId, SimulateQty);
        var unitPrice = priceRes.IsSuccess && priceRes.Value is not null ? priceRes.Value.UnitPrice : Math.Max(1m, NewLineUnitPrice);
        var promoRes = await _api.SimulatePromoCartV3Async(SelectedLegalEntity.Id, SelectedBranch.Id, SelectedProduct.Id, uomId, SimulateQty, unitPrice);
        if (!promoRes.IsSuccess || promoRes.Value is null)
        {
            SimPromoResult = promoRes.Problem?.Detail ?? "Gagal simulasi promo V3.";
            return false;
        }
        var p = promoRes.Value;
        SimPromoResult = $"Promo V3: Gross {p.CurrencyCode} {p.GrossSubtotal:N2} | Diskon -{p.CurrencyCode} {p.TotalDiscount:N2} | Net {p.CurrencyCode} {p.NetSubtotalBeforeTax:N2} | Bonus: {p.TotalBonusQty:N2}";
        return true;
    }

    private Guid ResolveSelectedProductUomId()
    {
        if (SelectedUom is not null && SelectedUom.Id != Guid.Empty) return SelectedUom.Id;
        var prod = SelectedProduct is not null ? Products.FirstOrDefault(p => p.Id == SelectedProduct.Id) : null;
        if (prod is not null && prod.BaseUomId != Guid.Empty) return prod.BaseUomId;
        return UomLookups.FirstOrDefault()?.Id ?? Guid.Empty;
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items) target.Add(item);
    }
}
