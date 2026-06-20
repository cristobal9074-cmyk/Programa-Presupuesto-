using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class UserPreferencesController
{
    private readonly IPreferencesShell _shell;
    internal UserPreferences Current => _prefs;
    private UserPreferences _prefs = new();

    internal UserPreferencesController(IPreferencesShell shell) => _shell = shell;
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
        _shell.SidebarCompactMode = _prefs.SidebarCompactMode;
        _shell.ApplyThemeFromPreferences();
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
        _prefs.LastPage        = _shell.CurrentPage;
        _prefs.LastProjectPath = _shell.CurrentProjectPath;
        _prefs.FontSize        = _shell.FontSize;
        _prefs.MaterialsPageSize = _shell.MaterialGridPageSize;
        _prefs.SidebarCompactMode = _shell.SidebarCompactMode;
        AddRecentFile(_shell.CurrentProjectPath);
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
            _shell.ApplyCustomMaximizedBounds();
            _shell.WindowState = FormWindowState.Maximized;
        }
    }

    private void ApplyMaterialsPageSize()
    {
        if (_prefs.MaterialsPageSize > 0)
        {
            _shell.MaterialGridPageSize = _prefs.MaterialsPageSize;
            _shell.CubicacionGridPageSize = Math.Max(100, _prefs.MaterialsPageSize);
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
            _shell.SetStatus($"Columnas de {gridName} guardadas.");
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
        _shell.SetStatus($"Zoom de grilla: {_shell.FontSize:0.0} pt");
    }

    private void ApplyLiveGridFontZoom(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.DefaultCellStyle.Font = AppTheme.Fonts.CachedSegoe(_shell.FontSize);
        grid.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.CachedSegoe(Math.Max(_shell.FontSize, 9.5f), FontStyle.Bold);
        grid.RowTemplate.Height = Math.Max(30, (int)Math.Round(_shell.FontSize * 3.4));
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
        _shell.FontSize = clamped;
        _prefs.FontSize = clamped;
    }

    /// <summary>Aumenta un paso. Llamar desde Ctrl++ o botón.</summary>
    internal void ZoomIn()
    {
        float next = FontSteps.FirstOrDefault(s => s > _shell.FontSize, FontSteps[^1]);
        ApplyFontSize(next);
        _shell.RefreshChrome();
    }

    /// <summary>Reduce un paso. Llamar desde Ctrl+- o botón.</summary>
    internal void ZoomOut()
    {
        float prev = FontSteps.LastOrDefault(s => s < _shell.FontSize, FontSteps[0]);
        ApplyFontSize(prev);
        _shell.RefreshChrome();
    }

    /// <summary>Restablece el zoom al tamaño por defecto (9 pt).</summary>
    internal void ZoomReset()
    {
        ApplyFontSize(DefaultFontSize);
        _shell.RefreshChrome();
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
    //  MEMBRETE GLOBAL (exportaciones)
    // ══════════════════════════════════════════════════════════════════════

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

        if (string.IsNullOrWhiteSpace(settings.SignatureName) && !string.IsNullOrWhiteSpace(_prefs.ProfessionalName))
            settings.SignatureName = _prefs.ProfessionalName.Trim();
        if (string.IsNullOrWhiteSpace(settings.SignatureRut))
            settings.SignatureRut = (_prefs.ProfessionalRut ?? "").Trim();
        if (string.IsNullOrWhiteSpace(settings.SignatureRole) && !string.IsNullOrWhiteSpace(_prefs.ProfessionalRole))
            settings.SignatureRole = _prefs.ProfessionalRole.Trim();
        if (string.IsNullOrWhiteSpace(settings.SignatureRegistroSec))
            settings.SignatureRegistroSec = (_prefs.ProfessionalRegistroSec ?? "").Trim();
        if (string.IsNullOrWhiteSpace(settings.SignatureImagePath))
            settings.SignatureImagePath = (_prefs.ProfessionalSignatureImagePath ?? "").Trim();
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
}
