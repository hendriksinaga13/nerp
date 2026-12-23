using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Wpf.Services;

/// <summary>
/// Renders B2B A4 / Half-A4 PrintableDocument models to WPF FlowDocument for Print Preview or Microsoft Print to PDF.
/// </summary>
public sealed class WpfA4PrintService
{
    public FlowDocument CreateFlowDocument(PrintableDocument document)
    {
        var isHalfA4 = document.Format == PaperFormat.HalfA4;
        var flow = new FlowDocument
        {
            PageWidth = 793.7, // 210mm @ 96 DPI
            PageHeight = isHalfA4 ? 559.4 : 1122.5, // 148mm vs 297mm @ 96 DPI
            PagePadding = new Thickness(36),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11
        };

        var previewText = A4DocumentBuilder.RenderPlainPreview(document);
        flow.Blocks.Add(new Paragraph(new Run(previewText)));
        return flow;
    }

    public bool ShowPrintDialog(PrintableDocument document)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true)
            return false;

        var flow = CreateFlowDocument(document);
        IDocumentPaginatorSource paginator = flow;
        dialog.PrintDocument(paginator.DocumentPaginator, $"{document.DocumentType} - {document.DocumentNumber}");
        return true;
    }
}
