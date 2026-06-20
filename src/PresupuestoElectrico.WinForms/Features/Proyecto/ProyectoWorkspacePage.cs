using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class ProyectoWorkspacePage : WorkspacePageBase
{
    private readonly ProyectoPageDeps _deps;

    private BudgetProjectSession Project => _deps.Session;
    private ProyectoPageServices Services => _deps.Services;

    public override NavigationPage Page => NavigationPage.Proyecto;

    public ProyectoWorkspacePage(ProyectoPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = BudgetUi.Surface;
    }

    public override void OnNavigatedTo() => RefreshContent();

    private void RefreshContent()
    {
        Controls.Clear();

        var project = Project.ProjectInfo;
        var session = Project;
        var proyectoVm = Services.ProyectoViewModel.Build(
            project.Nombre, project.Cliente, project.Ubicacion,
            project.UsuarioNombre, project.UsuarioRol,
            CurrencyLabel(project),
            project.EstadoPresupuesto,
            project.FechaCreacion, project.FechaModificacion,
            project.ValorUfClp, project.TipoCambioUsdClp,
            project.GastosGeneralesPct, project.UtilidadPct,
            project.MetrosCuadrados,
            session.Itemizado, session.Materiales, session.Cubicacion);
        var cost = _deps.GetCostBreakdown();
        var review = _deps.GetReviewSummary();
        int partidas = session.Itemizado.Count(x => !x.EsTitulo);
        int materiales = proyectoVm.Materiales;
        int partidasConAvance = Math.Max(0, partidas - review.EmptyPartidas);
        string avance = partidas == 0 ? "0%" : ((decimal)partidasConAvance / partidas).ToString("P0", CultureInfo.CurrentCulture);

        var page = BudgetUi.PageShell(2);
        page.Padding = AppTheme.Pad(16, 10, 16, 8);
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Controls.Add(page);

        var kpis = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = BudgetUi.Surface,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 4; i++)
            kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpis.Controls.Add(BudgetUi.Kpi("Estado del proyecto", proyectoVm.EstadoPresupuesto, session.IsDirty ? "Cambios pendientes de guardar" : "Proyecto guardado", AppTheme.Green), 0, 0);
        kpis.Controls.Add(BudgetUi.Kpi("Avance operativo", avance, $"{partidasConAvance:N0} de {partidas:N0} partidas con avance", BudgetUi.Blue), 1, 0);
        kpis.Controls.Add(BudgetUi.Kpi("Valor UF", project.ValorUfClp > 0 ? project.ValorUfClp.ToString("N2") : "Configurar", $"{CurrencyLabel(project)} / UF", AppTheme.Orange), 2, 0);
        kpis.Controls.Add(BudgetUi.Kpi("Alertas pendientes", review.TotalIssues.ToString("N0"), review.TotalIssues == 0 ? "Sin hallazgos activos" : "Revisar antes de exportar", review.TotalIssues == 0 ? AppTheme.Green : AppTheme.Red), 3, 0);
        page.Controls.Add(kpis, 0, 0);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = BudgetUi.Surface,
            Margin = AppTheme.Pad(0),
            Padding = Padding.Empty
        };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        page.Controls.Add(body, 0, 1);

        var contextStrip = BuildProjectHeroCard(project, proyectoVm, review);
        var quickAccess = BuildQuickAccessPanel(partidas, materiales, review);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BudgetUi.Surface,
            Margin = AppTheme.Pad(0)
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));

        body.Controls.Add(contextStrip, 0, 0);
        body.Controls.Add(content, 0, 1);
        body.Controls.Add(quickAccess, 0, 2);

        content.Controls.Add(BuildProjectDetailsCard(proyectoVm, cost), 0, 0);
        content.Controls.Add(BuildOperationalSummaryCard(partidas, materiales, review, cost, proyectoVm), 1, 0);

        page.SizeChanged += (_, _) => ApplyResponsiveFonts(page);
        ApplyResponsiveFonts(page);
    }

    private Control BuildProjectHeroCard(ProjectInfoRow project, ProyectoViewModel vm, FinalReviewSummary review)
    {
        var statusText = review.TotalIssues == 0 ? "Listo para exportar" : $"{review.TotalIssues:N0} alertas activas";
        var card = BudgetUi.Panel(
            "Proyecto",
            $"{vm.Nombre} · {vm.Cliente} · {CurrencyLabel(project)} {project.ValorUfClp:N2} · {vm.EstadoPresupuesto} · {statusText}");
        card.Padding = AppTheme.Pad(16, 36, 16, 8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));

        var info = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        info.Controls.Add(BudgetUi.InfoPair("Proyecto", vm.Nombre), 0, 0);
        info.Controls.Add(BudgetUi.InfoPair("Cliente", vm.Cliente), 1, 0);
        info.Controls.Add(BudgetUi.InfoPair("Ubicación", vm.Ubicacion), 0, 1);
        info.Controls.Add(BudgetUi.InfoPair("Responsable", $"{vm.UsuarioNombre} / {vm.UsuarioRol}"), 1, 1);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0, 0, 0, 0)
        };
        actions.Controls.Add(new Label
        {
            AutoSize = true,
            Text = vm.EstadoPresupuesto,
            ForeColor = review.TotalIssues == 0 ? AppTheme.Green : AppTheme.Orange,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            Margin = AppTheme.Pad(0, 0, 0, 2)
        });
        actions.Controls.Add(new Label
        {
            AutoSize = true,
            Text = project.PreciosCongelados
                ? $"Precios congelados · UF {project.ValorUfClpCongelado:N0}"
                : "Precios vivos · banco y catálogo activos",
            ForeColor = AppTheme.Muted,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        });

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        buttons.Controls.Add(BudgetUi.QuickButton("Gestionar antecedentes", OpenAntecedentesDialog, primary: review.TotalIssues == 0, width: 170));
        buttons.Controls.Add(project.PreciosCongelados
            ? BudgetUi.QuickButton("Descongelar precios", UnfreezeProjectPrices, width: 150)
            : BudgetUi.QuickButton("Congelar precios", FreezeProjectPrices, width: 150));
        buttons.Controls.Add(BudgetUi.QuickButton("Revisar alertas", () => _deps.Navigation.Navigate(NavigationPage.RevisionFinal), width: 140));
        actions.Controls.Add(buttons);

        layout.Controls.Add(info, 0, 0);
        layout.Controls.Add(actions, 1, 0);
        card.Controls.Add(layout);
        layout.BringToFront();
        return card;
    }

    private Control BuildAntecedentesCard(ProjectInfoRow project)
    {
        var summary = new AntecedentesTecnicosService().Summarize(project);
        string fechaCorte = summary.TieneFechaCorte
            ? project.FechaCorteAntecedentes!.Value.ToString("dd/MM/yyyy")
            : "Sin definir";
        string detalle = summary.Total == 0
            ? "Registra planos, especificaciones, addendas, exclusiones y pendientes del mandante."
            : $"{summary.Total:N0} documentos · {summary.Planos:N0} planos · {summary.PendientesMandante:N0} pendientes · corte {fechaCorte}";

        var card = BudgetUi.Panel(
            "Antecedentes técnicos",
            "Registro central de planos, revisiones, especificaciones, addendas, exclusiones, supuestos y pendientes.");
        card.Padding = AppTheme.Pad(14, 46, 14, 10);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        actions.Controls.Add(new Label
        {
            AutoSize = true,
            Text = detalle,
            ForeColor = summary.PendientesMandante > 0 ? AppTheme.State.Warning.Foreground : AppTheme.Muted,
            Margin = AppTheme.Pad(0, 6, 16, 0)
        });
        actions.Controls.Add(BudgetUi.QuickButton("Gestionar antecedentes…", OpenAntecedentesDialog, primary: summary.Total == 0, width: 190));
        if (summary.Exclusiones > 0)
            actions.Controls.Add(BudgetUi.QuickButton("Sincronizar oferta PDF", SyncAntecedentesToOferta, width: 170));

        card.Controls.Add(actions);
        actions.BringToFront();
        return card;
    }

    private void OpenAntecedentesDialog()
    {
        using var dialog = new AntecedentesTecnicosForm(Project.ProjectInfo, _deps.Host.UserDisplayName());
        if (dialog.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return;

        _deps.Host.PushUndoPoint("Antecedentes técnicos");
        _deps.Host.MarkProjectDirty("project_info");
        _deps.Host.ShowToast(
            "Antecedentes guardados",
            "El registro técnico quedó actualizado para mediciones, revisión y oferta.",
            ToastKind.Success);
        RefreshContent();
    }

    private void SyncAntecedentesToOferta()
    {
        var svc = new AntecedentesTecnicosService();
        _deps.Host.PushUndoPoint("Sincronizar antecedentes con oferta PDF");
        int planos = svc.SyncPlanosToOferta(Project.ProjectInfo);
        int exclusiones = svc.AppendExclusionsToOferta(Project.ProjectInfo);
        _deps.Host.MarkProjectDirty("project_info");
        _deps.Host.ShowToast(
            "Oferta actualizada",
            $"Se agregaron {planos:N0} planos y {exclusiones:N0} líneas de exclusión desde antecedentes.",
            ToastKind.Info);
    }

    private Control BuildPricePolicyCard(ProjectInfoRow project)
    {
        var card = BudgetUi.Panel(
            "Política de precios del presupuesto",
            project.PreciosCongelados
                ? "Los precios quedaron fijados con proveedor, fecha, moneda y UF usada. El banco no los cambia sin tu confirmación."
                : "Los precios siguen al catálogo y al banco. Congélalos antes de cerrar la oferta.");
        card.Padding = AppTheme.Pad(14, 46, 14, 10);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };

        if (project.PreciosCongelados)
        {
            string congelado = project.FechaCongelamientoPrecios?.ToString("dd/MM/yyyy HH:mm") ?? "—";
            string uf = project.ValorUfClpCongelado > 0m ? $"UF {project.ValorUfClpCongelado:N0}" : "UF no registrada";
            actions.Controls.Add(new Label
            {
                AutoSize = true,
                Text = $"Congelado el {congelado} · {uf}",
                ForeColor = AppTheme.State.Warning.Foreground,
                Margin = AppTheme.Pad(0, 6, 16, 0)
            });
            actions.Controls.Add(BudgetUi.QuickButton("Descongelar precios", UnfreezeProjectPrices, width: 150));
            actions.Controls.Add(BudgetUi.QuickButton("Actualizar desde banco…", () => _deps.Navigation.Navigate(NavigationPage.Buscador), width: 180));
        }
        else
        {
            actions.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "Precios vivos (catálogo / banco)",
                ForeColor = AppTheme.Muted,
                Margin = AppTheme.Pad(0, 6, 16, 0)
            });
            actions.Controls.Add(BudgetUi.QuickButton("Congelar precios", FreezeProjectPrices, primary: true, width: 150));
        }

        card.Controls.Add(actions);
        actions.BringToFront();
        return card;
    }

    private void FreezeProjectPrices()
    {
        if (!_deps.Host.Confirm(
                "Congelar precios del presupuesto",
                "Se guardará un snapshot de MAT, M.O., proveedor, fecha, moneda y UF usada en cada material.\n\n¿Continuar?",
                warning: false))
            return;

        _deps.Host.PushUndoPoint("Congelar precios del presupuesto");
        var freeze = new ProjectPriceFreezeService();
        freeze.Freeze(Project.Data, _deps.Host.UserDisplayName());
        _deps.Host.MarkProjectDirty("project_info", "materiales");
        _deps.Host.ShowToast("Precios congelados", "El presupuesto ya no tomará cambios del banco sin confirmación.", ToastKind.Success);
        RefreshContent();
    }

    private void UnfreezeProjectPrices()
    {
        if (!_deps.Host.Confirm(
                "Descongelar precios",
                "El proyecto volverá a sincronizar precios desde el catálogo y el banco.\nLos snapshots guardados se conservan como referencia.\n\n¿Continuar?",
                warning: true))
            return;

        _deps.Host.PushUndoPoint("Descongelar precios del presupuesto");
        new ProjectPriceFreezeService().Unfreeze(Project.ProjectInfo);
        _deps.Host.MarkProjectDirty("project_info");
        _deps.Host.ShowToast("Precios descongelados", "Puedes actualizar desde el banco o el catálogo.", ToastKind.Info);
        RefreshContent();
    }

    private Control BuildProjectDetailsCard(ProyectoViewModel vm, CostBreakdown cost)
    {
        var card = BudgetUi.Panel("Datos principales del proyecto", "Informaci\u00f3n usada por itemizado, APU, resumen y exportaci\u00f3n.");
        card.Padding = AppTheme.Pad(16, 54, 16, 14);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 4,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 3; i++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        for (int i = 0; i < 4; i++)
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));

        grid.Controls.Add(BudgetUi.InfoPair("Proyecto", vm.Nombre), 0, 0);
        grid.Controls.Add(BudgetUi.InfoPair("Cliente", vm.Cliente), 1, 0);
        grid.Controls.Add(BudgetUi.InfoPair("Responsable", $"{vm.UsuarioNombre} / {vm.UsuarioRol}"), 2, 0);
        grid.Controls.Add(BudgetUi.InfoPair("Ubicaci\u00f3n", vm.Ubicacion), 0, 1);
        grid.Controls.Add(BudgetUi.InfoPair("Fecha", vm.FechaCreacion.ToString("dd/MM/yyyy")), 1, 1);
        grid.Controls.Add(BudgetUi.InfoPair("Versi\u00f3n de oferta", ProjectOfferVersionLabel()), 2, 1);
        grid.Controls.Add(BudgetUi.InfoPair("Moneda", CurrencyInfoShort()), 0, 2);
        grid.Controls.Add(BudgetUi.InfoPair("Valor UF", vm.ValorUfClp > 0 ? vm.ValorUfClp.ToString("N2") : "Sin configurar"), 1, 2);
        grid.Controls.Add(BudgetUi.InfoPair("Estado del proyecto", vm.EstadoPresupuesto), 2, 2);
        grid.Controls.Add(BudgetUi.InfoPair("Costo directo", FormatMoney(vm, cost.CostoDirectoUf)), 0, 3);
        grid.Controls.Add(BudgetUi.InfoPair("Gastos generales", $"{vm.GastosGeneralesPct:N1}% / {FormatMoney(vm, cost.GastosGeneralesUf)}"), 1, 3);
        grid.Controls.Add(BudgetUi.InfoPair("Total oferta", FormatMoney(vm, cost.TotalVentaUf)), 2, 3);
        card.Controls.Add(grid);
        grid.BringToFront();
        return card;
    }

    private Control BuildOperationalSummaryCard(int partidas, int materiales, FinalReviewSummary review, CostBreakdown cost, ProyectoViewModel vm)
    {
        var card = BudgetUi.Panel("Resumen operativo", "Indicadores de trabajo sin informaci\u00f3n repetida.");
        card.Padding = AppTheme.Pad(16, 54, 16, 12);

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

        list.Controls.Add(SummaryLine("Partidas del itemizado", partidas.ToString("N0")), 0, 0);
        list.Controls.Add(SummaryLine("Partidas pendientes", review.EmptyPartidas.ToString("N0")), 0, 1);
        list.Controls.Add(SummaryLine("Materiales cargados", materiales.ToString("N0")), 0, 2);
        list.Controls.Add(SummaryLine("Materiales sin precio", review.MaterialsWithoutPrice.ToString("N0")), 0, 3);
        list.Controls.Add(SummaryLine("APU pendientes", review.MissingApus.ToString("N0")), 0, 4);
        list.Controls.Add(SummaryLine("Total oferta", FormatMoney(vm, cost.TotalVentaUf)), 0, 5);

        var reviewButton = BudgetUi.QuickButton("Revisar alertas", () => _deps.Navigation.Navigate(NavigationPage.RevisionFinal), primary: review.TotalIssues > 0, width: 170);
        var exportButton = BudgetUi.QuickButton("Preparar exportaci\u00f3n", () => _deps.Navigation.Navigate(NavigationPage.Exportar), width: 170);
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

    private Control BuildQuickAccessPanel(int partidas, int materiales, FinalReviewSummary review)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = BudgetUi.Surface,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0, 2, 0, 0)
        };
        for (int i = 0; i < 6; i++)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6F));

        panel.Controls.Add(QuickAccessCard("Itemizado", $"{partidas:N0} partidas", "Importar y validar", () => _deps.Navigation.Navigate(NavigationPage.Itemizado)), 0, 0);
        panel.Controls.Add(QuickAccessCard("APU", $"{review.MissingApus:N0} pendientes", "Precio unitario", () => _deps.Navigation.Navigate(NavigationPage.HojaCosto)), 1, 0);
        panel.Controls.Add(QuickAccessCard("Materiales", $"{materiales:N0} cargados", "Lista de precios", () => _deps.Navigation.Navigate(NavigationPage.Buscador)), 2, 0);
        panel.Controls.Add(QuickAccessCard("Revisi\u00f3n", $"{review.TotalIssues:N0} hallazgos", "Checklist final", () => _deps.Navigation.Navigate(NavigationPage.RevisionFinal)), 3, 0);
        panel.Controls.Add(QuickAccessCard("Resumen", "Vista cliente", "Totales y cap\u00edtulos", () => _deps.Navigation.Navigate(NavigationPage.Dashboard)), 4, 0);
        panel.Controls.Add(QuickAccessCard("Exportaci\u00f3n", "Excel / PDF", "Entrega final", () => _deps.Navigation.Navigate(NavigationPage.Exportar)), 5, 0);
        return panel;
    }

    private static Control QuickAccessCard(string title, string value, string subtitle, Action action)
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surfaces.Card,
            Padding = AppTheme.Pad(10, 6, 10, 6),
            Margin = AppTheme.Pad(3, 0, 3, 0),
            Cursor = Cursors.Hand
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(card.BackColor);
            using var border = new Pen(AppTheme.Surfaces.Line);
            var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 10);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
        };
        void WireClick(Control control)
        {
            control.Click += (_, _) => action();
            foreach (Control child in control.Controls)
                WireClick(child);
        }
        WireClick(card);

        card.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 18,
            Text = title,
            ForeColor = AppTheme.Surfaces.InkMuted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        });
        card.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Text = value,
            ForeColor = AppTheme.Blue,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        });
        card.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            ForeColor = AppTheme.Surfaces.InkMuted,
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });
        return card;
    }

    private static Control SummaryLine(string label, string value)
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
            ForeColor = AppTheme.Surfaces.InkMuted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        row.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = value,
            ForeColor = BudgetUi.Ink,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true
        }, 1, 0);
        return row;
    }

    private void ApplyResponsiveFonts(Control root)
    {
        float s = FontScale(root);
        foreach (Control c in AllControls(root))
        {
            if (c.Tag is string tag)
            {
                if (tag == "proj-title") c.Font = AppTheme.Fonts.Title(FontStyle.Bold);
                else if (tag == "proj-card-title") c.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                else if (tag == "proj-small") c.Font = AppTheme.Fonts.Micro(FontStyle.Regular);
                else if (tag == "proj-small-bold") c.Font = AppTheme.Fonts.Micro(FontStyle.Bold);
                else if (tag == "proj-value") c.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                else if (tag == "proj-total") c.Font = AppTheme.Fonts.Title(FontStyle.Bold);
                else if (tag == "proj-icon") c.Font = AppTheme.Fonts.MutedText(FontStyle.Bold);
            }
        }
    }

    private static float FontScale(Control root)
    {
        int w = Math.Max(900, root.Width);
        if (w < 1200) return 0.90F;
        if (w < 1450) return 0.94F;
        if (w < 1700) return 0.96F;
        return 1.00F;
    }

    private static IEnumerable<Control> AllControls(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control grandchild in AllControls(child))
                yield return grandchild;
        }
    }

    private string ProjectOfferVersionLabel()
    {
        var versions = Project.Versiones;
        string activeId = Project.ActiveVersionId;
        var active = versions.FirstOrDefault(v => string.Equals(v.Id, activeId, StringComparison.OrdinalIgnoreCase));
        if (active != null)
            return $"{active.Codigo} / {active.Estado}";
        if (versions.Count > 0)
            return $"{versions.Count:N0} versiones guardadas";
        return "Oferta inicial";
    }

    private string CurrencyInfoShort()
    {
        var p = Project.ProjectInfo;
        string uf = p.ValorUfClp > 0 ? $"UF {p.ValorUfClp:N0} CLP" : "UF no configurada";
        string usd = p.TipoCambioUsdClp > 0 ? $"USD {p.TipoCambioUsdClp:N2} CLP" : "USD no configurado";
        string fecha = p.FechaTipoCambio == DateTime.MinValue ? "sin fecha" : p.FechaTipoCambio.ToString("dd-MM-yyyy HH:mm");
        return $"{CurrencyLabel(p)} \u00b7 {uf} \u00b7 {usd} \u00b7 {fecha}";
    }

    private string FormatMoney(ProyectoViewModel vm, decimal uf)
    {
        return Services.CurrencyConversion.FormatMoneyFromUf(uf, vm.Moneda, vm.ValorUfClp, vm.TipoCambioUsdClp);
    }

    private static string CurrencyLabel(ProjectInfoRow project)
    {
        string label = (project.MonedaPresupuesto ?? "").Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(label) ? "UF" : label;
    }
}
