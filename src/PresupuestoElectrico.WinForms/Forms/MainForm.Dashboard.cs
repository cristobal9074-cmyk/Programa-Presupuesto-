using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowDashboard()
    {
        if (string.Equals(dashboardActivePanel, "Sensibilidad", StringComparison.OrdinalIgnoreCase))
        {
            ShowSensibilidad();
            return;
        }

        var dashboardPage = new DashboardPage(
            this,
            buildPageState: () => dashboardPresenter.BuildPageState(projectSession.Data, projectSession.IsDirty, projectSession.StateVersion),
            buildPersistentAlertPanel: BuildPersistentAlertPanel,
            buildRealtimeVarianceDashboardCard: BuildRealtimeVarianceDashboardCard,
            showMetricHistory: ShowDashboardMetricHistoryPanel,
            correctIssue: CorrectFinalReviewIssue,
            applyTheme: ApplyCurrentVisualTheme);
        dashboardPage.Render();
    }

    private Panel BuildDashboardSkeleton(string text)
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(16)
        };
        panel.Paint += (_, e) => DrawCard(panel, e.Graphics);
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        });
        return panel;
    }

    // Hist.: algunos KPI muestran mensajes de acción en vez de montos, por ejemplo
    // "Configurar m²" cuando MetrosCuadrados todavía no está definido. Esos textos
    // deben reducir fuente y, en anchos muy pequeños/DPI alto, partirse en dos líneas
    // para no quedar truncados dentro de la card.
    private static bool IsKpiConfigurationMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return value.Contains("Configurar", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m²", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m2", StringComparison.OrdinalIgnoreCase);
    }

    private Panel BuildResumenCubicacionCard()
    {
        var card = Card("CUBICACIÓN DE PARTIDAS", "Resumen general de materiales cubicados");
        var g = MakeGrid();
        g.Dock = DockStyle.Fill;
        g.ReadOnly = true;
        card.Controls.Add(g);
        g.BringToFront();

        g.Columns.Add("Codigo", "CÓDIGO");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Unidad", "UN");
        g.Columns.Add("Cantidad", "CANTIDAD");
        g.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        g.Columns[0].Width = 110;
        g.Columns[1].Width = 380;
        g.Columns[2].Width = 55;
        g.Columns[3].Width = 90;
        g.Columns[4].Width = 110;
        var cubicacionVm = services.CubicacionViewModel.Build(Cubicacion);
        foreach (var x in cubicacionVm.Rows)
            g.Rows.Add(x.Codigo, x.Descripcion, x.Unidad, FormatQty(x.Cantidad), ConvertUfToProjectCurrency(x.TotalUf).ToString(ProjectCurrencyNumberFormat()));
        return card;
    }

    private Panel BuildHojaCostoCard()
    {
        var cubicacionVm = services.CubicacionViewModel.Build(Cubicacion, "", gastosGeneralesPct, utilidadPct, metrosCuadrados);
        var totals = GetProjectTotals();
        var cost = GetCostBreakdown();
        decimal matPct = cubicacionVm.Summary.CostoDirectoUf > 0 ? cubicacionVm.Summary.MaterialUf / cubicacionVm.Summary.CostoDirectoUf : 0;
        decimal moPct = cubicacionVm.Summary.CostoDirectoUf > 0 ? cubicacionVm.Summary.ManoObraUf / cubicacionVm.Summary.CostoDirectoUf : 0;
        decimal ggPct = cubicacionVm.Summary.SubtotalUf > 0 ? cubicacionVm.Summary.GastosGeneralesUf / cubicacionVm.Summary.SubtotalUf : 0;

        var card = Card("HOJA DE COSTO - RESUMEN REAL", "Totales calculados desde la cubicación actual");
        var layout = new TableLayoutPanel { Dock = DockStyle.Left, Width = 530, ColumnCount = 2, RowCount = 3, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        card.Controls.Add(layout);

        layout.Controls.Add(MiniKpi("MATERIALES", FormatMoneyFromUf(totals.Material), $"{matPct:P1} del costo directo"), 0, 0);
        layout.Controls.Add(MiniKpi("COSTO DIRECTO", FormatMoneyFromUf(totals.Total), $"{cubicacionVm.LineasValorizadas:N0} líneas cubicadas"), 1, 0);
        layout.Controls.Add(MiniKpi("MANO DE OBRA", FormatMoneyFromUf(totals.ManoObra), $"{moPct:P1} del costo directo"), 0, 1);
        layout.Controls.Add(MiniKpi("GASTOS GENERALES", FormatMoneyFromUf(cost.GastosGenerales), $"{ggPct:P1} del subtotal"), 1, 1);
        layout.Controls.Add(BigKpi("TOTAL VENTA", FormatMoneyFromUf(cost.Venta), AppTheme.Navy, Color.White), 0, 2);
        layout.Controls.Add(BigKpi($"{ProjectCurrencyLabel()} / m²", cost.UfM2 > 0 ? FormatMoneyFromUf(cost.UfM2) + "/m²" : "Configurar m²", Color.FromArgb(235, 243, 254), AppTheme.Navy), 1, 2);

        var chart = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        chart.Paint += DrawBarChart;
        card.Controls.Add(chart);
        chart.BringToFront();
        return card;
    }

    private void ShowHojaCosto() => workspace.Controls.Add(BuildApuProPage());

    private Panel BuildWorkflowCard()
    {
        var review = BuildCurrentFinalReviewSummary();
        var card = Card("CONTROL OPERATIVO", "Estado de presupuesto sin flujo tipo proceso");
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.White,
            Padding = AppTheme.Pad(14, 52, 14, 14)
        };
        for (int i = 0; i < 4; i++)
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
        panel.Controls.Add(ProjectSummaryLine("Partidas pendientes", review.EmptyPartidas.ToString("N0")), 0, 0);
        panel.Controls.Add(ProjectSummaryLine("APU pendientes", review.MissingApus.ToString("N0")), 0, 1);
        panel.Controls.Add(ProjectSummaryLine("Materiales sin precio", review.MaterialsWithoutPrice.ToString("N0")), 0, 2);
        panel.Controls.Add(ProjectSummaryLine("Bloqueantes de entrega", review.BlockingCount.ToString("N0")), 0, 3);
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private Panel MiniKpi(string title, string value, string sub)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceSM), BackColor = Color.FromArgb(250, 252, 255) };
        p.Paint += (_, e) => DrawCard(p, e.Graphics);
        p.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 24, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Caption(FontStyle.Bold), TextAlign = ContentAlignment.BottomCenter });
        p.Controls.Add(new Label { Text = value, Dock = DockStyle.Top, Height = 30, ForeColor = AppTheme.Navy, Font = AppTheme.Fonts.Title(FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter });
        p.Controls.Add(new Label { Text = sub, Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Micro(), TextAlign = ContentAlignment.TopCenter });
        return p;
    }

    private Panel BigKpi(string title, string value, Color bg, Color fg)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceSM), BackColor = bg };
        p.Paint += (_, e) => DrawCard(p, e.Graphics);
        p.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 26, ForeColor = fg, Font = AppTheme.Fonts.Caption(FontStyle.Bold), TextAlign = ContentAlignment.BottomCenter });
        var valueLabel = new Label
        {
            Text = value,
            Tag = value,
            Dock = DockStyle.Fill,
            ForeColor = fg,
            Font = IsKpiConfigurationMessage(value) ? AppTheme.Fonts.Body(FontStyle.Bold) : AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = !IsKpiConfigurationMessage(value),
            UseMnemonic = false
        };
        p.Controls.Add(valueLabel);
        return p;
    }

    // ShowProyecto se movió a Pages/ProyectoPage.cs

    // BuildProjectDetailsProfessionalCard se movió a Pages/ProyectoPage.cs

    private Control BuildProjectOperationalSummaryCard(int partidas, int materiales, FinalReviewSummary review, (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) cost)
    {
        var card = BudgetPanel("Resumen operativo", "Indicadores de trabajo sin informacion repetida.");
        card.Padding = AppTheme.Pad(16, 58, 16, 12);

        var list = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 6; i++)
            list.RowStyles.Add(new RowStyle(SizeType.Percent, 11.5F));
        list.RowStyles.Add(new RowStyle(SizeType.Percent, 15.5F));
        list.RowStyles.Add(new RowStyle(SizeType.Percent, 15.5F));

        list.Controls.Add(ProjectSummaryLine("Partidas del itemizado", partidas.ToString("N0")), 0, 0);
        list.Controls.Add(ProjectSummaryLine("Partidas pendientes", review.EmptyPartidas.ToString("N0")), 0, 1);
        list.Controls.Add(ProjectSummaryLine("Materiales cargados", materiales.ToString("N0")), 0, 2);
        list.Controls.Add(ProjectSummaryLine("Materiales sin precio", review.MaterialsWithoutPrice.ToString("N0")), 0, 3);
        list.Controls.Add(ProjectSummaryLine("APU pendientes", review.MissingApus.ToString("N0")), 0, 4);
        list.Controls.Add(ProjectSummaryLine("Total oferta", FormatMoneyFromUf(cost.Venta)), 0, 5);

        var reviewButton = BudgetQuickButton("Revisar alertas", () => Navigate("RevisionFinal"), primary: review.TotalIssues > 0, width: 170);
        var exportButton = BudgetQuickButton("Preparar exportacion", () => Navigate("Exportar"), width: 170);
        reviewButton.Dock = DockStyle.Fill;
        exportButton.Dock = DockStyle.Fill;
        reviewButton.Margin = AppTheme.Pad(0, 4, 0, 3);
        exportButton.Margin = AppTheme.Pad(0, 3, 0, 0);
        list.Controls.Add(reviewButton, 0, 6);
        list.Controls.Add(exportButton, 0, 7);

        card.Controls.Add(list);
        list.BringToFront();
        return card;
    }

    private Control ProjectSummaryLine(string label, string value)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 0, 0, 2)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        row.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = label,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        row.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = value,
            ForeColor = BudgetInk,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true
        }, 1, 0);
        return row;
    }

    // BuildProjectQuickAccessPanel, ProjectQuickAccessCard, ProjectOfferVersionLabel se movieron a Pages/ProyectoPage.cs


    private ProyectoViewModel BuildProyectoViewModel()
    {
        return services.ProyectoViewModel.Build(
            ProjectTitle(),
            currentClientName,
            currentLocation,
            UserDisplayName(),
            UserRole(),
            ProjectCurrencyLabel(),
            currentBudgetStatus,
            projectCreatedAt,
            projectModifiedAt,
            valorUfClp,
            tipoCambioUsdClp,
            gastosGeneralesPct,
            utilidadPct,
            metrosCuadrados,
            Itemizado,
            Materiales,
            Cubicacion);
    }


    private (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals()
    {
        return GetProjectTotals(GetFullCostBreakdown());
    }

    private (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals(CostBreakdown cost)
    {
        return (cost.MaterialesUf, cost.ManoObraUf, cost.CostoDirectoUf);
    }

    private (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) ToCostTuple(CostBreakdown cost)
    {
        return (cost.CostoDirectoUf, cost.GastosGeneralesUf, cost.SubtotalUf, cost.UtilidadUf, cost.TotalVentaUf, cost.UfM2);
    }


    // ProjectFontScale, ApplyProjectResponsiveFonts, GetAllChildControls se movieron a Pages/ProyectoPage.cs


    private Panel BuildProyectoTabs()
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, AppTheme.SpaceSM),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 6, AppTheme.SpaceSM, 6)
        };
        panel.Paint += (_, e) => DrawBorder(panel, e.Graphics);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.Controls.Add(layout);

        var context = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"{ProjectTitle()}  |  {currentClientName}  |  {CurrencyInfoShort()}  |  {currentBudgetStatus}",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 0, AppTheme.SpaceSM, 0)
        };
        layout.Controls.Add(context, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        Button itemizado = ActionButton("Itemizado", Color.White, AppTheme.Navy, 100);
        Button cubicacion = ActionButton("Cubicacion", AppTheme.Navy, Color.White, 110);
        Button apu = ActionButton("APU", Color.White, AppTheme.Navy, 72);
        Button dashboard = ActionButton("Resumen", Color.White, AppTheme.Navy, 108);
        Button exportar = ActionButton("Exportar", Color.White, AppTheme.Navy, 96);

        itemizado.Click += (_, _) => Navigate("Itemizado");
        cubicacion.Click += (_, _) => Navigate("Cubicacion");
        apu.Click += (_, _) => Navigate("HojaCosto");
        dashboard.Click += (_, _) => Navigate("Dashboard");
        exportar.Click += (_, _) => Navigate("Exportar");

        actions.Controls.AddRange(new Control[] { itemizado, cubicacion, apu, dashboard, exportar });
        layout.Controls.Add(actions, 1, 0);

        return panel;
    }


    private Panel BuildProjectMainCardResponsive()
    {
        var card = CleanCard("PROYECTO ACTUAL", "Informacion ejecutiva del presupuesto");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 76F));
        card.Controls.Add(layout);
        layout.BringToFront();

        var image = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0, 0, 14, 0),
            BackColor = Color.FromArgb(225, 238, 252)
        };
        image.Paint += DrawProjectBuildingCard;
        layout.Controls.Add(image, 0, 0);

        var info = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        info.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.Controls.Add(info, 1, 0);

        info.Controls.Add(new Label
        {
            Text = $"  Proyecto Actual    {ProjectTitle()}",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Tag = "proj-title"
        }, 0, 0);

        // V2.7.4:
        // Grilla real y estable para evitar que los textos desaparezcan al redimensionar.
        var dataGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        dataGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        dataGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (int i = 0; i < 4; i++)
            dataGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
        info.Controls.Add(dataGrid, 0, 1);

        dataGrid.Controls.Add(ProjectInfoBlock("CL", "Cliente", currentClientName), 0, 0);
        dataGrid.Controls.Add(ProjectInfoBlock("FE", "Fecha creacion", projectCreatedAt.ToString("dd/MM/yyyy")), 1, 0);
        dataGrid.Controls.Add(ProjectInfoBlock("UB", "Ubicacion", currentLocation), 0, 1);
        dataGrid.Controls.Add(ProjectInfoBlock("UM", "Ultima modificacion", projectModifiedAt.ToString("dd/MM/yyyy HH:mm")), 1, 1);
        dataGrid.Controls.Add(ProjectInfoBlock("$", "Moneda", CurrencyInfoShort()), 0, 2);
        dataGrid.Controls.Add(ProjectInfoBlock("ES", "Estado formal", currentBudgetStatus), 1, 2);
        dataGrid.Controls.Add(ProjectInfoBlock("VE", "Version", "Hist. Motor Costos"), 0, 3);
        dataGrid.Controls.Add(ProjectInfoBlock("OK", "Ultimo cambio", BudgetStatusLastChangeText()), 1, 3);

        return card;
    }


    private TableLayoutPanel ProjectInfoLineResponsive(string icon1, string title1, string value1, string icon2, string title2, string value2)
    {
        // Se mantiene por compatibilidad, pero V2.7.4 usa ProjectInfoBlock directamente.
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = AppTheme.Pad(0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        row.Controls.Add(ProjectInfoBlock(icon1, title1, value1), 0, 0);
        row.Controls.Add(ProjectInfoBlock(icon2, title2, value2), 1, 0);
        return row;
    }


    private Panel ProjectInfoCell(string icon, string title, string value)
    {
        return ProjectInfoBlock(icon, title, value);
    }


    private Panel ProjectInfoBlock(string icon, string title, string value)
    {
        var p = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 8, 6),
            Padding = AppTheme.Pad(0)
        };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);

        var iconLabel = new Label
        {
            Text = icon,
            Dock = DockStyle.Left,
            Width = 26,
            ForeColor = AppTheme.Blue,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Tag = "proj-icon"
        };

        var valueLabel = new Label
        {
            Text = value,
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            Tag = "proj-small-bold"
        };

        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            Tag = "proj-small"
        };

        var txtPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(0, 2, 8, 2)
        };

        txtPanel.Controls.Add(titleLabel);
        txtPanel.Controls.Add(valueLabel);

        p.Controls.Add(txtPanel);
        p.Controls.Add(iconLabel);

        return p;
    }

    private Panel BuildProjectSummaryCardResponsive((decimal Material, decimal ManoObra, decimal Total) totals)
    {
        var card = CleanCard("RESUMEN GENERAL DEL PROYECTO", "");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        card.Controls.Add(layout);
        layout.BringToFront();

        var donut = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = totals };
        donut.Paint += DrawProjectDonut;
        layout.Controls.Add(donut, 0, 0);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 18F));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        layout.Controls.Add(right, 1, 0);

        decimal matPct = totals.Total > 0 ? totals.Material / totals.Total : 0;
        decimal moPct = totals.Total > 0 ? totals.ManoObra / totals.Total : 0;

        right.Controls.Add(new Label { Text = "Distribucion de costos", Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, Tag = "proj-small-bold" }, 0, 0);
        right.Controls.Add(ProjectLegendLineResponsive("", "Materiales", FormatMoneyFromUf(totals.Material), $"{matPct:P2}", AppTheme.Blue), 0, 1);
        right.Controls.Add(ProjectLegendLineResponsive("", "Mano de obra", FormatMoneyFromUf(totals.ManoObra), $"{moPct:P2}", AppTheme.Green), 0, 2);
        right.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Border, Margin = AppTheme.Pad(0) }, 0, 3);
        right.Controls.Add(new Label
        {
            Text = $"TOTAL PROYECTO    {FormatMoneyFromUf(totals.Total)}",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Blue,
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true,
            Tag = "proj-total"
        }, 0, 4);

        return card;
    }


    private TableLayoutPanel ProjectLegendLineResponsive(string bullet, string title, string value, string pct, Color color)
    {
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White, Margin = AppTheme.Pad(0) };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 24));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));

        p.Controls.Add(new Label { Text = bullet, Dock = DockStyle.Fill, ForeColor = color, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" }, 0, 0);
        p.Controls.Add(new Label { Text = $"{title}\n{value}", Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-small-bold" }, 1, 0);
        p.Controls.Add(new Label { Text = pct, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 2, 0);

        return p;
    }


    private Panel BuildProjectStatsCardResponsive(int partidas, int titulos, int materiales, decimal puntos, (decimal Material, decimal ManoObra, decimal Total) totals)
    {
        var card = CleanCard("ESTADISTICAS DEL PROYECTO", "");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = Color.White };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        card.Controls.Add(grid);
        grid.BringToFront();

        grid.Controls.Add(ProjectStatTileResponsive("PA", $"{partidas:N0}", "Partidas"), 0, 0);
        grid.Controls.Add(ProjectStatTileResponsive("MA", $"{materiales:N0}", "Materiales"), 1, 0);
        grid.Controls.Add(ProjectStatTileResponsive("TI", $"{titulos:N0}", "Titulos"), 0, 1);
        grid.Controls.Add(ProjectStatTileResponsive("CU", $"{puntos:N0}", "Cantidad cubicada"), 1, 1);
        grid.Controls.Add(ProjectStatTileResponsive("MO", FormatMoneyFromUf(totals.ManoObra), "Mano de obra"), 0, 2);
        grid.Controls.Add(ProjectStatTileResponsive("$", FormatMoneyFromUf(totals.Material), "Materiales"), 1, 2);

        return card;
    }


    private Panel ProjectStatTileResponsive(string icon, string value, string label)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceXS), BackColor = Color.FromArgb(251, 253, 255) };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8, 8, 8, 8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
        p.Controls.Add(layout);

        var ic = new Label { Text = icon, Dock = DockStyle.Fill, BackColor = Color.FromArgb(236, 244, 255), ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" };
        layout.Controls.Add(ic, 0, 0);
        layout.SetRowSpan(ic, 2);

        layout.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, Tag = "proj-value" }, 1, 0);
        layout.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.TopLeft, AutoEllipsis = true, Tag = "proj-small" }, 1, 1);

        string help = ProjectStatHelpText(label);
        SetContextualToolTipRecursive(p, help);

        return p;
    }


    private Panel BuildAreaDistributionCardResponsive()
    {
        var card = CleanCard("DISTRIBUCION POR AREAS", "Calculada desde la columna Area de la cubicacion");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        card.Controls.Add(layout);
        layout.BringToFront();

        var pie = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        pie.Paint += DrawAreaPie;
        layout.Controls.Add(pie, 0, 0);

        var legend = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
        for (int i = 0; i < 5; i++) legend.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
        layout.Controls.Add(legend, 1, 0);

        var areas = GetAreaTotals().Where(x => x.Total > 0).Take(4).ToList();
        Color[] colors = { AppTheme.Blue, AppTheme.Green, Color.FromArgb(244, 175, 28), Color.FromArgb(98, 85, 180) };
        decimal total = areas.Sum(x => x.Total);

        if (areas.Count == 0 || total <= 0)
        {
            legend.Controls.Add(new Label { Text = "Sin cubicacion valorizada", Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-small-bold" }, 0, 0);
        }
        else
        {
            for (int i = 0; i < areas.Count; i++)
            {
                decimal pct = areas[i].Total / total;
                legend.Controls.Add(AreaLineResponsive(colors[i % colors.Length], ShortLabel(areas[i].Area, 22), $"{pct:P1}"), 0, i);
            }
        }

        legend.Controls.Add(new Label { Text = "Ver desglose completo", Dock = DockStyle.Fill, ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 0, 4);

        return card;
    }


    private TableLayoutPanel AreaLineResponsive(Color color, string name, string pct)
    {
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 22));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));

        p.Controls.Add(new Label { Text = "", Dock = DockStyle.Fill, ForeColor = color, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" }, 0, 0);
        p.Controls.Add(new Label { Text = name, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-small-bold" }, 1, 0);
        p.Controls.Add(new Label { Text = pct, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 2, 0);

        return p;
    }


    private Panel BuildKeyIndicatorsCardResponsive((decimal Material, decimal ManoObra, decimal Total) totals, decimal puntos)
    {
        var card = CleanCard("INDICADORES CLAVE", "");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        decimal matPct = totals.Total > 0 ? totals.Material / totals.Total : 0;
        decimal moPct = totals.Total > 0 ? totals.ManoObra / totals.Total : 0;
        decimal costoPunto = puntos > 0 ? totals.Total / puntos : 0;

        var list = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
        for (int i = 0; i < 5; i++) list.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
        card.Controls.Add(list);
        list.BringToFront();

        var cost = GetCostBreakdown();
        list.Controls.Add(IndicatorLineResponsive("CP", "Costo por punto electrico", puntos > 0 ? FormatMoneyFromUf(costoPunto) : "Sin cubicacion"), 0, 0);
        list.Controls.Add(IndicatorLineResponsive("M2", "Costo por m2 construido", cost.UfM2 > 0 ? FormatMoneyFromUf(cost.UfM2) + "/m2" : "Configurar m2"), 0, 1);
        list.Controls.Add(IndicatorLineResponsive("MA", "Porcentaje de materiales", $"{matPct:P2}"), 0, 2);
        list.Controls.Add(IndicatorLineResponsive("MO", "Porcentaje de mano de obra", $"{moPct:P2}"), 0, 3);
        list.Controls.Add(IndicatorLineResponsive("UT", "Utilidad configurada", $"{utilidadPct:N2}%"), 0, 4);

        return card;
    }


    private TableLayoutPanel IndicatorLineResponsive(string icon, string label, string value)
    {
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = AppTheme.Pad(0, 4, 0, 4), BackColor = Color.FromArgb(251, 253, 255) };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));

        p.Controls.Add(new Label { Text = icon, Dock = DockStyle.Fill, ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" }, 0, 0);
        p.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-small" }, 1, 0);
        p.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 2, 0);

        SetContextualToolTipRecursive(p, IndicatorLineHelpText(label));

        return p;
    }


    private Panel BuildQuickActionCardResponsive(string title, string value, string subtitle, string icon)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(7, 8, 7, 0), BackColor = Color.White };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = AppTheme.Pad(14, 14, 14, 14), BackColor = AppTheme.Panel };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));
        p.Controls.Add(layout);

        var ic = new Label { Text = icon, Dock = DockStyle.Fill, ForeColor = Color.White, BackColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" };
        layout.Controls.Add(ic, 0, 0);
        layout.SetRowSpan(ic, 3);

        layout.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, Tag = "proj-small-bold" }, 1, 0);
        layout.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-value" }, 1, 1);
        layout.Controls.Add(new Label { Text = subtitle, Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.TopLeft, AutoEllipsis = true, Tag = "proj-small" }, 1, 2);

        return p;
    }


    private void DrawProjectBuildingCard(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
        using var bg = new LinearGradientBrush(r, Color.FromArgb(202, 225, 250), Color.FromArgb(238, 246, 255), 45F);
        e.Graphics.FillRectangle(bg, r);

        using var ground = new SolidBrush(Color.FromArgb(88, 125, 98));
        e.Graphics.FillRectangle(ground, 0, p.Height - 38, p.Width, 38);

        int bx = p.Width / 2 - 42;
        int by = 30;
        int bw = 84;
        int bh = Math.Max(60, p.Height - 72);
        using var body = new SolidBrush(Color.FromArgb(35, 88, 135));
        using var side = new SolidBrush(Color.FromArgb(20, 62, 105));
        using var glass = new SolidBrush(Color.FromArgb(155, 205, 235));
        using var pen = new Pen(Color.White, 1);

        e.Graphics.FillRectangle(body, bx, by, bw, bh);
        e.Graphics.FillPolygon(side, new[] { new Point(bx + bw, by), new Point(bx + bw + 24, by + 16), new Point(bx + bw + 24, by + bh + 6), new Point(bx + bw, by + bh) });

        for (int y = by + 12; y < by + bh - 8; y += 22)
        {
            for (int x = bx + 10; x < bx + bw - 10; x += 24)
                e.Graphics.FillRectangle(glass, x, y, 16, 12);
            e.Graphics.DrawLine(pen, bx, y + 18, bx + bw, y + 18);
        }

        using var borderPen = new Pen(Color.FromArgb(20, 60, 100), 2);
        e.Graphics.DrawRectangle(borderPen, bx, by, bw, bh);
    }


    private void DrawProjectDonut(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;

        var totals = p.Tag is ValueTuple<decimal, decimal, decimal> t
            ? (Material: t.Item1, ManoObra: t.Item2, Total: t.Item3)
            : GetProjectTotals();

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int size = Math.Min(p.Width, p.Height) - 42;
        if (size < 70) return;

        var rect = new Rectangle((p.Width - size) / 2, (p.Height - size) / 2, size, size);
        decimal matPct = totals.Total > 0 ? totals.Material / totals.Total : 0;
        float matSweep = (float)(matPct * 360m);
        float moSweep = 360f - matSweep;

        using var blue = new SolidBrush(AppTheme.Blue);
        using var green = new SolidBrush(AppTheme.Green);
        using var white = new SolidBrush(Color.White);
        e.Graphics.FillPie(blue, rect, -90, matSweep);
        e.Graphics.FillPie(green, rect, -90 + matSweep, moSweep);

        int inner = (int)(size * 0.60);
        var innerRect = new Rectangle((p.Width - inner) / 2, (p.Height - inner) / 2, inner, inner);
        e.Graphics.FillEllipse(white, innerRect);

        var titleFont = AppTheme.Fonts.Micro(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Body(FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var brush = new SolidBrush(AppTheme.TextDark);

        string totalText = totals.Total >= 1000 ? $"{totals.Total:N0}" : $"{totals.Total:N3}";
        e.Graphics.DrawString("TOTAL", titleFont, brush, new RectangleF(innerRect.X, innerRect.Y + 12, innerRect.Width, 18), sf);
        e.Graphics.DrawString(totalText, valueFont, brush, new RectangleF(innerRect.X + 2, innerRect.Y + innerRect.Height / 2 - 11, innerRect.Width - 4, 24), sf);
        e.Graphics.DrawString(ProjectCurrencyLabel(), titleFont, brush, new RectangleF(innerRect.X, innerRect.Bottom - 30, innerRect.Width, 18), sf);
    }


    private void DrawAreaPie(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);
        int size = Math.Min(p.Width, p.Height) - 54;
        if (size < 66) return;

        var areas = GetAreaTotals().Where(x => x.Total > 0).Take(5).ToList();
        decimal total = areas.Sum(x => x.Total);
        var rect = new Rectangle((p.Width - size) / 2, (p.Height - size) / 2, size, size);
        Color[] colors = { AppTheme.Blue, AppTheme.Green, Color.FromArgb(244, 175, 28), Color.FromArgb(98, 85, 180), AppTheme.Orange };

        if (areas.Count == 0 || total <= 0)
        {
            using var emptyBrush = new SolidBrush(Color.FromArgb(235, 241, 249));
            e.Graphics.FillEllipse(emptyBrush, rect);
        }
        else
        {
            float startAngle = -90;
            for (int i = 0; i < areas.Count; i++)
            {
                float sweep = (float)(areas[i].Total / total * 360m);
                using var brush = new SolidBrush(colors[i % colors.Length]);
                e.Graphics.FillPie(brush, rect, startAngle, sweep);
                startAngle += sweep;
            }
        }

        int inner = (int)(size * 0.56);
        using var white = new SolidBrush(Color.White);
        e.Graphics.FillEllipse(white, new Rectangle((p.Width - inner) / 2, (p.Height - inner) / 2, inner, inner));
    }


    private void DrawProjectSoftCard(Control c, Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Math.Max(1, c.Width - 1), Math.Max(1, c.Height - 1));

        using var path = RoundedRectPath(r, 8);
        using var bg = new SolidBrush(Color.FromArgb(250, 252, 255));
        using var pen = new Pen(Color.FromArgb(222, 229, 240));

        g.FillPath(bg, path);
        g.DrawPath(pen, path);
    }


    private GraphicsPath RoundedRectPath(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);



    private void MarkTitleRow(DataGridViewRow row)
    {
        row.DefaultCellStyle.BackColor = Color.FromArgb(232, 241, 255);
        row.DefaultCellStyle.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
    }

    private int SelectedRow(DataGridView g) => g.CurrentRow?.Index ?? -1;





    private decimal ParseDecimal(string value)
    {
        string text = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text)) return 0m;

        // Hist.: acepta formato chileno/español e inglés sin romper miles:
        // 0.035 | 0,035 | 1.250,50 | 1,250.50 | 1.250 | 1,250 | $ 12.500 | 12 500,75
        text = text.Replace(" ", " ");
        bool negative = text.Contains("(") && text.Contains(")");
        text = Regex.Replace(text, @"[^0-9,\.\-]", "");
        if (string.IsNullOrWhiteSpace(text) || text == "-" || text == "." || text == ",") return 0m;

        if (text.Count(ch => ch == '-') > 0)
        {
            negative = true;
            text = text.Replace("-", "");
        }

        int lastComma = text.LastIndexOf(',');
        int lastDot = text.LastIndexOf('.');
        string normalized;

        if (lastComma >= 0 && lastDot >= 0)
        {
            // Si vienen ambos separadores, el último es decimal y el otro es miles.
            normalized = lastComma > lastDot
                ? text.Replace(".", "").Replace(",", ".")
                : text.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            normalized = NormalizeSingleSeparatorDecimal(text, ',');
        }
        else if (lastDot >= 0)
        {
            normalized = NormalizeSingleSeparatorDecimal(text, '.');
        }
        else
        {
            normalized = text;
        }

        if (negative && !normalized.StartsWith("-", StringComparison.Ordinal))
            normalized = "-" + normalized;

        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var result))
            return result;

        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out result))
            return result;

        return 0m;
    }


    private string NormalizeSingleSeparatorDecimal(string text, char separator)
    {
        int count = text.Count(ch => ch == separator);
        string otherRemoved = separator == ',' ? text.Replace(".", "") : text.Replace(",", "");

        if (count > 1)
            return otherRemoved.Replace(separator.ToString(), "");

        int pos = otherRemoved.LastIndexOf(separator);
        if (pos < 0) return otherRemoved;

        int decimals = otherRemoved.Length - pos - 1;
        int integers = pos;

        // 1.250 / 1,250 normalmente significa miles. 0.035 / 0,035 normalmente significa decimal.
        bool looksLikeThousands = decimals == 3 && integers > 1;
        if (looksLikeThousands)
            return otherRemoved.Replace(separator.ToString(), "");

        return separator == ',' ? otherRemoved.Replace(",", ".") : otherRemoved;
    }

    private string FormatQty(decimal v) => v == Math.Truncate(v) ? v.ToString("0") : v.ToString("0.##");

    private void DrawCleanCard(Control c, Graphics g)
    {
        AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
    }

    private void DrawCard(Control c, Graphics g)
    {
        AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
    }

    private void DrawBorder(Control c, Graphics g)
    {
        using var p = new Pen(AppTheme.Border);
        g.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
    }

    private void DrawBottomLine(Control c, Graphics g)
    {
        using var p = new Pen(AppTheme.Border);
        g.DrawLine(p, 0, c.Height - 1, c.Width, c.Height - 1);
    }

    private GraphicsPath RoundedRect(Rectangle b, int radius)
        => AppTheme.RoundedRect(b, radius);

    private void DrawBarChart(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);
        var title = AppTheme.Fonts.Body(FontStyle.Bold);
        var small = AppTheme.Fonts.Micro();
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        e.Graphics.DrawString("ANÁLISIS MONETARIO POR ÁREA", title, textBrush, 18, 18);

        var values = GetAreaTotals()
            .Where(x => x.Total > 0)
            .OrderByDescending(x => x.Total)
            .Take(5)
            .ToList();

        if (values.Count == 0)
        {
            e.Graphics.DrawString("Sin cubicación valorizada para graficar.", small, textBrush, 18, 48);
            return;
        }

        int baseY = c.Height - 55;
        int maxH = Math.Max(80, c.Height - 130);
        int x0 = 72;
        int available = Math.Max(260, c.Width - 120);
        int gap = Math.Max(80, available / Math.Max(1, values.Count));
        int barW = Math.Min(72, Math.Max(42, gap - 28));
        decimal maxValue = values.Max(x => x.Total);
        Color[] colors = { AppTheme.Navy, AppTheme.Blue, AppTheme.Green, AppTheme.Orange, Color.FromArgb(140, 78, 180) };

        using var gridPen = new Pen(Color.FromArgb(230, 234, 242));
        for (int i = 0; i < 5; i++)
        {
            int y = baseY - i * maxH / 4;
            e.Graphics.DrawLine(gridPen, 60, y, c.Width - 30, y);
        }

        for (int i = 0; i < values.Count; i++)
        {
            int h = maxValue > 0 ? (int)(values[i].Total / maxValue * maxH) : 0;
            using var b = new SolidBrush(colors[i % colors.Length]);
            int x = x0 + i * gap;
            e.Graphics.FillRectangle(b, x, baseY - h, barW, h);
            e.Graphics.DrawString(FormatMoneyFromUfCompact(values[i].Total), small, textBrush, x - 6, baseY - h - 18);
            e.Graphics.DrawString(ShortLabel(values[i].Area, 15), small, Brushes.Black, x - 4, baseY + 6);
        }
    }

    private void DrawWorkflow(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);
        string[] icons = { "", "", "", "", "", "" };
        string[] titles = { "Cargar\nitemizado", "Buscar\ninsumos", "Cubicar\npartidas", "Calcular\ncostos", "Analizar", "Exportar\nExcel/PDF" };
        Color[] cols = { AppTheme.Navy, AppTheme.Blue, AppTheme.Green, AppTheme.Orange, Color.FromArgb(145, 75, 190), Color.FromArgb(90, 95, 210) };

        int gap = Math.Max(88, (c.Width - 110) / 6);
        int start = 36;
        int y = 62;
        for (int i = 0; i < 6; i++)
        {
            int x = start + i * gap;
            using var pen = new Pen(cols[i], 2);
            e.Graphics.DrawEllipse(pen, x, y, 48, 48);
            var f = AppTheme.Fonts.DisplaySmall(FontStyle.Bold);
            using var b = new SolidBrush(cols[i]);
            e.Graphics.DrawString(icons[i], f, b, x + 12, y + 8);
            if (i < 5)
            {
                using var ap = new Pen(Color.FromArgb(140, 150, 165), 1.4F);
                e.Graphics.DrawLine(ap, x + 55, y + 24, x + gap - 10, y + 24);
                e.Graphics.DrawString("→", AppTheme.Fonts.Subtitle(), Brushes.Gray, x + gap - 24, y + 15);
            }
            e.Graphics.DrawString(titles[i], AppTheme.Fonts.Caption(FontStyle.Bold), Brushes.Black, x - 8, y + 86);
        }
    }
}
