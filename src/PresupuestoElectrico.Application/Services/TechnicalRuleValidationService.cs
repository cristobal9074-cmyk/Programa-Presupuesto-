using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

public sealed record TechnicalRuleViolation(
    string Severity,
    string RuleName,
    string ItemId,
    string Item,
    string Message);

/// <summary>
/// Hist.: validación técnica configurable para detectar errores antes de aprobar/exportar.
/// No bloquea edición; entrega advertencias accionables para la revisión final.
/// </summary>
public sealed class TechnicalRuleValidationService
{
    public IReadOnlyList<TechnicalRuleViolation> Validate(ProjectFileData project)
    {
        if (project == null) return Array.Empty<TechnicalRuleViolation>();
        project.Proyecto ??= new ProjectInfoRow();
        project.Itemizado ??= new List<ItemizadoRow>();
        project.Cubicacion ??= new List<CubicacionRow>();

        EnsureDefaultRules(project.Proyecto);

        var violations = new List<TechnicalRuleViolation>();
        var cubicacionByItem = project.Cubicacion.GroupBy(x => x.ItemId ?? "").ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in project.Itemizado)
        {
            string itemLabel = !string.IsNullOrWhiteSpace(item.WBSCode) ? item.WBSCode : item.Item;
            string description = item.Descripcion ?? string.Empty;
            cubicacionByItem.TryGetValue(item.Id ?? "", out var rows);
            rows ??= new List<CubicacionRow>();

            foreach (var rule in project.Proyecto.TechnicalValidationRules.Where(x => x.Activa))
            {
                bool matchesDescription = string.IsNullOrWhiteSpace(rule.Contiene)
                    || description.IndexOf(rule.Contiene, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!matchesDescription) continue;

                if (!string.IsNullOrWhiteSpace(rule.UnidadEsperada)
                    && !string.Equals(item.Unidad?.Trim(), rule.UnidadEsperada.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(new TechnicalRuleViolation(
                        rule.Severidad,
                        rule.Nombre,
                        item.Id ?? string.Empty,
                        itemLabel,
                        $"La partida '{itemLabel}' contiene '{rule.Contiene}' y debería usar unidad '{rule.UnidadEsperada}', pero tiene '{item.Unidad}'."));
                }

                if (!string.IsNullOrWhiteSpace(rule.CodigoMaterialContiene)
                    && rows.Count > 0
                    && !rows.Any(r => (r.Codigo ?? "").IndexOf(rule.CodigoMaterialContiene, StringComparison.OrdinalIgnoreCase) >= 0
                                   || (r.Descripcion ?? "").IndexOf(rule.CodigoMaterialContiene, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    violations.Add(new TechnicalRuleViolation(
                        rule.Severidad,
                        rule.Nombre,
                        item.Id ?? string.Empty,
                        itemLabel,
                        $"La partida '{itemLabel}' requiere un material que contenga '{rule.CodigoMaterialContiene}' y no se encontró en su cubicación."));
                }
            }
        }

        violations.AddRange(ValidateWbs(project.Itemizado));
        return violations;
    }

    public void EnsureDefaultRules(ProjectInfoRow project)
    {
        project.TechnicalValidationRules ??= new List<TechnicalValidationRuleRow>();
        if (project.TechnicalValidationRules.Count > 0) return;

        project.TechnicalValidationRules.Add(new TechnicalValidationRuleRow
        {
            Nombre = "Canalización debe medirse en ML",
            Campo = "Descripcion",
            Contiene = "canalización",
            UnidadEsperada = "ML",
            Severidad = "Advertencia",
            Activa = true
        });

        project.TechnicalValidationRules.Add(new TechnicalValidationRuleRow
        {
            Nombre = "Bandeja debe medirse en ML",
            Campo = "Descripcion",
            Contiene = "bandeja",
            UnidadEsperada = "ML",
            Severidad = "Advertencia",
            Activa = true
        });
    }

    public IReadOnlyList<TechnicalRuleViolation> ValidateWbs(IReadOnlyList<ItemizadoRow> itemizado)
    {
        itemizado ??= Array.Empty<ItemizadoRow>();
        var violations = new List<TechnicalRuleViolation>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in itemizado)
        {
            string code = string.IsNullOrWhiteSpace(item.WBSCode) ? item.Item : item.WBSCode;
            if (string.IsNullOrWhiteSpace(code)) continue;
            if (!seen.Add(code.Trim()))
            {
                violations.Add(new TechnicalRuleViolation(
                    "Error",
                    "WBS único",
                    item.Id,
                    code,
                    $"El código WBS/ítem '{code}' está duplicado."));
            }

            item.NivelJerarquico = code.Count(ch => ch == '.') + 1;
            item.WBSCode = code.Trim();
        }

        return violations;
    }
}
