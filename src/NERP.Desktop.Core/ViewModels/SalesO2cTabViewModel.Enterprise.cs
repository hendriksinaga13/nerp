using System.Collections.ObjectModel;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed record SalesCartDraftLineItem(Guid ProductId, Guid UomId, string ProductDisplay, decimal Quantity, decimal DiscountPercent);

public sealed partial class SalesO2cTabViewModel
{
    private SalesCartDraftLineItem? _selectedCartLine;
    private SalesQuotationSummaryDto? _selectedQuotation;
    private SalesInvoiceSummaryDto? _selectedInvoice;
    private SalesCommercialSnapshotSummaryDto? _selectedSnapshot;

    private decimal _lineDiscountPercent;
    private int _quotationValidDays = 14;
    private decimal _deliveryQty = 1m;
    private decimal _invoiceQty = 1m;
    private decimal _returnQty = 1m;
    private string _returnReason = "Barang rusak / tidak sesuai";
    private decimal _overrideRequestedPrice = 20_000m;
    private string _overrideReasonCode = "NEGOSIASI_KHUSUS";
    private Guid _lastOverrideId;
    private Guid _lastEvaluatedCartId;
    private int _lastEvaluatedCartRevision;
    private decimal _policyMaxDiscountPercent = 15m;
    private decimal _policyDefaultTaxRatePercent = 11m;
    private string _policyCurrencyCode = "IDR";

    public ObservableCollection<SalesCartDraftLineItem> CartLines { get; } = [];
    public ObservableCollection<SalesQuotationSummaryDto> Quotations { get; } = [];
    public ObservableCollection<SalesDeliverySummaryDto> Deliveries { get; } = [];
    public ObservableCollection<SalesInvoiceSummaryDto> Invoices { get; } = [];
    public ObservableCollection<SalesReturnSummaryDto> Returns { get; } = [];
    public ObservableCollection<SalesCommercialSnapshotSummaryDto> CommercialSnapshots { get; } = [];

    public SalesCartDraftLineItem? SelectedCartLine { get => _selectedCartLine; set => SetProperty(ref _selectedCartLine, value); }
    public SalesQuotationSummaryDto? SelectedQuotation { get => _selectedQuotation; set => SetProperty(ref _selectedQuotation, value); }
    public SalesInvoiceSummaryDto? SelectedInvoice { get => _selectedInvoice; set => SetProperty(ref _selectedInvoice, value); }
    public SalesCommercialSnapshotSummaryDto? SelectedSnapshot { get => _selectedSnapshot; set => SetProperty(ref _selectedSnapshot, value); }

    public decimal LineDiscountPercent { get => _lineDiscountPercent; set => SetProperty(ref _lineDiscountPercent, value); }
    public int QuotationValidDays { get => _quotationValidDays; set => SetProperty(ref _quotationValidDays, value); }
    public decimal DeliveryQty { get => _deliveryQty; set => SetProperty(ref _deliveryQty, value); }
    public decimal InvoiceQty { get => _invoiceQty; set => SetProperty(ref _invoiceQty, value); }
    public decimal ReturnQty { get => _returnQty; set => SetProperty(ref _returnQty, value); }
    public string ReturnReason { get => _returnReason; set => SetProperty(ref _returnReason, value); }
    public decimal OverrideRequestedPrice { get => _overrideRequestedPrice; set => SetProperty(ref _overrideRequestedPrice, value); }
    public string OverrideReasonCode { get => _overrideReasonCode; set => SetProperty(ref _overrideReasonCode, value); }
    public Guid LastOverrideId { get => _lastOverrideId; private set => SetProperty(ref _lastOverrideId, value); }
    public Guid LastEvaluatedCartId { get => _lastEvaluatedCartId; private set => SetProperty(ref _lastEvaluatedCartId, value); }
    public int LastEvaluatedCartRevision { get => _lastEvaluatedCartRevision; private set => SetProperty(ref _lastEvaluatedCartRevision, value); }
    public decimal PolicyMaxDiscountPercent { get => _policyMaxDiscountPercent; set => SetProperty(ref _policyMaxDiscountPercent, value); }
    public decimal PolicyDefaultTaxRatePercent { get => _policyDefaultTaxRatePercent; set => SetProperty(ref _policyDefaultTaxRatePercent, value); }
    public string PolicyCurrencyCode { get => _policyCurrencyCode; set => SetProperty(ref _policyCurrencyCode, value); }

    public AsyncRelayCommand AddCartLineCommand { get; private set; } = null!;
    public RelayCommand RemoveCartLineCommand { get; private set; } = null!;
    public RelayCommand ClearCartLinesCommand { get; private set; } = null!;
    public AsyncRelayCommand SubmitCommercialSnapshotCommand { get; private set; } = null!;
    public AsyncRelayCommand ApproveDiscountCommand { get; private set; } = null!;
    public RelayCommand CancelOrderCommand { get; private set; } = null!;
    public AsyncRelayCommand CreateQuotationCommand { get; private set; } = null!;
    public AsyncRelayCommand ConvertQuotationCommand { get; private set; } = null!;
    public AsyncRelayCommand PostDeliveryOrderCommand { get; private set; } = null!;
    public AsyncRelayCommand PostSalesInvoiceCommand { get; private set; } = null!;
    public RelayCommand PreviewPostedInvoiceCommand { get; private set; } = null!;
    public AsyncRelayCommand PostSalesReturnCommand { get; private set; } = null!;
    public AsyncRelayCommand RequestCommercialOverrideCommand { get; private set; } = null!;
    public AsyncRelayCommand ApproveCommercialOverrideCommand { get; private set; } = null!;
    public AsyncRelayCommand CreateCommercialReturnLinkCommand { get; private set; } = null!;
    public AsyncRelayCommand SaveSalesPolicyCommand { get; private set; } = null!;

    private void InitializeEnterpriseO2cCommands()
    {
        AddCartLineCommand = new AsyncRelayCommand(() => AddCartLineAsync());
        RemoveCartLineCommand = new RelayCommand(() => { if (SelectedCartLine is not null) CartLines.Remove(SelectedCartLine); });
        ClearCartLinesCommand = new RelayCommand(() => CartLines.Clear());
        SubmitCommercialSnapshotCommand = new AsyncRelayCommand(() => SubmitCommercialSnapshotAsync());
        ApproveDiscountCommand = new AsyncRelayCommand(() => ApproveSelectedDiscountAsync());
        CancelOrderCommand = new RelayCommand(() => { if (SelectedOrder is not null) RequestCancelOrder(SelectedOrder.Id); }, () => SelectedOrder is not null);
        CreateQuotationCommand = new AsyncRelayCommand(() => CreateQuotationAsync());
        ConvertQuotationCommand = new AsyncRelayCommand(() => ConvertSelectedQuotationAsync());
        PostDeliveryOrderCommand = new AsyncRelayCommand(() => PostDeliveryOrderAsync());
        PostSalesInvoiceCommand = new AsyncRelayCommand(() => PostSalesInvoiceAsync());
        PreviewPostedInvoiceCommand = new RelayCommand(PreviewPostedInvoice);
        PostSalesReturnCommand = new AsyncRelayCommand(() => PostSalesReturnAsync());
        RequestCommercialOverrideCommand = new AsyncRelayCommand(() => RequestCommercialOverrideAsync());
        ApproveCommercialOverrideCommand = new AsyncRelayCommand(() => ReviewCommercialOverrideAsync(true));
        CreateCommercialReturnLinkCommand = new AsyncRelayCommand(() => CreateCommercialReturnLinkAsync());
        SaveSalesPolicyCommand = new AsyncRelayCommand(() => SaveSalesPolicyAsync());
    }

    private void RaiseEnterpriseSelectionChanged()
    {
        CancelOrderCommand?.RaiseCanExecuteChanged();
    }

    public async Task<bool> AddCartLineAsync()
    {
        if (SelectedProduct is null || Quantity <= 0m)
        {
            StatusMessage = "Pilih Produk dan Qty (>0) untuk menambah baris keranjang.";
            return false;
        }
        var uomId = await ResolveProductUomIdAsync(SelectedProduct.Id);
        CartLines.Add(new SalesCartDraftLineItem(SelectedProduct.Id, uomId, SelectedProduct.DisplayLabel, Quantity, Math.Max(0m, LineDiscountPercent)));
        StatusMessage = $"Ditambahkan ke keranjang: {SelectedProduct.DisplayLabel} × {Quantity:N2} (Total {CartLines.Count} item).";
        return true;
    }

    private async Task<IReadOnlyList<SalesCartDraftLineInput>> ResolveActiveCartDraftLinesAsync()
    {
        if (CartLines.Count > 0)
        {
            var result = new List<SalesCartDraftLineInput>(CartLines.Count);
            foreach (var c in CartLines)
            {
                var uomId = c.UomId != Guid.Empty ? c.UomId : await ResolveProductUomIdAsync(c.ProductId);
                if (uomId != Guid.Empty) result.Add(new SalesCartDraftLineInput(c.ProductId, uomId, c.Quantity, c.DiscountPercent));
            }
            return result;
        }
        if (ProductId == Guid.Empty || Quantity <= 0m) return [];
        var singleUom = await ResolveProductUomIdAsync(ProductId);
        return singleUom == Guid.Empty ? [] : [new SalesCartDraftLineInput(ProductId, singleUom, Quantity, LineDiscountPercent)];
    }

    private async Task<Guid> ResolveProductUomIdAsync(Guid productId)
    {
        var prodRes = await _api.ListProductsAsync();
        var prod = prodRes.IsSuccess ? prodRes.Value?.FirstOrDefault(p => p.Id == productId) : null;
        if (prod is not null && prod.BaseUomId != Guid.Empty) return prod.BaseUomId;
        var uomsRes = await _api.ListUomsAsync();
        return uomsRes.IsSuccess ? uomsRes.Value?.FirstOrDefault()?.Id ?? Guid.Empty : Guid.Empty;
    }

    private async Task RefreshEnterpriseO2cCoreAsync(Dictionary<Guid, string> custMap)
    {
        var qTask = _api.ListSalesQuotationsAsync();
        var dTask = _api.ListSalesDeliveriesAsync();
        var iTask = _api.ListSalesInvoicesAsync();
        var rTask = _api.ListSalesReturnsAsync();
        var sTask = _api.ListCommercialSnapshotsAsync();
        await Task.WhenAll(qTask, dTask, iTask, rTask, sTask);

        if (qTask.Result.IsSuccess && qTask.Result.Value is not null)
        {
            Quotations.Clear();
            foreach (var q in qTask.Result.Value)
                Quotations.Add(q with { CustomerDisplay = custMap.TryGetValue(q.CustomerId, out var cl) ? cl : q.CustomerDisplay });
            SelectedQuotation ??= Quotations.FirstOrDefault();
        }
        if (dTask.Result.IsSuccess && dTask.Result.Value is not null)
        {
            Deliveries.Clear();
            foreach (var d in dTask.Result.Value) Deliveries.Add(d);
        }
        if (iTask.Result.IsSuccess && iTask.Result.Value is not null)
        {
            Invoices.Clear();
            foreach (var inv in iTask.Result.Value)
                Invoices.Add(inv with { CustomerDisplay = custMap.TryGetValue(inv.CustomerId, out var cl) ? cl : inv.CustomerDisplay });
            SelectedInvoice ??= Invoices.FirstOrDefault();
        }
        if (rTask.Result.IsSuccess && rTask.Result.Value is not null)
        {
            Returns.Clear();
            foreach (var ret in rTask.Result.Value) Returns.Add(ret);
        }
        if (sTask.Result.IsSuccess && sTask.Result.Value is not null)
        {
            CommercialSnapshots.Clear();
            foreach (var sn in sTask.Result.Value) CommercialSnapshots.Add(sn);
            SelectedSnapshot ??= CommercialSnapshots.FirstOrDefault();
        }
        if (LegalEntityId != Guid.Empty)
        {
            var polRes = await _api.GetSalesPolicyAsync(LegalEntityId);
            if (polRes.IsSuccess && polRes.Value is not null)
            {
                PolicyMaxDiscountPercent = polRes.Value.MaxDiscountPercent;
                PolicyDefaultTaxRatePercent = polRes.Value.DefaultTaxRatePercent;
                PolicyCurrencyCode = polRes.Value.CurrencyCode;
            }
        }
    }

    public async Task<bool> SubmitCommercialSnapshotAsync()
    {
        if (LastEvaluatedCartId == Guid.Empty)
        {
            var ok = await EvaluateCommercialCartV3Async();
            if (!ok) return false;
        }
        var res = await _api.SubmitSalesCartV3Async(LastEvaluatedCartId, LastEvaluatedCartRevision);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal mengunci Snapshot Komersial V3.";
            return false;
        }
        await RefreshAsync();
        SelectedSnapshot = CommercialSnapshots.FirstOrDefault(s => s.Id == res.Value) ?? SelectedSnapshot;
        StatusMessage = $"Snapshot Komersial V3 berhasil disimpan (siap untuk Override SoD / Retur).";
        return true;
    }

    public async Task<bool> ApproveSelectedDiscountAsync()
    {
        if (SelectedOrder is null)
        {
            StatusMessage = "Pilih Sales Order terlebih dahulu.";
            return false;
        }
        var res = await _api.ApproveSalesOrderDiscountAsync(SelectedOrder.Id);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal approve diskon SO.";
            return false;
        }
        await RefreshAsync();
        StatusMessage = "Diskon Sales Order berhasil disetujui.";
        return true;
    }

    public void RequestCancelOrder(Guid salesOrderId)
    {
        _reasonModal.Open("Konfirmasi Pembatalan Sales Order", async reason =>
        {
            var res = await _api.CancelSalesOrderAsync(salesOrderId, reason);
            await RefreshAsync();
            StatusMessage = res.IsSuccess ? "Sales Order berhasil dibatalkan." : (res.Problem?.Detail ?? "Gagal membatalkan SO.");
        });
    }

    public async Task<bool> CreateQuotationAsync()
    {
        var lines = await ResolveActiveCartDraftLinesAsync();
        if (LegalEntityId == Guid.Empty || BranchId == Guid.Empty || WarehouseId == Guid.Empty || CustomerId == Guid.Empty || PriceListId == Guid.Empty || lines.Count == 0)
        {
            StatusMessage = "Lengkapi Perusahaan, Cabang, Gudang, Customer, Price List, dan minimal 1 Produk untuk Quotation.";
            return false;
        }
        var res = await _api.CreateSalesQuotationAsync(LegalEntityId, BranchId, WarehouseId, CustomerId, PriceListId, QuotationValidDays, lines);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal membuat Quotation.";
            return false;
        }
        CartLines.Clear();
        await RefreshAsync();
        StatusMessage = "Quotation (Penawaran) berhasil dibuat.";
        return true;
    }

    public async Task<bool> ConvertSelectedQuotationAsync()
    {
        if (SelectedQuotation is null)
        {
            StatusMessage = "Pilih Quotation terlebih dahulu untuk dikonversi ke Sales Order.";
            return false;
        }
        var res = await _api.ConvertSalesQuotationAsync(SelectedQuotation.Id);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal konversi Quotation ke Sales Order.";
            return false;
        }
        await RefreshAsync();
        StatusMessage = $"Quotation {SelectedQuotation.DocNumber} berhasil dikonversi menjadi Sales Order!";
        return true;
    }

    public async Task<bool> PostDeliveryOrderAsync()
    {
        if (SelectedOrder is null || ProductId == Guid.Empty || DeliveryQty <= 0m)
        {
            StatusMessage = "Pilih Sales Order, Produk, dan Qty Kirim (>0) untuk membuat Surat Jalan (DO).";
            return false;
        }
        var res = await _api.PostDeliveryOrderAsync(SelectedOrder.Id, ProductId, DeliveryQty);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal memposting Surat Jalan (DO).";
            return false;
        }
        await RefreshAsync();
        StatusMessage = $"Surat Jalan (DO) berhasil diposting untuk {SelectedOrder.DocNumber} (stok gudang otomatis terpotong).";
        return true;
    }

    public async Task<bool> PostSalesInvoiceAsync()
    {
        if (SelectedOrder is null || ProductId == Guid.Empty || InvoiceQty <= 0m)
        {
            StatusMessage = "Pilih Sales Order, Produk, dan Qty Faktur (>0) untuk menerbitkan Faktur Penjualan.";
            return false;
        }
        var res = await _api.PostSalesInvoiceAsync(SelectedOrder.Id, ProductId, InvoiceQty);
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal menerbitkan Faktur Penjualan (pastikan barang sudah dibuatkan Surat Jalan/DO).";
            return false;
        }
        await RefreshAsync();
        SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == res.Value) ?? Invoices.FirstOrDefault();
        PreviewPostedInvoice();
        StatusMessage = $"Faktur Penjualan (Invoice) berhasil diterbitkan & Piutang AR otomatis tercatat ke Finance!";
        return true;
    }

    public void PreviewPostedInvoice()
    {
        if (SelectedInvoice is null) return;
        var companyLabel = SelectedLegalEntity?.Name ?? "NERP Enterprise V3 Distributor";
        BuildA4InvoicePreview(
            companyLabel,
            SelectedInvoice.DocNumber,
            SelectedInvoice.CustomerDisplay,
            SelectedPaperFormat,
            [new PrintableDocumentLine(1, "INV-LINE", $"Faktur {SelectedInvoice.DocNumber}", 1m, "LOT", SelectedInvoice.SubtotalAmount, SelectedInvoice.SubtotalAmount)],
            SelectedInvoice.TaxAmount);
    }

    public async Task<bool> PostSalesReturnAsync()
    {
        if (SelectedOrder is null || ProductId == Guid.Empty || ReturnQty <= 0m || string.IsNullOrWhiteSpace(ReturnReason))
        {
            StatusMessage = "Pilih Sales Order, Produk, Qty Retur (>0), dan Alasan Retur.";
            return false;
        }
        var res = await _api.PostSalesReturnAsync(SelectedOrder.Id, ProductId, ReturnQty, ReturnReason.Trim());
        if (!res.IsSuccess)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal memposting Retur Penjualan.";
            return false;
        }
        await RefreshAsync();
        StatusMessage = "Retur Penjualan berhasil diposting (stok & kredit penyesuaian tercatat).";
        return true;
    }

    public async Task<bool> RequestCommercialOverrideAsync()
    {
        if (SelectedSnapshot is null || OverrideRequestedPrice <= 0m)
        {
            StatusMessage = "Pilih Snapshot Komersial V3 dan masukkan Harga Override (>0).";
            return false;
        }
        var res = await _api.RequestCommercialOverrideAsync(SelectedSnapshot.Id, 1, "UNIT_PRICE", OverrideRequestedPrice, OverrideReasonCode);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal mengajukan Override Harga V3.";
            return false;
        }
        LastOverrideId = res.Value.Id;
        StatusMessage = $"Pengajuan Override Harga Rp {OverrideRequestedPrice:N0} berhasil dibuat (menunggu Peer Approval SoD).";
        return true;
    }

    public async Task<bool> ReviewCommercialOverrideAsync(bool approve)
    {
        if (LastOverrideId == Guid.Empty)
        {
            StatusMessage = "Belum ada pengajuan Override Harga aktif untuk direview.";
            return false;
        }
        var res = await _api.ReviewCommercialOverrideAsync(LastOverrideId, approve, "Review via Desktop WPF");
        StatusMessage = res.IsSuccess
            ? "Override Harga DISETUJUI (Promo & PPN otomatis direkalkulasi)."
            : (res.Problem?.Detail ?? "Ditolak SoD (Maker tidak boleh menyetujui pengajuan sendiri — SALES_SOD_VIOLATION).");
        return res.IsSuccess;
    }

    public async Task<bool> CreateCommercialReturnLinkAsync()
    {
        if (SelectedSnapshot is null || ReturnQty <= 0m)
        {
            StatusMessage = "Pilih Snapshot Komersial V3 dan Qty Retur (>0).";
            return false;
        }
        var res = await _api.CreateCommercialReturnLinkAsync(SelectedSnapshot.Id, 1, ReturnQty);
        if (!res.IsSuccess || res.Value is null)
        {
            StatusMessage = res.Problem?.Detail ?? "Gagal mencatat Retur Snapshot Komersial V3.";
            return false;
        }
        var r = res.Value;
        StatusMessage = $"Retur Snapshot V3 sukses: Pembalikan Diskon Rp {r.ReversedDiscount:N0} | Pembalikan PPN Rp {r.ReversedTax:N0} | Net Credit Rp {r.ReversedNetCredit:N0}.";
        return true;
    }

    public async Task<bool> SaveSalesPolicyAsync()
    {
        if (LegalEntityId == Guid.Empty)
        {
            StatusMessage = "Pilih Perusahaan (Legal Entity) terlebih dahulu.";
            return false;
        }
        var res = await _api.UpdateSalesPolicyAsync(LegalEntityId, PolicyMaxDiscountPercent, PolicyDefaultTaxRatePercent, PolicyCurrencyCode);
        StatusMessage = res.IsSuccess
            ? $"Sales Policy tersimpan (Max Diskon {PolicyMaxDiscountPercent:N1}%, Default PPN {PolicyDefaultTaxRatePercent:N1}%)."
            : (res.Problem?.Detail ?? "Gagal menyimpan Sales Policy.");
        return res.IsSuccess;
    }
}
