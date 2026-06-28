using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public partial class ItemizadoView : UserControl
{
    public ItemizadoView()
    {
        InitializeComponent();
        DataGridExcelNavigation.Attach(ItemGrid);
        Loaded += (_, _) =>
        {
            if (DataContext is ItemizadoViewModel vm)
                vm.Refresh();
        };
    }

    private ItemizadoViewModel? Vm => DataContext as ItemizadoViewModel;

    private void OnGridBeginningEdit(object sender, DataGridBeginningEditEventArgs e)
    {
        if (Vm?.IsReadOnly == true)
            e.Cancel = true;
    }

    private void OnCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit)
            return;
        Vm?.OnCellEdited(e.Column.Header?.ToString());
    }

    private async void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm == null)
            return;

        DataGridExcelNavigation.HandlePreviewKeyDown(ItemGrid, e);
        if (e.Handled)
            return;

        if (e.Key == Key.Delete)
        {
            Vm.HandleDeleteKey();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
        {
            await Vm.HandlePasteKeyAsync(ItemGrid, showPreview: false);
            e.Handled = true;
        }
    }
}
