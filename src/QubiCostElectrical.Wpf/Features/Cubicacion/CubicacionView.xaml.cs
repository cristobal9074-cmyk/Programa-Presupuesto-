using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public partial class CubicacionView : UserControl
{
    private CubicacionViewModel Vm => (CubicacionViewModel)DataContext;

    // Editor de código activo (para navegar autocompletado sin perder foco)
    private TextBox? _codigoEditor;
    private readonly List<DataGridColumn> _sectorColumns = new();

    public CubicacionView(CubicacionViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        DataGridExcelNavigation.Attach(ResourceGrid);
        ApplyGridMode();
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

            if (e.PropertyName is nameof(CubicacionViewModel.IsSectorMatrixMode)
                or nameof(CubicacionViewModel.VisibleSectorHeaders))
            {
                ApplyGridMode();
            }

            if (e.PropertyName == nameof(CubicacionViewModel.SelectedRow))
            {
                var rowVm = vm.SelectedRow;
                if (rowVm != null)
                {
                    if (ResourceGrid.CurrentCell.Item != rowVm)
                    {
                        int index = ResourceGrid.Items.IndexOf(rowVm);
                        if (index >= 0)
                        {
                            var col = ResourceGrid.Columns.FirstOrDefault(c => c.Visibility == Visibility.Visible && !c.IsReadOnly)
                                      ?? ResourceGrid.Columns.FirstOrDefault(c => c.Visibility == Visibility.Visible);
                            if (col != null)
                            {
                                DataGridExcelNavigation.FocusCell(ResourceGrid, index, col);
                            }
                        }
                    }
                }
                else
                {
                    ResourceGrid.SelectedCells.Clear();
                }
            }
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Vm.SelectedPartida != null)
            PartidasList.ScrollIntoView(Vm.SelectedPartida);

        // Sin foco inicial dentro de la vista, ningún atajo de teclado llega
        // hasta que el usuario hace clic. Enfocar la grilla al entrar.
        if (!IsKeyboardFocusWithin)
            ResourceGrid.Focus();
    }

    // ── Teclado global ────────────────────────────────────────────────────
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        // Escape cierra autocompletado o cancela barra de fórmula o devuelve foco a la grilla
        if (e.Key == Key.Escape)
        {
            if (Vm.AutocompleteVisible)
            {
                Vm.AutocompleteVisible = false;
                _codigoEditor?.Focus();
            }
            else if (FormulaBox.IsKeyboardFocusWithin || ResourceSearchBox.IsKeyboardFocusWithin || SectorJumpBox.IsKeyboardFocusWithin)
            {
                ResourceGrid.Focus();
            }
            e.Handled = true;
            return;
        }

        // Con Alt presionado WPF entrega Key.System; la tecla real va en SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (e.KeyboardDevice.Modifiers == ModifierKeys.Alt)
        {
            if (key == Key.Up)
            {
                MoveSelectedPartida(-1);
                e.Handled = true;
                return;
            }
            if (key == Key.Down)
            {
                MoveSelectedPartida(1);
                e.Handled = true;
                return;
            }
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

    private void FlashSearchBoxNoMatch()
    {
        // El TextBox tiene BorderThickness=0, así que se pinta el Border contenedor (fondo +
        // borde rojos) — visible sin diálogo. Se restaura solo tras 600ms.
        var originalBg = ResourceSearchBorder.Background;
        var originalBorder = ResourceSearchBorder.BorderBrush;
        ResourceSearchBorder.Background = (System.Windows.Media.Brush)FindResource("Brush.RedSoft");
        ResourceSearchBorder.BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Red");
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(600)
        };
        timer.Tick += (_, _) =>
        {
            ResourceSearchBorder.Background = originalBg;
            ResourceSearchBorder.BorderBrush = originalBorder;
            timer.Stop();
        };
        timer.Start();
    }

    private void OnResourceSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return)
            return;

        var match = Vm.FindNextResource();
        e.Handled = true;
        if (match == null)
        {
            // Sin coincidencia: antes Enter no hacía nada y el usuario no sabía si el buscador
            // había funcionado. Un flash rojo breve en el borde comunica "no encontré nada"
            // sin interrumpir con un diálogo.
            FlashSearchBoxNoMatch();
            return;
        }

        int idx = ResourceGrid.Items.IndexOf(match);
        if (idx < 0) return;
        ResourceGrid.ScrollIntoView(ResourceGrid.Items[idx]);
        Vm.SelectedRow = match;
    }

    private void OnSectorJumpKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            if (Vm.GoToSectorCommand.CanExecute(null))
                Vm.GoToSectorCommand.Execute(null);
            ResourceGrid.Focus();
            e.Handled = true;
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
        if (Vm.IsReadOnly)
        {
            e.Cancel = true;
            return;
        }

        if (e.Row.Item is not CubicacionRowVm row) return;
        if (ReferenceEquals(e.Column, CantidadColumn))
            Vm.BeginFormulaBarEdit(row);
    }

    private void OnGridPreparingCellForEdit(object sender, DataGridPreparingCellForEditEventArgs e)
    {
        if (ReferenceEquals(e.Column, CodigoColumn) && e.EditingElement is TextBox tb)
        {
            _codigoEditor = tb;
            tb.TextChanged += OnCodigoEditorTextChanged;
            tb.PreviewKeyDown += OnCodigoEditorPreviewKeyDown;
            
            // Vincular el popup con la celda activa que se está editando
            AutocompletePopup.PlacementTarget = tb;
            
            // Si la edición empezó tecleando un carácter, ese carácter ya quedó en el
            // TextBox con el cursor detrás; seleccionar todo aquí lo dejaría marcado y la
            // siguiente tecla lo borraría en vez de continuar escribiendo el código.
            if (e.EditingEventArgs is KeyEventArgs or System.Windows.Input.TextCompositionEventArgs)
                tb.CaretIndex = tb.Text.Length;
            else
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
                var targetEnter = AutocompleteList.SelectedItem as AutocompleteSuggestionVm
                    ?? Vm.AutocompleteFirstItem;
                if (targetEnter != null)
                {
                    Vm.ApplyMaterialCommand.Execute(targetEnter.Material);
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    e.Handled = true;
                }
                break;

            case Key.Tab:
                // Tab con autocompletado abierto → aplica el seleccionado explícitamente,
                // o el primero solo si es coincidencia exacta (ver Key.Enter arriba).
                if (AutocompleteList.SelectedItem is AutocompleteSuggestionVm first)
                    Vm.ApplyMaterialCommand.Execute(first.Material);
                else if (Vm.AutocompleteFirstItemIsExactMatch && Vm.AutocompleteFirstItem is { } fallback)
                    Vm.ApplyMaterialCommand.Execute(fallback.Material);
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
        if (ReferenceEquals(e.Column, CodigoColumn) && e.EditingElement is TextBox tb)
        {
            tb.TextChanged -= OnCodigoEditorTextChanged;
            tb.PreviewKeyDown -= OnCodigoEditorPreviewKeyDown;
            if (ReferenceEquals(_codigoEditor, tb))
                _codigoEditor = null;
            AutocompletePopup.PlacementTarget = null;
            Vm.AutocompleteVisible = false;
        }

        if (e.EditAction == DataGridEditAction.Commit && e.Row.Item is CubicacionRowVm row)
            Vm.OnRowEdited(row);
    }

    private void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (HandleSectorNavigation(e))
            return;

        DataGridExcelNavigation.HandlePreviewKeyDown(ResourceGrid, e);
        if (e.Handled)
            return;

        bool editing = IsGridEditing();
        var modifiers = e.KeyboardDevice.Modifiers;
        // Con Alt presionado WPF entrega Key.System; la tecla real va en SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Insert o Ctrl+N → agregar nueva fila
        if ((e.Key == Key.Insert && modifiers == ModifierKeys.None && !editing) || (e.Key == Key.N && modifiers == ModifierKeys.Control && !editing))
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

        // Ctrl+D → duplicar fila seleccionada
        if (e.Key == Key.D && modifiers == ModifierKeys.Control && !editing)
        {
            if (Vm.DuplicateRowCommand.CanExecute(null))
                Vm.DuplicateRowCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Ctrl + (OEM Plus o Add del numpad) → insertar fila en la posición actual
        if (modifiers == ModifierKeys.Control && (key == Key.OemPlus || key == Key.Add))
        {
            if (Vm.InsertRowCommand.CanExecute(null))
            {
                if (editing)
                {
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Row, true);
                }
                Vm.InsertRowCommand.Execute(null);
            }
            e.Handled = true;
            return;
        }

        // Ctrl - (OEM Minus o Subtract del numpad) → eliminar fila(s) activa(s)
        if (modifiers == ModifierKeys.Control && (key == Key.OemMinus || key == Key.Subtract))
        {
            if (Vm.DeleteRowCommand.CanExecute(null))
            {
                if (editing)
                {
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Row, true);
                }
                Vm.DeleteRowCommand.Execute(null);
            }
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

        // Alt+Arriba/Abajo → navegar entre partidas (incluso editando)
        if (modifiers == ModifierKeys.Alt)
        {
            if (key == Key.Up)
            {
                if (editing)
                {
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Row, true);
                }
                NavigatePartida(-1);
                e.Handled = true;
                return;
            }
            if (key == Key.Down)
            {
                if (editing)
                {
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Row, true);
                }
                NavigatePartida(1);
                e.Handled = true;
                return;
            }
        }

        // Alt+Shift+Arriba/Abajo → reordenar fila
        if (modifiers == (ModifierKeys.Alt | ModifierKeys.Shift) && !editing)
        {
            if (key == Key.Up && Vm.MoveRowUpCommand.CanExecute(null))
            {
                Vm.MoveRowUpCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (key == Key.Down && Vm.MoveRowDownCommand.CanExecute(null))
            {
                Vm.MoveRowDownCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }
    }

    private void NavigatePartida(int delta)
    {
        MoveSelectedPartida(delta);
    }

    private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        => SyncGridSelectionFromGrid();

    private void OnGridCurrentCellChanged(object sender, EventArgs e)
        => SyncGridSelectionFromGrid();

    private void SyncGridSelectionFromGrid()
    {
        var selected = ResourceGrid.SelectedCells.Select(c => c.Item).OfType<CubicacionRowVm>().Distinct().ToList();
        if (selected.Count == 0 && ResourceGrid.CurrentCell.Item is CubicacionRowVm currentFromCell)
            selected.Add(currentFromCell);

        Vm.SyncGridRowSelection(selected);

        CubicacionRowVm? activeRow = ResourceGrid.CurrentCell.Item as CubicacionRowVm
            ?? ResourceGrid.SelectedItem as CubicacionRowVm;
        Vm.SelectedRow = activeRow;

        // Al cambiar de celda activa, cerrar el autocompletado para evitar molestias visuales
        Vm.AutocompleteVisible = false;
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

    private void OnTipoSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // SelectionChanged también se dispara cuando el BINDING actualiza el combo al cambiar
        // de fila seleccionada (no solo cuando el usuario elige un tipo). Sin este guard, el
        // solo hecho de recorrer filas marcaba el proyecto como "Cambios sin guardar" y
        // empujaba puntos de undo espurios. El teclado/mouse del usuario siempre deja el
        // foco dentro del combo; las actualizaciones programáticas del binding, no.
        if (sender is not ComboBox combo || !combo.IsKeyboardFocusWithin)
            return;

        // El combo de Tipo bindea directo a SelectedRow.Tipo (no pasa por RightPanelVm), así
        // que hay que avisar al ViewModel para que recalcule totales y marque cambios pendientes.
        if (Vm.SelectedRow != null)
            Vm.OnRowEdited(Vm.SelectedRow);
    }

    // ── Autocompletado (clic con ratón) ───────────────────────────────────
    private void OnAutocompleteMaterialSelected(object sender, MouseButtonEventArgs e)
    {
        if (AutocompleteList.SelectedItem is AutocompleteSuggestionVm suggestion)
            Vm.ApplyMaterialCommand.Execute(suggestion.Material);
    }

    private void OnAutocompleteKeyDown(object sender, KeyEventArgs e)
    {
        if (AutocompleteList.Items.Count == 0)
            return;

        switch (e.Key)
        {
            case Key.Down:
                MoveAutocompleteSelection(+1);
                e.Handled = true;
                break;
            case Key.Up:
                MoveAutocompleteSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                var targetListEnter = AutocompleteList.SelectedItem as AutocompleteSuggestionVm
                    ?? Vm.AutocompleteFirstItem;
                if (targetListEnter != null)
                {
                    Vm.ApplyMaterialCommand.Execute(targetListEnter.Material);
                    ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    e.Handled = true;
                }
                break;
            case Key.Tab:
                if (AutocompleteList.SelectedItem is AutocompleteSuggestionVm material)
                {
                    Vm.ApplyMaterialCommand.Execute(material.Material);
                    e.Handled = true;
                }
                else if (Vm.AutocompleteFirstItemIsExactMatch && Vm.AutocompleteFirstItem is { } first)
                {
                    Vm.ApplyMaterialCommand.Execute(first.Material);
                    e.Handled = true;
                }
                break;
            case Key.Escape:
                Vm.AutocompleteVisible = false;
                _codigoEditor?.Focus();
                e.Handled = true;
                break;
            default:
                _codigoEditor?.Focus();
                break;
        }
    }

    // ── Selección de partida desde la lista ───────────────────────────────
    private void OnPartidaSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PartidasList.SelectedItem is not PartidaListItemVm partida)
            return;

        if (!partida.EsPartida)
        {
            // Los títulos de sección no son seleccionables: el ViewModel ya ignoró la
            // asignación, pero el ListBox (binding TwoWay) igual marca el título como
            // "seleccionado" visualmente. Reponer la selección en la partida activa real.
            PartidasList.SelectedItem = Vm.SelectedPartida;
            return;
        }

        Vm.SelectedPartida = partida;
        // Scroll a la primera fila de la grilla al cambiar partida
        if (ResourceGrid.Items.Count > 0)
            ResourceGrid.ScrollIntoView(ResourceGrid.Items[0]);
    }

    private void OnPartidasListPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm.SelectedPartida == null || !Vm.SelectedPartida.EsPartida) return;

        // Start typing a number or press Enter to edit the quantity directly
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            txtCantidadOficial.Focus();
            txtCantidadOficial.SelectAll();
            e.Handled = true;
        }
        else if (e.Key >= Key.D0 && e.Key <= Key.D9)
        {
            txtCantidadOficial.Focus();
            txtCantidadOficial.Text = (e.Key - Key.D0).ToString();
            txtCantidadOficial.CaretIndex = 1;
            e.Handled = true;
        }
        else if (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9)
        {
            txtCantidadOficial.Focus();
            txtCantidadOficial.Text = (e.Key - Key.NumPad0).ToString();
            txtCantidadOficial.CaretIndex = 1;
            e.Handled = true;
        }
    }

    private void OnTxtCantidadOficialPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            // Force the binding to update
            var binding = BindingOperations.GetBindingExpression(txtCantidadOficial, TextBox.TextProperty);
            binding?.UpdateSource();
            
            // Move to the next partida and focus the list again
            MoveSelectedPartida(1);
            
            // Refocus the ListBox item
            var item = PartidasList.ItemContainerGenerator.ContainerFromItem(PartidasList.SelectedItem) as ListBoxItem;
            item?.Focus();
            
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            var binding = BindingOperations.GetBindingExpression(txtCantidadOficial, TextBox.TextProperty);
            binding?.UpdateTarget(); // Revert
            var item = PartidasList.ItemContainerGenerator.ContainerFromItem(PartidasList.SelectedItem) as ListBoxItem;
            item?.Focus();
            e.Handled = true;
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────
    private bool IsGridEditing()
    {
        // Solo puede haber una fila en edición a la vez; verificar el elemento con foco
        // es O(1) en vez de iterar todos los contenedores del DataGrid.
        return Keyboard.FocusedElement is TextBox tb && FindParent<DataGridCell>(tb) != null;
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parent = System.Windows.Media.VisualTreeHelper.GetParent(child);
        while (parent != null)
        {
            if (parent is T found) return found;
            parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
        }
        return null;
    }

    private void ApplyGridMode()
    {
        foreach (var column in _sectorColumns)
            ResourceGrid.Columns.Remove(column);
        _sectorColumns.Clear();

        if (!Vm.IsSectorMatrixMode)
        {
            // Modo Detalle: mostrar MAT UF / MO UF / TOTAL UF / ÁREA
            if (!ResourceGrid.Columns.Contains(MaterialPriceColumn)) ResourceGrid.Columns.Insert(5, MaterialPriceColumn);
            if (!ResourceGrid.Columns.Contains(LaborPriceColumn)) ResourceGrid.Columns.Insert(6, LaborPriceColumn);
            if (!ResourceGrid.Columns.Contains(TotalPriceColumn)) ResourceGrid.Columns.Insert(7, TotalPriceColumn);
            if (!ResourceGrid.Columns.Contains(AreaColumn)) ResourceGrid.Columns.Insert(8, AreaColumn);
            MaterialPriceColumn.Visibility = Visibility.Visible;
            LaborPriceColumn.Visibility = Visibility.Visible;
            TotalPriceColumn.Visibility = Visibility.Visible;
            AreaColumn.Visibility = Visibility.Visible;
            ResourceGrid.FrozenColumnCount = 5;
            return;
        }

        // Modo Casillas: ocultar MAT UF / MO UF / TOTAL UF / ÁREA para dar más espacio a sectores
        ResourceGrid.Columns.Remove(MaterialPriceColumn);
        ResourceGrid.Columns.Remove(LaborPriceColumn);
        ResourceGrid.Columns.Remove(TotalPriceColumn);
        ResourceGrid.Columns.Remove(AreaColumn);
        ResourceGrid.FrozenColumnCount = 5;

        for (int slot = 0; slot < CubicacionViewModel.SectorWindowSize; slot++)
        {
            int absoluteOffset = Vm.GetAbsoluteSectorOffset(slot);
            string headerText = slot < Vm.VisibleSectorHeaders.Count
                ? Vm.VisibleSectorHeaders[slot]
                : "";

            var header = new StackPanel
            {
                ToolTip = headerText,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            header.Children.Add(new TextBlock
            {
                Text = headerText,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                MaxWidth = 64,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            var elementStyle = new Style(typeof(TextBlock));
            elementStyle.Setters.Add(new Setter(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right));
            elementStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(3, 0, 7, 0)));

            var editingStyle = new Style(typeof(TextBox));
            editingStyle.Setters.Add(new Setter(TextBox.HorizontalContentAlignmentProperty, HorizontalAlignment.Right));
            editingStyle.Setters.Add(new Setter(TextBox.PaddingProperty, new Thickness(3, 0, 5, 0)));

            var cellStyle = new Style(typeof(DataGridCell), (Style)FindResource("DataGridCell.Excel"));
            cellStyle.Setters.Add(new Setter(Control.BackgroundProperty, (System.Windows.Media.Brush)FindResource("Brush.Surface2")));

            var column = new DataGridTextColumn
            {
                Header = header,
                Width = 72,
                MinWidth = 62,
                CanUserSort = false,
                Binding = new Binding($"SectorValues[{slot}]")
                {
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.LostFocus
                },
                ElementStyle = elementStyle,
                EditingElementStyle = editingStyle,
                CellStyle = cellStyle
            };

            ResourceGrid.Columns.Add(column);
            _sectorColumns.Add(column);
        }
    }

    private bool HandleSectorNavigation(KeyEventArgs e)
    {
        if (!Vm.IsSectorMatrixMode || _sectorColumns.Count == 0)
            return false;

        var modifiers = e.KeyboardDevice.Modifiers;
        int currentSlot = _sectorColumns.IndexOf(ResourceGrid.CurrentCell.Column);

        // Soporte para Tab y Shift+Tab en los bordes de la ventana
        if (e.Key == Key.Tab)
        {
            bool shiftPressed = (modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            if (!shiftPressed && currentSlot == _sectorColumns.Count - 1)
            {
                ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                if (Vm.MoveSectorWindow(1))
                {
                    FocusSectorColumn(_sectorColumns.Count - 1);
                    e.Handled = true;
                    return true;
                }
            }
            else if (shiftPressed && currentSlot == 0)
            {
                ResourceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                if (Vm.MoveSectorWindow(-1))
                {
                    FocusSectorColumn(0);
                    e.Handled = true;
                    return true;
                }
            }
        }

        if (modifiers == ModifierKeys.Control && e.Key is Key.Left or Key.Right)
        {
            // Ctrl+Izquierda en el primer sector visible → volver a la columna Código
            if (e.Key == Key.Left && currentSlot == 0)
            {
                FocusCodigoColumn();
                e.Handled = true;
                return true;
            }

            // Ctrl+Derecha desde la columna Código → ir al primer sector visible
            if (e.Key == Key.Right && ReferenceEquals(ResourceGrid.CurrentCell.Column, CodigoColumn))
            {
                FocusSectorColumn(0);
                e.Handled = true;
                return true;
            }

            int delta = e.Key == Key.Right
                ? CubicacionViewModel.SectorWindowSize
                : -CubicacionViewModel.SectorWindowSize;
            if (Vm.MoveSectorWindow(delta))
                FocusSectorColumn(e.Key == Key.Right ? 0 : _sectorColumns.Count - 1);
            e.Handled = true;
            return true;
        }

        if (modifiers != ModifierKeys.None || IsGridEditing())
            return false;

        if (e.Key == Key.Right && currentSlot == _sectorColumns.Count - 1)
        {
            if (Vm.MoveSectorWindow(1))
                FocusSectorColumn(_sectorColumns.Count - 1);
            e.Handled = true;
            return true;
        }

        if (e.Key == Key.Left && currentSlot == 0)
        {
            if (Vm.MoveSectorWindow(-1))
                FocusSectorColumn(0);
            e.Handled = true;
            return true;
        }

        return false;
    }

    private void FocusCodigoColumn()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (ResourceGrid.CurrentItem == null)
                return;

            int rowIndex = ResourceGrid.Items.IndexOf(ResourceGrid.CurrentItem);
            if (rowIndex >= 0)
            {
                DataGridExcelNavigation.FocusCell(ResourceGrid, rowIndex, CodigoColumn);
            }
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void FocusSectorColumn(int slot)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (ResourceGrid.CurrentItem == null || slot < 0 || slot >= _sectorColumns.Count)
                return;

            var column = _sectorColumns[slot];
            int rowIndex = ResourceGrid.Items.IndexOf(ResourceGrid.CurrentItem);
            if (rowIndex >= 0)
            {
                DataGridExcelNavigation.FocusCell(ResourceGrid, rowIndex, column);
            }
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void MoveSelectedPartida(int offset)
    {
        if (Vm == null || Vm.FilteredPartidas == null || Vm.FilteredPartidas.Count <= 1)
            return;

        int currentIndex = Vm.SelectedPartida != null ? Vm.FilteredPartidas.IndexOf(Vm.SelectedPartida) : -1;
        int targetIndex = currentIndex + offset;

        while (targetIndex >= 0 && targetIndex < Vm.FilteredPartidas.Count)
        {
            var candidate = Vm.FilteredPartidas[targetIndex];
            if (candidate.EsPartida)
            {
                Vm.SelectedPartida = candidate;
                PartidasList.ScrollIntoView(candidate);

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (ResourceGrid.Items.Count > 0)
                    {
                        var firstItem = ResourceGrid.Items[0];
                        var firstCol = ResourceGrid.Columns.FirstOrDefault(c => c.Visibility == Visibility.Visible && !c.IsReadOnly)
                                       ?? ResourceGrid.Columns.FirstOrDefault(c => c.Visibility == Visibility.Visible);
                        if (firstCol != null)
                        {
                            DataGridExcelNavigation.FocusCell(ResourceGrid, 0, firstCol);
                        }
                    }
                }), System.Windows.Threading.DispatcherPriority.Loaded);
                break;
            }
            targetIndex += offset;
        }
    }
}
