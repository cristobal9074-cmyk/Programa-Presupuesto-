using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class UserPreferencesController
{
    private readonly MainForm _shell;
    internal UserPreferences Current => _prefs;
    private UserPreferences _prefs = new();

    internal UserPreferencesController(MainForm shell) => _shell = shell;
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
        _shell.ShellState.SidebarCompactMode = _prefs.SidebarCompactMode;
        _shell.ShellPresentation.ApplyThemeFromPreferences();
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
        _prefs.LastPage        = _shell.ShellState.CurrentPage;
        _prefs.LastProjectPath = _shell.ShellState.CurrentProjectPath;
        _prefs.FontSize        = _shell.Font.Size;
        _prefs.MaterialsPageSize = _shell.ShellState.MaterialGridPageSize;
        _prefs.SidebarCompactMode = _shell.ShellState.SidebarCompactMode;
        AddRecentFile(_shell.ShellState.CurrentProjectPath);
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
            _shell.WindowState = FormWindowState.Normal;
            // Hist.: recortar al área de trabajo del monitor (sin barra de tareas) para que la
            // barra de estado inferior no quede fuera de la pantalla.
            Rectangle wa = Screen.FromPoint(new Point(_prefs.WindowX, _prefs.WindowY)).WorkingArea;
            int w = Math.Min(_prefs.WindowWidth, wa.Width);
            int h = Math.Min(_prefs.WindowHeight, wa.Height);
            int x = Math.Max(wa.Left, Math.Min(_prefs.WindowX, wa.Right - w));
            int y = Math.Max(wa.Top, Math.Min(_prefs.WindowY, wa.Bottom - h));
            _shell.Bounds = new Rectangle(x, y, w, h);
        }
        else
        {
            // Hist.: fijar el rectángulo maximizado al área de trabajo ANTES de maximizar.
            // Si no, un form sin borde se maximiza a pantalla completa y cubre la barra de
            // tareas, dejando la barra de estado inferior fuera de la zona visible.
            _shell.ShellLayout.ApplyCustomMaximizedBounds();
            _shell.WindowState = FormWindowState.Maximized;
        }
    }

    private void ApplyMaterialsPageSize()
    {
        if (_prefs.MaterialsPageSize > 0)
        {
            _shell.ShellState.MaterialGridPageSize = _prefs.MaterialsPageSize;
            _shell.ShellState.CubicacionGridPageSize = Math.Max(100, _prefs.MaterialsPageSize);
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
            _shell.ShellLayout.Status.Text = $"Columnas de {gridName} guardadas.";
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
        if (grid == null || (Control.ModifierKeys & Keys.Control) != Keys.Control) return;

        if (e.Delta > 0) ZoomIn();
        else if (e.Delta < 0) ZoomOut();

        ApplyLiveGridFontZoom(grid);
        UserPreferencesStore.Save(_prefs);
        _shell.ShellLayout.Status.Text = $"Zoom de grilla: {_shell.Font.Size:0.0} pt";
    }

    private void ApplyLiveGridFontZoom(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.DefaultCellStyle.Font = AppTheme.Fonts.CachedSegoe(_shell.Font.Size);
        grid.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.CachedSegoe(Math.Max(_shell.Font.Size, 9.5f), FontStyle.Bold);
        grid.RowTemplate.Height = Math.Max(30, (int)Math.Round(_shell.Font.Size * 3.4));
        grid.Invalidate();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  CAPTURAR PREFERENCIAS
    // ══════════════════════════════════════════════════════════════════════

    private void CaptureWindowState()
    {
        _prefs.WindowState = _shell.WindowState == FormWindowState.Maximized
            ? "Maximized" : "Normal";

        if (_shell.WindowState == FormWindowState.Normal)
        {
            _prefs.WindowX      = _shell.Bounds.X;
            _prefs.WindowY      = _shell.Bounds.Y;
            _prefs.WindowWidth  = _shell.Bounds.Width;
            _prefs.WindowHeight = _shell.Bounds.Height;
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
        _shell.Font = AppTheme.Fonts.CachedSegoe(clamped);
        _prefs.FontSize = clamped;
    }

    /// <summary>Aumenta un paso. Llamar desde Ctrl++ o botón.</summary>
    internal void ZoomIn()
    {
        float next = FontSteps.FirstOrDefault(s => s > _shell.Font.Size, FontSteps[^1]);
        ApplyFontSize(next);
        _shell.ShellPresentation.RefreshChrome();
    }

    /// <summary>Reduce un paso. Llamar desde Ctrl+- o botón.</summary>
    internal void ZoomOut()
    {
        float prev = FontSteps.LastOrDefault(s => s < _shell.Font.Size, FontSteps[0]);
        ApplyFontSize(prev);
        _shell.ShellPresentation.RefreshChrome();
    }

    /// <summary>Restablece el zoom al tamaño por defecto (9 pt).</summary>
    internal void ZoomReset()
    {
        ApplyFontSize(DefaultFontSize);
        _shell.ShellPresentation.RefreshChrome();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ARCHIVOS RECIENTES
    // ══════════════════════════════════════════════════════════════════════

    internal void AddRecentFile(string path)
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
    internal void ShowPreferencesDialog() => ShowPreferences();

    internal void ShowPreferences(Control? host = null)
    {
        var target = host ?? _shell.ShellLayout.Workspace;
        var card = (Control)_shell.ShellPresentation.CleanCard("PREFERENCIAS", "Apariencia, zoom, tema y comportamiento de la aplicación");
        target.Controls.Add(card);

        // ── Zoom ──────────────────────────────────────────────────────────
        var zoomPanel = new FlowLayoutPanel
        {
            Dock          = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = false,
        };
        var btnZoomOut = MakeDialogBtn("A−", 44);
        var lblZoomVal = new Label
        {
            Width     = 58,
            TextAlign = ContentAlignment.MiddleCenter,
            Text      = $"{_shell.Font.Size:N1} pt",
            Font      = AppTheme.Fonts.Body(),
            ForeColor = AppTheme.TextDark,
        };
        var btnZoomIn  = MakeDialogBtn("A+", 44);
        var btnZoomDef = MakeDialogBtn("Reset", 58);
        btnZoomOut.Click += (_, _) => { ZoomOut();   lblZoomVal.Text = $"{_shell.Font.Size:N1} pt"; };
        btnZoomIn .Click += (_, _) => { ZoomIn();    lblZoomVal.Text = $"{_shell.Font.Size:N1} pt"; };
        btnZoomDef.Click += (_, _) => { ZoomReset(); lblZoomVal.Text = $"{_shell.Font.Size:N1} pt"; };
        zoomPanel.Controls.AddRange(new Control[] { btnZoomOut, lblZoomVal, btnZoomIn, btnZoomDef });

        // ── Página de materiales ──────────────────────────────────────────
        var cboPage = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var opt in new[] { 50, 100, 250, 500, 1000 })
            cboPage.Items.Add(opt.ToString());
        cboPage.SelectedItem = _shell.ShellState.MaterialGridPageSize.ToString();
        if (cboPage.SelectedIndex < 0) cboPage.SelectedIndex = 2;

        // ── Última página al abrir ────────────────────────────────────────
        var cboPage2 = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboPage2.Items.AddRange(new object[] { "Proyecto", "Itemizado", "Cubicacion", "HojaCosto", "RevisionFinal", "Exportar", "Buscador", "Plantillas", "Dashboard" });
        cboPage2.SelectedItem = _prefs.LastPage;
        if (cboPage2.SelectedIndex < 0) cboPage2.SelectedIndex = 0;

        // ── Tema ──────────────────────────────────────────────────────────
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

        // ── Tema corporativo ──────────────────────────────────────────────
        var corporatePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var btnCorporateTheme = MakeDialogBtn("Editar colores / logo", 175);
        var btnReportDesigner = MakeDialogBtn("Diseñador informe", 155);
        btnCorporateTheme.Click += (_, _) => _shell.ShellPresentation.ShowCorporateThemeDialog();
        btnReportDesigner.Click += (_, _) => _shell.ShellPresentation.ShowReportDesignerDialog();
        corporatePanel.Controls.Add(btnCorporateTheme);
        corporatePanel.Controls.Add(btnReportDesigner);

        // ── Membrete corporativo ──────────────────────────────────────────
        var btnLetterhead = MakeDialogBtn("Editar membrete PDF / Excel", 210);
        btnLetterhead.Click += (_, _) => ShowLetterheadDialog();

        // ── URLs banco de precios ─────────────────────────────────────────
        var txtFeedUrls = new TextBox
        {
            Dock        = DockStyle.Fill,
            Multiline   = true,
            ScrollBars  = ScrollBars.Vertical,
            Text        = string.Join(Environment.NewLine, _prefs.PriceFeedUrls ?? new()),
            Font        = AppTheme.Fonts.Micro(),
            ForeColor   = AppTheme.TextDark,
            BackColor   = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            Height      = 72,
        };

        // ── Sidebar ───────────────────────────────────────────────────────
        var chkCompactSidebar = new CheckBox
        {
            Dock      = DockStyle.Fill,
            Text      = "Modo compacto: sólo íconos (56 px)",
            Checked   = _shell.ShellState.SidebarCompactMode,
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            Font      = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // ── Funciones experimentales ──────────────────────────────────────
        var chkExperimental = new CheckBox
        {
            Dock      = DockStyle.Fill,
            Text      = "Habilitar funciones experimentales (menú secundario)",
            Checked   = _prefs.ExperimentalFeaturesEnabled,
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            Font      = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // ── Botones Guardar / Cancelar ────────────────────────────────────
        var btnPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            BackColor     = AppTheme.Panel,
            WrapContents  = false,
            Margin        = Padding.Empty
        };
        var btnOk     = _shell.ShellPresentation.ActionButton("Guardar", AppTheme.Panel, AppTheme.Navy, 100);
        var btnCancel = MakeDialogBtn("Cancelar", 90);
        btnPanel.Controls.AddRange(new Control[] { btnOk, btnCancel });

        btnCancel.Click += (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.Dashboard);
        btnOk.Click += (_, _) =>
        {
            if (int.TryParse(cboPage.SelectedItem?.ToString(), out int ps) && ps > 0)
            {
                _shell.ShellState.MaterialGridPageSize = ps;
                _prefs.MaterialsPageSize = ps;
            }
            if (cboPage2.SelectedItem is string pg)
                _prefs.LastPage = pg;

            bool dark = cboTheme.SelectedIndex == 1;
            bool corporate = cboTheme.SelectedIndex == 2;
            _prefs.DarkMode = dark;
            _prefs.ThemeName = dark ? "Dark" : (corporate ? "Corporate" : "Default");
            _prefs.CorporateTheme ??= new CorporateThemePreferences();
            _prefs.CorporateTheme.Enabled = corporate;
            _shell.ShellState.SidebarCompactMode = chkCompactSidebar.Checked;
            _prefs.SidebarCompactMode = _shell.ShellState.SidebarCompactMode;
            _prefs.ExperimentalFeaturesEnabled = chkExperimental.Checked;
            _shell.ShellPresentation.ApplyThemeFromPreferences();
            _shell.ShellPresentation.ApplySidebarCompactMode();

            _prefs.FontSize = _shell.Font.Size;
            _prefs.PriceFeedUrls = txtFeedUrls.Lines
                .Select(l => l.Trim())
                .Where(l => l.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            UserPreferencesStore.Save(_prefs);

            _shell.ShellLayout.Status.Text = $"Preferencias guardadas · Fuente {_shell.Font.Size:N1} pt";
            _shell.ShellNavigation.Navigate(NavigationPage.Dashboard);
        };

        var builder = new FormRowBuilder(220, boldLabels: true)
            .Row("Tamaño de fuente (zoom)", zoomPanel)
            .Row("Filas por página (materiales)", cboPage)
            .Row("Abrir siempre en", cboPage2)
            .Multiline("Tema", themePanel, height: 56)
            .Row("Tema corporativo", corporatePanel)
            .Row("Membrete exportaciones", btnLetterhead)
            .Row("Sidebar", chkCompactSidebar)
            .Row("Funciones experimentales", chkExperimental)
            .Multiline("URLs de precios (una por línea)", txtFeedUrls, height: 80);
        builder.FullWidth(btnPanel, height: 44);

        var table = builder.Build();
        table.BackColor = AppTheme.Panel;
        card.Controls.Add(table);
        table.BringToFront();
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
            Size = AppTheme.Scale(new Size(700, 420)),
            MinimumSize = AppTheme.Scale(new Size(640, 380)),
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

        var builder = new FormRowBuilder(150, boldLabels: true)
            .Row("Razón social", txtCompany)
            .Row("RUT", txtRut)
            .Row("Dirección", txtAddress)
            .Row("Teléfono", txtPhone)
            .Row("Correo", txtEmail)
            .Row("Web", txtWebsite)
            .Row("Logo JPG/PNG", logoPanel);

        var note = new Label
        {
            Text = "Recomendación: usa un logo PNG/JPG horizontal, idealmente con fondo blanco o transparente.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Italic),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = true
        };
        builder.Multiline("Nota", note, height: 36);

        var table = builder.Build();
        table.BackColor = AppTheme.Panel;
        root.Controls.Add(table, 0, 1);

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
            _shell.ShellLayout.Status.Text = "Membrete guardado · Se usará en PDF y Excel";
            dlg.DialogResult = DialogResult.OK;
        };
        footer.Controls.Add(btnSave);
        footer.Controls.Add(btnCancel);
        root.Controls.Add(footer, 0, 2);

        dlg.AcceptButton = btnSave;
        dlg.CancelButton = btnCancel;
        dlg.ShowDialog(_shell);
    }

    internal void ApplyUserLetterheadTo(OfferPdfSettings settings)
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

    internal string LetterheadCompanyName() =>
        (_prefs.LetterheadCompanyName ?? "").Trim();

    internal string LetterheadContactLine()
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
