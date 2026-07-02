using System;
using System.Collections.Generic;
using System.Linq;

namespace QubiCostElectrical;

public sealed record CubicacionPartidaTotals(
    decimal Materiales,
    decimal ManoObra,
    decimal CostoDirecto,
    decimal PrecioUnitario,
    decimal TotalPartida);

public sealed record CubicacionRowValidation(
    string? CodigoError,
    string? CantidadError,
    IReadOnlyList<string> Errors,
    bool HasError,
    string ErrorMessage);

public sealed class CubicacionPresenterServices
{
    public IBudgetCalculationService BudgetCalculation { get; }
    public CubicacionCompositionService Composition { get; }

    public CubicacionPresenterServices(
        IBudgetCalculationService budgetCalculation,
        CubicacionCompositionService composition)
    {
        BudgetCalculation = budgetCalculation ?? throw new ArgumentNullException(nameof(budgetCalculation));
        Composition = composition ?? throw new ArgumentNullException(nameof(composition));
    }
}

public sealed class CubicacionPresenter
{
    private readonly CubicacionPresenterServices _services;
    private readonly BudgetProjectSession _session;

    public CubicacionPresenter(CubicacionPresenterServices services, BudgetProjectSession session)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public CubicacionPartidaTotals CalculatePartidaTotals(string partidaId, IReadOnlyList<CubicacionRow> rows)
    {
        var validRows = rows.Where(r => !string.IsNullOrWhiteSpace(r.Codigo) || !string.IsNullOrWhiteSpace(r.Descripcion) || r.Cantidad != 0m || r.MatUf != 0m || r.MoUf != 0m).ToList();
        if (validRows.Count == 0)
            return new CubicacionPartidaTotals(0, 0, 0, 0, 0);

        var cost = _services.BudgetCalculation.CalculateBudget(
            validRows,
            BudgetSettings.FromValues(_session.GastosGeneralesPct, _session.UtilidadPct, _session.MetrosCuadrados));

        var item = _session.Itemizado.FirstOrDefault(x =>
            string.Equals(x.Id, partidaId, StringComparison.OrdinalIgnoreCase));
        decimal qty = item?.Cantidad ?? 1m;
        decimal precioUnitario = qty != 0 ? cost.CostoDirectoUf / qty : 0m;

        return new CubicacionPartidaTotals(
            cost.MaterialesUf,
            cost.ManoObraUf,
            cost.CostoDirectoUf,
            precioUnitario,
            cost.CostoDirectoUf);
    }

    public CubicacionRowValidation ValidateRow(CubicacionRow row)
    {
        var errors = new List<string>();
        string? codigoError = null;
        string? cantidadError = null;

        if (!string.IsNullOrWhiteSpace(row.Codigo) && !_session.Materiales.Any(m =>
                string.Equals(m.Codigo, row.Codigo, StringComparison.OrdinalIgnoreCase)))
            codigoError = $"Código '{row.Codigo}' no existe en el catálogo.";

        if (!string.IsNullOrWhiteSpace(codigoError))
            errors.Add(codigoError);

        if (row.Cantidad == 0m && !HasFormula(row) && !string.IsNullOrWhiteSpace(row.Codigo))
        {
            cantidadError = "Cantidad es cero.";
            errors.Add(cantidadError);
        }

        if (row.MatUf == 0m && row.MoUf == 0m && !string.IsNullOrWhiteSpace(row.Codigo))
            errors.Add("Precio unitario es cero.");

        return new CubicacionRowValidation(
            codigoError,
            cantidadError,
            errors,
            errors.Count > 0,
            string.Join("\n", errors));
    }

    public void AfterRowEdited(CubicacionRow row)
    {
        _session.EnsureWritable("editar cubicación");
        _session.SyncCubicacionRowComposition(row);
    }

    public void AfterMedicionesChanged(string itemId)
    {
        _session.EnsureWritable("editar mediciones de cubicación");
        _session.ApplyCubicacionMedicionesForPartida(itemId);
    }

    public void DeleteRows(IReadOnlyCollection<string> rowIds)
    {
        if (rowIds == null || rowIds.Count == 0)
            return;

        _session.EnsureWritable("eliminar recursos de cubicación");
        _session.RemoveCubicacionRows(rowIds);
        _session.MarkDirty("cubicacion");
    }

    private static bool HasFormula(CubicacionRow row)
        => !string.IsNullOrWhiteSpace(row.TotalExpression)
           || (row.QtyExpressions != null && row.QtyExpressions.Any(e => !string.IsNullOrWhiteSpace(e)));
}
