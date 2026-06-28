using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public partial class CubicacionView : UserControl
{
    private CubicacionViewModel Vm => (CubicacionViewModel)DataContext;

    // Editor de código activo (para navegar autocompletado sin perder foco)
    private TextBox? _codigoEditor;

    public CubicacionView(CubicacionViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        DataGridExcelNavigation.Attach(ResourceGrid);
        Loaded += OnLoaded;
        // Seleccionar primer ítem del popup al abrirse
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CubicacionViewModel.AutocompleteVisible)
                && vm.AutocompleteVisible
                && AutocompleteList.Items.Count > 0)
            {
                AutocompleteList.SelectedIndex = 0;
            }
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Vm.SelectedPartida != null)
            PartidasList.ScrollIntoView(Vm.SelectedPartida);
    }

    // ── Teclado global ────────────────────────────────────────────────────
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        // Escape cierra autocompletado o cancela barra de fórmula
        if (e.Key == Key.Escape)
        {
            if (Vm.AutocompleteVisible)
            {
                Vm.AutocompleteVisible = false;
                _codigoEditor?.Focus();
            }
            e.Handled = true;
            return;
        }

        if (e.KeyboardDevice.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.S:
                    if (Vm.SaveCommand.CanExecute(null))
                        ((ICommand)Vm.SaveCommand).Execute(null);
                    e.Handled = true;
                    return;
                case Key.V:
                    if (Keyboard.FocusedElement is not TextBoxBase || ReferenceEquals(Keyboard.FocusedElement, ResourceGrid))
                    {
                        OnPasteKeyDown(sender, e);
                        e.Handled = true;
                    }
                    return;
                case Key.D:
                    if (Vm.DuplicateRowCommand.CanExecute(null))
                        Vm.DuplicateRowCommand.Execute(null);
                    e.Handled = true;
                    return;
            }
        }
    }

    // ── Barra de fórmula ─────────────────────────────────────────────────
    private void OnFormulaBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            Vm.CommitFormulaBar();
            ResourceGrid.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Vm.AbortFormulaBar();
            ResourceGrid.Focus();
            e.Handled = true;
        }
    }

    // ── DataGrid ─────────────────────────────────────────────────────────
    private void OnGridBeginningEdit(object sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Row.Item is not CubicacionRowVm row) return;
        if (e.Column.Header?.ToString() == "CANTIDAD")
            Vm.BeginFormulaBarEdit(row);
    }

    private void OnGridPreparingCellForEdit(object sender, DataGridPreparingCellForEditEventArgs e)
    {
        if (e.Column.Header?.ToString() == "CÓDIGO" && e.EditingElement is TextBox tb)
        {
            _codigoEditor = tb;
            tb.TextChanged += OnCodigoEditorTextChanged;
            tb.PreviewKeyDown += OnCodigoEditorPreviewKeyDown;
            // Seleccionar todo el texto al entrar en edición
            tb.SelectAll();
        }
    }

    private void OnCodigoEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox tb && ResourceGrid.CurrentItem is CubicacionRowVm row)
            _ = Vm.NotifyCodigoChangedAsync(row, tb.Text);
    }

    private void OnCodigoEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Vm.AutocompleteVisible) return;

        switch (e.Key)
        {
            case Key.Down:
                // Mover selección en el popup hacia abajo sin perder foco del editor
                MoveAutocompleteSelection(+1);
                e.Handled = true;
                break;

            case Key.Up:
                MoveAutocompleteSelection(-1);
                e.Handled = true;
                break;

            case Key.Enter:
                if (AutocompleteList.SelectedItem is MaterialRow m)
                {
                    Vm.ApplyMaterialCommand.Execute(m);
                    e.Handled = true;
                }
                break;

            case Key.Tab:
                // Tab con autocompletado abierto → aplica el primero si hay selección
                if (AutocompleteList.SelectedItem is MaterialRow first)
                    Vm.ApplyMaterialCommand.Execute(first);
                // No marcar Handled para que Tab avance a la siguiente celda
                break;

            case Key.Escape:
                Vm.AutocompleteVisible = false;
                e.Handled = true;
                break;
        }
    }

    private void MoveAutocompleteSelection(int delta)
    {
        int count = AutocompleteList.Items.Count;
        if (count == 0) return;

        int current = AutocompleteList.SelectedIndex;
        int next = Math.Clamp(current + delta, 0, count - 1);
        AutocompleteList.SelectedIndex = next;
        AutocompleteList.ScrollIntoView(AutocompleteList.SelectedItem);
    }

    private void OnGridCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.Column.Header?.ToString() == "CÓDIGO" && e.EditingElement is TextBox tb)
        {
            tb.TextChanged -= OnCodigoEditorTextChanged;
            tb.PreviewKeyDown -= OnCodigoEditorPreviewKeyDown;
            if (ReferenceEquals(_codigoEditor, tb))
                _codigoEditor = null;
            Vm.AutocompleteVisible = false;
        }

        if (e.EditAction == DataGridEditAction.Commit && e.Row.Item is CubicacionRowVm row)
            Vm.OnRowEdited(row);
    }

    private void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        DataGridExcelNavigation.HandlePreviewKeyDown(ResourceGrid, e);
        if (e.Handled)
            return;

        bool editing = IsGridEditing();
        var modifiers = e.KeyboardDevice.Modifiers;

        // Insert → agregar nueva fila
        if (e.Key == Key.Insert && modifiers == ModifierKeys.None && !editing)
        {
            if (Vm.AddRowCommand.CanExecute(null))
                Vm.AddRowCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Delete → eliminar filas seleccionadas (sin editar)
        if (e.Key == Key.Delete && modifiers == ModifierKeys.None && !editing)
        {
            if (Vm.DeleteRowCommand.CanExecute(null))
                Vm.DeleteRowCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // F2 → foco a barra de fórmula
        if (e.Key == Key.F2 && !editing)
        {
            FormulaBox.Focus();
            FormulaBox.SelectAll();
            e.Handled = true;
            return;
        }

        // Alt+Arriba/Abajo → reordenar fila
        if (modifiers == ModifierKeys.Alt)
        {
            if (e.Key == Key.Up && Vm.MoveRowUpCommand.CanExecute(null))
            {
                Vm.MoveRowUpCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Down && Vm.MoveRowDownCommand.CanExecute(null))
            {
                Vm.MoveRowDownCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }

        // Ctrl+Arriba/Abajo → navegar entre partidas
        if (modifiers == ModifierKeys.Control && !editing)
        {
            if (e.Key == Key.Up)
            {
                NavigatePartida(-1);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Down)
            {
                NavigatePartida(+1);
                e.Handled = true;
                return;
            }
        }
    }

    private void NavigatePartida(int delta)
    {
        var partidas = Vm.FilteredPartidas;
        if (partidas.Count == 0) return;

        int current = Vm.SelectedPartida != null ? partidas.IndexOf(Vm.SelectedPartida) : -1;
        // Buscar la siguiente partida real (no título)
        int next = current + delta;
        while (next >= 0 && next < partidas.Count && !partidas[next].EsPartida)
            next += delta;

        if (next >= 0 && next < partidas.Count && partidas[next].EsPartida)
        {
            Vm.SelectedPartida = partidas[next];
            PartidasList.SelectedItem = partidas[next];
            PartidasList.ScrollIntoView(partidas[next]);
        }
    }

    private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ResourceGrid.SelectedItem is CubicacionRowVm row)
            Vm.SelectedRow = row;
        else
            Vm.SelectedRow = null;
    }

    // ── Pegado desde Excel ────────────────────────────────────────────────
    private void OnPasteClick(object sender, RoutedEventArgs e, bool showPreview = false)
    {
        if (!Clipboard.ContainsText()) return;
        var text = Clipboard.GetText();

        if (!showPreview && Vm.TryPasteAnchored(ResourceGrid, text))
            return;

        Vm.PasteClipboardDirect(text, showPreview);
    }

    private void OnPasteToolbarClick(object sender, RoutedEventArgs e)
        => OnPasteClick(sender, e, showPreview: true);

    private void OnPasteKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBoxBase tb && !ReferenceEquals(tb, ResourceGrid))
            return;
        OnPasteClick(sender, e, showPreview: false);
    }

    private void OnCreateMaterialClick(object sender, RoutedEventArgs e)
        => Vm.BeginQuickAddMaterial();

    // ── Autocompletado (clic con ratón) ───────────────────────────────────
    private void OnAutocompleteMaterialSelected(object sender, MouseButtonEventArgs e)
    {
        if (AutocompleteList.SelectedItem is MaterialRow m)
            Vm.ApplyMaterialCommand.Execute(m);
    }

    private void OnAutocompleteKeyDown(object sender, KeyEventArgs e)
    {
        // El teclado en el popup siempre redirige al editor de código
        // que ya maneja las teclas vía OnCodigoEditorPreviewKeyDown
        _codigoEditor?.Focus();
    }

    // ── Selección de partida desde la lista ───────────────────────────────
    private void OnPartidaSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PartidasList.SelectedItem is PartidaListItemVm partida && partida.EsPartida)
        {
            Vm.SelectedPartida = partida;
            // Scroll a la primera fila de la grilla al cambiar partida
            if (ResourceGrid.Items.Count > 0)
                ResourceGrid.ScrollIntoView(ResourceGrid.Items[0]);
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────
    private bool IsGridEditing()
    {
        foreach (var item in ResourceGrid.Items)
        {
            var row = ResourceGrid.ItemContainerGenerator.ContainerFromItem(item) as DataGridRow;
            if (row?.IsEditing == true) return true;
        }
        return false;
    }
}
