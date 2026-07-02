using System;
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
    }

    private ItemizadoViewModel? Vm => DataContext as ItemizadoViewModel;

    private void OnGridBeginningEdit(object sender, DataGridBeginningEditEventArgs e)
    {
        if (Vm?.IsReadOnly == true)
        {
            e.Cancel = true;
            return;
        }

        if (e.Row.Item is ItemizadoRowVm row)
        {
            string? header = e.Column.Header?.ToString();
            if (string.Equals(header, "Ítem", StringComparison.OrdinalIgnoreCase))
                row.BeginItemEdit();
        }

        if (e.Row.Item is ItemizadoRowVm row2 && row2.EsTitulo)
        {
            string? header = e.Column.Header?.ToString();
            if (header is "Ud." or "Cantidad" or "Excl. cubic.")
                e.Cancel = true;
        }
    }

    private void OnCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit)
            return;

        if (e.Row.Item is ItemizadoRowVm row)
            Vm?.OnCellEdited(e.Column.Header?.ToString(), row);
    }

    private async void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm == null)
            return;

        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None && !IsGridEditing())
        {
            Vm.HandleDeleteKey();
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Alt && !IsGridEditing())
        {
            if (e.Key == Key.Up)
            {
                Vm.MoveUpCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Down)
            {
                Vm.MoveDownCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }

        DataGridExcelNavigation.HandlePreviewKeyDown(ItemGrid, e);
        if (e.Handled)
            return;

        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
        {
            await Vm.HandlePasteKeyAsync(ItemGrid, showPreview: true);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Insert && Keyboard.Modifiers == ModifierKeys.None && !IsGridEditing())
        {
            if (Vm.AddPartidaCommand.CanExecute(null))
            {
                Vm.AddPartidaCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private void OnRowContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is DataGridRow row && row.Item is ItemizadoRowVm vm && Vm != null)
            Vm.SelectedRow = vm;
    }

    private bool IsGridEditing()
    {
        foreach (var item in ItemGrid.Items)
        {
            if (ItemGrid.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row && row.IsEditing)
                return true;
        }
        return false;
    }
}
