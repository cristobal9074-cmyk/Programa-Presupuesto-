using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private CalculadoraPage? _calculadoraPage;
    private List<CalcCellRow>? _calculadoraFallback;

    private List<CalcCellRow> GetCalculadoraSnapshot()
    {
        if (_calculadoraPage != null && !_calculadoraPage.IsDisposed)
            return _calculadoraPage.GetSnapshot();
        return _calculadoraFallback ?? new List<CalcCellRow>();
    }

    private void LoadCalculadoraSnapshot(List<CalcCellRow>? cells)
    {
        _calculadoraFallback = cells;
        if (_calculadoraPage != null && !_calculadoraPage.IsDisposed)
            _calculadoraPage.LoadSnapshot(cells);
    }

    private void ClearCalculadoraMemory()
    {
        _calculadoraFallback = null;
        if (_calculadoraPage != null && !_calculadoraPage.IsDisposed)
            _calculadoraPage.ClearAll();
    }

    private void SaveCalculadoraFromGrid()
    {
        if (_calculadoraPage != null && !_calculadoraPage.IsDisposed)
            _calculadoraPage.CommitEdit();
    }

    private void ShowCalculadora()
    {
        ClearWorkspaceControls();

        var initialCells = _calculadoraFallback ?? projectSession.Calculadora;

        _calculadoraPage = new CalculadoraPage(
            initialCells,
            pushUndo: (reason, captureUi) => PushUndoPoint(reason, captureUiState: captureUi),
            reportError: ReportHandledException,
            setStatus: msg => status.Text = msg,
            insertBudgetSummary: InsertBudgetSummaryIntoCalculator);

        workspace.Controls.Add(_calculadoraPage);
    }

    private void InsertBudgetSummaryIntoCalculator()
    {
        if (_calculadoraPage == null || _calculadoraPage.IsDisposed) return;
        try
        {
            SaveCurrentUiStateSafe();
            PushUndoPoint("Insertar resumen de presupuesto en hoja de cálculos", captureUiState: false);

            var totals = GetProjectTotals();
            var cost = GetCostBreakdown();

            _calculadoraPage.SetRaw(0, 0, "Proyecto");
            _calculadoraPage.SetRaw(0, 1, ProjectTitle());
            _calculadoraPage.SetRaw(1, 0, "Cliente");
            _calculadoraPage.SetRaw(1, 1, currentClientName);
            _calculadoraPage.SetRaw(3, 0, $"Materiales {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(3, 1, CalculadoraPage.FmtDecimal(ConvertUfToProjectCurrency(totals.Material)));
            _calculadoraPage.SetRaw(4, 0, $"Mano de obra {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(4, 1, CalculadoraPage.FmtDecimal(ConvertUfToProjectCurrency(totals.ManoObra)));
            _calculadoraPage.SetRaw(5, 0, $"Costo directo {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(5, 1, "=B4+B5");
            _calculadoraPage.SetRaw(6, 0, $"Gastos generales {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(6, 1, CalculadoraPage.FmtDecimal(ConvertUfToProjectCurrency(cost.GastosGenerales)));
            _calculadoraPage.SetRaw(7, 0, $"Subtotal {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(7, 1, "=B6+B7");
            _calculadoraPage.SetRaw(8, 0, $"Utilidad {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(8, 1, CalculadoraPage.FmtDecimal(ConvertUfToProjectCurrency(cost.Utilidad)));
            _calculadoraPage.SetRaw(9, 0, $"Total venta {ProjectCurrencyLabel()}");
            _calculadoraPage.SetRaw(9, 1, "=B8+B9");
            _calculadoraPage.SetRaw(10, 0, $"{ProjectCurrencyLabel()}/m²");
            _calculadoraPage.SetRaw(10, 1, metrosCuadrados > 0 ? "=B10/" + CalculadoraPage.FmtDecimal(metrosCuadrados) : "0");

            _calculadoraPage.RefreshGrid();
            status.Text = "Resumen del presupuesto insertado en la hoja de cálculos.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Insertar resumen en hoja de cálculos", showUser: true);
        }
    }
}
