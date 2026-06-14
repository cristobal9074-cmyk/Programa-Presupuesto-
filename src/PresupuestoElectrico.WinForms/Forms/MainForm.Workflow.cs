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

        var steps = new List<WorkflowStepStatusRow>
        {
            new() { Step = "1 Proyecto", Status = string.IsNullOrWhiteSpace(currentProjectName) || currentProjectName == "Proyecto sin nombre" ? "Pendiente" : "OK", Detail = ProjectTitle() },
            new() { Step = "2 Itemizado", Status = totalPartidas > 0 ? "OK" : "Pendiente", Detail = $"{totalPartidas:N0} partidas" },
            new() { Step = "3 Cubicación", Status = summary.EmptyPartidas == 0 && totalPartidas > 0 ? "OK" : "Revisar", Detail = $"{Math.Max(0, cubicadas):N0}/{totalPartidas:N0}" },
            new() { Step = "4 APU", Status = summary.MissingApus == 0 && totalPartidas > 0 ? "OK" : "Revisar", Detail = $"{Math.Max(0, apuOk):N0}/{totalPartidas:N0}" },
            new() { Step = "5 Revisión", Status = summary.ReadyToExport ? "OK" : "Bloqueado", Detail = $"{summary.BlockingCount:N0} bloqueantes", IsBlocked = !summary.ReadyToExport },
            new() { Step = "6 Exportar", Status = summary.ReadyToExport ? "Disponible" : "Bloqueado", Detail = summary.ReadyToExport ? "Listo" : "Corregir revisión", IsBlocked = !summary.ReadyToExport }
        };

        var bar = new WorkflowTimelineBar
        {
            Dock = DockStyle.Bottom,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        bar.SetSteps(steps);
        bar.StepClicked += step => NavigateWorkflowStep(step.Step);

        return bar;
    }

    private Color WorkflowColor(WorkflowStepStatusRow step)
    {
        if (step.IsBlocked || string.Equals(step.Status, "Bloqueado", StringComparison.OrdinalIgnoreCase)) return AppTheme.Red;
        if (string.Equals(step.Status, "OK", StringComparison.OrdinalIgnoreCase) || string.Equals(step.Status, "Disponible", StringComparison.OrdinalIgnoreCase)) return AppTheme.Green;
        if (string.Equals(step.Status, "Revisar", StringComparison.OrdinalIgnoreCase)) return AppTheme.Orange;
        return AppTheme.Muted;
    }

    private void NavigateWorkflowStep(string step)
    {
        if (step.StartsWith("1")) Navigate("Proyecto");
        else if (step.StartsWith("2")) Navigate("Itemizado");
        else if (step.StartsWith("3")) Navigate("Cubicacion");
        else if (step.StartsWith("4")) Navigate("HojaCosto");
        else if (step.StartsWith("5")) Navigate("RevisionFinal");
        else if (step.StartsWith("6")) Navigate("Exportar");
    }

    private Control BuildPersistentAlertPanel(FinalReviewSummary summary)
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceXS),
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = summary.ReadyToExport ? AppTheme.SuccessSoft : AppTheme.WarningSoft
        };
        panel.Paint += (_, e) => DrawCard(panel, e.Graphics);

        string text = summary.ReadyToExport
            ? "Oferta lista para exportar · sin bloqueantes"
            : $"Alertas de oferta: {summary.BlockingCount:N0} bloqueantes · {summary.CriticalCount:N0} críticos · {summary.WarningCount:N0} advertencias";

        var lbl = new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = summary.ReadyToExport ? AppTheme.Green : AppTheme.Red,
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
}
