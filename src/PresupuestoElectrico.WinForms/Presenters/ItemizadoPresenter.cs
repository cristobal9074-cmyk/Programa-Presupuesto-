using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

public sealed record ItemizadoGridState(
    IReadOnlyList<ItemizadoRow> Rows,
    PartidaCompletionSummary Completion);

public sealed record ItemizadoImportPlan(
    IReadOnlyList<ItemizadoRow> Rows,
    int Partidas,
    int Titulos,
    bool RequiresReplaceConfirmation,
    int CurrentRowCount,
    string ActionLabel);

public sealed record ItemizadoCubicacionNavigation(
    string ItemId,
    string ItemCode,
    string Description);

public sealed class ItemizadoPresenter
{
    private readonly AppServices _services;
    private readonly BudgetProjectSession _session;
    private readonly ImportarItemizadoUseCase _importarItemizado;
    private readonly PegarItemizadoUseCase _pegarItemizado;

    public ItemizadoPresenter(
        AppServices services,
        BudgetProjectSession session,
        ImportarItemizadoUseCase importarItemizado,
        PegarItemizadoUseCase pegarItemizado)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _importarItemizado = importarItemizado ?? throw new ArgumentNullException(nameof(importarItemizado));
        _pegarItemizado = pegarItemizado ?? throw new ArgumentNullException(nameof(pegarItemizado));
    }

    public ItemizadoGridState BuildGridState()
    {
        var rows = _session.Itemizado;
        var completion = _services.PartidaCompletion.Build(rows, _session.Cubicacion);
        return new ItemizadoGridState(rows, completion);
    }

    public void SyncFromView(IReadOnlyList<ItemizadoEditableCell> cells)
        => _services.Itemizado.SyncEditableRows(_session.Itemizado, cells);

    public (ItemizadoImportPlan? Plan, string? Error) TryBuildImportPlan(string filePath, string actionLabel = "Importar itemizado")
    {
        var table = _services.ItemizadoSpreadsheet.ReadFirstWorksheet(filePath);
        return TryBuildImportPlanFromTable(table, actionLabel);
    }

    public (ItemizadoImportPlan? Plan, string? Error) TryBuildImportPlanFromTable(
        IReadOnlyList<IReadOnlyList<string>> table,
        string actionLabel = "Importar itemizado")
    {
        var mutable = table.Select(row => row.ToList()).ToList();
        var result = _importarItemizado.Execute(mutable);
        if (!string.IsNullOrWhiteSpace(result.Error))
            return (null, result.Error);

        return (BuildImportPlan(result.Rows, actionLabel), null);
    }

    public (PegarItemizadoResult Result, ItemizadoImportPlan? Plan) TryBuildPastePlan(string clipboardText)
    {
        var result = _pegarItemizado.Execute(clipboardText);
        if (result.Rows.Count == 0)
            return (result, null);

        return (result, BuildImportPlan(result.Rows, "Pegar itemizado"));
    }

    public void CommitReplace(IReadOnlyList<ItemizadoRow> rows)
    {
        _services.Itemizado.ReplaceAll(
            _session.Itemizado,
            _session.Cubicacion,
            _session.QtyHeadersByItem,
            rows);
        _session.ClearCubicacionCompositionLayers();
    }

    public string BuildReplaceConfirmationMessage(int currentRowCount, string actionLabel)
        => $"Esto reemplazará el itemizado actual ({currentRowCount:N0} filas) y borrará la cubicación asociada.\n\n¿Continuar?";

    public string BuildDeleteConfirmationMessage(string description)
        => $"¿Eliminar?\n\n{description}";

    public string BuildClearConfirmationMessage()
        => "¿Vaciar todo el itemizado?\n\nEsto también eliminará la cubicación asociada.";

    public string BuildImportStatusMessage(int partidas, int titulos)
    {
        string detail = titulos > 0
            ? $"{partidas:N0} partidas · {titulos:N0} títulos"
            : $"{partidas:N0} partidas";
        return detail;
    }

    public ItemizadoMutationResult AddBelow(int selectedIndex, string desc, string unidad)
        => _services.Itemizado.AddBelow(_session.Itemizado, selectedIndex, desc, unidad);

    public ItemizadoMutationResult AddTitle()
        => _services.Itemizado.AddTitle(_session.Itemizado);

    public ItemizadoMutationResult Move(int selectedIndex, int direction)
        => _services.Itemizado.Move(_session.Itemizado, selectedIndex, direction);

    public ItemizadoMutationResult MoveTo(int fromIndex, int toIndex)
        => _services.Itemizado.MoveTo(_session.Itemizado, fromIndex, toIndex);

    public ItemizadoMutationResult DeleteAt(int selectedIndex)
        => _services.Itemizado.DeleteAt(
            _session.Itemizado,
            _session.Cubicacion,
            _session.QtyHeadersByItem,
            selectedIndex);

    public void ClearAll()
    {
        _services.Itemizado.Clear(_session.Itemizado, _session.Cubicacion, _session.QtyHeadersByItem);
        _session.ClearCubicacionCompositionLayers();
    }

    public void ApplyAssistedPartida(int rowIndex, string code, string description, string unit)
        => _services.Itemizado.ApplyAssistedPartidaDetails(_session.Itemizado, rowIndex, code, description, unit);

    public ItemizadoCubicacionNavigation? TryBuildCubicacionNavigation(string itemId)
    {
        var item = _session.Itemizado.FirstOrDefault(x =>
            string.Equals(x.Id, itemId ?? "", StringComparison.OrdinalIgnoreCase));
        if (item == null || item.EsTitulo)
            return null;

        return new ItemizadoCubicacionNavigation(item.Id, item.Item ?? "", item.Descripcion ?? "");
    }

    public string? ValidateCubicacionNavigation(string itemId)
    {
        var item = _session.Itemizado.FirstOrDefault(x =>
            string.Equals(x.Id, itemId ?? "", StringComparison.OrdinalIgnoreCase));
        if (item == null || item.EsTitulo)
            return "Selecciona una partida, no un título, para cubicar.";
        return null;
    }

    public int CountRows() => _session.Itemizado.Count;

    public ItemizadoRow? GetRowAt(int index)
        => index >= 0 && index < _session.Itemizado.Count ? _session.Itemizado[index] : null;

    private ItemizadoImportPlan BuildImportPlan(IReadOnlyList<ItemizadoRow> rows, string actionLabel)
    {
        int partidas = rows.Count(r => !r.EsTitulo);
        int titulos = rows.Count(r => r.EsTitulo);
        return new ItemizadoImportPlan(
            rows,
            partidas,
            titulos,
            _session.Itemizado.Count > 0,
            _session.Itemizado.Count,
            actionLabel);
    }
}
