using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        if (e.Key == Key.Escape)
        {
            grid.CancelEdit();
            e.Handled = true;
            return;
        }

        bool editing = IsEditing(grid);

        if (!editing)
        {
            if (e.Key == Key.F2)
            {
                grid.BeginEdit();
                e.Handled = true;
                return;
            }

            if (e.Key is Key.Enter or Key.Return or Key.Tab)
            {
                var cell = GetCurrentCell(grid);
                if (cell != null)
                {
                    if (e.Key is Key.Enter or Key.Return)
                    {
                        MoveToRowOffset(grid, cell.Column, (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
                    }
                    else
                    {
                        MoveToColumnOffset(grid, cell, (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
                    }
                    e.Handled = true;
                    return;
                }
            }

            // Delete / Backspace: borrar contenido de la celda de inmediato
            if (e.Key is Key.Delete or Key.Back)
            {
                var cell = GetCurrentCell(grid);
                if (cell != null && !cell.IsReadOnly)
                {
                    if (cell.Column is DataGridBoundColumn boundColumn && boundColumn.Binding is System.Windows.Data.Binding binding)
                    {
                        var propertyName = binding.Path.Path;
                        var dataContext = cell.DataContext;
                        if (dataContext != null)
                        {
                            if (propertyName.StartsWith("SectorValues["))
                            {
                                var parts = propertyName.Split('[', ']');
                                if (parts.Length > 1 && int.TryParse(parts[1], out int index))
                                {
                                    // Usando reflexión/dinámico o casteando a tipo conocido
                                    var prop = dataContext.GetType().GetProperty("SectorValues");
                                    var list = prop?.GetValue(dataContext) as System.Collections.ObjectModel.ObservableCollection<string>;
                                    if (list != null && index < list.Count)
                                    {
                                        list[index] = string.Empty;
                                    }
                                }
                            }
                            else
                            {
                                var prop = dataContext.GetType().GetProperty(propertyName);
                                if (prop != null && prop.CanWrite)
                                {
                                    if (prop.PropertyType == typeof(string))
                                        prop.SetValue(dataContext, string.Empty);
                                    else if (prop.PropertyType == typeof(decimal))
                                        prop.SetValue(dataContext, 0m);
                                }
                            }
                            var bindingExpr = cell.GetBindingExpression(DataGridCell.ContentProperty);
                            bindingExpr?.UpdateTarget();
                        }
                    }
                    e.Handled = true;
                    return;
                }
            }

            // Teclas con flechas mueven la celda seleccionada (Excel style)
            if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
            {
                var cell = GetCurrentCell(grid);
                if (cell != null)
                {
                    int offsetCol = e.Key == Key.Right ? 1 : (e.Key == Key.Left ? -1 : 0);
                    int offsetRow = e.Key == Key.Down ? 1 : (e.Key == Key.Up ? -1 : 0);

                    if (offsetCol != 0)
                    {
                        MoveToColumnOffset(grid, cell, offsetCol);
                        e.Handled = true;
                    }
                    else if (offsetRow != 0)
                    {
                        MoveToRowOffset(grid, cell.Column, offsetRow);
                        e.Handled = true;
                    }
                }
            }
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

        // Enter: confirmar y mover a la fila de abajo
        if (e.Key is Key.Enter or Key.Return)
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            MoveToRowOffset(grid, cell.Column, 1);
            e.Handled = true;
            return;
        }

        // Tab / Shift+Tab: confirmar y mover columna izquierda/derecha
        if (e.Key == Key.Tab)
        {
            bool backward = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            if (backward)
                MoveToColumnOffset(grid, cell, -1);
            else
                MoveToColumnOffset(grid, cell, 1);
            e.Handled = true;
            return;
        }

        // Up / Down en edición: confirmar y mover arriba/abajo
        if (e.Key is Key.Up or Key.Down)
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            MoveToRowOffset(grid, cell.Column, e.Key == Key.Down ? 1 : -1);
            e.Handled = true;
            return;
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
            var cell = GetCurrentCell(grid);
            cell?.Focus();
        }, DispatcherPriority.Input);
    }

    private static bool IsEditing(DataGrid grid)
    {
        var cell = GetCurrentCell(grid);
        return cell?.IsEditing == true;
    }

    private static DataGridCell? GetCurrentCell(DataGrid grid)
    {
        var cellInfo = grid.CurrentCell;
        if (!cellInfo.IsValid) return null;

        var row = grid.ItemContainerGenerator.ContainerFromItem(cellInfo.Item) as DataGridRow;
        if (row == null) return null;

        int colIndex = grid.Columns.IndexOf(cellInfo.Column);
        if (colIndex < 0) return null;

        var presenter = FindVisualChild<DataGridCellsPresenter>(row);
        if (presenter == null) return null;

        var cell = presenter.ItemContainerGenerator.ContainerFromIndex(colIndex) as DataGridCell;
        if (cell == null)
        {
            grid.ScrollIntoView(row.Item, grid.Columns[colIndex]);
            cell = presenter.ItemContainerGenerator.ContainerFromIndex(colIndex) as DataGridCell;
        }
        return cell;
    }

    private static T? FindVisualChild<T>(DependencyObject obj) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
        {
            var child = VisualTreeHelper.GetChild(obj, i);
            if (child is T match)
                return match;
            var childOfChild = FindVisualChild<T>(child);
            if (childOfChild != null)
                return childOfChild;
        }
        return null;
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
