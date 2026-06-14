using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private sealed class BudgetAlertItem
    {
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Severity { get; set; } = "Media";
        public string Page { get; set; } = "RevisionFinal";
        public string TargetId { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }

    private void ShowGlobalCommandPalette()
    {
        try
        {
            var items = BuildGlobalSearchItems();
            using var palette = new GlobalCommandPalette(items, ActivateGlobalSearchItem, _prefs.CommandHistory);
            palette.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Búsqueda global Ctrl+K", showUser: true);
        }
    }

    private List<GlobalSearchItem> BuildGlobalSearchItems()
    {
        var items = new List<GlobalSearchItem>();

        foreach (var item in Itemizado)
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

        foreach (var material in Materiales)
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

        foreach (var apu in Apus)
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
            // Navegación completa: la paleta cubre todas las superficies principales de la app.
            new GlobalSearchItem { Module = "Navegación", Page = "Proyecto", Title = "Datos del proyecto", Subtitle = "cliente, ubicación, moneda, UF, estado", Shortcut = "Alt+P" },
            new GlobalSearchItem { Module = "Navegación", Page = "Itemizado", Title = "Itemizado del proyecto", Subtitle = "partidas, títulos, WBS y orden del presupuesto", Shortcut = "Alt+2" },
            new GlobalSearchItem { Module = "Navegación", Page = "Cubicacion", Title = "Cubicación de partidas", Subtitle = "detalle de materiales, cantidades y zonas", Shortcut = "Alt+3" },
            new GlobalSearchItem { Module = "Navegación", Page = "HojaCosto", Title = "APU", Subtitle = "análisis de precios unitarios y recursos", Shortcut = "Alt+4" },
            new GlobalSearchItem { Module = "Navegación", Page = "RevisionFinal", Title = "Revisión final", Subtitle = "validaciones, alertas y habilitación de exportación", Shortcut = "Alt+5" },
            new GlobalSearchItem { Module = "Navegación", Page = "Exportar", Title = "Exportar Excel / PDF / Word", Subtitle = "reportes finales, memoria y carta editable", Shortcut = "Alt+6" },
            new GlobalSearchItem { Module = "Navegación", Page = "Dashboard", Title = "Dashboard ejecutivo", Subtitle = "KPIs, totales, margen y resumen", Shortcut = "Alt+9" },
            new GlobalSearchItem { Module = "Navegación", Page = "Buscador", Title = "Materiales", Subtitle = "catálogo, búsqueda rápida y precios", Shortcut = "Alt+7" },
            new GlobalSearchItem { Module = "Navegación", Page = "ListaCompra", Title = "Lista de compra", Subtitle = "consolidado de materiales por código y tolerancia", Shortcut = "Materiales › Compra" },
            new GlobalSearchItem { Module = "Navegación", Page = "AuditoriaPrecios", Title = "Auditoría de precios", Subtitle = "trazabilidad, precios vencidos y materiales sin precio", Shortcut = "Materiales › Auditoría" },
            new GlobalSearchItem { Module = "Navegación", Page = "Plantillas", Title = "Plantillas", Subtitle = "plantillas de cubicación reutilizables", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Calculadora", Title = "Cálculos desde Excel", Subtitle = "pegar fórmulas y validar cantidades", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Versiones", Title = "Versiones del presupuesto", Subtitle = "historial y snapshots internos", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Comparador", Title = "Comparador clásico", Subtitle = "comparar presupuestos y totales", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "OrdenesCambio", Title = "Órdenes de cambio", Subtitle = "gestión de cambios y adicionales", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "AnalisisPro", Title = "Análisis técnico", Subtitle = "insights técnicos y distribución de costos", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "AnalisisLive", Title = "Gráficos avanzados", Subtitle = "visualización liviana sin dependencias pesadas", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Sensibilidad", Title = "Análisis de sensibilidad", Subtitle = "impacto de precios, UF y rendimientos", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Clientes", Title = "CRM clientes", Subtitle = "datos comerciales y trazabilidad por cliente", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Monedas", Title = "Monedas y UF", Subtitle = "UF/CLP/USD y parámetros financieros", Shortcut = "Módulo" },
            new GlobalSearchItem { Module = "Navegación", Page = "Preferencias", Title = "Preferencias", Subtitle = "tema claro/oscuro, zoom, página inicial", Shortcut = "Ctrl+," },
            new GlobalSearchItem { Module = "Navegación", Page = "Varianza", Title = "Panel de varianza en tiempo real", Subtitle = "base vs actual por partida con semáforo", Shortcut = "v3.131" },
            new GlobalSearchItem { Module = "Navegación", Page = "KanbanWorkflow", Title = "Kanban del workflow", Subtitle = "Borrador / En revisión / Aprobado con drag-and-drop", Shortcut = "v3.131" },
            new GlobalSearchItem { Module = "Navegación", Page = "TimelinePartidas", Title = "Timeline de cambios por partida", Subtitle = "historial de cantidades, precios y delta de costo", Shortcut = "v3.131" },
            new GlobalSearchItem { Module = "Navegación", Page = "AlertasProactivas", Title = "Alertas proactivas configurables", Subtitle = "umbrales propios de costo, varianza y APU", Shortcut = "v3.131" },
            new GlobalSearchItem { Module = "Navegación", Page = "ImportacionInteligente", Title = "Importación Excel inteligente", Subtitle = "preview, mapeo automático, duplicados y merge", Shortcut = "v3.131" },
            new GlobalSearchItem { Module = "Navegación", Page = "ReporteEjecutivo", Title = "Reporte ejecutivo automático", Subtitle = "PDF de una página con KPIs y firma/hash", Shortcut = "Q1 2027" },
            new GlobalSearchItem { Module = "Navegación", Page = "ComparadorVisual", Title = "Comparador de versiones visual", Subtitle = "diff lado a lado: agregado, eliminado, modificado", Shortcut = "Q1 2027" },
            new GlobalSearchItem { Module = "Navegación", Page = "AdjuntosCubicacion", Title = "Fotos y adjuntos por fila", Subtitle = "respaldos por fila de cubicación: fotos, PDF, planos y documentos", Shortcut = "Pro" },
            new GlobalSearchItem { Module = "Navegación", Page = "ManoObraJornada", Title = "Mano de obra por jornada", Subtitle = "HH/APU convertidas a jornadas y cuadrillas", Shortcut = "Pro" },
            new GlobalSearchItem { Module = "Navegación", Page = "CurvaSAvance", Title = "Curva S de avance", Subtitle = "avance físico/financiero acumulado por área", Shortcut = "Pro" },
            new GlobalSearchItem { Module = "Navegación", Page = "PreciosVencidos", Title = "Alerta de vencimiento de precio", Subtitle = "semáforo de precios antiguos por material", Shortcut = "Pro" },
            new GlobalSearchItem { Module = "Navegación", Page = "OfertaFirmaDigital", Title = "PDF de oferta con firma digital", Subtitle = "hash SHA-256 y trazabilidad de firma de oferta", Shortcut = "Pro" },

            // Acciones ejecutables desde cualquier pantalla.
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_new_electrical_partida", Title = "Nueva partida eléctrica", Subtitle = "crea una partida nueva desde cualquier pantalla", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_import_itemizado", Title = "Importar itemizado Excel", Subtitle = "abre el importador de itemizado con preview", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Exportar", TargetId = "__action_export_pdf", Title = "Exportar PDF versión activa", Subtitle = "abre el exportador de PDF/oferta", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Exportar", TargetId = "__action_export_excel", Title = "Exportar Excel final", Subtitle = "envía la exportación a revisión final", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Proyecto", TargetId = "__action_save", Title = "Guardar proyecto", Subtitle = "guarda el proyecto activo inmediatamente", Shortcut = "Ctrl+S" },
            new GlobalSearchItem { Module = "Acciones", Page = "Proyecto", TargetId = "__action_save_as", Title = "Guardar proyecto como", Subtitle = "permite elegir un nuevo archivo de proyecto", Shortcut = "Ctrl+Shift+S" },
            new GlobalSearchItem { Module = "Acciones", Page = "Proyecto", TargetId = "__action_status_approved", Title = "Cambiar estado a Aprobado", Subtitle = "registra transición de workflow del presupuesto", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "RevisionFinal", TargetId = "__action_notifications", Title = "Abrir centro de notificaciones", Subtitle = "historial de alertas, autosaves y eventos del workflow", Shortcut = "Alertas" },
            new GlobalSearchItem { Module = "Acciones", Page = "OfertaFirmaDigital", TargetId = "__action_sign_offer", Title = "Firmar oferta actual", Subtitle = "registra hash SHA-256 de la oferta vigente", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "PreciosVencidos", TargetId = "__action_price_expiry", Title = "Revisar precios vencidos", Subtitle = "abre el semáforo de antigüedad de precios", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_split_itemizado", Title = "Abrir split-view Itemizado | Cubicación", Subtitle = "partidas a la izquierda y cubicación seleccionada a la derecha", Shortcut = "Vista" },
            new GlobalSearchItem { Module = "Acciones", Page = "Exportar", TargetId = "__action_export_bc3", Title = "Exportar BC3 (FIEBDC-3)", Subtitle = "intercambio con Presto, Arquímedes y bancos de precios", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Itemizado", TargetId = "__action_import_bc3", Title = "Importar BC3 (FIEBDC-3)", Subtitle = "trae itemizado, recursos y descomposición desde un .bc3", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "EstadosPago", TargetId = "__action_estado_pago", Title = "Estados de pago", Subtitle = "certificación de avance físico/financiero con retención", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "Mediciones", TargetId = "__action_mediciones", Title = "Líneas de medición", Subtitle = "cómputo métrico Nº×Long×Anch×Alt al estilo Presto/Arquímedes", Shortcut = "Acción" },
            new GlobalSearchItem { Module = "Acciones", Page = "ReajustePrecios", TargetId = "__action_reajuste", Title = "Reajuste polinómico de precios", Subtitle = "revisión de precios K = fija + Σ(peso·Índice_t/Índice_0)", Shortcut = "Acción" },

            // Reportes específicos.
            new GlobalSearchItem { Module = "Reportes", Page = "Exportar", TargetId = "__memoria_cubicacion_pdf", Title = "Memoria de cubicación PDF", Subtitle = "reporte imprimible por partida y área", Shortcut = "Ctrl+Alt+M" },
            new GlobalSearchItem { Module = "Reportes", Page = "Exportar", TargetId = "__memoria_cubicacion_excel", Title = "Memoria de cubicación Excel", Subtitle = "detalle editable con expresiones de cantidad", Shortcut = "Ctrl+Alt+Shift+M" },
            new GlobalSearchItem { Module = "Cubicación", Page = "Cubicacion", TargetId = "__clone_cubicacion", Title = "Copiar cubicación entre partidas", Subtitle = "clonar la cubicación completa de una partida a otra similar", Shortcut = "Ctrl+Shift+D" }
        });

        return items;
    }

    private void ActivateGlobalSearchItem(GlobalSearchItem item)
    {
        if (item == null) return;
        RecordCommandPaletteUse(item);
        if (HandleCommandPaletteAction(item))
            return;
        Navigate(item.Page);

        SafeBeginInvoke(() =>
        {
            try
            {
                if (item.Page == "Itemizado" && gridItemizado != null && gridItemizado.Columns.Contains("Id"))
                    SelectGridRowByCellValue(gridItemizado, "Id", item.TargetId, "Descripcion");
                else if (item.Page == "Buscador" && gridMateriales != null && gridMateriales.Columns.Contains("Codigo"))
                    SelectGridRowByCellValue(gridMateriales, "Codigo", item.TargetId, "Descripcion");
                else if (item.Page == "Cubicacion" && string.Equals(item.TargetId, "__clone_cubicacion", StringComparison.OrdinalIgnoreCase))
                {
                    ShowCloneCubicacionDialog();
                }
                else if (item.Page == "Exportar" && string.Equals(item.TargetId, "__memoria_cubicacion_pdf", StringComparison.OrdinalIgnoreCase))
                {
                    ExportCubicacionReportPdfWithDialog();
                }
                else if (item.Page == "Exportar" && string.Equals(item.TargetId, "__memoria_cubicacion_excel", StringComparison.OrdinalIgnoreCase))
                {
                    ExportCubicacionReportExcelWithDialog();
                }
                else if (item.Page == "Cubicacion" && !string.IsNullOrWhiteSpace(item.TargetId))
                {
                    currentItemId = item.TargetId;
                    RebuildCurrentPageAfterHistory();
                }

                status.Text = $"Búsqueda global · {item.Module}: {item.Title}";
            }
            catch (Exception ex)
            {
                ReportHandledException(ex, "Navegar desde búsqueda global", showUser: false);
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
                Navigate("Itemizado");
                SafeBeginInvoke(ImportItemizadoFromExcel);
                return true;

            case "__action_export_pdf":
                Navigate("Exportar");
                SafeBeginInvoke(() => RequestExportThroughFinalReview("PDF"));
                return true;

            case "__action_export_excel":
                Navigate("Exportar");
                SafeBeginInvoke(() => RequestExportThroughFinalReview("Excel"));
                return true;

            case "__action_save":
                SaveProjectWithDialog(false);
                return true;

            case "__action_save_as":
                SaveProjectWithDialog(true);
                return true;

            case "__action_status_approved":
                ChangeBudgetStatusFromCommandPalette("Aprobado");
                return true;

            case "__action_notifications":
                ShowNotificationsFlyout();
                return true;

            case "__action_price_expiry":
                Navigate("PreciosVencidos");
                return true;

            case "__action_export_bc3":
                SafeBeginInvoke(ExportProjectToBc3WithDialog);
                return true;

            case "__action_import_bc3":
                SafeBeginInvoke(ImportProjectFromBc3WithDialog);
                return true;

            case "__action_estado_pago":
                SafeBeginInvoke(ShowEstadosPagoPage);
                return true;

            case "__action_mediciones":
                SafeBeginInvoke(ShowMedicionesDialog);
                return true;

            case "__action_reajuste":
                SafeBeginInvoke(ShowReajustePreciosDialog);
                return true;

            case "__action_split_itemizado":
                Navigate("Itemizado");
                SafeBeginInvoke(RefreshItemizadoCubicacionPreviewFromSelection);
                return true;

            default:
                return false;
        }
    }

    private static void SelectGridRowByCellValue(DataGridView grid, string columnName, string value, string preferredCell)
    {
        if (grid == null || string.IsNullOrWhiteSpace(value)) return;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            string current = Convert.ToString(row.Cells[columnName].Value) ?? "";
            if (!string.Equals(current, value, StringComparison.OrdinalIgnoreCase)) continue;
            row.Selected = true;
            grid.CurrentCell = grid.Columns.Contains(preferredCell) ? row.Cells[preferredCell] : row.Cells[columnName];
            try { grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index); } catch { }
            return;
        }
    }

    private List<BudgetAlertItem> BuildActiveAlerts()
    {
        var alerts = new List<BudgetAlertItem>();
        var cubByItem = Cubicacion.Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
        var apuByItem = Apus.Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalPartidaUf), StringComparer.OrdinalIgnoreCase);

        foreach (var partida in Itemizado.Where(x => !x.EsTitulo))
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

        foreach (var material in Materiales.Where(x => string.IsNullOrWhiteSpace(x.Unidad)))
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

        foreach (var material in Materiales.Where(x => string.Equals(x.EstadoPrecio, "AlzaPrecio", StringComparison.OrdinalIgnoreCase)))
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

        foreach (var apu in Apus.Where(x => !string.Equals(x.Estado, "OK", StringComparison.OrdinalIgnoreCase) || x.PrecioUnitUf <= 0m || x.Recursos.Count == 0))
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

        int criticalPriceDays = ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : ProjectInfo.PriceExpiryCriticalDays;
        foreach (var material in Materiales.Where(x => x.PrecioAntiguedadDias >= criticalPriceDays).Take(25))
        {
            alerts.Add(new BudgetAlertItem
            {
                Severity = "Media",
                Page = "PreciosVencidos",
                TargetId = material.Codigo,
                Title = "Precio vencido",
                Detail = $"{material.Codigo} · {material.Descripcion} tiene {material.PrecioAntiguedadDias:N0} días desde la última actualización."
            });
        }

        return alerts;
    }

    private void UpdateAlertIndicators()
    {
        try
        {
            int count = GetCachedActiveAlertCount();
            string text = count > 99 ? "99+" : count.ToString("N0");

            if (lblSidebarAlertBadge != null && !lblSidebarAlertBadge.IsDisposed)
            {
                lblSidebarAlertBadge.Visible = count > 0;
                lblSidebarAlertBadge.Text = text;
                lblSidebarAlertBadge.BackColor = count > 0 ? AppTheme.Red : AppTheme.Green;
            }

            if (btnStatusAlerts != null && !btnStatusAlerts.IsDisposed)
            {
                btnStatusAlerts.Text = count == 0 ? "Alertas 0" : $"Alertas {text}";
                btnStatusAlerts.ForeColor = count == 0 ? AppTheme.Green : AppTheme.Red;
            }

            if (lblTitleBarAlerts != null && !lblTitleBarAlerts.IsDisposed)
            {
                lblTitleBarAlerts.Text = count == 0 ? "Alertas" : $"Alertas {text}";
                lblTitleBarAlerts.ForeColor = count == 0 ? AppTheme.SidebarText : Color.White;
                lblTitleBarAlerts.BackColor = count == 0 ? AppTheme.SidebarDark : AppTheme.SidebarHover;
            }
        }
        catch
        {
        }
    }

    private void ShowAlertsPanel()
    {
        ShowNotificationsFlyout();
    }

    private void ShowNotificationsFlyout()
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

            int width = Math.Min(460, Math.Max(360, ClientSize.Width / 3));
            int top = appTitleBar != null && !appTitleBar.IsDisposed ? appTitleBar.Height : 0;
            var panel = new SmoothPanel
            {
                Width = width,
                Height = Math.Max(320, ClientSize.Height - top),
                Left = ClientSize.Width,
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
                    status.Text = $"Historial alerta · {history.Title}";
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
            var btnOpen = ActionButton("Abrir", AppTheme.Navy, Color.White, 92);
            btnOpen.Click += (_, _) =>
            {
                if (list.SelectedItem is BudgetAlertItem alert)
                {
                    CloseNotificationsFlyout(animated: true);
                    OpenAlertTarget(alert);
                }
            };
            var btnReview = ActionButton("Revisión final", Color.White, AppTheme.Navy, 132);
            btnReview.Click += (_, _) => { CloseNotificationsFlyout(animated: true); Navigate("RevisionFinal"); };
            var btnClearHistory = ActionButton("Limpiar historial", Color.White, AppTheme.Muted, 138);
            btnClearHistory.Click += (_, _) => { notificationHistory.Clear(); CloseNotificationsFlyout(animated: true); status.Text = "Historial de alertas limpiado"; };
            footer.Controls.Add(btnOpen);
            footer.Controls.Add(btnReview);
            footer.Controls.Add(btnClearHistory);
            root.Controls.Add(footer, 0, 3);

            alertsFlyout = panel;
            Controls.Add(panel);
            panel.BringToFront();
            AnimateNotificationsFlyout(panel, opening: true);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Panel de notificaciones", showUser: true);
        }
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

        int targetLeft = opening ? ClientSize.Width - panel.Width : ClientSize.Width + 4;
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

    private void CloseNotificationsFlyout(bool animated)
    {
        if (alertsFlyout == null || alertsFlyout.IsDisposed) return;
        if (animated) AnimateNotificationsFlyout(alertsFlyout, opening: false);
        else
        {
            alertsFlyout.Dispose();
            alertsFlyout = null;
        }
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
        Navigate(alert.Page);
        SafeBeginInvoke(() =>
        {
            if (alert.Page == "Cubicacion" && !string.IsNullOrWhiteSpace(alert.TargetId))
            {
                currentItemId = alert.TargetId;
                RebuildCurrentPageAfterHistory();
            }
            else if (alert.Page == "Buscador" && gridMateriales.Columns.Contains("Codigo"))
            {
                SelectGridRowByCellValue(gridMateriales, "Codigo", alert.TargetId, "Descripcion");
            }
            else if (alert.Page == "HojaCosto")
            {
                status.Text = $"APU seleccionado para revisión · {alert.Detail}";
            }

            status.Text = $"Alerta abierta · {alert.Title}";
        });
    }

}
