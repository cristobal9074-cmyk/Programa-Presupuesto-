using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        BackColor = AppTheme.Qubi.Canvas;
    }

    public override void OnNavigatedTo() => RefreshContent();

    private void RefreshContent()
    {
        Controls.Clear();
        SuspendLayout();

        var project = Project.ProjectInfo;
        var session = Project;
        var vm = Services.ProyectoViewModel.Build(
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

        BackColor = AppTheme.Qubi.Canvas;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Qubi.Canvas,
            Margin = Padding.Empty,
            Padding = new Padding(24, 16, 24, 16)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        root.Controls.Add(BuildViewHeader(project, review), 0, 0);
        root.Controls.Add(BuildMainCard(project, vm, cost), 0, 1);

        Controls.Add(root);
        ResumeLayout(true);
    }

    // ── View header ──────────────────────────────────────────────────────────

    private Control BuildViewHeader(ProjectInfoRow project, FinalReviewSummary review)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 0, 10)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var title = new Label
        {
            Text = "Datos del proyecto",
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.Qubi.PageTitle,
            AutoSize = true,
            Dock = DockStyle.Top
        };
        var sub = new Label
        {
            Text = "Información centralizada del presupuesto y parámetros comerciales",
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Qubi.MutedText,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(0, 0, 0, 2)
        };
        left.Controls.Add(sub);
        left.Controls.Add(title);

        var right = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = new Padding(0, 4, 0, 0)
        };

        string estado = project.EstadoPresupuesto ?? "Borrador";
        (Color pillBg, Color pillFg) = estado.ToLowerInvariant() switch
        {
            "aprobado" or "aprobada" => (AppTheme.Qubi.SuccessBg, AppTheme.Qubi.SuccessText),
            "en revisión" or "revision" => (AppTheme.Qubi.InfoBg, AppTheme.Qubi.InfoText),
            "rechazado" or "rechazada" => (AppTheme.Qubi.ErrorBg, AppTheme.Qubi.ErrorText),
            _ => (AppTheme.Qubi.WarningBg, AppTheme.Qubi.WarningText)
        };
        var pill = new SmoothPanel
        {
            Size = new Size(96, 26),
            Margin = new Padding(0, 2, 8, 0),
            BackColor = Color.Transparent
        };
        var pillCapture = (pillBg, pillFg, estado);
        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), 12);
            using var fill = new SolidBrush(pillCapture.pillBg);
            e.Graphics.FillPath(fill, path);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var brush = new SolidBrush(pillCapture.pillFg);
            e.Graphics.DrawString(pillCapture.estado, AppTheme.Fonts.Micro(FontStyle.Bold), brush,
                new RectangleF(0, 0, pill.Width, pill.Height), sf);
        };

        var btnGuardar = new Button
        {
            Text = "Guardar cambios",
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            ForeColor = AppTheme.OnPrimary,
            BackColor = AppTheme.Qubi.Blue,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(128, 28),
            Margin = new Padding(0, 1, 0, 0),
            Cursor = Cursors.Hand
        };
        btnGuardar.FlatAppearance.BorderSize = 0;
        btnGuardar.Click += (_, _) =>
        {
            _deps.Host.MarkProjectDirty("project_info");
            _deps.Host.ShowToast("Proyecto guardado", "Los datos del proyecto quedaron guardados.", ToastKind.Success);
        };

        right.Controls.Add(pill);
        right.Controls.Add(btnGuardar);

        panel.Controls.Add(left, 0, 0);
        panel.Controls.Add(right, 1, 0);
        return panel;
    }

    // ── Main card ─────────────────────────────────────────────────────────────

    private Control BuildMainCard(ProjectInfoRow project, ProyectoViewModel vm, CostBreakdown cost)
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = Padding.Empty
        };
        card.Resize += (_, _) =>
        {
            if (card.Width < 4 || card.Height < 4) return;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, card.Width, card.Height), AppTheme.Radius.Lg);
            card.Region = new Region(path);
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var border = new Pen(AppTheme.Qubi.ContextBorder);
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), AppTheme.Radius.Lg);
            e.Graphics.DrawPath(border, path);
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        layout.Controls.Add(BuildSubtabs(), 0, 0);
        layout.Controls.Add(BuildFormGrid(project, vm), 0, 1);
        layout.Controls.Add(BuildMetricStrip(project, vm, cost), 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    // ── Subtabs ───────────────────────────────────────────────────────────────

    private static Control BuildSubtabs()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Padding = new Padding(14, 0, 0, 0)
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Qubi.ContextBorder);
            e.Graphics.DrawLine(pen, 0, panel.Height - 1, panel.Width, panel.Height - 1);
        };

        string[] tabs = { "Información general", "Parámetros comerciales", "Alcance y exclusiones", "Responsables" };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            WrapContents = false,
            Margin = Padding.Empty
        };

        foreach (var tab in tabs)
        {
            bool active = tab == "Información general";
            var capturedTab = tab;
            var capturedActive = active;

            int w = TextRenderer.MeasureText(tab, AppTheme.Fonts.Micro(FontStyle.Bold)).Width + 22;
            var lbl = new SmoothPanel
            {
                Size = new Size(w, 40),
                BackColor = Color.Transparent,
                Cursor = active ? Cursors.Default : Cursors.Hand,
                Margin = Padding.Empty
            };
            lbl.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color fg = capturedActive ? AppTheme.Qubi.Blue : Color.FromArgb(0x70, 0x80, 0x96);
                var font = capturedActive ? AppTheme.Fonts.Micro(FontStyle.Bold) : AppTheme.Fonts.Micro();
                using var brush = new SolidBrush(fg);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(capturedTab, font, brush,
                    new RectangleF(0, 0, lbl.Width, lbl.Height - 2), sf);
                if (capturedActive)
                {
                    using var pen = new Pen(AppTheme.Qubi.Blue, 2);
                    e.Graphics.DrawLine(pen, 0, lbl.Height - 2, lbl.Width, lbl.Height - 2);
                }
            };
            flow.Controls.Add(lbl);
        }

        panel.Controls.Add(flow);
        return panel;
    }

    // ── Form grid ─────────────────────────────────────────────────────────────

    private Control BuildFormGrid(ProjectInfoRow project, ProyectoViewModel vm)
    {
        var wrapper = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Padding = new Padding(16, 14, 16, 14)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = Padding.Empty
        };
        for (int i = 0; i < 3; i++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        for (int i = 0; i < 3; i++)
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.333F));

        grid.Controls.Add(FormField("Nombre del proyecto", project.Nombre,
            v => { project.Nombre = v; MarkDirty(); }), 0, 0);
        grid.Controls.Add(FormField("Cliente", project.Cliente,
            v => { project.Cliente = v; MarkDirty(); }), 1, 0);
        grid.Controls.Add(EstadoField(project,
            v => { project.EstadoPresupuesto = v; MarkDirty(); }), 2, 0);

        grid.Controls.Add(FormField("Ubicación", project.Ubicacion,
            v => { project.Ubicacion = v; MarkDirty(); }), 0, 1);
        grid.Controls.Add(FormField("Fecha de creación", vm.FechaCreacion.ToString("dd/MM/yyyy"), null), 1, 1);
        grid.Controls.Add(MonedaField(project,
            v => { project.MonedaPresupuesto = v; MarkDirty(); }), 2, 1);

        grid.Controls.Add(FormField("Valor UF (CLP)",
            project.ValorUfClp > 0 ? project.ValorUfClp.ToString("N2", CultureInfo.CurrentCulture) : "",
            v =>
            {
                if (decimal.TryParse(v.Replace(".", "").Replace(",", "."),
                    NumberStyles.Any, CultureInfo.InvariantCulture, out decimal uf))
                { project.ValorUfClp = uf; MarkDirty(); }
            }), 0, 2);
        grid.Controls.Add(FormField("Gastos generales %",
            project.GastosGeneralesPct.ToString("N1", CultureInfo.CurrentCulture),
            v =>
            {
                if (decimal.TryParse(v.Replace(",", "."),
                    NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gg))
                { project.GastosGeneralesPct = gg; MarkDirty(); }
            }), 1, 2);
        grid.Controls.Add(FormField("Utilidad %",
            project.UtilidadPct.ToString("N1", CultureInfo.CurrentCulture),
            v =>
            {
                if (decimal.TryParse(v.Replace(",", "."),
                    NumberStyles.Any, CultureInfo.InvariantCulture, out decimal u))
                { project.UtilidadPct = u; MarkDirty(); }
            }), 2, 2);

        wrapper.Controls.Add(grid);
        return wrapper;
    }

    private static Control FormField(string label, string value, Action<string>? onChange)
    {
        var cell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 10, 10)
        };
        cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        cell.RowStyles.Add(new RowStyle(SizeType.Absolute, 15));
        cell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        cell.Controls.Add(new Label
        {
            Text = label.ToUpperInvariant(),
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = Color.FromArgb(0x61, 0x72, 0x86),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);

        if (onChange == null)
        {
            cell.Controls.Add(new Label
            {
                Text = value,
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = Color.FromArgb(0x26, 0x3B, 0x52),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            }, 0, 1);
        }
        else
        {
            var txt = new TextBox
            {
                Text = value,
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = Color.FromArgb(0x26, 0x3B, 0x52),
                BackColor = AppTheme.Panel,
                BorderStyle = BorderStyle.FixedSingle,
                Dock = DockStyle.Fill
            };
            txt.Leave += (_, _) => onChange(txt.Text.Trim());
            cell.Controls.Add(txt, 0, 1);
        }
        return cell;
    }

    private static Control EstadoField(ProjectInfoRow project, Action<string> onChange)
    {
        var cell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 10)
        };
        cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        cell.RowStyles.Add(new RowStyle(SizeType.Absolute, 15));
        cell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        cell.Controls.Add(new Label
        {
            Text = "ESTADO",
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = Color.FromArgb(0x61, 0x72, 0x86),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var combo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = Color.FromArgb(0x26, 0x3B, 0x52),
            BackColor = AppTheme.Panel
        };
        combo.Items.AddRange(new[] { "Borrador", "En revisión", "Aprobado", "Rechazado", "En espera" });
        combo.SelectedItem = project.EstadoPresupuesto ?? "Borrador";
        if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
        combo.SelectedIndexChanged += (_, _) => onChange(combo.SelectedItem?.ToString() ?? "Borrador");
        cell.Controls.Add(combo, 0, 1);
        return cell;
    }

    private static Control MonedaField(ProjectInfoRow project, Action<string> onChange)
    {
        var cell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 10)
        };
        cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        cell.RowStyles.Add(new RowStyle(SizeType.Absolute, 15));
        cell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        cell.Controls.Add(new Label
        {
            Text = "MONEDA DE OFERTA",
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = Color.FromArgb(0x61, 0x72, 0x86),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var combo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = Color.FromArgb(0x26, 0x3B, 0x52),
            BackColor = AppTheme.Panel
        };
        combo.Items.AddRange(new[] { "UF", "CLP", "USD" });
        string moneda = project.MonedaPresupuesto?.Trim().ToUpperInvariant() ?? "UF";
        combo.SelectedItem = combo.Items.Contains(moneda) ? moneda : "UF";
        if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
        combo.SelectedIndexChanged += (_, _) => onChange(combo.SelectedItem?.ToString() ?? "UF");
        cell.Controls.Add(combo, 0, 1);
        return cell;
    }

    // ── Metric strip ──────────────────────────────────────────────────────────

    private Control BuildMetricStrip(ProjectInfoRow project, ProyectoViewModel vm, CostBreakdown cost)
    {
        var strip = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = Padding.Empty
        };
        for (int i = 0; i < 4; i++)
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        strip.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Qubi.ContextBorder);
            e.Graphics.DrawLine(pen, 0, 0, strip.Width, 0);
        };

        strip.Controls.Add(MetricCell("Gastos generales", $"{project.GastosGeneralesPct:N1}%", rightBorder: true), 0, 0);
        strip.Controls.Add(MetricCell("Utilidad objetivo", $"{project.UtilidadPct:N1}%", rightBorder: true), 1, 0);
        strip.Controls.Add(MetricCell("Costo directo", FormatMoney(vm, cost.CostoDirectoUf), rightBorder: true), 2, 0);
        strip.Controls.Add(MetricCell("Total oferta", FormatMoney(vm, cost.TotalVentaUf), rightBorder: false), 3, 0);
        return strip;
    }

    private static Control MetricCell(string label, string value, bool rightBorder)
    {
        var cell = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Padding = new Padding(14, 10, 14, 10)
        };
        if (rightBorder)
        {
            cell.Paint += (_, e) =>
            {
                using var pen = new Pen(AppTheme.Qubi.ContextBorder);
                e.Graphics.DrawLine(pen, cell.Width - 1, 0, cell.Width - 1, cell.Height);
            };
        }

        var lbl = new Label
        {
            Text = label,
            Font = AppTheme.Fonts.Micro(),
            ForeColor = AppTheme.Qubi.MutedText,
            Dock = DockStyle.Top,
            Height = 16,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        var val = new Label
        {
            Text = value,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.Qubi.PageTitle,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        cell.Controls.Add(val);
        cell.Controls.Add(lbl);
        return cell;
    }

    private void MarkDirty() => _deps.Host.MarkProjectDirty("project_info");

    // ── Business logic (preserved) ────────────────────────────────────────────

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

    // ── Helpers ───────────────────────────────────────────────────────────────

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
        return $"{CurrencyLabel(p)} · {uf} · {usd} · {fecha}";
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
