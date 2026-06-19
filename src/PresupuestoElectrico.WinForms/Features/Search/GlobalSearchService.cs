using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class GlobalSearchService
{
    private readonly MainForm _shell;

    private Panel? alertsFlyout;
    private System.Windows.Forms.Timer? alertsFlyoutTimer;
    private readonly List<NotificationHistoryItem> notificationHistory = new();

    private int cachedAlertCount = -1;
    private int cachedAlertStateVersion = -1;
    private DateTime cachedAlertUtc = DateTime.MinValue;

    internal GlobalSearchService(MainForm shell) => _shell = shell;

    private BudgetProjectSession Session => _shell.ShellState.Session;

    private sealed class BudgetAlertItem
    {
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Severity { get; set; } = "Media";
        public string Page { get; set; } = "RevisionFinal";
        public string TargetId { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }

    private sealed class NotificationHistoryItem
    {
        public string Key { get; set; } = "";
        public string Severity { get; set; } = "Media";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }

    internal void ShowGlobalCommandPalette()
    {
        try
        {
            var items = BuildGlobalSearchItems();
            using var palette = new GlobalCommandPalette(items, ActivateGlobalSearchItem, _shell._prefs.CommandHistory);
            palette.ShowDialog(_shell);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Búsqueda global Ctrl+K", showUser: true);
        }
    }

    internal void UpdateAlertIndicators()
    {
        try
        {
            int count = GetCachedActiveAlertCount();
            string text = count > 99 ? "99+" : count.ToString("N0");

            _shell.ShellLayout.AppNavigationBar?.UpdateAlertBadge(count, text);

            var btnStatusAlerts = _shell.ShellLayout.BtnStatusAlerts;
            if (btnStatusAlerts != null && !btnStatusAlerts.IsDisposed)
            {
                btnStatusAlerts.Text = count == 0 ? "Alertas 0" : $"Alertas {text}";
                btnStatusAlerts.ForeColor = count == 0 ? AppTheme.Green : AppTheme.Red;
            }

            var modernStatusBar = _shell.ShellLayout.ModernStatusBar;
            if (modernStatusBar != null && !modernStatusBar.IsDisposed)
                modernStatusBar.UpdateAlerts(count);

            var appTitleBar = _shell.ShellLayout.AppTitleBar;
            if (appTitleBar != null && !appTitleBar.IsDisposed)
                appTitleBar.UpdateAlertsBadge(count);

            UpdateNavTabSyncBadges();
        }
        catch
        {
        }
    }

    internal void ShowAlertsPanel() => ShowNotificationsFlyout();

    internal void ShowNotificationsFlyout()
    {
        try
        {
            var alerts = BuildActiveAlerts();
            TrackNotificationHistory(alerts);

            if (alertsFlyout != null && !alertsFlyout.IsDisposed)
            {
                alertsFlyout.Dispose();
                alertsFlyout = null;
            }

            int width = Math.Min(460, Math.Max(360, _shell.ShellLayout.ClientSize.Width / 3));
            var appTitleBar = _shell.ShellLayout.AppTitleBar;
            int top = appTitleBar != null && !appTitleBar.IsDisposed ? appTitleBar.Height : 0;
            var panel = new SmoothPanel
            {
                Width = width,
                Height = Math.Max(320, _shell.ShellLayout.ClientSize.Height - top),
                Left = _shell.ShellLayout.ClientSize.Width,
                Top = top,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                Visible = true
            };
            panel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var shadow = new SolidBrush(Color.FromArgb(AppTheme.IsDarkMode ? 100 : 34, Color.Black));
                e.Graphics.FillRectangle(shadow, 0, 0, 10, panel.Height);
                using var pen = new Pen(AppTheme.BorderSoft);
                e.Graphics.DrawLine(pen, 0, 0, 0, panel.Height);
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            panel.Controls.Add(root);

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = alerts.Count == 0 ? "Centro de notificaciones" : $"Centro de notificaciones · {alerts.Count:N0}",
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.Title(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel
            };
            var close = new Label
            {
                Dock = DockStyle.Fill,
                Text = "×",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                BackColor = AppTheme.Panel
            };
            close.Click += (_, _) => CloseNotificationsFlyout(animated: true);
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(close, 1, 0);
            root.Controls.Add(header, 0, 0);

            var tabs = new Label
            {
                Dock = DockStyle.Fill,
                Text = alerts.Count == 0 ? "Sin problemas activos · historial disponible" : "Alertas activas con acción directa · doble clic o botón Abrir",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Table(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel
            };
            root.Controls.Add(tabs, 0, 1);

            var list = new ListBox
            {
                Dock = DockStyle.Fill,
                DrawMode = DrawMode.OwnerDrawVariable,
                BorderStyle = BorderStyle.None,
                BackColor = AppTheme.PanelSoft,
                ForeColor = AppTheme.TextDark,
                IntegralHeight = false
            };
            list.MeasureItem += (_, e) => e.ItemHeight = 74;
            var currentOrHistory = alerts.Count > 0
                ? alerts.Cast<object>().ToList()
                : notificationHistory.Take(40).Cast<object>().ToList();
            foreach (var item in currentOrHistory) list.Items.Add(item);
            list.DrawItem += (_, e) => DrawNotificationItem(list, e);
            list.DoubleClick += (_, _) =>
            {
                if (list.SelectedItem is BudgetAlertItem alert)
                {
                    CloseNotificationsFlyout(animated: true);
                    OpenAlertTarget(alert);
                }
                else if (list.SelectedItem is NotificationHistoryItem history)
                {
                    _shell.ShellLayout.Status.Text = $"Historial alerta · {history.Title}";
                }
            };
            root.Controls.Add(list, 0, 2);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = AppTheme.Panel,
                WrapContents = false,
                Padding = AppTheme.Pad(0, 6, 0, 0)
            };
            var btnOpen = _shell.ShellPresentation.ActionButton("Abrir", AppTheme.Navy, Color.White, 92);
            btnOpen.Click += (_, _) =>
            {
                if (list.SelectedItem is BudgetAlertItem alert)
                {
                    CloseNotificationsFlyout(animated: true);
                    OpenAlertTarget(alert);
                }
            };
            var btnReview = _shell.ShellPresentation.ActionButton("Revisión final", Color.White, AppTheme.Navy, 132);
            btnReview.Click += (_, _) => { CloseNotificationsFlyout(animated: true); _shell.ShellNavigation.Navigate(NavigationPage.RevisionFinal); };
            var btnClearHistory = _shell.ShellPresentation.ActionButton("Limpiar historial", Color.White, AppTheme.Muted, 138);
            btnClearHistory.Click += (_, _) => { notificationHistory.Clear(); CloseNotificationsFlyout(animated: true); _shell.ShellLayout.Status.Text = "Historial de alertas limpiado"; };
            footer.Controls.Add(btnOpen);
            footer.Controls.Add(btnReview);
            footer.Controls.Add(btnClearHistory);
            root.Controls.Add(footer, 0, 3);

            alertsFlyout = panel;
            _shell.ShellLayout.Controls.Add(panel);
            panel.BringToFront();
            AnimateNotificationsFlyout(panel, opening: true);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Panel de notificaciones", showUser: true);
        }
    }

    internal bool IsAlertsFlyoutVisible() => alertsFlyout != null && !alertsFlyout.IsDisposed && alertsFlyout.Visible;

    internal void CloseNotificationsFlyout(bool animated)
    {
        if (alertsFlyout == null || alertsFlyout.IsDisposed) return;
        if (animated) AnimateNotificationsFlyout(alertsFlyout, opening: false);
        else
        {
            alertsFlyout.Dispose();
            alertsFlyout = null;
        }
    }

    internal void InvalidateAlertCountCache()
    {
        cachedAlertCount = -1;
        cachedAlertStateVersion = -1;
        cachedAlertUtc = DateTime.MinValue;
    }

    internal List<string> EvaluateProactiveAlerts()
    {
        EnsureDefaultProactiveAlertRules();
        var alerts = new List<string>();
        var cost = _shell.ShellOps.GetFullCostBreakdown();
        var variance = _shell.ShellOps.AnalyzeVariance();
        int partidasSinApu = Session.Itemizado.Count(i => !i.EsTitulo && !Session.Apus.Any(a => string.Equals(a.ItemId, i.Id, StringComparison.OrdinalIgnoreCase)));
        foreach (var rule in Session.ProactiveAlertRules.Where(x => x.Activa))
        {
            bool hit = rule.Tipo switch
            {
                "CostoTotalUf" => rule.Umbral > 0m && cost.TotalVentaUf >= rule.Umbral,
                "VariacionPct" => Math.Abs(variance.DeltaActualVsBasePct) >= rule.Umbral,
                "PartidasSinApu" => partidasSinApu > rule.Umbral,
                "MaterialesSinPrecio" => Session.Materiales.Count(x => x.MatUf <= 0m && x.MoUf <= 0m) > rule.Umbral,
                "PrecioVencido" => Session.Materiales.Count(x => x.PrecioAntiguedadDias >= (rule.Umbral <= 0m ? 180m : rule.Umbral)) > 0,
                _ => false
            };
            if (hit) alerts.Add($"{rule.Severidad}: {rule.Nombre} — {rule.Mensaje}");
        }
        return alerts;
    }

    internal void ShowProactiveAlertsConfig()
    {
        EnsureDefaultProactiveAlertRules();
        var card = _shell.ShellPresentation.CleanCard("ALERTAS PROACTIVAS CONFIGURABLES", "Define umbrales propios para costo, variación y partidas pendientes de APU");
        _shell.ShellLayout.Workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        card.Controls.Add(root);
        root.BringToFront();
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Ejemplos: costo > X UF, varianza > X%, más de N partidas sin APU.", Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted, BackColor = Color.White }, 0, 0);
        var grid = _shell.ShellPresentation.MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.Columns.Add("Id", "ID");
        grid.Columns.Add("Activa", "ACTIVA");
        grid.Columns.Add("Nombre", "NOMBRE");
        grid.Columns.Add("Tipo", "TIPO");
        grid.Columns.Add("Umbral", "UMBRAL");
        grid.Columns.Add("Severidad", "SEVERIDAD");
        grid.Columns.Add("Mensaje", "MENSAJE");
        grid.Columns["Id"].Visible = false;
        foreach (var rule in Session.ProactiveAlertRules)
            grid.Rows.Add(rule.Id, rule.Activa ? "Sí" : "No", rule.Nombre, rule.Tipo, rule.Umbral.ToString("N2"), rule.Severidad, rule.Mensaje);
        root.Controls.Add(grid, 0, 1);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White };
        var save = _shell.ShellPresentation.ActionButton("Guardar reglas", AppTheme.Navy, Color.White, 140);
        var eval = _shell.ShellPresentation.ActionButton("Evaluar ahora", Color.White, AppTheme.Navy, 130);
        save.Click += (_, _) =>
        {
            SaveProactiveRulesFromGrid(grid);
            UserPreferencesStore.Save(_shell._prefs);
            _shell.ShellPersistence.MarkProjectDirty("project_info");
            AppToast.ShowSuccess("Reglas de alerta guardadas.");
        };
        eval.Click += (_, _) => ShowProactiveAlertResults();
        footer.Controls.Add(save);
        footer.Controls.Add(eval);
        root.Controls.Add(footer, 0, 2);
    }

    private List<GlobalSearchItem> BuildGlobalSearchItems()
    {
        var items = new List<GlobalSearchItem>();

        foreach (var item in Session.Itemizado)
        {
            if (string.IsNullOrWhiteSpace(item.Descripcion) && string.IsNullOrWhiteSpace(item.Item)) continue;
            items.Add(new GlobalSearchItem
            {
                Module = "Itemizado",
                Page = "Itemizado",
                TargetId = item.Id,
                Title = $"{item.Item} · {item.Descripcion}".Trim(' ', '·'),
                Subtitle = $"Unidad {item.Unidad} · cantidad {item.Cantidad:N2}"
            });
        }

        foreach (var material in Session.Materiales)
        {
            items.Add(new GlobalSearchItem
            {
                Module = "Materiales",
                Page = "Buscador",
                TargetId = material.Codigo,
                Title = $"{material.Codigo} · {material.Descripcion}".Trim(' ', '·'),
                Subtitle = $"{material.Unidad} · {material.Categoria} / {material.Subcategoria} · {material.EstadoPrecio}"
            });
        }

        foreach (var apu in Session.Apus)
        {
            items.Add(new GlobalSearchItem
            {
                Module = "APU",
                Page = "HojaCosto",
                TargetId = apu.Id,
                Title = apu.Descripcion,
                Subtitle = $"Unidad {apu.Unidad} · Precio {apu.PrecioUnitUf:N4} UF · Estado {apu.Estado}"
            });
        }

        items.AddRange(new[]
        {
            new GlobalSearchItem { Module = "Navegación", Page = "Proyecto", Title = "Datos del proyecto", Subtitle = "cliente, ubicación, moneda, UF, estado", Shortcut = "Alt+P" },
            new GlobalSearchItem { Module = "Navegación", Page = "Itemizado", Title = "Itemizado del proyecto", Subtitle = "partidas, títulos, WBS y orden del presupuesto", Shortcut = "Alt+2" },
            new GlobalSearchItem { Module = "Navegación", Page = "Cubicacion", Title = "Cubicación de partidas", Subtitle = "detalle de materiales, cantidades y zonas", Shortcut = "Alt+3" },
            new GlobalSearchItem { Module = "Navegación", Page = "HojaCosto", Title = "APU", Subtitle = "análisis de precios unitarios y recursos", Shortcut = "Alt+4" },
            new GlobalSearchItem { Module = "Navegación", Page = "RevisionFinal", Title = "Revisión final", Subtitle = "validaciones, alertas y habilitación de exportación", Shortcut = "Alt+5" },
            new GlobalSearchItem { Module = "Navegación", Page = "Exportar", Title = "Exportar Excel / PDF / Word", Subtitle = "reportes finales, memoria y carta editable", Shortcut = "Alt+6" },
            new GlobalSearchItem { Module = "Navegación", Page = "Dashboard", Title = "Resumen", Subtitle = "KPIs, totales, margen y resumen del presupuesto", Shortcut = "Alt+9" },
            new GlobalSearchItem { Module = "Navegación", Page = "Buscador", Title = "Materiales", Subtitle = "catálogo, búsqueda rápida y precios", Shortcut = "Alt+7" },
            new GlobalSearchItem { Module = "Navegación", Page = "ListaCompra", Title = "Lista de compra", Subtitle = "consolidado de materiales por código y tolerancia", Shortcut = "Materiales › Compra" },
            new GlobalSearchItem { Module = "Navegación", Page = "AuditoriaPrecios", Title = "Auditoría de precios", Subtitle = "trazabilidad, precios vencidos y materiales sin precio", Shortcut = "Materiales › Auditoría" },
            new GlobalSearchItem { Module = "Navegación", Page = "Plantillas", Title = "Plantillas", Subtitle = "plantillas de cubicación reutilizables", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Proyecto", Title = "Datos del proyecto", Subtitle = "UF, GG%, utilidad, cliente y parámetros financieros", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "RevisionFinal", Title = "Revisión final", Subtitle = "validaciones, alertas y habilitación de exportación", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Preferencias", Title = "Preferencias", Subtitle = "tema claro/oscuro, zoom, página inicial", Shortcut = "Ctrl+," },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_new_electrical_partida", Title = "Nueva partida eléctrica", Subtitle = "crea una partida nueva desde cualquier pantalla", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_import_itemizado", Title = "Importar itemizado Excel", Subtitle = "abre el importador de itemizado con preview", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Exportar", TargetId = "__action_export_pdf", Title = "Exportar PDF versión activa", Subtitle = "abre el exportador de PDF/oferta", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Exportar", TargetId = "__action_export_excel", Title = "Exportar Excel final", Subtitle = "envía la exportación a revisión final", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Proyecto", TargetId = "__action_save", Title = "Guardar proyecto", Subtitle = "guarda el proyecto activo inmediatamente", Shortcut = "Ctrl+S" },
            new GlobalSearchItem { Module = "Acciones", Page = "Proyecto", TargetId = "__action_save_as", Title = "Guardar proyecto como", Subtitle = "permite elegir un nuevo archivo de proyecto", Shortcut = "Ctrl+Shift+S" },
            new GlobalSearchItem { Module = "Acciones", Page = "Proyecto", TargetId = "__action_status_approved", Title = "Cambiar estado a Aprobado", Subtitle = "registra transición de workflow del presupuesto", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "RevisionFinal", TargetId = "__action_notifications", Title = "Abrir centro de notificaciones", Subtitle = "historial de alertas, autosaves y eventos del workflow", Shortcut = "Alertas" },
            new GlobalSearchItem { Module = "Acciones", Page = "OfertaFirmaDigital", TargetId = "__action_sign_offer", Title = "Firmar oferta actual", Subtitle = "registra hash SHA-256 de la oferta vigente", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_split_itemizado", Title = "Abrir split-view Itemizado | Cubicación", Subtitle = "partidas a la izquierda y cubicación seleccionada a la derecha", Shortcut = "Vista" },
            new GlobalSearchItem { Module = "Acciones", Page = "Exportar", TargetId = "__action_export_bc3", Title = "Exportar BC3 (FIEBDC-3)", Subtitle = "intercambio con Presto, Arquímedes y bancos de precios", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_import_bc3", Title = "Importar BC3 (FIEBDC-3)", Subtitle = "trae itemizado, recursos y descomposición desde un .bc3", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Reportes", Page = "Exportar", TargetId = "__memoria_cubicacion_pdf", Title = "Memoria de cubicación PDF", Subtitle = "reporte imprimible por partida y área", Shortcut = "Ctrl+Alt+M" },
            new GlobalSearchItem { Module = "Reportes", Page = "Exportar", TargetId = "__memoria_cubicacion_excel", Title = "Memoria de cubicación Excel", Subtitle = "detalle editable con expresiones de cantidad", Shortcut = "Ctrl+Alt+Shift+M" },
            new GlobalSearchItem { Module = "Cubicación", Page = "Cubicacion", TargetId = "__clone_cubicacion", Title = "Copiar cubicación entre partidas", Subtitle = "clonar la cubicación completa de una partida a otra similar", Shortcut = "Ctrl+Shift+D" }
        });

        if (!(_shell._prefs?.ExperimentalFeaturesEnabled ?? false))
        {
            var experimentalPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Dashboard",
                "ListaCompra",
                "Monedas"
            };

            items.RemoveAll(x => experimentalPages.Contains(x.Page ?? string.Empty));
        }

        return items;
    }

    private void ActivateGlobalSearchItem(GlobalSearchItem item)
    {
        if (item == null) return;
        RecordCommandPaletteUse(item);
        if (HandleCommandPaletteAction(item))
            return;
        _shell.ShellNavigation.Navigate(item.Page);

        _shell.ShellPresentation.SafeBeginInvoke(() =>
        {
            try
            {
                if (item.Page == "Itemizado")
                {
                    Session.PendingItemizadoSelectionId = item.TargetId;
                }
                else if (item.Page == "Buscador")
                    Session.PendingMaterialSelectionCode = item.TargetId;
                else if (item.Page == "Cubicacion" && string.Equals(item.TargetId, "__clone_cubicacion", StringComparison.OrdinalIgnoreCase))
                {
                    _shell.ShellNavigation.CubicacionPage.ShowCloneCubicacionDialog();
                }
                else if (item.Page == "Exportar" && string.Equals(item.TargetId, "__memoria_cubicacion_pdf", StringComparison.OrdinalIgnoreCase))
                {
                    _shell.ShellOps.ExportCubicacionReportPdfWithDialog();
                }
                else if (item.Page == "Exportar" && string.Equals(item.TargetId, "__memoria_cubicacion_excel", StringComparison.OrdinalIgnoreCase))
                {
                    _shell.ShellOps.ExportCubicacionReportExcelWithDialog();
                }
                else if (item.Page == "Cubicacion" && !string.IsNullOrWhiteSpace(item.TargetId))
                {
                    _shell.ShellState.CurrentItemId = item.TargetId;
                    _shell.ShellNavigation.RebuildCurrentPageAfterHistory();
                }

                _shell.ShellLayout.Status.Text = $"Búsqueda global · {item.Module}: {item.Title}";
            }
            catch (Exception ex)
            {
                _shell.ShellPresentation.ReportHandledException(ex, "Navegar desde búsqueda global", showUser: false);
            }
        });
    }

    private bool HandleCommandPaletteAction(GlobalSearchItem item)
    {
        string target = item.TargetId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(target) || !target.StartsWith("__action_", StringComparison.OrdinalIgnoreCase))
            return false;

        switch (target)
        {
            case "__action_new_electrical_partida":
                AddElectricalPartidaFromCommandPalette();
                return true;

            case "__action_import_itemizado":
                _shell.ShellNavigation.Navigate(NavigationPage.Itemizado);
                _shell.ShellPresentation.SafeBeginInvoke(_shell.ShellOps.ImportItemizadoFromExcel);
                return true;

            case "__action_export_pdf":
                _shell.ShellNavigation.Navigate(NavigationPage.Exportar);
                _shell.ShellPresentation.SafeBeginInvoke(() => _shell.ShellOps.RequestExportThroughFinalReview("PDF"));
                return true;

            case "__action_export_excel":
                _shell.ShellNavigation.Navigate(NavigationPage.Exportar);
                _shell.ShellPresentation.SafeBeginInvoke(() => _shell.ShellOps.RequestExportThroughFinalReview("Excel"));
                return true;

            case "__action_save":
                _shell.ShellOps.SaveProjectWithDialog(false);
                return true;

            case "__action_save_as":
                _shell.ShellOps.SaveProjectWithDialog(true);
                return true;

            case "__action_status_approved":
                ChangeBudgetStatusFromCommandPalette("Aprobado");
                return true;

            case "__action_notifications":
                ShowNotificationsFlyout();
                return true;

            case "__action_export_bc3":
                _shell.ShellPresentation.SafeBeginInvoke(_shell.ShellOps.ExportProjectToBc3WithDialog);
                return true;

            case "__action_import_bc3":
                _shell.ShellPresentation.SafeBeginInvoke(_shell.ShellOps.ImportProjectFromBc3WithDialog);
                return true;

            case "__action_split_itemizado":
                _shell.ShellNavigation.Navigate(NavigationPage.Itemizado);
                return true;

            default:
                return false;
        }
    }

    private void RecordCommandPaletteUse(GlobalSearchItem item)
    {
        try
        {
            string key = CommandPaletteKey(item);
            if (string.IsNullOrWhiteSpace(key)) return;

            _shell._prefs.CommandHistory ??= new();
            _shell._prefs.CommandHistory.RemoveAll(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            _shell._prefs.CommandHistory.Insert(0, key);
            while (_shell._prefs.CommandHistory.Count > 18)
                _shell._prefs.CommandHistory.RemoveAt(_shell._prefs.CommandHistory.Count - 1);

            UserPreferencesStore.Save(_shell._prefs);
        }
        catch
        {
        }
    }

    private static string CommandPaletteKey(GlobalSearchItem item)
    {
        if (item == null) return string.Empty;
        return string.IsNullOrWhiteSpace(item.TargetId)
            ? $"{item.Page}|{item.Title}"
            : $"{item.Page}|{item.TargetId}|{item.Title}";
    }

    private List<BudgetAlertItem> BuildActiveAlerts()
    {
        var alerts = new List<BudgetAlertItem>();
        var cubByItem = Session.Cubicacion.Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
        var apuByItem = Session.Apus.Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalPartidaUf), StringComparer.OrdinalIgnoreCase);

        foreach (var partida in Session.Itemizado.Where(x => !x.EsTitulo))
        {
            cubByItem.TryGetValue(partida.Id, out decimal cub);
            apuByItem.TryGetValue(partida.Id, out decimal apu);
            if (cub <= 0m && apu <= 0m)
            {
                alerts.Add(new BudgetAlertItem
                {
                    Severity = "Alta",
                    Page = "Cubicacion",
                    TargetId = partida.Id,
                    Title = "Partida sin precio",
                    Detail = $"{partida.Item} · {partida.Descripcion} no tiene cubicación ni APU valorizado."
                });
            }
        }

        foreach (var material in Session.Materiales.Where(x => string.IsNullOrWhiteSpace(x.Unidad)))
        {
            alerts.Add(new BudgetAlertItem
            {
                Severity = "Media",
                Page = "Buscador",
                TargetId = material.Codigo,
                Title = "Material sin unidad",
                Detail = $"{material.Codigo} · {material.Descripcion} no tiene unidad definida."
            });
        }

        foreach (var material in Session.Materiales.Where(x => string.Equals(x.EstadoPrecio, "AlzaPrecio", StringComparison.OrdinalIgnoreCase)))
        {
            alerts.Add(new BudgetAlertItem
            {
                Severity = "Media",
                Page = "Buscador",
                TargetId = material.Codigo,
                Title = "Alza de precio detectada",
                Detail = $"{material.Codigo} · {material.Descripcion} fue marcado con alza de precio en la última importación."
            });
        }

        foreach (var apu in Session.Apus.Where(x => !string.Equals(x.Estado, "OK", StringComparison.OrdinalIgnoreCase) || x.PrecioUnitUf <= 0m || x.Recursos.Count == 0))
        {
            alerts.Add(new BudgetAlertItem
            {
                Severity = apu.PrecioUnitUf <= 0m ? "Alta" : "Media",
                Page = "HojaCosto",
                TargetId = apu.Id,
                Title = "APU incompleto",
                Detail = $"{apu.Descripcion}: estado {apu.Estado}, recursos {apu.Recursos.Count}, precio {apu.PrecioUnitUf:N4} UF."
            });
        }

        int criticalPriceDays = Session.ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : Session.ProjectInfo.PriceExpiryCriticalDays;
        foreach (var material in Session.Materiales.Where(x => x.PrecioAntiguedadDias >= criticalPriceDays).Take(25))
        {
            alerts.Add(new BudgetAlertItem
            {
                Severity = "Media",
                Page = "Buscador",
                TargetId = material.Codigo,
                Title = "Precio vencido",
                Detail = $"{material.Codigo} · {material.Descripcion} tiene {material.PrecioAntiguedadDias:N0} días desde la última actualización."
            });
        }

        return alerts;
    }

    private int GetCachedActiveAlertCount()
    {
        int version = Session.StateVersion;
        if (cachedAlertCount >= 0
            && cachedAlertStateVersion == version
            && (DateTime.UtcNow - cachedAlertUtc).TotalSeconds < 15)
        {
            return cachedAlertCount;
        }

        cachedAlertCount = CalculateActiveAlertCountFast();
        cachedAlertStateVersion = version;
        cachedAlertUtc = DateTime.UtcNow;
        return cachedAlertCount;
    }

    private int CalculateActiveAlertCountFast()
    {
        try
        {
            var pricedItems = Session.Cubicacion
                .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && x.UfTotal > 0m)
                .Select(x => x.ItemId)
                .Concat(Session.Apus.Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && x.TotalPartidaUf > 0m).Select(x => x.ItemId))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            int count = 0;
            count += Session.Itemizado.Count(x => !x.EsTitulo && !pricedItems.Contains(x.Id));
            count += Session.Materiales.Count(x => string.IsNullOrWhiteSpace(x.Unidad));
            int criticalPriceDays = Session.ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : Session.ProjectInfo.PriceExpiryCriticalDays;
            count += Session.Apus.Count(x => !string.Equals(x.Estado, "OK", StringComparison.OrdinalIgnoreCase) || x.PrecioUnitUf <= 0m || x.Recursos.Count == 0);
            count += Session.Materiales.Count(x => x.PrecioAntiguedadDias >= criticalPriceDays);
            return count;
        }
        catch
        {
            return BuildActiveAlerts().Count;
        }
    }

    private void UpdateNavTabSyncBadges()
    {
        var appNavigationBar = _shell.ShellLayout.AppNavigationBar;
        if (appNavigationBar == null) return;

        bool cubicacionPendiente = false;
        try
        {
            var itemIds = new HashSet<string>(
                Session.Itemizado.Where(i => !string.IsNullOrEmpty(i.Id)).Select(i => i.Id!),
                StringComparer.OrdinalIgnoreCase);
            var cubIds = new HashSet<string>(
                Session.Cubicacion.Where(c => !string.IsNullOrEmpty(c.ItemId) &&
                                       c.QtyExpressions != null &&
                                       c.QtyExpressions.Any(q => !string.IsNullOrWhiteSpace(q)))
                          .Select(c => c.ItemId!),
                StringComparer.OrdinalIgnoreCase);
            cubicacionPendiente = itemIds.Count > 0 && itemIds.Any(id => !cubIds.Contains(id));
        }
        catch { }

        bool preciosVencidos = false;
        try
        {
            int critDays = Session.ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : Session.ProjectInfo.PriceExpiryCriticalDays;
            preciosVencidos = Session.Materiales.Any(m => m.PrecioAntiguedadDias >= critDays);
        }
        catch { }

        appNavigationBar.SetTabBadge("Cubicacion", cubicacionPendiente, AppTheme.Orange);
        appNavigationBar.SetTabBadge("CubicacionSC", false, AppTheme.Orange);
        appNavigationBar.SetTabBadge("Exportar", preciosVencidos, AppTheme.Red);
    }

    private void DrawNotificationItem(ListBox list, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        object raw = list.Items[e.Index];
        string severity;
        string title;
        string detail;
        DateTime timestamp;

        if (raw is BudgetAlertItem alert)
        {
            severity = alert.Severity;
            title = alert.Title;
            detail = alert.Detail;
            timestamp = alert.Timestamp;
        }
        else if (raw is NotificationHistoryItem h)
        {
            severity = h.Severity;
            title = h.Title;
            detail = h.Detail;
            timestamp = h.Timestamp;
        }
        else return;

        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color back = selected ? AppTheme.LightBlue : list.BackColor;
        using var brush = new SolidBrush(back);
        e.Graphics.FillRectangle(brush, e.Bounds);

        Color severityColor = severity.Equals("Alta", StringComparison.OrdinalIgnoreCase) ? AppTheme.Red : AppTheme.Orange;
        var dot = new Rectangle(e.Bounds.Left + 12, e.Bounds.Top + 15, 10, 10);
        using (var dotBrush = new SolidBrush(severityColor)) e.Graphics.FillEllipse(dotBrush, dot);

        var titleRect = new Rectangle(e.Bounds.Left + 32, e.Bounds.Top + 8, e.Bounds.Width - 46, 22);
        var detailRect = new Rectangle(e.Bounds.Left + 32, e.Bounds.Top + 31, e.Bounds.Width - 46, 22);
        var timeRect = new Rectangle(e.Bounds.Left + 32, e.Bounds.Top + 53, e.Bounds.Width - 46, 18);
        TextRenderer.DrawText(e.Graphics, $"{severity} · {title}", AppTheme.Fonts.Body(FontStyle.Bold), titleRect, severityColor, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, detail, AppTheme.Fonts.Table(), detailRect, AppTheme.TextDark, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, timestamp.ToString("dd/MM HH:mm"), AppTheme.Fonts.Micro(FontStyle.Bold), timeRect, AppTheme.Muted, TextFormatFlags.EndEllipsis);
    }

    private void AnimateNotificationsFlyout(Control panel, bool opening)
    {
        alertsFlyoutTimer?.Stop();
        alertsFlyoutTimer?.Dispose();

        int targetLeft = opening ? _shell.ShellLayout.ClientSize.Width - panel.Width : _shell.ShellLayout.ClientSize.Width + 4;
        alertsFlyoutTimer = new System.Windows.Forms.Timer { Interval = 12 };
        alertsFlyoutTimer.Tick += (_, _) =>
        {
            if (panel.IsDisposed)
            {
                alertsFlyoutTimer?.Stop();
                return;
            }

            int diff = targetLeft - panel.Left;
            if (Math.Abs(diff) <= 8)
            {
                panel.Left = targetLeft;
                alertsFlyoutTimer?.Stop();
                if (!opening)
                {
                    panel.Dispose();
                    if (ReferenceEquals(alertsFlyout, panel)) alertsFlyout = null;
                }
                return;
            }

            panel.Left += Math.Sign(diff) * Math.Max(8, Math.Abs(diff) / 4);
        };
        alertsFlyoutTimer.Start();
    }

    private void TrackNotificationHistory(IEnumerable<BudgetAlertItem> alerts)
    {
        foreach (var alert in alerts)
        {
            string key = $"{alert.Severity}|{alert.Title}|{alert.Detail}";
            notificationHistory.RemoveAll(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
            notificationHistory.Insert(0, new NotificationHistoryItem
            {
                Key = key,
                Severity = alert.Severity,
                Title = alert.Title,
                Detail = alert.Detail,
                Timestamp = DateTime.Now
            });
        }

        while (notificationHistory.Count > 80)
            notificationHistory.RemoveAt(notificationHistory.Count - 1);
    }

    private void OpenAlertTarget(BudgetAlertItem alert)
    {
        _shell.ShellNavigation.Navigate(alert.Page);
        _shell.ShellPresentation.SafeBeginInvoke(() =>
        {
            if (alert.Page == "Cubicacion" && !string.IsNullOrWhiteSpace(alert.TargetId))
            {
                _shell.ShellState.CurrentItemId = alert.TargetId;
                _shell.ShellNavigation.RebuildCurrentPageAfterHistory();
            }
            else if (alert.Page == "Buscador")
            {
                Session.PendingMaterialSelectionCode = alert.TargetId;
            }
            else if (alert.Page == "HojaCosto")
            {
                _shell.ShellLayout.Status.Text = $"APU seleccionado para revisión · {alert.Detail}";
            }

            _shell.ShellLayout.Status.Text = $"Alerta abierta · {alert.Title}";
        });
    }

    private void EnsureDefaultProactiveAlertRules()
    {
        if (Session.ProactiveAlertRules.Count > 0) return;
        Session.ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Costo total supera umbral", Tipo = "CostoTotalUf", Umbral = _shell._prefs.BudgetTotalAlertUf, Severidad = "Crítica", Mensaje = "El presupuesto supera el monto máximo definido." });
        Session.ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Desviación sobre base", Tipo = "VariacionPct", Umbral = _shell._prefs.BudgetVarianceAlertThresholdPct <= 0m ? 8m : _shell._prefs.BudgetVarianceAlertThresholdPct, Severidad = "Advertencia", Mensaje = "La desviación contra el presupuesto base supera el umbral." });
        Session.ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Partidas sin APU", Tipo = "PartidasSinApu", Umbral = _shell._prefs.PartidasSinApuAlertThreshold <= 0 ? 3 : _shell._prefs.PartidasSinApuAlertThreshold, Severidad = "Advertencia", Mensaje = "Hay demasiadas partidas sin análisis de precio unitario." });
        Session.ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Precios vencidos", Tipo = "PrecioVencido", Umbral = Session.ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : Session.ProjectInfo.PriceExpiryCriticalDays, Severidad = "Advertencia", Mensaje = "Hay materiales con precio vencido que deben actualizarse antes de ofertar." });
    }

    private void SaveProactiveRulesFromGrid(DataGridView grid)
    {
        Session.ProactiveAlertRules.Clear();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            string name = Convert.ToString(row.Cells["Nombre"].Value) ?? "";
            if (string.IsNullOrWhiteSpace(name)) continue;
            Session.ProactiveAlertRules.Add(new ProactiveAlertRuleRow
            {
                Id = Convert.ToString(row.Cells["Id"].Value) ?? Guid.NewGuid().ToString("N"),
                Activa = !string.Equals(Convert.ToString(row.Cells["Activa"].Value), "No", StringComparison.OrdinalIgnoreCase),
                Nombre = name.Trim(),
                Tipo = Convert.ToString(row.Cells["Tipo"].Value) ?? "CostoTotalUf",
                Umbral = _shell.ShellOps.ParseDecimal(Convert.ToString(row.Cells["Umbral"].Value) ?? "0"),
                Severidad = Convert.ToString(row.Cells["Severidad"].Value) ?? "Advertencia",
                Mensaje = Convert.ToString(row.Cells["Mensaje"].Value) ?? ""
            });
        }
        var costRule = Session.ProactiveAlertRules.FirstOrDefault(x => x.Tipo == "CostoTotalUf");
        var varRule = Session.ProactiveAlertRules.FirstOrDefault(x => x.Tipo == "VariacionPct");
        var apuRule = Session.ProactiveAlertRules.FirstOrDefault(x => x.Tipo == "PartidasSinApu");
        if (costRule != null) _shell._prefs.BudgetTotalAlertUf = costRule.Umbral;
        if (varRule != null) _shell._prefs.BudgetVarianceAlertThresholdPct = varRule.Umbral;
        if (apuRule != null) _shell._prefs.PartidasSinApuAlertThreshold = (int)Math.Round(apuRule.Umbral);
    }

    private void ShowProactiveAlertResults()
    {
        var alerts = EvaluateProactiveAlerts();
        if (alerts.Count == 0)
            AppToast.ShowSuccess("Sin alertas activas.");
        else
            AppToast.ShowWarning($"{alerts.Count} alerta(s) activa(s): {alerts[0]}{(alerts.Count > 1 ? $" (+{alerts.Count - 1} más)" : "")}.");
    }

    private void AddElectricalPartidaFromCommandPalette()
    {
        _shell.ShellOps.PushUndoPoint("Nueva partida eléctrica desde Command Palette");
        _shell.ShellState.Services.Itemizado.AddBelow(Session.Itemizado, -1, "Nueva partida eléctrica", "GL");
        _shell.ShellPersistence.MarkProjectDirty("itemizado");
        _shell.ShellNavigation.Navigate(NavigationPage.Itemizado);
    }

    private void ChangeBudgetStatusFromCommandPalette(string statusName)
    {
        _shell.ShellOps.SetBudgetWorkflowStatus(statusName, markDirty: true, addHistory: true, note: "Command Palette");
        _shell.ShellLayout.Status.Text = "Estado cambiado desde Command Palette: " + statusName;
    }
}
