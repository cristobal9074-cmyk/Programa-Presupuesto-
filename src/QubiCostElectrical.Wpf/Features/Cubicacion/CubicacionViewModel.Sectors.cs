using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    public const int MaximumSectorCount = 300;
    // Antes 15: la matriz mostraba una "ventana" de 15 casillas a la vez y saltar más allá
    // recargaba todo (headers, valores de cada fila) — se sentía como cambiar de zona en vez
    // de desplazarse por una sola hoja de cálculo continua. Ahora las 300 columnas existen
    // siempre como columnas reales de la grilla y WPF las virtualiza
    // (EnableColumnVirtualization), así que mover el foco o hacer scroll no dispara ningún
    // recálculo — igual que desplazarse por una hoja de Excel ancha. Ya no hay concepto de
    // "ventana visible": los offsets de sector (0-299) se usan directos en toda la clase.
    public const int SectorWindowSize = MaximumSectorCount;

    private bool isSectorMatrixMode = true;

    public ObservableCollection<string> VisibleSectorHeaders { get; } = new();

    public bool IsSectorMatrixMode
    {
        get => isSectorMatrixMode;
        set
        {
            if (!SetProperty(ref isSectorMatrixMode, value))
                return;

            OnPropertyChanged(nameof(IsDetailMode));
            OnPropertyChanged(nameof(SectorModeDescription));
        }
    }

    public bool IsDetailMode => !IsSectorMatrixMode;

    public string SectorModeDescription => IsSectorMatrixMode
        ? "300 casillas · desplazate con las flechas o el scroll horizontal"
        : "Costos, precios y atributos del recurso";

    public ICommand ShowSectorMatrixCommand { get; private set; } = null!;
    public ICommand ShowResourceDetailCommand { get; private set; } = null!;
    public ICommand ManageZonasCommand { get; private set; } = null!;
    public ICommand OpenHojaCubicacionCommand { get; private set; } = null!;

    private void InitializeSectorMatrix()
    {
        ShowSectorMatrixCommand = new RelayCommand(() => IsSectorMatrixMode = true);
        ShowResourceDetailCommand = new RelayCommand(() => IsSectorMatrixMode = false);
        ManageZonasCommand = new RelayCommand(ManageZonas, () => !session.IsReadOnly);
        OpenHojaCubicacionCommand = new RelayCommand(OpenHojaCubicacion);

        RefreshSectorWindow();
    }

    // Alt+clic (o "Ir a Hoja de Cubicación" del menú contextual) en una casilla de la matriz de
    // sectores: abre la Hoja de Cubicación en modo selección y, si el usuario elige un valor
    // (columna Suma de un ítem), lo escribe directo en ESA casilla — misma ruta que escribir la
    // expresión a mano (undo, recálculo, guardado, todo igual).
    public void PickSectorValueFromHojaCubicacion(CubicacionRowVm row, int absoluteOffset)
    {
        if (session.IsReadOnly)
            return;

        var itemsGuardados = session.HojaCubicacion.Select(HojaCubicacionItemVm.FromSaved).ToList();
        var (pickedValue, itemsActuales) = HojaCubicacionDialog.PickValue(System.Windows.Application.Current.MainWindow, itemsGuardados);

        session.HojaCubicacion.Clear();
        session.HojaCubicacion.AddRange(itemsActuales.Select(vm => vm.ToSaved()));
        session.MarkDirty("hoja_cubicacion");

        if (pickedValue == null)
            return;

        string expression = pickedValue.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        ApplySectorExpression(row, absoluteOffset, expression, pushUndo: true, syncSectorValuesSlot: true);
    }

    // Herramienta de cubicación con trazabilidad: se guarda con el proyecto (tabla propia en el
    // .qce), no solo en memoria — cerrar el diálogo (Esc, botón Cerrar o la X), cerrar el
    // proyecto o cerrar la app entera no debe perder lo escrito. Se permite abrirla aunque la
    // sesión esté en modo solo lectura; simplemente no se guardan los cambios en ese caso.
    private void OpenHojaCubicacion()
    {
        var itemsGuardados = session.HojaCubicacion.Select(HojaCubicacionItemVm.FromSaved).ToList();
        var dialog = new HojaCubicacionDialog(itemsGuardados) { Owner = System.Windows.Application.Current.MainWindow };
        dialog.ShowDialog();

        if (session.IsReadOnly)
            return;

        session.HojaCubicacion.Clear();
        session.HojaCubicacion.AddRange(dialog.Items.Select(vm => vm.ToSaved()));
        HasPendingChanges = true;
        SaveStatusText = "Cambios sin guardar";
        session.MarkDirty("hoja_cubicacion");
    }

    private void ManageZonas()
    {
        if (session.IsReadOnly)
            return;

        var dialog = new ZonasProyectoDialog(session.ZonasProyecto);
        if (dialog.ShowDialog() != true)
            return;

        host.UndoService.PushUndoPoint(session, "Editar zonas del proyecto");
        session.ZonasProyecto.Clear();
        session.ZonasProyecto.AddRange(dialog.Zonas);

        RefreshSectorWindow();
        if (SelectedRow != null)
            RightPanel.LoadRow(SelectedRow);
        MarkDirty();
    }

    internal void InitializeSectorRow(CubicacionRowVm row)
    {
        row.SectorExpressionChanged = OnSectorExpressionChanged;
        row.LoadSectorWindow(0);
        RefreshSectorDisplayValues(row);
    }

    // Recalcula y publica en SectorDisplayValues el RESULTADO de cada fórmula de sector (ej.
    // celda con "2+3" muestra "5"), igual que una celda de Excel que muestra el resultado y no
    // el texto de la fórmula. SectorValues (el texto crudo) no se toca acá — solo se usa
    // mientras se está editando la celda.
    private void RefreshSectorDisplayValues(CubicacionRowVm row)
    {
        querySvc.EvaluateStoredExpressions(session, row.Source, MaximumSectorCount, (offset, value) =>
            row.SetSectorDisplayValue(offset, CubicacionRowVm.FormatDecimal(value)));
    }

    internal void RefreshSectorWindow()
    {
        VisibleSectorHeaders.Clear();
        for (int offset = 0; offset < MaximumSectorCount; offset++)
            VisibleSectorHeaders.Add(ResolveSectorHeader(offset));

        foreach (var row in Rows)
        {
            row.LoadSectorWindow(0);
            RefreshSectorDisplayValues(row);
        }

        OnPropertyChanged(nameof(VisibleSectorHeaders));
    }

    private string ResolveSectorHeader(int offset)
    {
        var zones = session.ZonasProyecto
            .Where(z => z.Activa)
            .OrderBy(z => z.Orden)
            .ToList();

        if (offset < zones.Count && !string.IsNullOrWhiteSpace(zones[offset].Nombre))
            return zones[offset].Nombre.Trim();

        if (selectedPartida != null &&
            session.QtyHeadersByItem.TryGetValue(selectedPartida.Id, out var headers) &&
            headers != null && offset < headers.Length &&
            !string.IsNullOrWhiteSpace(headers[offset]))
        {
            return headers[offset].Trim();
        }

        return "";
    }

    private void OnSectorExpressionChanged(CubicacionRowVm row, int offset, string expression)
        => ApplySectorExpression(row, offset, expression, pushUndo: true, syncSectorValuesSlot: false);

    public void SetSectorExpressionDirect(CubicacionRowVm row, int offset, string expression)
    {
        // Llamado desde el panel de zonas (derecho), que no toca row.SectorValues directamente,
        // por eso debe resincronizarlo acá.
        ApplySectorExpression(row, offset, expression, pushUndo: false, syncSectorValuesSlot: true);
    }

    private void ApplySectorExpression(CubicacionRowVm row, int offset, string? expression, bool pushUndo, bool syncSectorValuesSlot)
    {
        if (session.IsReadOnly || offset < 0 || offset >= MaximumSectorCount)
            return;

        if (pushUndo && !hasPendingUndoForEdit)
        {
            host.UndoService.PushUndoPoint(session, $"Editar sector {offset + 1}");
            hasPendingUndoForEdit = true;
        }

        // Editar SOLO una casilla de sector (sin tocar antes Código/Descripción/Cantidad) en una
        // fila de relleno nueva nunca la persistía en session.Cubicacion — a diferencia de
        // OnRowEdited (usado por las demás columnas), este camino no llamaba a
        // EnsureRowInSession. La fila quedaba huérfana y su contenido se perdía al cambiar de
        // partida o guardar, dando la impresión de que "solo se pegó la última casilla" al
        // pegar/escribir varias casillas seguidas de una fila nueva.
        EnsureRowInSession(row);

        int requiredLength = Math.Max(row.Source.QtyExpressions?.Length ?? 0, offset + 1);
        var expressions = querySvc.NormalizeExpressions(row.Source.QtyExpressions, requiredLength);
        expressions[offset] = expression?.Trim() ?? string.Empty;
        var compactedExpressions = TrimTrailingEmptyExpressions(expressions);
        row.Source.QtyExpressions = compactedExpressions;
        row.Source.TotalExpression = string.Empty;
        // Blanquear primero la celda editada: EvaluateStoredExpressions solo invoca el callback
        // para sectores con expresión NO vacía, así que si se borró el contenido de la celda
        // (offset justo editado ahora vacío), el callback no la toca y quedaría mostrando el
        // valor calculado anterior si no se limpia acá.
        if (string.IsNullOrWhiteSpace(expressions[offset]))
            row.SetSectorDisplayValue(offset, string.Empty);
        row.Cantidad = querySvc.EvaluateStoredExpressions(session, row.Source, MaximumSectorCount, (zoneOffset, zoneValue) =>
            row.SetSectorDisplayValue(zoneOffset, CubicacionRowVm.FormatDecimal(zoneValue)));
        decimal calculatedQuantity = row.Cantidad;
        row.RefreshDisplayProperties();

        if (syncSectorValuesSlot)
            row.SectorValues[offset] = expression ?? string.Empty;

        cubicacionPresenter.AfterRowEdited(row.Source);
        ScheduleRefreshTotals();
        ValidateRow(row);
        UpdatePartidaCount(selectedPartida);
        NotifyCubicacionSummaryChanged();
        MarkDirty();
        // Los observadores de sesión pueden recomponer la fila legacy al publicar el cambio.
        // Se consolida al final para conservar sectores vacíos intermedios y el sector 300.
        row.Source.QtyExpressions = compactedExpressions;
        row.Cantidad = calculatedQuantity;
        session.SyncCubicacionRowComposition(row.Source);
        if (ReferenceEquals(SelectedRow, row))
            RightPanel.LoadRow(row);
    }

    private static string[] TrimTrailingEmptyExpressions(string[] expressions)
    {
        int last = expressions.Length - 1;
        while (last >= 0 && string.IsNullOrWhiteSpace(expressions[last]))
            last--;

        if (last < 0)
            return Array.Empty<string>();

        var result = new string[last + 1];
        Array.Copy(expressions, result, result.Length);
        return result;
    }
}
