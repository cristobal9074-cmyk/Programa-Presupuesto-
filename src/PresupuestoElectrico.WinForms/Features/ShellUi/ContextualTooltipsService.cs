using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ContextualTooltipsService
{
    private readonly IProjectLifecycleShell _shell;
    private readonly Dictionary<string, ToolTip> _floatingToolTips = new(StringComparer.OrdinalIgnoreCase);

    internal ContextualTooltipsService(IProjectLifecycleShell shell) => _shell = shell;

    internal static ToolTip CreateShellToolTip(string title)
    {
        return new ToolTip
        {
            AutoPopDelay = 16000,
            InitialDelay = 450,
            ReshowDelay = 120,
            ShowAlways = true,
            IsBalloon = true,
            ToolTipIcon = ToolTipIcon.Info,
            ToolTipTitle = title
        };
    }

    internal void SetContextualToolTip(Control? control, string text)
    {
        if (control == null || string.IsNullOrWhiteSpace(text)) return;
        GetContextualToolTipScope(control).SetToolTip(control, text.Trim());
    }

    internal void SetContextualToolTipRecursive(Control? control, string text)
    {
        if (control == null || string.IsNullOrWhiteSpace(text)) return;
        SetContextualToolTip(control, text);
        foreach (Control child in control.Controls)
            SetContextualToolTipRecursive(child, text);
    }

    internal Label AddHelpGlyph(Control parent, string tooltip, Color foreColor, Color backColor)
    {
        SetContextualToolTip(parent, tooltip);
        return new Label
        {
            Text = string.Empty,
            Width = 0,
            Height = 0,
            Visible = false,
            TabStop = false
        };
    }

    internal string DashboardKpiHelpText(string metricKey, string title, decimal currentValue)
    {
        _ = _shell.ShellOps.GetProjectTotals();
        var cost = _shell.ShellOps.GetCachedBudgetCostBreakdown();
        string value = metricKey switch
        {
            "UfM2" => currentValue.ToString("N2") + " UF/m²",
            _ => _shell.ShellOps.FormatMoneyFromUf(currentValue)
        };

        string delta = "La variación compara el valor actual contra la última versión guardada del presupuesto.";

        return metricKey switch
        {
            "Venta" =>
                $"{title}\n\n" +
                "Cómo se calcula con BudgetEngine:\n" +
                "1) Costo directo = materiales + M.O. + equipos + subcontratos + herramientas + mermas.\n" +
                $"2) Riesgo/imprevistos = costo directo × {_shell.ShellState.RiesgoPct:N2}%.\n" +
                $"3) GG = (costo directo + riesgo) × {_shell.ShellState.GastosGeneralesPct:N2}%.\n" +
                $"4) Utilidad = subtotal × {_shell.ShellState.UtilidadPct:N2}%.\n" +
                $"5) Descuento = bruto × {_shell.ShellState.DescuentoPct:N2}%. IVA: {(_shell.ShellState.IncluirIvaEnTotal ? "incluido" : "no incluido")}.\n\n" +
                $"Actual: {value}\n" +
                $"Costo directo: {_shell.ShellOps.FormatMoneyFromUf(cost.CostoDirectoUf)}\n" +
                $"GG: {_shell.ShellOps.FormatMoneyFromUf(cost.GastosGeneralesUf)}\n" +
                $"Utilidad: {_shell.ShellOps.FormatMoneyFromUf(cost.UtilidadUf)}\n\n" + delta,

            "Material" =>
                $"{title}\n\n" +
                "Cómo se calcula:\n" +
                "Suma de todas las líneas de cubicación con código de material.\n" +
                "Materiales = Σ(Cantidad calculada × Precio MAT UF).\n\n" +
                $"Actual: {value}\n" +
                $"Líneas valorizadas: {_shell.ShellState.Session.Cubicacion.Count(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.MatUf > 0m):N0}\n" +
                $"Cantidad de materiales únicos: {_shell.ShellState.Session.Cubicacion.Where(x => !string.IsNullOrWhiteSpace(x.Codigo)).Select(x => x.Codigo.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count():N0}\n\n" + delta,

            "ManoObra" =>
                $"{title}\n\n" +
                "Cómo se calcula:\n" +
                "Suma de la mano de obra asociada a cada línea de cubicación.\n" +
                "Mano de obra = Σ(Cantidad calculada × Precio M.O. UF).\n\n" +
                $"Actual: {value}\n" +
                $"Líneas con M.O.: {_shell.ShellState.Session.Cubicacion.Count(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.MoUf > 0m):N0}\n" +
                "En APU, la M.O. puede venir de rendimiento HH × valor HH.\n\n" + delta,

            "UfM2" =>
                $"{title}\n\n" +
                "Cómo se calcula:\n" +
                "UF/m² = Total venta UF / metros cuadrados configurados del proyecto.\n\n" +
                $"Actual: {value}\n" +
                $"Total venta: {_shell.ShellOps.FormatMoneyFromUf(cost.TotalVentaUf)}\n" +
                $"m² configurados: {_shell.ShellState.MetrosCuadrados:N2}\n\n" +
                "Si aparece 0,00 debes configurar los m² del proyecto en datos del proyecto.",

            _ =>
                $"{title}\n\nValor actual: {value}\n\n{delta}"
        };
    }

    internal string CubicacionKpiHelpText(string title)
    {
        string key = (title ?? "").Trim().ToUpperInvariant();
        return key switch
        {
            "MATERIAL" =>
                "Material\n\n" +
                "Suma del costo de materiales de la partida seleccionada.\n" +
                "Fórmula por línea: Cantidad calculada × Precio MAT UF.\n" +
                "La cantidad puede venir de números directos o fórmulas en las celdas grises.",

            "MANO DE OBRA" =>
                "Mano de obra\n\n" +
                "Suma del costo de instalación asociado a la partida seleccionada.\n" +
                "Fórmula por línea: Cantidad calculada × Precio M.O. UF.\n" +
                "Cuando la partida viene desde APU, este valor puede incluir rendimiento, HH, herramientas e imprevistos.",

            "TOTAL PARTIDA" =>
                "Total partida\n\n" +
                "Total = Material + Mano de obra de la partida seleccionada.\n" +
                "Este total alimenta el costo directo del presupuesto y luego se aplican GG y utilidad.",

            "RENDIMIENTO / HH" => ApuRendimientoHhHelpText(),
            _ =>
                "KPI de cubicación\n\nMuestra el resumen de costo de la partida seleccionada."
        };
    }

    internal string ApuRendimientoHhHelpText()
    {
        return "Rendimiento / HH\n\n" +
               "Rendimiento indica cuánto recurso se consume por una unidad de partida.\n" +
               "Ejemplo: si una partida tiene 100 m y usa 8 HH, el rendimiento es 0,08 HH/m.\n\n" +
               "HH significa horas-hombre.\n" +
               "Costo M.O. unitario = Rendimiento HH × Valor HH.\n" +
               "Costo total M.O. = Cantidad de la partida × Costo M.O. unitario.\n\n" +
               "En APU, revisa que el rendimiento represente la productividad real de instalación, no solo el precio del material.";
    }

    internal string FinalReviewKpiHelpText(string title)
    {
        string key = (title ?? "").Trim().ToUpperInvariant();
        return key switch
        {
            "ESTADO" =>
                "Estado de revisión\n\n" +
                "LISTO significa que no hay hallazgos críticos bloqueantes.\n" +
                "REVISAR significa que debes corregir problemas antes de exportar con confianza.",
            "CRÍTICOS" =>
                "Críticos\n\n" +
                "Cuenta partidas vacías, materiales inexistentes o materiales usados sin precio.\n" +
                "Son problemas que pueden cambiar directamente el valor final del presupuesto.",
            "ADVERTENCIAS" =>
                "Advertencias\n\n" +
                "Incluye partidas sin APU, áreas no asignadas u otros puntos que no bloquean, pero bajan la calidad técnica del presupuesto.",
            "CONFIANZA" =>
                "Score de confianza\n\n" +
                "Indicador interno de calidad del presupuesto.\n" +
                "Baja cuando hay partidas vacías, precios faltantes, APU incompletos o áreas no asignadas.",
            "TOTAL HALLAZGOS" =>
                "Total hallazgos\n\n" +
                "Suma todos los problemas detectados en la revisión final: críticos, advertencias y revisiones recomendadas.",
            _ =>
                "KPI de revisión final\n\nExplica el estado de calidad del presupuesto antes de exportar."
        };
    }

    internal string ProjectProgressHelpText(string title)
    {
        string key = (title ?? "").Trim().ToUpperInvariant();
        return key switch
        {
            "PARTIDAS CON CUBICACIÓN" =>
                "Partidas con cubicación\n\nPorcentaje de partidas reales del itemizado que tienen al menos una línea de cubicación con cantidad válida.",
            "PARTIDAS CON APU" =>
                "Partidas con APU\n\nPorcentaje de partidas reales que tienen análisis de precio unitario con recursos asociados.",
            "MATERIALES CON PRECIO" =>
                "Materiales con precio\n\nPorcentaje de materiales usados que tienen precio MAT o M.O. cargado en la lista de precios/APU.",
            "ÁREAS ASIGNADAS" =>
                "Áreas asignadas\n\nPorcentaje de líneas de cubicación que tienen área real asignada y no quedaron en General o sin clasificar.",
            _ =>
                $"{title}\n\nIndicador de avance del proyecto mostrado en el resumen del presupuesto."
        };
    }

    internal string ProjectStatHelpText(string label)
    {
        string key = (label ?? "").Trim().ToUpperInvariant();
        return key switch
        {
            "PARTIDAS" => "Partidas\n\nCantidad de partidas reales del itemizado. No cuenta títulos ni separadores.",
            "CUBICACIÓN" => "Cubicación\n\nCantidad de líneas de cubicación registradas en el proyecto.",
            "MATERIALES" => "Materiales\n\nCantidad de materiales cargados o valorizados en el proyecto, según la tarjeta donde aparece.",
            "TÍTULOS" => "Títulos\n\nCapítulos o agrupadores del itemizado. Sirven para estructurar el presupuesto.",
            "CANTIDAD CUBICADA" => "Cantidad cubicada\n\nSuma general de cantidades ingresadas en cubicación. Sirve como indicador de avance, no como costo.",
            "MANO DE OBRA" => "Mano de obra\n\nTotal UF de instalación calculado desde cubicación y/o APU.",
            "APU" => "APU\n\nCantidad de análisis de precio unitario creados en el proyecto.",
            "OC" => "OC\n\nCantidad de órdenes de cambio registradas sobre el presupuesto.",
            _ => $"{label}\n\nIndicador del proyecto actual."
        };
    }

    internal string IndicatorLineHelpText(string label)
    {
        string key = (label ?? "").Trim().ToUpperInvariant();
        return key switch
        {
            "COSTO POR PUNTO ELÉCTRICO" =>
                "Costo por punto eléctrico\n\nCosto directo total / cantidad cubicada de puntos. Útil para comparar edificios similares.",
            "COSTO POR M² CONSTRUIDO" =>
                "Costo por m² construido\n\nTotal venta UF / m² del proyecto. Requiere configurar los m² en datos del proyecto.",
            "PORCENTAJE DE MATERIALES" =>
                "Porcentaje de materiales\n\nMateriales UF / costo directo total.",
            "PORCENTAJE DE MANO DE OBRA" =>
                "Porcentaje de mano de obra\n\nMano de obra UF / costo directo total.",
            "UTILIDAD CONFIGURADA" =>
                "Utilidad configurada\n\nPorcentaje aplicado sobre subtotal: costo directo + gastos generales.",
            _ => $"{label}\n\nIndicador calculado desde el presupuesto actual."
        };
    }

    internal void Dispose()
    {
        foreach (ToolTip tip in _floatingToolTips.Values)
        {
            try { tip.Dispose(); }
            catch { }
        }
        _floatingToolTips.Clear();

        try { _shell.ShellLayout.SidebarTip.Dispose(); } catch { }
        try { _shell.ShellLayout.HeaderTip.Dispose(); } catch { }
        try { _shell.ShellLayout.WorkspaceTip.Dispose(); } catch { }
    }

    private ToolTip GetContextualToolTipScope(Control control)
    {
        if (IsControlInside(control, _shell.ShellLayout.Sidebar)) return _shell.ShellLayout.SidebarTip;
        if (IsControlInside(control, _shell.ShellLayout.Header) || IsControlInside(control, _shell.ShellLayout.AppTitleBar) || IsControlInside(control, _shell.ShellLayout.ModernStatusBar))
            return _shell.ShellLayout.HeaderTip;
        if (IsControlInside(control, _shell.ShellLayout.Workspace)) return _shell.ShellLayout.WorkspaceTip;

        string scope = control.FindForm() == _shell.ShellForm ? "Main" : "Floating";
        if (_floatingToolTips.TryGetValue(scope, out ToolTip? tip))
            return tip;

        tip = CreateShellToolTip(scope == "Floating" ? "Ventana" : "Ayuda");
        _floatingToolTips[scope] = tip;
        return tip;
    }

    private static bool IsControlInside(Control? control, Control? possibleParent)
    {
        if (control == null || possibleParent == null || possibleParent.IsDisposed) return false;
        for (Control? current = control; current != null; current = current.Parent)
        {
            if (ReferenceEquals(current, possibleParent)) return true;
        }
        return false;
    }
}
