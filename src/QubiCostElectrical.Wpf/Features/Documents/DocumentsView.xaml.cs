using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Features.Documents;

public partial class DocumentsView : UserControl
{
    public DocumentsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        DataContextChanged += (_, _) => SyncDatePicker();
    }

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is DocumentsViewModel vm)
            vm.Load();
        SyncDatePicker();
    }

    private void SyncDatePicker()
    {
        if (DataContext is DocumentsViewModel vm)
            FechaCortePicker.IsEnabled = !vm.SinFechaCorte;
    }

    private void OnCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (DataContext is DocumentsViewModel vm)
            vm.OnGridEdited();
    }
}
