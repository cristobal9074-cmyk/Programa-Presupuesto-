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
    private static readonly string[] DefaultHeaders300 = Enumerable.Range(1, 300).Select(i => "").ToArray();
    private static readonly string[] QVarNames = Enumerable.Range(1, 301).Select(i => $"q{i}").ToArray();
    private static readonly string[] ZonaVarNames = Enumerable.Range(1, 301).Select(i => $"zona{i}").ToArray();
    private static readonly string[] ZonaUnderlineVarNames = Enumerable.Range(1, 301).Select(i => $"zona_{i}").ToArray();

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
        return EvaluateStoredExpressionsCore(session, row, qtyColumnCount, null, null, null);
    }

    public void RecalculateAll(BudgetProjectSession session, int qtyColumnCount = 300)
    {
        var baseVariablesCache = new Dictionary<string, Dictionary<string, decimal>>(StringComparer.OrdinalIgnoreCase);
        var headersCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        // Diccionario de trabajo reutilizable: se llena desde baseVariables + zone vars en cada fila,
        // evitando new Dictionary(..., baseVariables) (copia O(n)) por cada fila con fórmula.
        var workVars = new Dictionary<string, decimal>(64, StringComparer.OrdinalIgnoreCase);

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

            row.Cantidad = EvaluateStoredExpressionsCore(session, row, qtyColumnCount, baseVariables, headers, workVars);
        }
    }

    public void RecalculateForItem(BudgetProjectSession session, string itemId, int qtyColumnCount = 300)
    {
        Dictionary<string, decimal>? baseVariables = null;
        string[]? headers = null;
        var workVars = new Dictionary<string, decimal>(64, StringComparer.OrdinalIgnoreCase);

        foreach (var row in session.Cubicacion)
        {
            if (!string.Equals(row.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!HasExpressions(row))
                continue;

            baseVariables ??= BuildFormulaVariables(session, itemId);
            headers ??= GetHeaders(session, itemId, qtyColumnCount);

            row.Cantidad = EvaluateStoredExpressionsCore(session, row, qtyColumnCount, baseVariables, headers, workVars);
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
            string qVar = i < QVarNames.Length ? QVarNames[i] : $"q{i + 1}";
            string zVar = i < ZonaVarNames.Length ? ZonaVarNames[i] : $"zona{i + 1}";
            string zuVar = i < ZonaUnderlineVarNames.Length ? ZonaUnderlineVarNames[i] : $"zona_{i + 1}";
            variables[qVar] = value;
            variables[zVar] = value;
            variables[zuVar] = value;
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

    // Sobrecarga interna que acepta un dict reutilizable para evitar allocaciones O(n) por fila.
    private decimal EvaluateStoredExpressionsCore(
        BudgetProjectSession session, CubicacionRow row, int qtyColumnCount,
        Dictionary<string, decimal>? baseVariables, string[]? headers,
        Dictionary<string, decimal>? workVars = null)
    {
        if (row == null) return 0m;

        // Buscar si hay alguna expresión real sin crear el array completo de 300 slots.
        string[]? srcExpr = row.QtyExpressions;
        bool hasStoredExpressions = false;
        int exprLen = srcExpr?.Length ?? 0;
        for (int i = 0; i < exprLen; i++)
        {
            if (!string.IsNullOrWhiteSpace(srcExpr![i]))
            { hasStoredExpressions = true; break; }
        }

        if (!hasStoredExpressions && string.IsNullOrWhiteSpace(row.TotalExpression))
            return ApplyRounding(row, 0m);

        // Reutilizar workVars si se proporcionó; si no, crear uno nuevo (llamada puntual).
        Dictionary<string, decimal> variables;
        if (workVars != null)
        {
            workVars.Clear();
            if (baseVariables != null)
                foreach (var kv in baseVariables) workVars[kv.Key] = kv.Value;
            else
                foreach (var kv in BuildFormulaVariables(session, row.ItemId)) workVars[kv.Key] = kv.Value;
            variables = workVars;
        }
        else
        {
            variables = baseVariables != null
                ? new Dictionary<string, decimal>(baseVariables, StringComparer.OrdinalIgnoreCase)
                : BuildFormulaVariables(session, row.ItemId);
        }

        // Usar array pooled de zona en stack si cabe; si no, en heap.
        decimal[]? zoneHeap = null;
        Span<decimal> zoneValues = qtyColumnCount <= 512
            ? stackalloc decimal[qtyColumnCount]
            : (zoneHeap = new decimal[qtyColumnCount]);
        zoneValues.Clear();
        decimal total = 0m;

        if (hasStoredExpressions)
        {
            int limit = Math.Min(exprLen, qtyColumnCount);
            for (int i = 0; i < limit; i++)
            {
                string? expression = srcExpr![i];
                if (string.IsNullOrWhiteSpace(expression))
                    continue;

                var result = EvaluateSafe(expression, variables);
                if (result.Success)
                {
                    zoneValues[i] = result.Value;
                    total += result.Value;
                }
            }
        }

        // Publicar valores de zona en el dict de variables (para TotalExpression).
        if (headers != null)
        {
            for (int i = 0; i < qtyColumnCount; i++)
            {
                decimal value = zoneValues[i];
                if (value == 0m && i >= exprLen) continue; // zona vacía fuera del rango: omitir
                string qVar = i < QVarNames.Length ? QVarNames[i] : $"q{i + 1}";
                string zVar = i < ZonaVarNames.Length ? ZonaVarNames[i] : $"zona{i + 1}";
                string zuVar = i < ZonaUnderlineVarNames.Length ? ZonaUnderlineVarNames[i] : $"zona_{i + 1}";
                variables[qVar] = value;
                variables[zVar] = value;
                variables[zuVar] = value;
                string header = i < headers.Length ? headers[i] : string.Empty;
                string key = NormalizeVariableName(header);
                if (QuantityFormulaService.IsValidVariableName(key))
                    variables[key] = value;
            }
            variables["zonas_total"] = total;
            variables["q_total"] = total;
        }
        else
        {
            // Sin headers externos: publicar al menos las variables de zona indexadas.
            for (int i = 0; i < Math.Min(exprLen, qtyColumnCount); i++)
            {
                decimal value = zoneValues[i];
                string qVar = i < QVarNames.Length ? QVarNames[i] : $"q{i + 1}";
                string zVar = i < ZonaVarNames.Length ? ZonaVarNames[i] : $"zona{i + 1}";
                string zuVar = i < ZonaUnderlineVarNames.Length ? ZonaUnderlineVarNames[i] : $"zona_{i + 1}";
                variables[qVar] = value;
                variables[zVar] = value;
                variables[zuVar] = value;
            }
            variables["zonas_total"] = total;
            variables["q_total"] = total;
        }

        string totalFormula = (row.TotalExpression ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(totalFormula))
        {
            var totalResult = EvaluateSafe(totalFormula, variables);
            if (totalResult.Success)
                total = totalResult.Value;
        }

        _ = zoneHeap; // suprimir warning si stackalloc path
        return ApplyRounding(row, total);
    }

    private static string[] GetHeaders(BudgetProjectSession session, string itemId, int count)
    {
        if (!string.IsNullOrWhiteSpace(itemId) && session.QtyHeadersByItem.TryGetValue(itemId, out var stored))
        {
            var result = new string[count];
            for (int i = 0; i < count; i++)
            {
                result[i] = stored != null && i < stored.Length && stored[i] != null
                    ? stored[i]
                    : "";
            }
            return result;
        }

        if (count == 300)
            return DefaultHeaders300;

        var defaults = new string[count];
        for (int i = 0; i < count; i++) 
            defaults[i] = "";
        return defaults;
    }

    private static string NormalizeVariableName(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return string.Empty;
        string raw = label.Trim().ToLowerInvariant();
        if (raw.Length == 0) return string.Empty;

        // Usar Span<char> en stack para strings cortos (evita List<char>+ToArray()).
        Span<char> buf = raw.Length <= 256 ? stackalloc char[raw.Length + 3] : new char[raw.Length + 3];
        int len = 0;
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
            if (char.IsLetterOrDigit(ch) || ch == '_') { buf[len++] = ch; lastUnderscore = false; }
            else if (!lastUnderscore) { buf[len++] = '_'; lastUnderscore = true; }
        }

        // Trim underscores desde los extremos sin crear string intermedio.
        int start = 0, end = len;
        while (start < end && buf[start] == '_') start++;
        while (end > start && buf[end - 1] == '_') end--;
        if (start >= end) return string.Empty;

        string key = new string(buf.Slice(start, end - start));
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
