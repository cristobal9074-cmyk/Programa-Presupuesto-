using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace QubiCostElectrical;

public interface ICubicacionTakeoffQueryService
{
    Dictionary<string, decimal> BuildFormulaVariables(BudgetProjectSession session, string itemId);
    decimal EvaluateStoredExpressions(BudgetProjectSession session, CubicacionRow row, int qtyColumnCount = 300);
    void RecalculateAll(BudgetProjectSession session, int qtyColumnCount = 300);
    void RecalculateForItem(BudgetProjectSession session, string itemId, int qtyColumnCount = 300);
    decimal ApplyRounding(CubicacionRow row, decimal value);
    string[] NormalizeExpressions(string[]? expressions, int count);
}

public sealed class CubicacionTakeoffQueryService : ICubicacionTakeoffQueryService
{
    public Dictionary<string, decimal> BuildFormulaVariables(BudgetProjectSession session, string itemId)
    {
        var variables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["m2"] = session.MetrosCuadrados,
            ["metros_cuadrados"] = session.MetrosCuadrados,
            ["valor_uf"] = session.ValorUfClp,
            ["uf_clp"] = session.ValorUfClp,
            ["dolar_clp"] = session.TipoCambioUsdClp,
            ["gastos_generales_pct"] = session.GastosGeneralesPct,
            ["utilidad_pct"] = session.UtilidadPct,
            ["herramientas_pct"] = session.HerramientasPct,
            ["mermas_pct"] = session.MermasPct,
            ["riesgo_pct"] = session.RiesgoPct,
            ["descuento_pct"] = session.DescuentoPct,
            ["iva_pct"] = session.IvaPct
        };

        var item = session.Itemizado.FirstOrDefault(x =>
            string.Equals(x.Id, itemId ?? "", StringComparison.OrdinalIgnoreCase));
        if (item != null)
        {
            variables["cantidad_item"] = item.Cantidad;
            variables["cantidad_partida"] = item.Cantidad;
        }

        foreach (var kv in session.ProjectVariables)
        {
            if (QuantityFormulaService.IsValidVariableName(kv.Key))
                variables[QuantityFormulaService.NormalizeVariableName(kv.Key)] = kv.Value;
        }

        return variables;
    }

    public decimal EvaluateStoredExpressions(BudgetProjectSession session, CubicacionRow row, int qtyColumnCount = 300)
    {
        return EvaluateStoredExpressionsCore(session, row, qtyColumnCount, null, null);
    }

    public void RecalculateAll(BudgetProjectSession session, int qtyColumnCount = 300)
    {
        var baseVariablesCache = new Dictionary<string, Dictionary<string, decimal>>(StringComparer.OrdinalIgnoreCase);
        var headersCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in session.Cubicacion)
        {
            if (!HasExpressions(row))
                continue;

            string itemKey = row.ItemId ?? string.Empty;
            if (!baseVariablesCache.TryGetValue(itemKey, out var baseVariables))
            {
                baseVariables = BuildFormulaVariables(session, itemKey);
                baseVariablesCache[itemKey] = baseVariables;
            }

            if (!headersCache.TryGetValue(itemKey, out var headers))
            {
                headers = GetHeaders(session, itemKey, qtyColumnCount);
                headersCache[itemKey] = headers;
            }

            row.Cantidad = EvaluateStoredExpressionsCore(session, row, qtyColumnCount, baseVariables, headers);
        }
    }

    public void RecalculateForItem(BudgetProjectSession session, string itemId, int qtyColumnCount = 300)
    {
        Dictionary<string, decimal>? baseVariables = null;
        string[]? headers = null;

        foreach (var row in session.Cubicacion)
        {
            if (!string.Equals(row.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!HasExpressions(row))
                continue;

            baseVariables ??= BuildFormulaVariables(session, itemId);
            headers ??= GetHeaders(session, itemId, qtyColumnCount);

            row.Cantidad = EvaluateStoredExpressionsCore(session, row, qtyColumnCount, baseVariables, headers);
        }
    }

    public decimal ApplyRounding(CubicacionRow row, decimal value)
    {
        if (row == null || row.RedondeoMultiplo <= 0m) return value;
        decimal multiple = row.RedondeoMultiplo;
        string mode = (row.RedondeoModo ?? "").Trim().ToUpperInvariant();
        decimal ratio = value / multiple;
        return mode switch
        {
            "ARRIBA" or "CEIL" or "SUPERIOR" => Math.Ceiling(ratio) * multiple,
            "ABAJO" or "FLOOR" or "INFERIOR" => Math.Floor(ratio) * multiple,
            "CERCANO" or "ROUND" or "REDONDEAR" => Math.Round(ratio, 0, MidpointRounding.AwayFromZero) * multiple,
            _ => value
        };
    }

    public string[] NormalizeExpressions(string[]? expressions, int count)
    {
        var result = new string[count];
        if (expressions == null) return result;
        for (int i = 0; i < Math.Min(count, expressions.Length); i++)
            result[i] = expressions[i] ?? "";
        return result;
    }

    private void AddZoneVariables(BudgetProjectSession session, string itemId, Dictionary<string, decimal> variables, decimal[] zoneValues, int qtyColumnCount)
    {
        string[] headers = GetHeaders(session, itemId, qtyColumnCount);
        for (int i = 0; i < zoneValues.Length; i++)
        {
            decimal value = zoneValues[i];
            variables[$"q{i + 1}"] = value;
            variables[$"zona{i + 1}"] = value;
            variables[$"zona_{i + 1}"] = value;
            string header = i < headers.Length ? headers[i] : string.Empty;
            string key = NormalizeVariableName(header);
            if (QuantityFormulaService.IsValidVariableName(key))
                variables[key] = value;
        }
        variables["zonas_total"] = zoneValues.Sum();
        variables["q_total"] = zoneValues.Sum();
    }

    private static bool HasExpressions(CubicacionRow row)
    {
        if (row == null) return false;

        if (row.QtyExpressions != null)
        {
            for (int i = 0; i < row.QtyExpressions.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(row.QtyExpressions[i]))
                    return true;
            }
        }

        return !string.IsNullOrWhiteSpace(row.TotalExpression);
    }

    private decimal EvaluateStoredExpressionsCore(BudgetProjectSession session, CubicacionRow row, int qtyColumnCount, Dictionary<string, decimal>? baseVariables, string[]? headers)
    {
        if (row == null) return 0m;

        var expressions = NormalizeExpressions(row.QtyExpressions, qtyColumnCount);
        bool hasStoredExpressions = false;
        for (int i = 0; i < expressions.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(expressions[i]))
            {
                hasStoredExpressions = true;
                break;
            }
        }

        if (!hasStoredExpressions && string.IsNullOrWhiteSpace(row.TotalExpression))
            return ApplyRounding(row, row.Cantidad);

        var variables = baseVariables != null
            ? new Dictionary<string, decimal>(baseVariables, StringComparer.OrdinalIgnoreCase)
            : BuildFormulaVariables(session, row.ItemId);

        var zoneValues = new decimal[expressions.Length];
        decimal total = 0m;

        for (int i = 0; i < expressions.Length; i++)
        {
            string expression = expressions[i] ?? string.Empty;
            if (string.IsNullOrWhiteSpace(expression))
            {
                zoneValues[i] = 0m;
                continue;
            }

            var result = EvaluateSafe(expression, variables);
            if (result.Success)
            {
                zoneValues[i] = result.Value;
                total += result.Value;
            }
        }

        if (headers != null)
        {
            for (int i = 0; i < zoneValues.Length; i++)
            {
                decimal value = zoneValues[i];
                variables[$"q{i + 1}"] = value;
                variables[$"zona{i + 1}"] = value;
                variables[$"zona_{i + 1}"] = value;
                string header = i < headers.Length ? headers[i] : string.Empty;
                string key = NormalizeVariableName(header);
                if (QuantityFormulaService.IsValidVariableName(key))
                    variables[key] = value;
            }
            variables["zonas_total"] = zoneValues.Sum();
            variables["q_total"] = zoneValues.Sum();
        }
        else
        {
            AddZoneVariables(session, row.ItemId, variables, zoneValues, qtyColumnCount);
        }

        string totalFormula = (row.TotalExpression ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(totalFormula))
        {
            var totalResult = EvaluateSafe(totalFormula, variables);
            if (totalResult.Success)
                total = totalResult.Value;
        }

        return ApplyRounding(row, total);
    }

    private static string[] GetHeaders(BudgetProjectSession session, string itemId, int count)
    {
        if (!string.IsNullOrWhiteSpace(itemId) && session.QtyHeadersByItem.TryGetValue(itemId, out var stored))
        {
            var result = new string[count];
            for (int i = 0; i < count; i++)
                result[i] = stored != null && i < stored.Length ? stored[i] ?? $"Zona {i + 1}" : $"Zona {i + 1}";
            return result;
        }
        var defaults = new string[count];
        for (int i = 0; i < count; i++) defaults[i] = $"Zona {i + 1}";
        return defaults;
    }

    private static string NormalizeVariableName(string? label)
    {
        string raw = (label ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var chars = new List<char>(raw.Length);
        bool lastUnderscore = false;
        foreach (char original in raw)
        {
            char ch = original switch
            {
                'á' or 'à' or 'ä' or 'â' => 'a',
                'é' or 'è' or 'ë' or 'ê' => 'e',
                'í' or 'ì' or 'ï' or 'î' => 'i',
                'ó' or 'ò' or 'ö' or 'ô' => 'o',
                'ú' or 'ù' or 'ü' or 'û' => 'u',
                'ñ' => 'n',
                _ => original
            };
            if (char.IsLetterOrDigit(ch) || ch == '_') { chars.Add(ch); lastUnderscore = false; }
            else if (!lastUnderscore) { chars.Add('_'); lastUnderscore = true; }
        }
        string key = new string(chars.ToArray()).Trim('_');
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        if (!(char.IsLetter(key[0]) || key[0] == '_')) key = "z_" + key;
        return key;
    }

    private static QuantityFormulaResult EvaluateSafe(string expression, IReadOnlyDictionary<string, decimal> variables)
    {
        try
        {
            var result = QuantityFormulaService.Evaluate(expression, variables);
            if (!result.Success) return result;
            if (result.Value == decimal.MinValue || result.Value == decimal.MaxValue)
                return new QuantityFormulaResult(0m, false, "Resultado fuera de rango.");
            return result;
        }
        catch (DivideByZeroException)
        {
            return new QuantityFormulaResult(0m, false, "División por cero.");
        }
        catch (OverflowException)
        {
            return new QuantityFormulaResult(0m, false, "Resultado demasiado grande.");
        }
        catch (Exception ex)
        {
            return new QuantityFormulaResult(0m, false, ex.Message);
        }
    }
}
