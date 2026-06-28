using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace QubiCostElectrical.Wpf.Infrastructure;

public static class DataGridExcelNavigation
{
    public static void Attach(DataGrid grid)
    {
        grid.PreparingCellForEdit += OnPreparingCellForEdit;
    }

    public static void HandlePreviewKeyDown(DataGrid grid, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && grid.CurrentCell.IsValid)
        {
            grid.CancelEdit();
            e.Handled = true;
        }
    }

    private static void OnPreparingCellForEdit(object? sender, DataGridPreparingCellForEditEventArgs e)
    {
        if (e.EditingElement is not TextBox textBox)
            return;

        textBox.PreviewKeyDown -= OnEditorPreviewKeyDown;
        textBox.PreviewKeyDown += OnEditorPreviewKeyDown;
        textBox.SelectAll();
    }

    private static void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox)
            return;

        var grid = FindParent<DataGrid>(textBox);
        var cell = FindParent<DataGridCell>(textBox);
        if (grid == null || cell?.Column == null)
            return;

        if (e.Key is Key.Enter or Key.Return)
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            MoveToRowOffset(grid, cell.Column, 1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Tab)
        {
            bool backward = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            if (backward)
                MoveToColumnOffset(grid, cell, -1);
            else
                MoveToColumnOffset(grid, cell, 1);
            e.Handled = true;
        }
    }

    private static void MoveToRowOffset(DataGrid grid, DataGridColumn column, int rowOffset)
    {
        int rowIndex = grid.Items.IndexOf(grid.CurrentItem);
        if (rowIndex < 0)
            return;

        int targetRow = rowIndex + rowOffset;
        if (targetRow < 0 || targetRow >= grid.Items.Count)
            return;

        FocusCell(grid, targetRow, column);
    }

    private static void MoveToColumnOffset(DataGrid grid, DataGridCell currentCell, int columnOffset)
    {
        int rowIndex = grid.Items.IndexOf(grid.CurrentItem);
        if (rowIndex < 0)
            return;

        var columns = grid.Columns
            .Where(c => c.Visibility == Visibility.Visible && !c.IsReadOnly)
            .OrderBy(c => c.DisplayIndex)
            .ToList();
        if (columns.Count == 0)
            return;

        int currentIndex = columns.IndexOf(currentCell.Column);
        if (currentIndex < 0)
            return;

        int targetIndex = currentIndex + columnOffset;
        int targetRow = rowIndex;

        if (targetIndex < 0)
        {
            targetRow--;
            targetIndex = columns.Count - 1;
        }
        else if (targetIndex >= columns.Count)
        {
            targetRow++;
            targetIndex = 0;
        }

        if (targetRow < 0 || targetRow >= grid.Items.Count)
            return;

        FocusCell(grid, targetRow, columns[targetIndex]);
    }

    private static void FocusCell(DataGrid grid, int rowIndex, DataGridColumn column)
    {
        var item = grid.Items[rowIndex];
        grid.SelectedItem = item;
        grid.CurrentCell = new DataGridCellInfo(item, column);
        grid.ScrollIntoView(item, column);

        grid.Dispatcher.BeginInvoke(() =>
        {
            if (grid.CommitEdit(DataGridEditingUnit.Row, true))
                return;
            grid.BeginEdit();
        }, DispatcherPriority.Input);
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        var current = child;
        while (current != null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
