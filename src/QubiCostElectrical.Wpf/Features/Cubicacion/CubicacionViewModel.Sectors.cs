using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    public const int SectorWindowSize = 15;
    public const int MaximumSectorCount = 300;

    private int sectorWindowStart;
    private bool isSectorMatrixMode = true;
    private string sectorJumpText = "";

    public ObservableCollection<string> VisibleSectorHeaders { get; } = new();

    public int SectorWindowStart
    {
        get => sectorWindowStart;
        private set
        {
            int normalized = Math.Clamp(value, 0, MaximumSectorCount - SectorWindowSize);
            if (!SetProperty(ref sectorWindowStart, normalized))
                return;

            RefreshSectorWindow();
        }
    }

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

    public string SectorWindowLabel =>
        $"Sectores {SectorWindowStart + 1:N0}–{SectorWindowStart + SectorWindowSize:N0} de {MaximumSectorCount:N0}";

    public string SectorModeDescription => IsSectorMatrixMode
        ? "15 casillas activas · las restantes se cargan al navegar"
        : "Costos, precios y atributos del recurso";

    public ICommand ShowSectorMatrixCommand { get; private set; } = null!;
    public ICommand ShowResourceDetailCommand { get; private set; } = null!;
    public ICommand PreviousSectorWindowCommand { get; private set; } = null!;
    public ICommand NextSectorWindowCommand { get; private set; } = null!;
    public ICommand GoToSectorCommand { get; private set; } = null!;
    public ICommand ManageZonasCommand { get; private set; } = null!;

    // Navegar 300 sectores de a 15 en 15 con ‹ › es lento (~20 saltos para llegar al final).
    // Este campo permite saltar directo a un sector escribiendo su número.
    public string SectorJumpText
    {
        get => sectorJumpText;
        set => SetProperty(ref sectorJumpText, value);
    }

    private void InitializeSectorMatrix()
    {
        ShowSectorMatrixCommand = new RelayCommand(() => IsSectorMatrixMode = true);
        ShowResourceDetailCommand = new RelayCommand(() => IsSectorMatrixMode = false);
        PreviousSectorWindowCommand = new RelayCommand(
            () => MoveSectorWindow(-SectorWindowSize),
            () => SectorWindowStart > 0);
        NextSectorWindowCommand = new RelayCommand(
            () => MoveSectorWindow(SectorWindowSize),
            () => SectorWindowStart + SectorWindowSize < MaximumSectorCount);
        GoToSectorCommand = new RelayCommand(GoToSector);
        ManageZonasCommand = new RelayCommand(ManageZonas, () => !session.IsReadOnly);

        RefreshSectorWindow();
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

    private void GoToSector()
    {
        if (!int.TryParse(SectorJumpText.Trim(), out int sectorNumber) || sectorNumber < 1)
            return;

        SectorWindowStart = sectorNumber - 1;
        IsSectorMatrixMode = true;
        SectorJumpText = "";
    }

    public bool MoveSectorWindow(int delta)
    {
        int previous = SectorWindowStart;
        SectorWindowStart += delta;
        return previous != SectorWindowStart;
    }

    public int GetAbsoluteSectorOffset(int visibleSlot) => SectorWindowStart + visibleSlot;

    private void InitializeSectorRow(CubicacionRowVm row)
    {
        row.SectorExpressionChanged = OnSectorExpressionChanged;
        row.LoadSectorWindow(SectorWindowStart);
    }

    private void RefreshSectorWindow()
    {
        VisibleSectorHeaders.Clear();
        for (int slot = 0; slot < SectorWindowSize; slot++)
            VisibleSectorHeaders.Add(ResolveSectorHeader(SectorWindowStart + slot));

        foreach (var row in Rows)
            row.LoadSectorWindow(SectorWindowStart);

        OnPropertyChanged(nameof(SectorWindowLabel));
        OnPropertyChanged(nameof(VisibleSectorHeaders));
        (PreviousSectorWindowCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (NextSectorWindowCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private string ResolveSectorHeader(int offset)
    {
        if (selectedPartida != null &&
            session.QtyHeadersByItem.TryGetValue(selectedPartida.Id, out var headers) &&
            headers != null && offset < headers.Length &&
            !string.IsNullOrWhiteSpace(headers[offset]))
        {
            return headers[offset].Trim();
        }

        var zones = session.ZonasProyecto
            .Where(z => z.Activa)
            .OrderBy(z => z.Orden)
            .ToList();

        if (offset < zones.Count && !string.IsNullOrWhiteSpace(zones[offset].Nombre))
            return zones[offset].Nombre.Trim();

        return "";
    }

    private void OnSectorExpressionChanged(CubicacionRowVm row, int visibleSlot, string expression)
    {
        int offset = SectorWindowStart + visibleSlot;
        ApplySectorExpression(row, offset, expression, pushUndo: true, syncSectorValuesSlot: false);
    }

    public void SetSectorExpressionDirect(CubicacionRowVm row, int offset, string expression)
    {
        // Llamado desde el panel de zonas (derecho), que no toca row.SectorValues directamente,
        // por eso debe resincronizar la ventana visible si el offset cae dentro de ella.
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

        int requiredLength = Math.Max(row.Source.QtyExpressions?.Length ?? 0, offset + 1);
        var expressions = querySvc.NormalizeExpressions(row.Source.QtyExpressions, requiredLength);
        expressions[offset] = expression?.Trim() ?? string.Empty;
        var compactedExpressions = TrimTrailingEmptyExpressions(expressions);
        row.Source.QtyExpressions = compactedExpressions;
        row.Source.TotalExpression = string.Empty;
        row.Cantidad = querySvc.EvaluateStoredExpressions(session, row.Source, MaximumSectorCount);
        decimal calculatedQuantity = row.Cantidad;
        row.RefreshDisplayProperties();

        if (syncSectorValuesSlot && offset >= SectorWindowStart && offset < SectorWindowStart + SectorWindowSize)
        {
            int slot = offset - SectorWindowStart;
            row.SectorValues[slot] = expression ?? string.Empty;
        }

        cubicacionPresenter.AfterRowEdited(row.Source);
        ScheduleRefreshTotals();
        ValidateRows();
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
