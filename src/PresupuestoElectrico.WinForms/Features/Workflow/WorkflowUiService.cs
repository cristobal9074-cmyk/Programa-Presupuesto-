using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class WorkflowUiService
{
    private readonly IProjectLifecycleShell _shell;

    internal WorkflowUiService(IProjectLifecycleShell shell) => _shell = shell;

    internal Control BuildWorkflowBar()
    {
        var summary = _shell.ShellOps.BuildCurrentFinalReviewSummary();
        var itemizado = _shell.ShellState.Session.Itemizado;
        int totalPartidas = itemizado.Count(x => !x.EsTitulo);
        int cubicadas = totalPartidas - summary.EmptyPartidas;
        int apuOk = totalPartidas - summary.MissingApus;
        var apuMode = BudgetSettings.ParseApuMode(_shell.ShellState.Session.Data.Proyecto?.ApuCostingMode);

        var steps = new List<WorkflowStepStatusRow>
        {
            new() { Step = "1 Proyecto",   NavPage = "Proyecto",
                    Status = string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectName) || _shell.ShellState.CurrentProjectName == "Proyecto sin nombre" ? "Pendiente" : "OK",
                    Detail = _shell.ShellOps.ProjectTitle() },
            new() { Step = "2 Itemizado",  NavPage = "Itemizado",
                    Status = totalPartidas > 0 ? "OK" : "Pendiente",
                    Detail = $"{totalPartidas:N0} partidas" },
            new() { Step = "3 Cubicación", NavPage = "Cubicacion",
                    Status = apuMode == BudgetApuMode.ApuManda
                        ? "Disponible"
                        : summary.EmptyPartidas == 0 && totalPartidas > 0 ? "OK" : "Revisar",
                    Detail = apuMode == BudgetApuMode.ApuManda
                        ? "Opcional en modo APU"
                        : $"{Math.Max(0, cubicadas):N0}/{totalPartidas:N0}" },
        };

        if (apuMode != BudgetApuMode.CubicacionManda)
        {
            string apuLabel = apuMode == BudgetApuMode.ApuManda ? "4 APU" : "4 APU+Cub.";
            steps.Add(new() { Step = apuLabel, NavPage = "HojaCosto",
                              Status = summary.MissingApus == 0 && totalPartidas > 0 ? "OK" : "Revisar",
                              Detail = $"{Math.Max(0, apuOk):N0}/{totalPartidas:N0}" });
        }

        steps.Add(new() { Step = "5 Revisión",  NavPage = "RevisionFinal",
                          Status = summary.ReadyToExport ? "OK" : "Bloqueado",
                          Detail = $"{summary.BlockingCount:N0} bloqueantes",
                          IsBlocked = !summary.ReadyToExport });
        steps.Add(new() { Step = "6 Exportar",  NavPage = "Exportar",
                          Status = summary.ReadyToExport ? "Disponible" : "Bloqueado",
                          Detail = summary.ReadyToExport ? "Listo" : "Corregir revisión",
                          IsBlocked = !summary.ReadyToExport });

        var bar = new WorkflowTimelineBar
        {
            Dock = DockStyle.Bottom,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        bar.SetSteps(steps);
        bar.StepClicked += step =>
        {
            if (!string.IsNullOrEmpty(step.NavPage)
                && NavigationPageCatalog.TryFromKey(step.NavPage, out NavigationPage target))
            {
                _shell.ShellNavigation.Navigate(target);
            }
        };

        return bar;
    }

    internal Control BuildPersistentAlertPanel(FinalReviewSummary summary, IEnumerable<BudgetInconsistencia>? motorErrors = null)
    {
        var errores = (motorErrors ?? Enumerable.Empty<BudgetInconsistencia>()).ToList();
        bool hasMotorErrors = errores.Count > 0;

        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceXS),
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = hasMotorErrors ? AppTheme.WarningSoft : (summary.ReadyToExport ? AppTheme.SuccessSoft : AppTheme.WarningSoft)
        };
        panel.Paint += (_, e) => _shell.ShellPresentation.DrawCard(panel, e.Graphics);

        string text;
        Color fg;
        if (hasMotorErrors)
        {
            var primer = errores[0];
            string extra = errores.Count > 1 ? $" (+{errores.Count - 1} más)" : "";
            text = $"⚠ Motor de cálculo: {primer.Detalle}{extra}";
            fg = AppTheme.Amber;
        }
        else if (summary.ReadyToExport)
        {
            text = "Oferta lista para exportar · sin bloqueantes";
            fg = AppTheme.Green;
        }
        else
        {
            text = $"Alertas de oferta: {summary.BlockingCount:N0} bloqueantes · {summary.CriticalCount:N0} críticos · {summary.WarningCount:N0} advertencias";
            fg = AppTheme.Red;
        }

        var lbl = new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = fg,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        var btn = _shell.ShellPresentation.ActionButton("Ver revisión final", AppTheme.Panel, AppTheme.Navy, 145);
        btn.Dock = DockStyle.Right;
        btn.Click += (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.RevisionFinal);

        panel.Controls.Add(lbl);
        panel.Controls.Add(btn);
        return panel;
    }

    internal void ShowWorkflowKanban()
    {
        EnsureDefaultPartidaWorkflow();
        var card = _shell.ShellPresentation.CleanCard("KANBAN DEL WORKFLOW", "Arrastra partidas entre Borrador / En revisión / Aprobado para cambiar el estado operativo");
        _shell.ShellLayout.Workspace.Controls.Add(card);
        var board = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        for (int i = 0; i < 3; i++) board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        card.Controls.Add(board);
        board.BringToFront();
        board.Controls.Add(BuildKanbanColumn(_shell.ShellOps.WorkflowDraft), 0, 0);
        board.Controls.Add(BuildKanbanColumn(_shell.ShellOps.WorkflowReview), 1, 0);
        board.Controls.Add(BuildKanbanColumn(_shell.ShellOps.WorkflowApproved), 2, 0);
    }

    internal bool WorkflowEquals(string a, string b)
        => string.Equals(NormalizePartidaWorkflow(a), NormalizePartidaWorkflow(b), StringComparison.OrdinalIgnoreCase);

    internal void EnsureDefaultPartidaWorkflow()
    {
        var itemizado = _shell.ShellState.Session.Itemizado;
        var workflow = _shell.ShellState.Session.PartidaWorkflow;
        foreach (var item in itemizado.Where(x => !x.EsTitulo))
        {
            if (workflow.Any(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase))) continue;
            workflow.Add(new PartidaWorkflowRow { ItemId = item.Id, Estado = _shell.ShellOps.WorkflowDraft, Responsable = _shell.ShellOps.UserDisplayName(), FechaCambio = AppClock.Now });
        }
        workflow.RemoveAll(x => !itemizado.Any(i => string.Equals(i.Id, x.ItemId, StringComparison.OrdinalIgnoreCase)));
    }

    internal void SetPartidaWorkflowState(string itemId, string estado, string origin)
    {
        EnsureDefaultPartidaWorkflow();
        var workflow = _shell.ShellState.Session.PartidaWorkflow;
        var wf = workflow.FirstOrDefault(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
        if (wf == null) return;
        string previous = wf.Estado;
        string next = NormalizePartidaWorkflow(estado);
        if (WorkflowEquals(previous, next)) return;
        wf.Estado = next;
        wf.Responsable = _shell.ShellOps.UserDisplayName();
        wf.FechaCambio = AppClock.Now;
        _shell.ShellState.Session.PartidaTimeline.Add(new PartidaChangeTimelineRow
        {
            ItemId = itemId,
            Fecha = AppClock.Now,
            Usuario = _shell.ShellOps.UserDisplayName(),
            Campo = "Workflow",
            ValorAnterior = previous,
            ValorNuevo = next,
            DeltaCostoUf = 0m,
            Origen = origin
        });
        _shell.ShellPersistence.MarkProjectDirty("project_info");
    }

    private Control BuildKanbanColumn(string estado)
    {
        var root = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.PanelSoft, Margin = AppTheme.Pad(AppTheme.SpaceSM), Padding = AppTheme.Pad(10) };
        root.Paint += (_, e) => _shell.ShellPresentation.DrawBorder(root, e.Graphics);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = root.BackColor };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(layout);
        var workflow = _shell.ShellState.Session.PartidaWorkflow;
        var itemizado = _shell.ShellState.Session.Itemizado;
        int count = workflow.Count(x => WorkflowEquals(x.Estado, estado));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"{estado.ToUpperInvariant()}  ·  {count}", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = WorkflowColor(estado), BackColor = root.BackColor, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var list = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = AppTheme.Panel, Font = AppTheme.Fonts.Table(), IntegralHeight = false, AllowDrop = true, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 54, Tag = estado };
        list.DrawItem += DrawKanbanItem;
        list.MouseDown += (s, e) => { if (list.SelectedItem is KanbanItem k) list.DoDragDrop(k.ItemId, DragDropEffects.Move); };
        list.DragEnter += (_, e) => { if (e.Data?.GetDataPresent(typeof(string)) == true) e.Effect = DragDropEffects.Move; };
        list.DragDrop += (_, e) =>
        {
            string id = Convert.ToString(e.Data?.GetData(typeof(string))) ?? "";
            if (string.IsNullOrWhiteSpace(id)) return;
            SetPartidaWorkflowState(id, estado, "Kanban");
            ShowWorkflowKanban();
        };
        foreach (var item in itemizado.Where(x => !x.EsTitulo))
        {
            var wf = workflow.FirstOrDefault(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            if (wf == null || !WorkflowEquals(wf.Estado, estado)) continue;
            list.Items.Add(new KanbanItem(item.Id, item.Item, item.Descripcion, item.Unidad, wf.Responsable));
        }
        layout.Controls.Add(list, 0, 1);
        return root;
    }

    private sealed record KanbanItem(string ItemId, string Item, string Descripcion, string Unidad, string Responsable)
    {
        public override string ToString() => $"{Item} · {Descripcion}";
    }

    private void DrawKanbanItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ListBox list || e.Index < 0 || e.Index >= list.Items.Count) return;
        var item = (KanbanItem)list.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using var b = new SolidBrush(selected ? AppTheme.InfoSoft : AppTheme.Panel);
        e.Graphics.FillRectangle(b, e.Bounds);
        var title = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + 6, e.Bounds.Width - 20, 18);
        var desc = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + 25, e.Bounds.Width - 20, 18);
        TextRenderer.DrawText(e.Graphics, $"{item.Item} · {item.Unidad}", AppTheme.Fonts.Table(FontStyle.Bold), title, AppTheme.TextDark, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, item.Descripcion, AppTheme.Fonts.Caption(), desc, AppTheme.Muted, TextFormatFlags.EndEllipsis);
    }

    private string NormalizePartidaWorkflow(string? estado)
    {
        string s = (estado ?? "").Trim().ToLowerInvariant();
        if (s.Contains("apro")) return _shell.ShellOps.WorkflowApproved;
        if (s.Contains("revi")) return _shell.ShellOps.WorkflowReview;
        return _shell.ShellOps.WorkflowDraft;
    }

    private Color WorkflowColor(WorkflowStepStatusRow step)
    {
        if (step.IsBlocked || string.Equals(step.Status, "Bloqueado", StringComparison.OrdinalIgnoreCase)) return AppTheme.Red;
        if (string.Equals(step.Status, "OK", StringComparison.OrdinalIgnoreCase) || string.Equals(step.Status, "Disponible", StringComparison.OrdinalIgnoreCase)) return AppTheme.Green;
        if (string.Equals(step.Status, "Revisar", StringComparison.OrdinalIgnoreCase)) return AppTheme.Orange;
        return AppTheme.Muted;
    }

    private Color WorkflowColor(string estado)
    {
        estado = NormalizePartidaWorkflow(estado);
        if (estado == _shell.ShellOps.WorkflowApproved) return AppTheme.Green;
        if (estado == _shell.ShellOps.WorkflowReview) return AppTheme.Orange;
        return AppTheme.Blue;
    }
}
