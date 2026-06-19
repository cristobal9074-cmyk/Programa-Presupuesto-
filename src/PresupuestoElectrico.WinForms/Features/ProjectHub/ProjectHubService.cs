using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectHubService
{
    private readonly MainForm _shell;
    private Panel? _projectSwitcherFlyout;

    internal ProjectHubService(MainForm shell) => _shell = shell;

    internal void PopulateProjectCenter(Control host)
    {
        _shell.ShellPresentation.CloseAllToasts();
        host.Controls.Clear();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(28, 24, 28, 22)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));
        host.Controls.Add(root);

        root.Controls.Add(BuildProjectCenterHeader(), 0, 0);
        root.Controls.Add(BuildProjectCenterActions(), 0, 1);
        root.Controls.Add(BuildProjectCenterRecentPanel(), 0, 2);

        _shell.ShellLayout.Status.Text = "Centro de proyectos listo.";
    }

    internal void ShowProjectSwitcherFlyout()
    {
        try
        {
            if (_projectSwitcherFlyout != null && !_projectSwitcherFlyout.IsDisposed)
            {
                _projectSwitcherFlyout.Dispose();
                _projectSwitcherFlyout = null;
                return;
            }

            var recents = _shell.ShellOps.GetRecentFiles().Where(File.Exists).Take(8).ToList();

            int flyoutWidth = 420;
            int rowH = 64;
            int headerH = 52;
            int footerH = 48;
            int contentH = recents.Count > 0 ? recents.Count * rowH : 72;
            int flyoutHeight = headerH + contentH + footerH;

            var titleBar = _shell.ShellLayout.AppTitleBar;
            int topOffset = titleBar != null && !titleBar.IsDisposed ? titleBar.Height : 0;

            var panel = new Panel
            {
                Width = flyoutWidth,
                Height = flyoutHeight,
                Left = _shell.ShellLayout.ClientSize.Width - flyoutWidth,
                Top = topOffset,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = AppTheme.Panel,
                Padding = new Padding(0)
            };
            panel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var shadow = new SolidBrush(Color.FromArgb(AppTheme.IsDarkMode ? 100 : 32, Color.Black));
                e.Graphics.FillRectangle(shadow, 0, 0, 8, panel.Height);
                using var pen = new Pen(AppTheme.BorderSoft);
                e.Graphics.DrawLine(pen, 0, 0, 0, panel.Height);
                e.Graphics.DrawLine(pen, 0, panel.Height - 1, panel.Width, panel.Height - 1);
            };

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = headerH,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.PanelSoft,
                Padding = AppTheme.Pad(16, 0, 8, 0)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            header.Paint += (_, e) =>
            {
                using var pen = new Pen(AppTheme.Border);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "Proyectos recientes",
                Font = AppTheme.Fonts.Title(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            }, 0, 0);

            var close = new Label
            {
                Dock = DockStyle.Fill,
                Text = "×",
                Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                ForeColor = AppTheme.Muted,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent
            };
            close.Click += (_, _) =>
            {
                _projectSwitcherFlyout?.Dispose();
                _projectSwitcherFlyout = null;
            };
            close.MouseEnter += (_, _) => close.ForeColor = AppTheme.Red;
            close.MouseLeave += (_, _) => close.ForeColor = AppTheme.Muted;
            header.Controls.Add(close, 1, 0);

            var listHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Panel,
                AutoScroll = false
            };

            if (recents.Count == 0)
            {
                listHost.Controls.Add(new Label
                {
                    Dock = DockStyle.Fill,
                    Text = "Sin proyectos recientes",
                    Font = AppTheme.Fonts.Body(),
                    ForeColor = AppTheme.Muted,
                    TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = Color.Transparent,
                    Padding = AppTheme.Pad(0)
                });
            }
            else
            {
                int y = 0;
                foreach (string path in recents)
                {
                    listHost.Controls.Add(BuildRecentProjectRow(path, rowH, y));
                    y += rowH;
                }
            }

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = footerH,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = AppTheme.Pad(8, 6, 8, 6),
                BackColor = AppTheme.PanelSoft
            };
            footer.Paint += (_, e) =>
            {
                using var pen = new Pen(AppTheme.Border);
                e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            var btnAbrir = new ModernActionButton
            {
                Text = "Abrir proyecto…",
                Width = 140,
                Height = AppTheme.Metrics.ButtonHeight,
                Font = AppTheme.Fonts.Table(FontStyle.Bold),
                Margin = AppTheme.Pad(4, 2, 0, 2)
            };
            btnAbrir.Configure(AppTheme.Navy, Color.White, AppTheme.Navy,
                AppTheme.Blue, AppTheme.Blue, Color.FromArgb(0, 65, 135), ghost: false);
            btnAbrir.Click += (_, _) =>
            {
                _projectSwitcherFlyout?.Dispose();
                _projectSwitcherFlyout = null;
                _shell.ShellOps.LoadProjectWithDialog();
            };

            var btnNuevo = new ModernActionButton
            {
                Text = "Nuevo",
                Width = 80,
                Height = AppTheme.Metrics.ButtonHeight,
                Font = AppTheme.Fonts.Table(FontStyle.Bold),
                Margin = AppTheme.Pad(4, 2, 0, 2)
            };
            btnNuevo.Configure(AppTheme.Panel, AppTheme.Navy, AppTheme.Border,
                AppTheme.PanelSoft, AppTheme.Blue, Color.FromArgb(226, 238, 252), ghost: true);
            btnNuevo.Click += (_, _) =>
            {
                _projectSwitcherFlyout?.Dispose();
                _projectSwitcherFlyout = null;
                StartNewProjectWizardFromCenter();
            };

            footer.Controls.Add(btnAbrir);
            footer.Controls.Add(btnNuevo);

            panel.Controls.Add(listHost);
            panel.Controls.Add(footer);
            panel.Controls.Add(header);

            _shell.ShellLayout.Controls.Add(panel);
            panel.BringToFront();
            _projectSwitcherFlyout = panel;

            void CloseOnClick(object? s, EventArgs _)
            {
                if (_projectSwitcherFlyout == null || _projectSwitcherFlyout.IsDisposed) return;
                var pt = _shell.PointToClient(Control.MousePosition);
                if (!_projectSwitcherFlyout.Bounds.Contains(pt))
                {
                    _projectSwitcherFlyout.Dispose();
                    _projectSwitcherFlyout = null;
                    _shell.MouseDown -= CloseOnClick;
                }
            }
            _shell.MouseDown += CloseOnClick;
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Selector de proyectos", showUser: false);
        }
    }

    internal void EnsureProjectWorkspaceShell() => _shell.ShellNavigation.EnsureProjectWorkspaceShell();

    internal async Task LoadProjectWithProgressAsync()
    {
        string path;
        bool isSQLite;

        using (var dialog = new OpenFileDialog
        {
            Title = "Cargar proyecto",
            Filter = "Base de datos SQLite (*.db;*.pepro.db)|*.db;*.pepro.db" +
                     "|Proyecto JSON (*.pepro;*.json)|*.pepro;*.json" +
                     "|Todos los archivos (*.*)|*.*",
            Multiselect = false
        })
        {
            if (dialog.ShowDialog(_shell) != DialogResult.OK) return;
            path = dialog.FileName;
            isSQLite = path.EndsWith(".db", StringComparison.OrdinalIgnoreCase);
        }

        string fileName = Path.GetFileName(path);

        using var splash = new LoadingForm(fileName);
        splash.Show(_shell);
        splash.BringToFront();

        try
        {
            if (isSQLite)
                await LoadSQLiteWithProgressAsync(path, keepProjectPath: "", splash);
            else
                await LoadJsonWithProgressAsync(path, splash);
        }
        catch (Exception ex)
        {
            splash.Close();
            _shell.ShellPresentation.ReportHandledException(ex, "Cargar proyecto", showUser: true);
            return;
        }

        await Task.Delay(200);
        splash.Close();
    }

    internal async Task LoadRecentProjectFromCenterAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            _shell.ShellPresentation.ShowToast("Proyecto no disponible", "El archivo reciente ya no existe en esa ruta.", ToastKind.Warning);
            return;
        }

        using var splash = new LoadingForm(Path.GetFileName(path));
        splash.Show(_shell);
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
            _shell.ShellPresentation.ReportHandledException(ex, "Abrir proyecto reciente", showUser: true);
        }
    }

    internal void StartNewProjectWizardFromCenter()
    {
        using var wizard = new NewProjectWizardForm();
        if (wizard.ShowDialog(_shell) != DialogResult.OK) return;

        _shell.ShellOps.PushUndoPoint("Nuevo proyecto");
        _shell.ShellOps.ApplyOnboardingProject(wizard.Result);
        _shell.ShellOps.MarkOnboardingCompleted();
        _shell.ShellOps.SaveUserPreferences();
        _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Proyecto);
        _shell.ShellNavigation.RebuildCurrentPageAfterHistory();
        _shell.ShellPresentation.ShowToast("Proyecto creado", "Completa los datos del proyecto o importa el itemizado.", ToastKind.Success);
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

        grid.Controls.Add(BuildProjectCenterActionCard("Nuevo proyecto", "Crear presupuesto desde asistente", "Completa cliente, obra, moneda e item inicial.", AppTheme.Blue, StartNewProjectWizardFromCenter), 0, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Abrir proyecto", "Cargar .pepro o SQLite", "Continúa un presupuesto existente sin buscar en menús.", AppTheme.Navy, () => _ = LoadProjectWithProgressAsync()), 1, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Últimos proyectos", "Ver accesos recientes", "Abre rápido archivos usados recientemente.", AppTheme.Green, FocusRecentProjectList), 2, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Plantillas", "Biblioteca de partidas", "Gestiona plantillas reutilizables para cubicación.", AppTheme.Orange, () => _shell.ShellNavigation.Navigate(NavigationPage.Plantillas)), 3, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Base de precios", "Materiales y tarifas", "Importa, revisa o busca códigos de materiales.", Color.FromArgb(90, 72, 166), () => _shell.ShellNavigation.Navigate(NavigationPage.Buscador)), 4, 0);
        grid.Controls.Add(BuildProjectCenterActionCard("Importar Excel", "Itemizado de constructora", "Pega o carga partidas para iniciar el flujo.", AppTheme.Red, _shell.ShellOps.ImportItemizadoFromExcel), 5, 0);

        return grid;
    }

    private Control BuildProjectCenterActionCard(string title, string eyebrow, string detail, Color accent, Action action)
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0, 0, 10, 0),
            Padding = AppTheme.Pad(12),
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
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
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
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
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
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        }, 0, 2);

        var button = _shell.ShellPresentation.ActionButton("Abrir", AppTheme.Panel, AppTheme.Navy, 84);
        button.Dock = DockStyle.Left;
        button.Click += (_, _) => action();
        layout.Controls.Add(button, 0, 3);

        return card;
    }

    private Control BuildProjectCenterRecentPanel()
    {
        var card = _shell.ShellPresentation.CleanCard("Últimos proyectos", "Accesos recientes y estado actual del presupuesto");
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

        foreach (string path in _shell.ShellOps.GetRecentFiles().Where(File.Exists).Take(8))
        {
            var info = new FileInfo(path);
            int row = list.Rows.Add(Path.GetFileNameWithoutExtension(path), path, info.LastWriteTime.ToString("dd-MM-yyyy HH:mm"));
            list.Rows[row].Tag = path;
        }

        list.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && list.Rows[e.RowIndex].Tag is string recentPath)
                _ = LoadRecentProjectFromCenterAsync(recentPath);
        };
        layout.Controls.Add(list, 0, 0);
        _shell.ShellPresentation.UpdateGridEmptyState(list, "ProjectCenterRecent", "Sin proyectos recientes", "Crea o abre un presupuesto para fijarlo aquí.", "Abrir proyecto", () => _ = LoadProjectWithProgressAsync(), forceVisible: list.Rows.Count == 0);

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

        side.Controls.Add(BuildProjectCenterMetric("Estado actual", _shell.ShellState.CurrentBudgetStatus, AppTheme.Green), 0, 0);
        side.Controls.Add(BuildProjectCenterMetric("Partidas", _shell.ShellState.ItemizadoNonTitleCount.ToString("N0"), AppTheme.Blue), 0, 1);
        side.Controls.Add(BuildProjectCenterMetric("Materiales", _shell.ShellState.MaterialesCount.ToString("N0"), AppTheme.Orange), 0, 2);
        side.Controls.Add(BuildProjectCenterMetric("Total", $"{_shell.ShellOps.CalculateTotalVentaUf():N3} UF", AppTheme.Navy), 0, 3);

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

    private static Control BuildProjectCenterMetric(string label, string value, Color color)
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

    private Control BuildRecentProjectRow(string path, int rowH, int top)
    {
        bool isActive = string.Equals(path, _shell.ShellPersistence.CurrentSQLiteDatabasePath, StringComparison.OrdinalIgnoreCase);
        bool hover = false;

        var row = new Panel
        {
            Left = 0,
            Top = top,
            Width = 420,
            Height = rowH,
            BackColor = isActive ? AppTheme.InfoSoft : AppTheme.Panel,
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        row.Paint += (_, e) =>
        {
            e.Graphics.Clear(hover ? AppTheme.InfoSoft : (isActive ? AppTheme.InfoSoft : AppTheme.Panel));
            if (isActive)
            {
                using var bar = new SolidBrush(AppTheme.Blue);
                e.Graphics.FillRectangle(bar, 0, 0, 3, row.Height);
            }
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
        };

        string name = Path.GetFileNameWithoutExtension(path);
        string dir = Path.GetDirectoryName(path) ?? "";
        var info = new FileInfo(path);

        var nameLabel = new Label
        {
            Text = name + (isActive ? "  ·  activo" : ""),
            ForeColor = isActive ? AppTheme.Blue : AppTheme.TextDark,
            Font = isActive ? AppTheme.Fonts.Body(FontStyle.Bold) : AppTheme.Fonts.Body(),
            AutoSize = false,
            TextAlign = ContentAlignment.BottomLeft,
            Left = 16, Top = 10, Width = 380, Height = 22,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        };
        var pathLabel = new Label
        {
            Text = $"{dir}  ·  {info.LastWriteTime:dd-MM-yyyy HH:mm}",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            AutoSize = false,
            TextAlign = ContentAlignment.TopLeft,
            Left = 16, Top = 34, Width = 380, Height = 18,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            UseMnemonic = false
        };

        row.Controls.Add(nameLabel);
        row.Controls.Add(pathLabel);

        void Enter(object? _, EventArgs __) { hover = true; row.Invalidate(); }
        void Leave(object? _, EventArgs __) { hover = false; row.Invalidate(); }

        foreach (Control c in new Control[] { row, nameLabel, pathLabel })
        {
            c.MouseEnter += Enter;
            c.MouseLeave += Leave;
        }

        void OpenProject(object? _, EventArgs __)
        {
            if (isActive) return;
            _projectSwitcherFlyout?.Dispose();
            _projectSwitcherFlyout = null;
            _ = LoadRecentProjectFromCenterAsync(path);
        }
        row.Click += OpenProject;
        nameLabel.Click += OpenProject;
        pathLabel.Click += OpenProject;

        return row;
    }

    private async Task LoadJsonWithProgressAsync(string path, LoadingForm splash)
    {
        var progress = MakeProgress(splash);

        progress.Report((5f, "Leyendo archivo…"));
        string json = await Task.Run(() => File.ReadAllText(path, System.Text.Encoding.UTF8));

        progress.Report((20f, "Deserializando proyecto…"));
        ProjectFileData data = await Task.Run(() =>
        {
            var opts = _shell.ShellOps.ProjectJsonOptions();
            return JsonSerializer.Deserialize<ProjectFileData>(json, opts)
                   ?? throw new InvalidOperationException("El archivo no contiene un proyecto válido.");
        });

        progress.Report((55f, $"Cargando {data.Materiales?.Count ?? 0} materiales…"));
        await Task.Delay(1);
        _shell.ShellOps.ApplyProjectSnapshot(data);

        progress.Report((75f, "Reconstruyendo interfaz…"));
        await Task.Delay(1);
        _shell.ShellState.CurrentProjectPath = path;
        _shell.ShellOps.AddRecentFile(path);
        _shell.ShellOps.SaveUserPreferences();
        _shell.ShellPersistence.MarkProjectSaved();

        progress.Report((85f, "Verificando autoguardado…"));
        bool restoredAutoSave = _shell.ShellPersistence.OfferRestoreAutosaveForProject(path);
        bool restoredSQLite = !restoredAutoSave && await _shell.ShellPersistence.OfferRestoreSQLiteForProjectAsync(path);

        progress.Report((92f, "Construyendo vistas…"));
        await Task.Delay(1);
        EnsureProjectWorkspaceShell();
        _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Dashboard);
        _shell.ShellNavigation.ClearWorkspaceControls();
        _shell.ShellLayout.UpdateCustomTitleBarState();
        _shell.ShellNavigation.BuildPageHeader();
        _shell.ShellNavigation.BuildSidebar();
        _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);

        progress.Report((97f, "Sincronizando base de datos…"));
        await Task.Delay(1);
        _shell.ShellPersistence.QueueAllSQLiteScopes();
        await _shell.ShellPersistence.PersistProjectToSQLiteAsync("proyecto cargado", force: true);

        progress.Report((100f, "¡Listo!"));

        _shell.ShellLayout.Status.Text = restoredAutoSave
            ? $"Proyecto cargado con autoguardado recuperado: {Path.GetFileName(path)}"
            : restoredSQLite
                ? $"Proyecto cargado con SQLite recuperado: {Path.GetFileName(path)}"
                : $"Proyecto cargado: {Path.GetFileName(path)}";
    }

    private async Task LoadSQLiteWithProgressAsync(string databasePath, string? keepProjectPath, LoadingForm splash)
    {
        var progress = MakeProgress(splash);

        progress.Report((10f, "Conectando base de datos…"));
        ProjectFileData data = await Task.Run(
            () => _shell.ShellPersistence.LoadSQLiteSnapshotWithBackupFallback(databasePath));

        progress.Report((55f, $"Cargando {data.Materiales?.Count ?? 0} materiales…"));
        await Task.Delay(1);
        _shell.ShellOps.ApplyProjectSnapshot(data);

        progress.Report((70f, "Aplicando datos de cubicación…"));
        await Task.Delay(1);
        _shell.ShellState.CurrentProjectPath = keepProjectPath ?? "";
        _shell.ShellPersistence.SetCurrentSQLiteDatabasePath(databasePath);
        _shell.ShellOps.AddRecentFile(databasePath);
        _shell.ShellOps.SaveUserPreferences();

        try
        {
            _shell.ShellPersistence.SetLastSQLiteSaveAt(_shell.ShellPersistence.GetCachedSQLiteLastSavedAt(databasePath));
        }
        catch
        {
            _shell.ShellPersistence.SetLastSQLiteSaveAt(File.Exists(databasePath)
                ? File.GetLastWriteTime(databasePath)
                : DateTime.MinValue);
        }

        _shell.ShellPersistence.ClearSQLiteDirtyScopes();

        progress.Report((85f, "Construyendo vistas…"));
        await Task.Delay(1);
        _shell.ShellPersistence.MarkProjectDirty();
        EnsureProjectWorkspaceShell();
        _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Dashboard);
        _shell.ShellNavigation.ClearWorkspaceControls();
        _shell.ShellLayout.UpdateCustomTitleBarState();
        _shell.ShellNavigation.BuildPageHeader();
        _shell.ShellNavigation.BuildSidebar();
        _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);

        progress.Report((100f, "¡Listo!"));
        _shell.ShellPersistence.UpdateSQLiteStatusBar("recuperado", databasePath);
        _shell.ShellLayout.Status.Text = $"Proyecto SQLite cargado: {Path.GetFileName(databasePath)}";
    }

    private void FocusRecentProjectList()
    {
        _shell.ShellPresentation.ShowToast("Últimos proyectos", "Haz doble clic sobre un proyecto reciente para abrirlo.", ToastKind.Info);
    }

    private static void BindClickRecursive(Control root, EventHandler handler)
    {
        root.Click += handler;
        foreach (Control child in root.Controls)
            BindClickRecursive(child, handler);
    }

    private static void DrawProjectCenterCard(Control card, Graphics g, Color accent)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 8);
        using var fill = new SolidBrush(AppTheme.Panel);
        using var border = new Pen(AppTheme.Border, 1f);
        using var accentPen = new Pen(accent, 4f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        g.DrawLine(accentPen, 0, 14, 0, card.Height - 14);
    }

    private static IProgress<(float Pct, string Step)> MakeProgress(LoadingForm splash)
    {
        return new Progress<(float Pct, string Step)>(t =>
        {
            if (!splash.IsDisposed)
                splash.Report(t.Pct, t.Step);
        });
    }
}
