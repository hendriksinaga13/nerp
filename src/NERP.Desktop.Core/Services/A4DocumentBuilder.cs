using System.Globalization;
using System.Text;

namespace NERP.Desktop.Core.Services;

public enum PaperFormat
{
    A4,
    HalfA4
}

public sealed record PrintableDocumentLine(
    int LineNo,
    string Code,
    string Description,
    decimal Quantity,
    string Uom,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record PrintableDocument(
    string DocumentType,
    string DocumentNumber,
    DateTimeOffset DocumentDateUtc,
    PaperFormat Format,
    string CompanyName,
    string CounterpartyName,
    string? CounterpartyTaxId,
    string CurrencyCode,
    IReadOnlyList<PrintableDocumentLine> Lines,
    decimal Subtotal,
    decimal TaxBaseDppNilaiLain,
    decimal TaxAmount,
    decimal WithholdingAmount,
    decimal GrandTotal,
    string FooterNote);

public static class A4DocumentBuilder
{
    public static PrintableDocument BuildFakturPajak(
        string companyName,
        string nsfpNumber,
        string buyerName,
        string buyerNpwp,
        DateTimeOffset txDateUtc,
        decimal taxBase,
        decimal dppNilaiLain,
        decimal ppnAmount,
        decimal pphAmount,
        decimal totalPayable) =>
        new(
            "FAKTUR PAJAK (CORETAX)",
            nsfpNumber,
            txDateUtc,
            PaperFormat.A4,
            companyName,
            buyerName,
            buyerNpwp,
            "IDR",
            [new PrintableDocumentLine(1, "BKP/JKP", "Penyerahan Barang/Jasa Kena Pajak", 1m, "LOT", taxBase, taxBase)],
            taxBase,
            dppNilaiLain,
            ppnAmount,
            pphAmount,
            totalPayable,
            "Dokumen dicetak dari NERP Enterprise V3 — sesuai PMK DPP Nilai Lain & Coretax.");

    public static PrintableDocument BuildB2BInvoice(
        string companyName,
        string invoiceNumber,
        string customerName,
        DateTimeOffset invoiceDateUtc,
        PaperFormat format,
        IReadOnlyList<PrintableDocumentLine> lines,
        decimal taxAmount,
        string currencyCode = "IDR")
    {
        var subtotal = lines.Sum(l => l.LineTotal);
        return new PrintableDocument(
            "SALES INVOICE",
            invoiceNumber,
            invoiceDateUtc,
            format,
            companyName,
            customerName,
            null,
            currencyCode,
            lines,
            subtotal,
            subtotal,
            taxAmount,
            0m,
            subtotal + taxAmount,
            "Pembayaran dianggap lunas setelah dana efektif diterima di rekening perusahaan.");
    }

    public static string RenderPlainPreview(PrintableDocument doc)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"============================================================");
        sb.AppendLine($"{doc.CompanyName}  [{doc.Format}]");
        sb.AppendLine($"{doc.DocumentType} — No: {doc.DocumentNumber}");
        sb.AppendLine($"Tanggal : {doc.DocumentDateUtc:yyyy-MM-dd}");
        sb.AppendLine($"Kepada  : {doc.CounterpartyName}" + (string.IsNullOrWhiteSpace(doc.CounterpartyTaxId) ? string.Empty : $" (NPWP: {doc.CounterpartyTaxId})"));
        sb.AppendLine($"------------------------------------------------------------");
        foreach (var l in doc.Lines)
        {
            sb.AppendLine($"{l.LineNo,2}. {l.Code,-12} {l.Description,-24} {l.Quantity,6:0.##} {l.Uom,-4} {l.LineTotal,14:N2}");
        }
        sb.AppendLine($"------------------------------------------------------------");
        sb.AppendLine($"Subtotal       : {doc.CurrencyCode} {doc.Subtotal.ToString("N2", CultureInfo.InvariantCulture)}");
        if (doc.TaxBaseDppNilaiLain != doc.Subtotal)
            sb.AppendLine($"DPP Nilai Lain : {doc.CurrencyCode} {doc.TaxBaseDppNilaiLain.ToString("N2", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"PPN            : {doc.CurrencyCode} {doc.TaxAmount.ToString("N2", CultureInfo.InvariantCulture)}");
        if (doc.WithholdingAmount > 0m)
            sb.AppendLine($"PPh Potong     : -{doc.CurrencyCode} {doc.WithholdingAmount.ToString("N2", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"GRAND TOTAL    : {doc.CurrencyCode} {doc.GrandTotal.ToString("N2", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"============================================================");
        sb.AppendLine(doc.FooterNote);
        return sb.ToString();
    }
}
