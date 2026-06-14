using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Gestión de preferencias del usuario dentro de MainForm.
///
/// INTEGRACIÓN (3 líneas en MainForm.cs):
///
///   // 1. Al final del constructor, después de BuildShell():
///   LoadAndApplyPreferences();
///
///   // 2. En el evento Shown (después de SafeInitialNavigate()):
///   ApplyLastPage();
///
///   // 3. Agregar en MainForm_KeyDown o en un botón del sidebar:
///   FormClosing += (_, _) => CaptureAndSavePreferences();
/// </summary>
public sealed partial class MainForm
{
    // Preferencias cargadas al inicio; actualizadas en tiempo real.
    private UserPreferences _prefs = new();
    private readonly HashSet<string> _gridPreferenceSubscriptions = new(StringComparer.OrdinalIgnoreCase);

    // ══════════════════════════════════════════════════════════════════════
    //  CICLO DE VIDA
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Llama esto al final del constructor, después de BuildShell().
    /// Carga el JSON y aplica todas las preferencias a la UI.
    /// </summary>
    internal void LoadAndApplyPreferences()
    {
        _prefs = UserPreferencesStore.Load();
        ApplyWindowState();
        sidebarCompactMode = _prefs.SidebarCompactMode;
        ApplyThemeFromPreferences();
        ApplyFontSize(_prefs.FontSize);
        ApplyMaterialsPageSize();
        // Las columnas de grillas se aplican cuando cada grilla se construye
        // mediante ApplyGridPreferences(gridName, grid) llamado desde sus Build*().
    }

    /// <summary>
    /// Navega a la última página visitada.
    /// Llamar desde el evento Shown, después de SafeInitialNavigate().
    /// </summary>
    internal void ApplyLastPage()
    {
        // Hist.: la app abre en el Dashboard ejecutivo.
        // El último proyecto se mantiene como referencia reciente y puede cargarse
        // automáticamente para mostrar KPIs reales al iniciar.
        if (!string.IsNullOrWhiteSpace(_prefs.LastProjectPath))
            AddRecentFile(_prefs.LastProjectPath);
    }

    /// <summary>
    /// Captura el estado actual de la UI y guarda el JSON.
    /// Llamar en FormClosing.
    /// </summary>
    internal void CaptureAndSavePreferences()
    {
        CaptureWindowState();
        _prefs.LastPage        = currentPage;
        _prefs.LastProjectPath = currentProjectPath;
        _prefs.FontSize        = Font.Size;
        _prefs.MaterialsPageSize = materialGridPageSize;
        _prefs.SidebarCompactMode = sidebarCompactMode;
        AddRecentFile(currentProjectPath);
        UserPreferencesStore.Save(_prefs);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  APLICAR PREFERENCIAS
    // ══════════════════════════════════════════════════════════════════════

    private void ApplyWindowState()
    {
        if (_prefs.WindowState == "Normal"
            && _prefs.WindowWidth  >= 800
            && _prefs.WindowHeight >= 600)
        {
            WindowState = FormWindowState.Normal;
            // Hist.: recortar al área de trabajo del monitor (sin barra de tareas) para que la
            // barra de estado inferior no quede fuera de la pantalla.
            Rectangle wa = Screen.FromPoint(new Point(_prefs.WindowX, _prefs.WindowY)).WorkingArea;
            int w = Math.Min(_prefs.WindowWidth, wa.Width);
            int h = Math.Min(_prefs.WindowHeight, wa.Height);
            int x = Math.Max(wa.Left, Math.Min(_prefs.WindowX, wa.Right - w));
            int y = Math.Max(wa.Top, Math.Min(_prefs.WindowY, wa.Bottom - h));
            Bounds = new Rectangle(x, y, w, h);
        }
        else
        {
            // Hist.: fijar el rectángulo maximizado al área de trabajo ANTES de maximizar.
            // Si no, un form sin borde se maximiza a pantalla completa y cubre la barra de
            // tareas, dejando la barra de estado inferior fuera de la zona visible.
            ApplyCustomMaximizedBounds();
            WindowState = FormWindowState.Maximized;
        }
    }

    private void ApplyMaterialsPageSize()
    {
        if (_prefs.MaterialsPageSize > 0)
        {
            materialGridPageSize = _prefs.MaterialsPageSize;
            cubicacionGridPageSize = Math.Max(100, _prefs.MaterialsPageSize);
        }
    }

    /// <summary>
    /// Aplica anchos y visibilidad guardados a una grilla concreta.
    /// Llamar al final de cada método ConfigureXxxGridColumns().
    /// Ejemplo: ApplyGridPreferences("Materiales", gridMateriales);
    /// </summary>
    internal void ApplyGridPreferences(string gridName, DataGridView grid)
    {
        // Anchos
        if (_prefs.GridColumnWidths.TryGetValue(gridName, out var widths))
        {
            foreach (DataGridViewColumn col in grid.Columns)
            {
                if (widths.TryGetValue(col.Name, out int w) && w >= 20)
                    col.Width = w;
            }
        }

        // Visibilidad
        if (_prefs.GridHiddenColumns.TryGetValue(gridName, out var hidden))
        {
            foreach (DataGridViewColumn col in grid.Columns)
                col.Visible = !hidden.Contains(col.Name);
        }

        // Orden visual de columnas
        if (_prefs.GridColumnDisplayIndexes.TryGetValue(gridName, out var order))
        {
            foreach (DataGridViewColumn col in grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => order.TryGetValue(c.Name, out int idx) ? idx : c.DisplayIndex))
            {
                if (order.TryGetValue(col.Name, out int displayIndex) && displayIndex >= 0 && displayIndex < grid.Columns.Count)
                {
                    try { col.DisplayIndex = displayIndex; } catch { /* WinForms puede rechazar índices duplicados mientras reconstruye */ }
                }
            }
        }

        GridConditionalFormatter.EnableColumnConfigurationMenu(grid, gridName, _prefs, () =>
        {
            CaptureAllColumnLayout(gridName, grid);
            UserPreferencesStore.Save(_prefs);
            status.Text = $"Columnas de {gridName} guardadas.";
        });

        GridConditionalFormatter.EnableSparkBars(grid, () => EstimateGridNumericMaxValue(grid));

        // Escuchar cambios futuros para persistirlos en memoria al instante.
        // Evita suscribirse varias veces cuando una grilla se reconstruye o pagina.
        string subscriptionKey = $"{gridName}:{grid.GetHashCode()}";
        if (_gridPreferenceSubscriptions.Add(subscriptionKey))
        {
            grid.ColumnWidthChanged += (_, e) =>
                CaptureColumnWidth(gridName, e.Column);

            grid.ColumnDisplayIndexChanged += (_, _) =>
                CaptureAllColumnLayout(gridName, grid);

            grid.ColumnStateChanged += (_, _) =>
                CaptureAllColumnLayout(gridName, grid);

            grid.MouseWheel += (sender, e) => HandleGridCtrlMouseWheelZoom(sender as DataGridView, e);
        }
    }


    private decimal EstimateGridNumericMaxValue(DataGridView grid)
    {
        decimal max = 0m;
        try
        {
            int rowLimit = Math.Min(grid.Rows.Count, 300);
            foreach (DataGridViewColumn col in grid.Columns)
            {
                string key = $"{col.Name} {col.HeaderText}";
                if (!key.Contains("UF", StringComparison.OrdinalIgnoreCase)
                    && !key.Contains("PRECIO", StringComparison.OrdinalIgnoreCase)
                    && !key.Contains("TOTAL", StringComparison.OrdinalIgnoreCase)
                    && !key.Contains("VAR", StringComparison.OrdinalIgnoreCase))
                    continue;

                for (int i = 0; i < rowLimit; i++)
                {
                    object? value = grid.Rows[i].Cells[col.Index].Value;
                    if (value != null && decimal.TryParse(Convert.ToString(value), out decimal parsed))
                        max = Math.Max(max, Math.Abs(parsed));
                }
            }
        }
        catch
        {
            // Sólo afecta a la visualización condicional; la grilla debe seguir funcionando.
        }

        return max <= 0m ? 1m : max;
    }

    private void HandleGridCtrlMouseWheelZoom(DataGridView? grid, MouseEventArgs e)
    {
        if (grid == null || (ModifierKeys & Keys.Control) != Keys.Control) return;

        if (e.Delta > 0) ZoomIn();
        else if (e.Delta < 0) ZoomOut();

        ApplyLiveGridFontZoom(grid);
        UserPreferencesStore.Save(_prefs);
        status.Text = $"Zoom de grilla: {Font.Size:0.0} pt";
    }

    private void ApplyLiveGridFontZoom(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.DefaultCellStyle.Font = AppTheme.Fonts.CachedSegoe(Font.Size);
        grid.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.CachedSegoe(Math.Max(Font.Size, 9.5f), FontStyle.Bold);
        grid.RowTemplate.Height = Math.Max(30, (int)Math.Round(Font.Size * 3.4));
        grid.Invalidate();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  CAPTURAR PREFERENCIAS
    // ══════════════════════════════════════════════════════════════════════

    private void CaptureWindowState()
    {
        _prefs.WindowState = WindowState == FormWindowState.Maximized
            ? "Maximized" : "Normal";

        if (WindowState == FormWindowState.Normal)
        {
            _prefs.WindowX      = Bounds.X;
            _prefs.WindowY      = Bounds.Y;
            _prefs.WindowWidth  = Bounds.Width;
            _prefs.WindowHeight = Bounds.Height;
        }
    }

    private void CaptureColumnWidth(string gridName, DataGridViewColumn col)
    {
        if (!_prefs.GridColumnWidths.ContainsKey(gridName))
            _prefs.GridColumnWidths[gridName] = new();

        _prefs.GridColumnWidths[gridName][col.Name] = col.Width;
    }

    private void CaptureAllColumnWidths(string gridName, DataGridView grid)
    {
        var dict = new Dictionary<string, int>();
        foreach (DataGridViewColumn col in grid.Columns)
            dict[col.Name] = col.Width;

        _prefs.GridColumnWidths[gridName] = dict;
    }

    private void CaptureAllColumnLayout(string gridName, DataGridView grid)
    {
        var widths = new Dictionary<string, int>();
        var displayIndexes = new Dictionary<string, int>();
        var hidden = new List<string>();

        foreach (DataGridViewColumn col in grid.Columns)
        {
            widths[col.Name] = col.Width;
            displayIndexes[col.Name] = col.DisplayIndex;
            if (!col.Visible)
                hidden.Add(col.Name);
        }

        _prefs.GridColumnWidths[gridName] = widths;
        _prefs.GridColumnDisplayIndexes[gridName] = displayIndexes;
        _prefs.GridHiddenColumns[gridName] = hidden;
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ZOOM DE FUENTE
    // ══════════════════════════════════════════════════════════════════════

    private static readonly float[] FontSteps = { 8.0f, 8.5f, 9.0f, 9.5f, 10.0f, 10.5f, 11.0f };
    private const float DefaultFontSize = 9.0f;

    /// <summary>Aplica el tamaño de fuente a toda la app (en cascada por herencia WinForms).</summary>
    private void ApplyFontSize(float size)
    {
        float clamped = Math.Max(FontSteps[0], Math.Min(size, FontSteps[^1]));
        Font = AppTheme.Fonts.CachedSegoe(clamped);
        _prefs.FontSize = clamped;
    }

    /// <summary>Aumenta un paso. Llamar desde Ctrl++ o botón.</summary>
    internal void ZoomIn()
    {
        float next = FontSteps.FirstOrDefault(s => s > Font.Size, FontSteps[^1]);
        ApplyFontSize(next);
        RefreshChrome();
    }

    /// <summary>Reduce un paso. Llamar desde Ctrl+- o botón.</summary>
    internal void ZoomOut()
    {
        float prev = FontSteps.LastOrDefault(s => s < Font.Size, FontSteps[0]);
        ApplyFontSize(prev);
        RefreshChrome();
    }

    /// <summary>Restablece el zoom al tamaño por defecto (9 pt).</summary>
    internal void ZoomReset()
    {
        ApplyFontSize(DefaultFontSize);
        RefreshChrome();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ARCHIVOS RECIENTES
    // ══════════════════════════════════════════════════════════════════════

    private void AddRecentFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        _prefs.RecentFiles.RemoveAll(r =>
            string.Equals(r, path, StringComparison.OrdinalIgnoreCase));

        _prefs.RecentFiles.Insert(0, path);

        while (_prefs.RecentFiles.Count > 8)
            _prefs.RecentFiles.RemoveAt(_prefs.RecentFiles.Count - 1);
    }

    /// <summary>Devuelve la lista de archivos recientes (para menú o pantalla de inicio).</summary>
    internal IReadOnlyList<string> GetRecentFiles() => _prefs.RecentFiles.AsReadOnly();

    // ══════════════════════════════════════════════════════════════════════
    //  DIÁLOGO DE PREFERENCIAS
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Abre un diálogo para que el usuario ajuste sus preferencias.
    /// Llamar desde un botón en el sidebar o desde Ctrl+,
    /// </summary>
    internal void ShowPreferencesDialog()
    {
        using var dlg = new Form
        {
            Text             = "Preferencias de la aplicación",
            StartPosition    = FormStartPosition.CenterParent,
            Size             = new Size(720, 560),
            MinimizeBox      = false,
            MaximizeBox      = false,
            FormBorderStyle  = FormBorderStyle.FixedDialog,
            BackColor        = BudgetSurface,
        };

        var table = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            ColumnCount = 2,
            RowCount    = 8,
            Padding     = AppTheme.Pad(18),
            BackColor   = BudgetSurface,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 7; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dlg.Controls.Add(table);

        Label Lbl(string text) => new()
        {
            Text      = text,
            Dock      = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = AppTheme.TextDark,
            Font      = AppTheme.Fonts.Body(FontStyle.Bold),
        };

        // ── Zoom ──────────────────────────────────────────────────────────
        table.Controls.Add(Lbl("Tamaño de fuente (zoom)"), 0, 0);

        var zoomPanel = new FlowLayoutPanel
        {
            Dock        = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };

        var btnZoomOut = MakeDialogBtn("A−", 44);
        var lblZoomVal = new Label
        {
            Width     = 58,
            TextAlign = ContentAlignment.MiddleCenter,
            Text      = $"{Font.Size:N1} pt",
            Font      = AppTheme.Fonts.Body(),
            ForeColor = AppTheme.TextDark,
        };
        var btnZoomIn  = MakeDialogBtn("A+", 44);
        var btnZoomDef = MakeDialogBtn("Reset", 58);

        btnZoomOut.Click += (_, _) => { ZoomOut();  lblZoomVal.Text = $"{Font.Size:N1} pt"; };
        btnZoomIn .Click += (_, _) => { ZoomIn();   lblZoomVal.Text = $"{Font.Size:N1} pt"; };
        btnZoomDef.Click += (_, _) => { ZoomReset();lblZoomVal.Text = $"{Font.Size:N1} pt"; };

        zoomPanel.Controls.AddRange(new Control[] { btnZoomOut, lblZoomVal, btnZoomIn, btnZoomDef });
        table.Controls.Add(zoomPanel, 1, 0);

        // ── Página de materiales ──────────────────────────────────────────
        table.Controls.Add(Lbl("Filas por página (materiales)"), 0, 1);

        var cboPage = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var opt in new[] { 50, 100, 250, 500, 1000 })
            cboPage.Items.Add(opt.ToString());
        cboPage.SelectedItem = materialGridPageSize.ToString();
        if (cboPage.SelectedIndex < 0) cboPage.SelectedIndex = 2;
        table.Controls.Add(cboPage, 1, 1);

        // ── Última página al abrir ────────────────────────────────────────
        table.Controls.Add(Lbl("Abrir siempre en"), 0, 2);

        var cboPage2 = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboPage2.Items.AddRange(new object[] { "Proyecto", "Itemizado", "Cubicacion", "HojaCosto", "RevisionFinal", "Exportar", "Buscador", "Plantillas", "Dashboard" });
        cboPage2.SelectedItem = _prefs.LastPage;
        if (cboPage2.SelectedIndex < 0) cboPage2.SelectedIndex = 0;
        table.Controls.Add(cboPage2, 1, 2);

        // ── Tema ──────────────────────────────────────────────────────────
        table.Controls.Add(Lbl("Tema"), 0, 3);

        var cboTheme = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTheme.Items.Add("Default (azul marino)");
        cboTheme.Items.Add("Dark (modo oscuro completo)");
        cboTheme.Items.Add("Corporativo personalizable");
        cboTheme.SelectedIndex = _prefs.DarkMode || string.Equals(_prefs.ThemeName, "Dark", StringComparison.OrdinalIgnoreCase)
            ? 1
            : (_prefs.CorporateTheme?.Enabled == true || string.Equals(_prefs.ThemeName, "Corporate", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
        var lblThemeNote = new Label
        {
            Text      = "El tema se guarda en UserPreferences; el modo corporativo usa colores/logo editables para UI y exportaciones.",
            ForeColor = AppTheme.Muted,
            Font      = AppTheme.Fonts.Micro(FontStyle.Italic),
            Dock      = DockStyle.Bottom,
            Height    = 16,
        };
        var themePanel = new Panel { Dock = DockStyle.Fill };
        themePanel.Controls.Add(cboTheme);
        themePanel.Controls.Add(lblThemeNote);
        cboTheme.Dock = DockStyle.Top;
        table.Controls.Add(themePanel, 1, 3);

        // ── Tema corporativo ──────────────────────────────────────────────
        table.Controls.Add(Lbl("Tema corporativo"), 0, 4);
        var corporatePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var btnCorporateTheme = MakeDialogBtn("Editar colores / logo", 175);
        var btnReportDesigner = MakeDialogBtn("Diseñador informe", 155);
        btnCorporateTheme.Click += (_, _) => ShowCorporateThemeDialog();
        btnReportDesigner.Click += (_, _) => ShowReportDesignerDialog();
        corporatePanel.Controls.Add(btnCorporateTheme);
        corporatePanel.Controls.Add(btnReportDesigner);
        table.Controls.Add(corporatePanel, 1, 4);

        // ── Membrete corporativo ──────────────────────────────────────────
        table.Controls.Add(Lbl("Membrete exportaciones"), 0, 5);
        var btnLetterhead = MakeDialogBtn("Editar membrete PDF / Excel", 210);
        btnLetterhead.Click += (_, _) => ShowLetterheadDialog();
        table.Controls.Add(btnLetterhead, 1, 5);

        // ── Sidebar ───────────────────────────────────────────────────────
        table.Controls.Add(Lbl("Sidebar"), 0, 6);
        var chkCompactSidebar = new CheckBox
        {
            Dock = DockStyle.Fill,
            Text = "Modo compacto: sólo íconos (56 px)",
            Checked = sidebarCompactMode,
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        table.Controls.Add(chkCompactSidebar, 1, 6);

        // ── Botones OK / Cancelar ─────────────────────────────────────────
        var btnPanel = new FlowLayoutPanel
        {
            Dock          = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
        };
        var btnOk     = MakeDialogBtn("Guardar", 90);
        var btnCancel = MakeDialogBtn("Cancelar", 90);
        btnPanel.Controls.AddRange(new Control[] { btnOk, btnCancel });
        table.Controls.Add(btnPanel, 0, 7);
        table.SetColumnSpan(btnPanel, 2);

        btnCancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        btnOk.Click     += (_, _) =>
        {
            // Aplicar cambios de página size
            if (int.TryParse(cboPage.SelectedItem?.ToString(), out int ps) && ps > 0)
            {
                materialGridPageSize = ps;
                _prefs.MaterialsPageSize = ps;
            }

            // Última página preferida
            if (cboPage2.SelectedItem is string pg)
                _prefs.LastPage = pg;

            // Tema
            bool dark = cboTheme.SelectedIndex == 1;
            bool corporate = cboTheme.SelectedIndex == 2;
            _prefs.DarkMode = dark;
            _prefs.ThemeName = dark ? "Dark" : (corporate ? "Corporate" : "Default");
            _prefs.CorporateTheme ??= new CorporateThemePreferences();
            _prefs.CorporateTheme.Enabled = corporate;
            sidebarCompactMode = chkCompactSidebar.Checked;
            _prefs.SidebarCompactMode = sidebarCompactMode;
            ApplyThemeFromPreferences();
            ApplySidebarCompactMode();

            // Guardar preferencias inmediatamente
            _prefs.FontSize = Font.Size;
            UserPreferencesStore.Save(_prefs);

            status.Text = $"Preferencias guardadas · Fuente {Font.Size:N1} pt";
            dlg.DialogResult = DialogResult.OK;
        };

        dlg.ShowDialog(this);
    }


    /// <summary>
    /// Edita el membrete global usado en PDF y Excel. Se guarda en UserPreferences,
    /// no dentro de un proyecto específico, para que todos los presupuestos nuevos
    /// usen la misma razón social, RUT, datos de contacto y logo.
    /// </summary>
    internal void ShowLetterheadDialog()
    {
        using var dlg = new Form
        {
            Text = "Membrete configurable",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(700, 420),
            MinimumSize = new Size(640, 380),
            BackColor = AppTheme.Panel,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        dlg.Controls.Add(root);

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = "Membrete para documentos comerciales",
            Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var subtitle = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 20,
            Text = "Estos datos se guardan en UserPreferences y aparecerán en PDF y Excel.",
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var header = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
        header.Controls.Add(subtitle);
        header.Controls.Add(title);
        root.Controls.Add(header, 0, 0);

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 8,
            Padding = AppTheme.Pad(0, 10, 0, 0),
            BackColor = AppTheme.Panel,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 8; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.Controls.Add(table, 0, 1);

        Label Lbl(string text) => new()
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
        };

        TextBox Txt(string value, int maxLength = 180) => new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            Text = value ?? "",
            MaxLength = maxLength,
            BorderStyle = BorderStyle.None,
            Font = AppTheme.Fonts.Body(),
        };

        var txtCompany = Txt(_prefs.LetterheadCompanyName, 140);
        var txtRut = Txt(_prefs.LetterheadRut, 30);
        var txtAddress = Txt(_prefs.LetterheadAddress, 180);
        var txtPhone = Txt(_prefs.LetterheadPhone, 80);
        var txtEmail = Txt(_prefs.LetterheadEmail, 110);
        var txtWebsite = Txt(_prefs.LetterheadWebsite, 110);
        var txtLogo = Txt(_prefs.LetterheadLogoPath, 260);

        var logoPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = AppTheme.Panel };
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        var btnBrowse = MakeDialogBtn("Buscar", 82);
        var btnClear = MakeDialogBtn("Quitar", 64);
        btnBrowse.Click += (_, _) =>
        {
            using var open = new OpenFileDialog
            {
                Title = "Seleccionar logo de membrete",
                Filter = "Logo JPG/PNG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos (*.*)|*.*",
                Multiselect = false,
            };
            if (open.ShowDialog(dlg) == DialogResult.OK)
                txtLogo.Text = open.FileName;
        };
        btnClear.Click += (_, _) => txtLogo.Text = "";
        logoPanel.Controls.Add(txtLogo, 0, 0);
        logoPanel.Controls.Add(btnBrowse, 1, 0);
        logoPanel.Controls.Add(btnClear, 2, 0);

        void AddRow(int row, string label, Control control)
        {
            table.Controls.Add(Lbl(label), 0, row);
            table.Controls.Add(control, 1, row);
        }

        AddRow(0, "Razón social", txtCompany);
        AddRow(1, "RUT", txtRut);
        AddRow(2, "Dirección", txtAddress);
        AddRow(3, "Teléfono", txtPhone);
        AddRow(4, "Correo", txtEmail);
        AddRow(5, "Web", txtWebsite);
        AddRow(6, "Logo JPG/PNG", logoPanel);

        var note = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Recomendación: usa un logo PNG/JPG horizontal, idealmente con fondo blanco o transparente.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Italic),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        table.Controls.Add(note, 1, 7);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 0),
        };
        var btnSave = MakeDialogBtn("Guardar", 95);
        var btnCancel = MakeDialogBtn("Cancelar", 95);
        btnCancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        btnSave.Click += (_, _) =>
        {
            _prefs.LetterheadCompanyName = AppTextValidator.NormalizeText(txtCompany.Text, "", 140);
            _prefs.LetterheadRut = AppTextValidator.NormalizeText(txtRut.Text, "", 30);
            _prefs.LetterheadAddress = AppTextValidator.NormalizeText(txtAddress.Text, "", 180);
            _prefs.LetterheadPhone = AppTextValidator.NormalizeText(txtPhone.Text, "", 80);
            _prefs.LetterheadEmail = AppTextValidator.NormalizeText(txtEmail.Text, "", 110);
            _prefs.LetterheadWebsite = AppTextValidator.NormalizeText(txtWebsite.Text, "", 110);
            _prefs.LetterheadLogoPath = txtLogo.Text.Trim();
            UserPreferencesStore.Save(_prefs);
            status.Text = "Membrete guardado · Se usará en PDF y Excel";
            dlg.DialogResult = DialogResult.OK;
        };
        footer.Controls.Add(btnSave);
        footer.Controls.Add(btnCancel);
        root.Controls.Add(footer, 0, 2);

        dlg.AcceptButton = btnSave;
        dlg.CancelButton = btnCancel;
        dlg.ShowDialog(this);
    }

    private void ApplyUserLetterheadTo(OfferPdfSettings settings)
    {
        if (settings == null) return;
        if (!string.IsNullOrWhiteSpace(_prefs.LetterheadCompanyName)) settings.CompanyName = _prefs.LetterheadCompanyName.Trim();
        settings.CompanyRut = (_prefs.LetterheadRut ?? "").Trim();
        settings.CompanyAddress = (_prefs.LetterheadAddress ?? "").Trim();
        settings.CompanyPhone = (_prefs.LetterheadPhone ?? "").Trim();
        settings.CompanyEmail = (_prefs.LetterheadEmail ?? "").Trim();
        settings.CompanyWebsite = (_prefs.LetterheadWebsite ?? "").Trim();
        settings.LogoPath = (_prefs.LetterheadLogoPath ?? "").Trim();
    }

    private string LetterheadCompanyName() =>
        (_prefs.LetterheadCompanyName ?? "").Trim();

    private string LetterheadContactLine()
    {
        return string.Join(" | ", new[]
        {
            string.IsNullOrWhiteSpace(_prefs.LetterheadRut) ? "" : $"RUT: {_prefs.LetterheadRut.Trim()}",
            _prefs.LetterheadAddress,
            _prefs.LetterheadPhone,
            _prefs.LetterheadEmail,
            _prefs.LetterheadWebsite
        }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    // ── Ayuda: botón pequeño del diálogo ──────────────────────────────────
    private static Button MakeDialogBtn(string text, int width) => new()
    {
        Text      = text,
        Width     = width,
        Height    = 30,
        FlatStyle = FlatStyle.Flat,
        BackColor = AppTheme.LightBlue,
        ForeColor = AppTheme.Navy,
        Font      = AppTheme.Fonts.BodySmall(),
        Cursor    = Cursors.Hand,
    };
}
