using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowProjectCenter()
    {
        ClearWorkspaceControls();
        CloseAllToasts();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(28, 24, 28, 22)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 238));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        workspace.Controls.Add(root);

        root.Controls.Add(BuildProjectCenterHeader(), 0, 0);
        root.Controls.Add(BuildProjectCenterActions(), 0, 1);
        root.Controls.Add(BuildProjectCenterRecentPanel(), 0, 2);

        status.Text = "Centro de proyectos listo.";
    }

    private Control BuildProjectCenterHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 44,
            Text = "Centro de proyectos",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Display(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            UseMnemonic = false
        };

        var subtitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            Text = "Comienza desde una acción clara: crear, abrir, importar o preparar tu base de precios.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        panel.Controls.Add(subtitle);
        panel.Controls.Add(title);
        return panel;
    }

    private Control BuildProjectCenterActions()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 0, 0, 14)
        };

        for (int i = 0; i < 6; i++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));

        grid.Controls.Add(BuildProjectCenterActionCard("Nuevo proyecto", "Crear presupuesto desde asistente", "Completa cliente, obra, moneda e item inicial.", AppTheme.Blue, () => StartNewProjectWizardFromCenter()), 0, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Abrir proyecto", "Cargar .pepro o SQLite", "Continúa un presupuesto existente sin buscar en menús.", AppTheme.Navy, () => _ = LoadProjectWithProgressAsync()), 1, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Últimos proyectos", "Ver accesos recientes", "Abre rápido archivos usados recientemente.", AppTheme.Green, () => FocusRecentProjectList()), 2, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Plantillas", "Biblioteca de partidas", "Gestiona plantillas reutilizables para cubicación.", AppTheme.Orange, () => Navigate("Plantillas")), 3, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Base de precios", "Materiales y tarifas", "Importa, revisa o busca códigos de materiales.", Color.FromArgb(90, 72, 166), () => Navigate("Buscador")), 4, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Importar Excel", "Itemizado de constructora", "Pega o carga partidas para iniciar el flujo.", AppTheme.Red, ImportItemizadoFromExcel), 5, 0);

        return grid;
    }

    private Control BuildProjectCenterActionCard(string title, string eyebrow, string detail, Color accent, Action action)
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0, 0, 12, 0),
            Padding = AppTheme.Pad(16),
            BackColor = AppTheme.Panel,
            Cursor = Cursors.Hand
        };
        card.Paint += (_, e) => DrawProjectCenterCard(card, e.Graphics, accent);
        BindClickRecursive(card, (_, _) => action());

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        card.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = eyebrow,
            ForeColor = accent,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        }, 0, 0);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        }, 0, 1);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = detail,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        }, 0, 2);

        var button = ActionButton("Abrir", AppTheme.Panel, AppTheme.Navy, 92);
        button.Dock = DockStyle.Left;
        button.Click += (_, _) => action();
        layout.Controls.Add(button, 0, 3);

        return card;
    }

    private Control BuildProjectCenterRecentPanel()
    {
        var card = CleanCard("Últimos proyectos", "Accesos recientes y estado actual del presupuesto");
        card.Padding = AppTheme.Pad(18);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        card.Controls.Add(layout);

        var list = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None
        };
        AppTheme.ApplyProfessionalGridTheme(list);
        list.Columns.Add("Nombre", "PROYECTO");
        list.Columns.Add("Ruta", "RUTA");
        list.Columns.Add("Fecha", "MODIFICADO");
        list.Columns["Nombre"].FillWeight = 35;
        list.Columns["Ruta"].FillWeight = 47;
        list.Columns["Fecha"].FillWeight = 18;

        foreach (string path in GetRecentFiles().Where(File.Exists).Take(8))
        {
            var info = new FileInfo(path);
            int row = list.Rows.Add(Path.GetFileNameWithoutExtension(path), path, info.LastWriteTime.ToString("dd-MM-yyyy HH:mm"));
            list.Rows[row].Tag = path;
        }

        list.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && list.Rows[e.RowIndex].Tag is string path)
                _ = LoadRecentProjectFromCenterAsync(path);
        };
        layout.Controls.Add(list, 0, 0);
        UpdateGridEmptyState(list, "ProjectCenterRecent", "Sin proyectos recientes", "Crea o abre un presupuesto para fijarlo aquí.", "Abrir proyecto", () => _ = LoadProjectWithProgressAsync(), forceVisible: list.Rows.Count == 0);

        var side = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(18, 0, 0, 0)
        };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(side, 1, 0);

        side.Controls.Add(BuildProjectCenterMetric("Estado actual", currentBudgetStatus, AppTheme.Green), 0, 0);
        side.Controls.Add(BuildProjectCenterMetric("Partidas", Itemizado.Count(x => !x.EsTitulo).ToString("N0"), AppTheme.Blue), 0, 1);
        side.Controls.Add(BuildProjectCenterMetric("Materiales", Materiales.Count.ToString("N0"), AppTheme.Orange), 0, 2);
        side.Controls.Add(BuildProjectCenterMetric("Total", $"{CalculateTotalVentaUf():N3} UF", AppTheme.Navy), 0, 3);

        var hint = new Label
        {
            Dock = DockStyle.Fill,
            Text = "El Centro de proyectos evita entrar a una pantalla cargada sin contexto. Desde aquí eliges cómo comenzar el presupuesto.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.TopLeft,
            BackColor = Color.Transparent,
            UseMnemonic = false
        };
        side.Controls.Add(hint, 0, 4);

        return card;
    }

    private Control BuildProjectCenterMetric(string label, string value, Color color)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = AppTheme.Pad(0, 4, 0, 4) };
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = value,
            ForeColor = color,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        });
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Text = label,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        });
        return panel;
    }

    private async Task LoadRecentProjectFromCenterAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            ShowToast("Proyecto no disponible", "El archivo reciente ya no existe en esa ruta.", ToastKind.Warning);
            return;
        }

        using var splash = new LoadingForm(Path.GetFileName(path));
        splash.Show(this);
        splash.BringToFront();

        try
        {
            if (path.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
                await LoadSQLiteWithProgressAsync(path, keepProjectPath: "", splash);
            else
                await LoadJsonWithProgressAsync(path, splash);

            await Task.Delay(160);
            splash.Close();
        }
        catch (Exception ex)
        {
            splash.Close();
            ReportHandledException(ex, "Abrir proyecto reciente", showUser: true);
        }
    }

    private void StartNewProjectWizardFromCenter()
    {
        using var wizard = new NewProjectWizardForm();
        if (wizard.ShowDialog(this) != DialogResult.OK) return;

        PushUndoPoint("Nuevo proyecto");
        ApplyOnboardingProject(wizard.Result);
        _prefs.OnboardingCompleted = true;
        _prefs.OnboardingVersion = CurrentOnboardingVersion;
        UserPreferencesStore.Save(_prefs);
        navigationPresenter.NavigateTo("Proyecto");
        RebuildCurrentPageAfterHistory();
        ShowToast("Proyecto creado", "Completa los datos del proyecto o importa el itemizado.", ToastKind.Success);
    }

    private void FocusRecentProjectList()
    {
        ShowToast("Últimos proyectos", "Haz doble clic sobre un proyecto reciente para abrirlo.", ToastKind.Info);
    }

    private decimal CalculateTotalVentaUf()
    {
        try
        {
            var snapshot = CreateProjectSnapshot();
            var result = budgetPresenter.Calculate(snapshot);
            return result.TotalVentaUf;
        }
        catch
        {
            return 0m;
        }
    }

    private static void DrawProjectCenterCard(Control card, Graphics g, Color accent)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 8);
        using var fill = new SolidBrush(AppTheme.Panel);
        using var border = new Pen(AppTheme.Border, 1f);
        using var accentPen = new Pen(accent, 4f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        g.DrawLine(accentPen, 0, 14, 0, card.Height - 14);
    }
}
