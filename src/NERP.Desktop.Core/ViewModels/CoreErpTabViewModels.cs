using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class MasterDataTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private string _searchQuery = string.Empty;
    private string _lastScannedBarcode = string.Empty;
    private string _statusMessage = string.Empty;

    public MasterDataTabViewModel(NerpDesktopApiClient api) : base("masterdata", "Master Data")
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
    }

    public ObservableCollection<ProductSummaryDto> Products { get; } = [];
    public string SearchQuery { get => _searchQuery; set => SetProperty(ref _searchQuery, value); }
    public string LastScannedBarcode { get => _lastScannedBarcode; private set => SetProperty(ref _lastScannedBarcode, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public AsyncRelayCommand RefreshCommand { get; }

    public override void OnBarcodeScanned(string barcode)
    {
        LastScannedBarcode = barcode;
        SearchQuery = barcode;
    }

    public async Task RefreshAsync()
    {
        var res = await _api.ListProductsAsync();
        if (!res.IsSuccess || res.Value is null)
            return;

        Products.Clear();
        foreach (var p in res.Value)
            Products.Add(p);

        StatusMessage = $"Dimuat {Products.Count} produk.";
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
}

public sealed class InventoryTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private string _lastActionStatus = string.Empty;

    public InventoryTabViewModel(NerpDesktopApiClient api, bool canOverrideNegativeStock, SensitiveActionModalState reasonModal)
        : base("inventory", "Inventory & Ledger")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanOverrideNegativeStock = canOverrideNegativeStock;
    }

    public bool CanOverrideNegativeStock { get; }
    public string LastActionStatus { get => _lastActionStatus; private set => SetProperty(ref _lastActionStatus, value); }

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

    public ProcurementTabViewModel(NerpDesktopApiClient api, bool canApprovePo) : base("procurement", "Procurement (P2P)")
    {
        _api = api;
        CanApprovePo = canApprovePo;
    }

    public bool CanApprovePo { get; }
}

public sealed class SalesO2cTabViewModel : WorkspaceTabViewModel
{
    private readonly NerpDesktopApiClient _api;
    private readonly SensitiveActionModalState _reasonModal;
    private string _lastPrintPreview = string.Empty;

    public SalesO2cTabViewModel(NerpDesktopApiClient api, bool canOverrideCredit, SensitiveActionModalState reasonModal)
        : base("sales", "Sales (O2C)")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanOverrideCredit = canOverrideCredit;
    }

    public bool CanOverrideCredit { get; }
    public string LastPrintPreview { get => _lastPrintPreview; private set => SetProperty(ref _lastPrintPreview, value); }

    public void RequestCreditOverride(Guid salesOrderId)
    {
        if (!CanOverrideCredit) return;
        _reasonModal.Open("Konfirmasi Release Credit Hold (sales:credit:override)", async reason =>
        {
            await _api.ReleaseCreditHoldAsync(salesOrderId, reason);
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

    public FinanceGlTabViewModel(NerpDesktopApiClient api, bool canReopenPeriod, SensitiveActionModalState reasonModal)
        : base("finance", "Finance & GL")
    {
        _api = api;
        _reasonModal = reasonModal;
        CanReopenPeriod = canReopenPeriod;
    }

    public bool CanReopenPeriod { get; }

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
