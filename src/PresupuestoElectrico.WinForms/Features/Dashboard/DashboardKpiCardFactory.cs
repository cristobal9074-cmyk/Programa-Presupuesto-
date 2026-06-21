using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class DashboardKpiCardFactory
{
    public static Panel BuildRow(IReadOnlyList<DashboardExecutiveKpiDefinition> kpis, ToolTip toolTip, Func<DashboardExecutiveKpiDefinition, string> formatValue)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = kpis.Count,
            RowCount = 1,
            BackColor = QBuilder.Canvas,
            Margin = new Padding(0, 0, 0, 14)
        };
        for (int i = 0; i < kpis.Count; i++)
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / kpis.Count));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        for (int i = 0; i < kpis.Count; i++)
        {
            var card = BuildCard(kpis[i], toolTip, formatValue);
            card.Margin = i < kpis.Count - 1 ? new Padding(0, 0, 14, 0) : Padding.Empty;
            row.Controls.Add(card, i, 0);
        }
        return row;
    }

    public static Control BuildCard(DashboardExecutiveKpiDefinition kpi, ToolTip toolTip, Func<DashboardExecutiveKpiDefinition, string> formatValue)
    {
        string value = formatValue(kpi);
        bool positive = kpi.Accent == DashboardExecutiveKpiAccent.RiskLow;
        bool negative = kpi.Accent == DashboardExecutiveKpiAccent.RiskHigh;
        var card = QBuilder.KpiCard(kpi.Title, value, kpi.Caption, positive, negative);
        toolTip.SetToolTip(card, kpi.HelpTooltip);
        return card;
    }

    public static string FormatKpiValue(DashboardExecutiveKpiDefinition kpi, Func<decimal, string> formatMoney)
    {
        return kpi.ValueKind switch
        {
            DashboardExecutiveKpiValueKind.Money => formatMoney(kpi.MoneyValueUf ?? 0m),
            DashboardExecutiveKpiValueKind.ConfigurationHint => "Configurar m²",
            _ => kpi.TextValue ?? string.Empty
        };
    }
}
