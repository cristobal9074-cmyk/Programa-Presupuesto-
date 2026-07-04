using System;
using System.Collections.Generic;
using System.Globalization;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private string formulaBarText = "";
    private string formulaBarResult = "";
    private bool formulaBarHasError;

    public string FormulaBarText
    {
        get => formulaBarText;
        set
        {
            if (SetProperty(ref formulaBarText, value))
                EvaluateFormulaBar(value);
        }
    }

    public string FormulaBarResult
    {
        get => formulaBarResult;
        private set => SetProperty(ref formulaBarResult, value);
    }

    public bool FormulaBarHasError
    {
        get => formulaBarHasError;
        private set => SetProperty(ref formulaBarHasError, value);
    }

    private void UpdateFormulaBar()
    {
        if (selectedRow == null)
        {
            formulaBarText = "";
            formulaBarResult = "";
            formulaBarHasError = false;
            OnPropertyChanged(nameof(FormulaBarText));
            OnPropertyChanged(nameof(FormulaBarResult));
            OnPropertyChanged(nameof(FormulaBarHasError));
            return;
        }

        string expr = selectedRow.Source.TotalExpression;
        if (string.IsNullOrWhiteSpace(expr) && selectedRow.Source.QtyExpressions?.Length > 0)
            expr = selectedRow.Source.QtyExpressions[0] ?? "";

        if (string.IsNullOrWhiteSpace(expr))
            expr = selectedRow.Cantidad.ToString(CultureInfo.InvariantCulture);

        formulaBarText = expr;
        OnPropertyChanged(nameof(FormulaBarText));
        EvaluateFormulaBar(expr);
    }

    private void EvaluateFormulaBar(string expr)
    {
        if (string.IsNullOrWhiteSpace(expr))
        {
            FormulaBarResult = "";
            FormulaBarHasError = false;
            return;
        }

        var variables = selectedPartida != null
            ? querySvc.BuildFormulaVariables(session, selectedPartida.Id)
            : new Dictionary<string, decimal>();

        var result = QuantityFormulaService.Evaluate(expr, variables);
        if (result.Success)
        {
            FormulaBarResult = $"= {result.Value:N4}";
            FormulaBarHasError = false;
        }
        else
        {
            FormulaBarResult = result.Error;
            FormulaBarHasError = true;
        }
    }

    public void CommitFormulaBarToSelectedRow()
    {
        if (!CanEdit || SelectedRow == null)
            return;

        string expr = (formulaBarText ?? "").Trim();
        if (string.IsNullOrEmpty(expr))
        {
            SelectedRow.Source.TotalExpression = "";
            SelectedRow.Source.QtyExpressions = Array.Empty<string>();
            SelectedRow.Cantidad = 0m;
        }
        else
        {
            bool isFormula = QuantityFormulaService.IsFormulaLike(expr);
            if (isFormula)
            {
                SelectedRow.Source.TotalExpression = expr;
                cubicacionPresenter.AfterRowEdited(SelectedRow.Source);
                decimal evaluated = querySvc.EvaluateStoredExpressions(session, SelectedRow.Source);
                SelectedRow.Cantidad = evaluated;
            }
            else
            {
                string normalized = expr.Replace(",", ".");
                if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal v))
                {
                    SelectedRow.Source.TotalExpression = "";
                    SelectedRow.Source.QtyExpressions = Array.Empty<string>();
                    SelectedRow.Cantidad = v;
                }
                else
                    return;
            }
        }

        OnRowEdited(SelectedRow);
        UpdateFormulaBar();
    }

    public void CommitFormulaBar() => CommitFormulaBarToSelectedRow();

    public void AbortFormulaBar() => UpdateFormulaBar();

    public void BeginFormulaBarEdit(CubicacionRowVm row)
    {
        if (SelectedRow == null || !ReferenceEquals(SelectedRow, row)) return;
    }
}
