using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Panel? projectSwitcherFlyout = null;

    internal void ShowProjectSwitcherFlyout()
    {
        try
        {
            if (projectSwitcherFlyout != null && !projectSwitcherFlyout.IsDisposed)
            {
                projectSwitcherFlyout.Dispose();
                projectSwitcherFlyout = null;
                return;
            }

            var recents = GetRecentFiles().Where(File.Exists).Take(8).ToList();

            int flyoutWidth = 420;
            int rowH = 64;
            int headerH = 52;
            int footerH = 48;
            int contentH = recents.Count > 0 ? recents.Count * rowH : 72;
            int flyoutHeight = headerH + contentH + footerH;

            int topOffset = appTitleBar != null && !appTitleBar.IsDisposed ? appTitleBar.Height : 0;

            var panel = new Panel
            {
                Width = flyoutWidth,
                Height = flyoutHeight,
                Left = ClientSize.Width - flyoutWidth,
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

            // ─── Encabezado ───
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
                projectSwitcherFlyout?.Dispose();
                projectSwitcherFlyout = null;
            };
            close.MouseEnter += (_, _) => close.ForeColor = AppTheme.Red;
            close.MouseLeave += (_, _) => close.ForeColor = AppTheme.Muted;
            header.Controls.Add(close, 1, 0);

            // ─── Lista de proyectos ───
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

            // ─── Pie con acciones ───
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
                projectSwitcherFlyout?.Dispose();
                projectSwitcherFlyout = null;
                LoadProjectWithDialog();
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
                projectSwitcherFlyout?.Dispose();
                projectSwitcherFlyout = null;
                StartNewProjectWizardFromCenter();
            };

            footer.Controls.Add(btnAbrir);
            footer.Controls.Add(btnNuevo);

            panel.Controls.Add(listHost);
            panel.Controls.Add(footer);
            panel.Controls.Add(header);

            Controls.Add(panel);
            panel.BringToFront();
            projectSwitcherFlyout = panel;

            // Cierra si el usuario hace clic fuera del flyout.
            void CloseOnClick(object? s, EventArgs _)
            {
                if (projectSwitcherFlyout == null || projectSwitcherFlyout.IsDisposed) return;
                var pt = PointToClient(MousePosition);
                if (!projectSwitcherFlyout.Bounds.Contains(pt))
                {
                    projectSwitcherFlyout.Dispose();
                    projectSwitcherFlyout = null;
                    MouseDown -= CloseOnClick;
                }
            }
            MouseDown += CloseOnClick;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Selector de proyectos", showUser: false);
        }
    }

    private Control BuildRecentProjectRow(string path, int rowH, int top)
    {
        bool isActive = string.Equals(path, currentSQLiteDatabasePath, StringComparison.OrdinalIgnoreCase);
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
            projectSwitcherFlyout?.Dispose();
            projectSwitcherFlyout = null;
            _ = LoadRecentProjectFromCenterAsync(path);
        }
        row.Click += OpenProject;
        nameLabel.Click += OpenProject;
        pathLabel.Click += OpenProject;

        return row;
    }
}
