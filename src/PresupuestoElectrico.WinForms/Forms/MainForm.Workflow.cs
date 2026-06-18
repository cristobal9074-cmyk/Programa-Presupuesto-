using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Control BuildWorkflowBar()
    {
        var summary = BuildCurrentFinalReviewSummary();
        int totalPartidas = Itemizado.Count(x => !x.EsTitulo);
        int cubicadas = totalPartidas - summary.EmptyPartidas;
        int apuOk = totalPartidas - summary.MissingApus;
        var apuMode = BudgetSettings.ParseApuMode(projectSession.Data.Proyecto?.ApuCostingMode);

        var steps = new List<WorkflowStepStatusRow>
        {
            new() { Step = "1 Proyecto",   NavPage = "Proyecto",
                    Status = string.IsNullOrWhiteSpace(currentProjectName) || currentProjectName == "Proyecto sin nombre" ? "Pendiente" : "OK",
                    Detail = ProjectTitle() },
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
        bar.StepClicked += step => { if (!string.IsNullOrEmpty(step.NavPage)) Navigate(step.NavPage); };

        return bar;
    }

    private Color WorkflowColor(WorkflowStepStatusRow step)
    {
        if (step.IsBlocked || string.Equals(step.Status, "Bloqueado", StringComparison.OrdinalIgnoreCase)) return AppTheme.Red;
        if (string.Equals(step.Status, "OK", StringComparison.OrdinalIgnoreCase) || string.Equals(step.Status, "Disponible", StringComparison.OrdinalIgnoreCase)) return AppTheme.Green;
        if (string.Equals(step.Status, "Revisar", StringComparison.OrdinalIgnoreCase)) return AppTheme.Orange;
        return AppTheme.Muted;
    }

    private Control BuildPersistentAlertPanel(FinalReviewSummary summary, IEnumerable<BudgetInconsistencia>? motorErrors = null)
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
        panel.Paint += (_, e) => DrawCard(panel, e.Graphics);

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
        var btn = ActionButton("Ver revisión final", Color.White, AppTheme.Navy, 145);
        btn.Dock = DockStyle.Right;
        btn.Click += (_, _) => Navigate("RevisionFinal");

        panel.Controls.Add(lbl);
        panel.Controls.Add(btn);
        return panel;
    }

    // ── Kanban de workflow ───────────────────────────────────────────────────

    private void ShowWorkflowKanban()
    {
        EnsureDefaultPartidaWorkflow();
        var card = CleanCard("KANBAN DEL WORKFLOW", "Arrastra partidas entre Borrador / En revisión / Aprobado para cambiar el estado operativo");
        workspace.Controls.Add(card);
        var board = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        for (int i = 0; i < 3; i++) board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        card.Controls.Add(board);
        board.BringToFront();
        board.Controls.Add(BuildKanbanColumn(WorkflowDraft), 0, 0);
        board.Controls.Add(BuildKanbanColumn(WorkflowReview), 1, 0);
        board.Controls.Add(BuildKanbanColumn(WorkflowApproved), 2, 0);
    }

    private Control BuildKanbanColumn(string estado)
    {
        var root = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(248, 250, 253), Margin = AppTheme.Pad(AppTheme.SpaceSM), Padding = AppTheme.Pad(10) };
        root.Paint += (_, e) => DrawBorder(root, e.Graphics);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = root.BackColor };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(layout);
        int count = PartidaWorkflow.Count(x => WorkflowEquals(x.Estado, estado));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"{estado.ToUpperInvariant()}  ·  {count}", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = WorkflowColor(estado), BackColor = root.BackColor, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var list = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = AppTheme.Fonts.Table(), IntegralHeight = false, AllowDrop = true, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 54, Tag = estado };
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
        foreach (var item in Itemizado.Where(x => !x.EsTitulo))
        {
            var wf = PartidaWorkflow.FirstOrDefault(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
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
        using var b = new SolidBrush(selected ? Color.FromArgb(229, 241, 255) : Color.White);
        e.Graphics.FillRectangle(b, e.Bounds);
        var title = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + 6, e.Bounds.Width - 20, 18);
        var desc = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + 25, e.Bounds.Width - 20, 18);
        TextRenderer.DrawText(e.Graphics, $"{item.Item} · {item.Unidad}", AppTheme.Fonts.Table(FontStyle.Bold), title, AppTheme.TextDark, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, item.Descripcion, AppTheme.Fonts.Caption(), desc, AppTheme.Muted, TextFormatFlags.EndEllipsis);
    }

    private void EnsureDefaultPartidaWorkflow()
    {
        foreach (var item in Itemizado.Where(x => !x.EsTitulo))
        {
            if (PartidaWorkflow.Any(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase))) continue;
            PartidaWorkflow.Add(new PartidaWorkflowRow { ItemId = item.Id, Estado = WorkflowDraft, Responsable = UserDisplayName(), FechaCambio = DateTime.Now });
        }
        PartidaWorkflow.RemoveAll(x => !Itemizado.Any(i => string.Equals(i.Id, x.ItemId, StringComparison.OrdinalIgnoreCase)));
    }

    private bool WorkflowEquals(string a, string b) => string.Equals(NormalizePartidaWorkflow(a), NormalizePartidaWorkflow(b), StringComparison.OrdinalIgnoreCase);

    private string NormalizePartidaWorkflow(string? estado)
    {
        string s = (estado ?? "").Trim().ToLowerInvariant();
        if (s.Contains("apro")) return WorkflowApproved;
        if (s.Contains("revi")) return WorkflowReview;
        return WorkflowDraft;
    }

    private Color WorkflowColor(string estado)
    {
        estado = NormalizePartidaWorkflow(estado);
        if (estado == WorkflowApproved) return AppTheme.Green;
        if (estado == WorkflowReview) return AppTheme.Orange;
        return AppTheme.Blue;
    }

    private void SetPartidaWorkflowState(string itemId, string estado, string origin)
    {
        EnsureDefaultPartidaWorkflow();
        var wf = PartidaWorkflow.FirstOrDefault(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
        if (wf == null) return;
        string previous = wf.Estado;
        string next = NormalizePartidaWorkflow(estado);
        if (WorkflowEquals(previous, next)) return;
        wf.Estado = next;
        wf.Responsable = UserDisplayName();
        wf.FechaCambio = DateTime.Now;
        PartidaTimeline.Add(new PartidaChangeTimelineRow
        {
            ItemId = itemId,
            Fecha = DateTime.Now,
            Usuario = UserDisplayName(),
            Campo = "Workflow",
            ValorAnterior = previous,
            ValorNuevo = next,
            DeltaCostoUf = 0m,
            Origen = origin
        });
        MarkProjectDirty("project_info");
    }
}
