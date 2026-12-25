using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using NERP.Desktop.Core.ViewModels;

namespace NERP.Desktop.Wpf.Views;

public partial class SalesO2cView : UserControl
{
    public SalesO2cView()
    {
        InitializeComponent();
    }

    private void OnPrintPreviewClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SalesO2cTabViewModel vm || string.IsNullOrWhiteSpace(vm.LastPrintPreview))
        {
            MessageBox.Show("Pilih Faktur / Sales Order lalu klik Preview terlebih dahulu sebelum mencetak.", "Cetak Dokumen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new PrintDialog();
        if (dlg.ShowDialog() == true)
        {
            var doc = new FlowDocument(new Paragraph(new Run(vm.LastPrintPreview)))
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                PagePadding = new Thickness(32)
            };
            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "NERP Enterprise V3 — Faktur Penjualan");
        }
    }
}
