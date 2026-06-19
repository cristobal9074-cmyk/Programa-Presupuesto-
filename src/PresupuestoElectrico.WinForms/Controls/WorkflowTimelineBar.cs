using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: flujo de trabajo interactivo tipo timeline/Gantt compacto.
/// Reemplaza labels planos por pasos clickeables con línea de progreso, iconografía y detalle contextual.
/// </summary>
public sealed class WorkflowTimelineBar : Control
{
    private readonly List<WorkflowStepStatusRow> steps = new();
    private readonly ToolTip tooltip = new() { AutomaticDelay = 250, AutoPopDelay = 7000 };
    private int hoverIndex = -1;

    public event Action<WorkflowStepStatusRow>? StepClicked;

    public WorkflowTimelineBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Height = 48;
        Cursor = Cursors.Hand;
        BackColor = AppTheme.Panel;
        MouseMove += (_, e) => SetHover(HitTest(e.Location));
        MouseLeave += (_, _) => SetHover(-1);
        MouseClick += (_, e) =>
        {
            int i = HitTest(e.Location);
            if (i >= 0 && i < steps.Count)
                StepClicked?.Invoke(steps[i]);
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Height = Dpi(48);
    }

    private int Dpi(int px) => Math.Max(px, (int)(px * DeviceDpi / 96f));

    public void SetSteps(IEnumerable<WorkflowStepStatusRow> items)
    {
        steps.Clear();
        if (items != null) steps.AddRange(items);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var bg = new SolidBrush(AppTheme.Panel);
        g.FillRectangle(bg, ClientRectangle);

        if (steps.Count == 0)
        {
            TextRenderer.DrawText(g, "Workflow sin datos", AppTheme.Fonts.Table(), ClientRectangle, AppTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        int pad = Dpi(28);
        int cy = Height / 2;
        int left = pad;
        int right = Width - pad;
        int segment = steps.Count <= 1 ? 0 : Math.Max(1, (right - left) / (steps.Count - 1));

        using var basePen = new Pen(AppTheme.BorderSoft, 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(basePen, left, cy, right, cy);

        int okCount = steps.TakeWhile(IsCompleteStep).Count();
        if (okCount > 1)
        {
            using var progressPen = new Pen(AppTheme.Green, 3F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(progressPen, left, cy, left + segment * (okCount - 1), cy);
        }

        int rNormal = Dpi(10);
        int rHover = Dpi(12);
        int labelOffset = Dpi(13);
        int labelHeight = Dpi(18);

        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            int x = steps.Count == 1 ? Width / 2 : left + segment * i;
            bool hover = i == hoverIndex;
            Color color = StepColor(step);
            int radius = hover ? rHover : rNormal;
            var circle = new Rectangle(x - radius, cy - radius, radius * 2, radius * 2);
            using var shadow = new SolidBrush(AppTheme.WithAlpha(Color.Black, hover ? 42 : 18));
            g.FillEllipse(shadow, Rectangle.Inflate(circle, 2, 2));
            using var fill = new SolidBrush(AppTheme.Panel);
            using var border = new Pen(color, hover ? 3F : 2.2F);
            g.FillEllipse(fill, circle);
            g.DrawEllipse(border, circle);

            string icon = StepIcon(step);
            TextRenderer.DrawText(g, icon, AppTheme.Fonts.Body(FontStyle.Bold), circle, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            string label = ShortLabel(step.Step);
            var textRect = new Rectangle(x - 50, cy + labelOffset, 100, labelHeight);
            TextRenderer.DrawText(g, label, AppTheme.Fonts.Micro(FontStyle.Bold), textRect, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private int HitTest(Point p)
    {
        if (steps.Count == 0) return -1;
        int pad = Dpi(28);
        int left = pad;
        int right = Width - pad;
        int segment = steps.Count <= 1 ? 0 : Math.Max(1, (right - left) / (steps.Count - 1));
        int cy = Height / 2;
        int hitRadius = Dpi(24);
        for (int i = 0; i < steps.Count; i++)
        {
            int x = steps.Count == 1 ? Width / 2 : left + segment * i;
            if (Math.Abs(p.X - x) <= hitRadius && Math.Abs(p.Y - cy) <= Dpi(22)) return i;
        }
        return -1;
    }

    private void SetHover(int index)
    {
        if (hoverIndex == index) return;
        hoverIndex = index;
        string tip = index >= 0 && index < steps.Count ? $"{steps[index].Step} · {steps[index].Status}\n{steps[index].Detail}" : string.Empty;
        tooltip.SetToolTip(this, tip);
        Invalidate();
    }

    private static bool IsCompleteStep(WorkflowStepStatusRow step)
        => string.Equals(step.Status, "OK", StringComparison.OrdinalIgnoreCase)
           || string.Equals(step.Status, "Disponible", StringComparison.OrdinalIgnoreCase);

    private static Color StepColor(WorkflowStepStatusRow step)
    {
        if (step.IsBlocked || string.Equals(step.Status, "Bloqueado", StringComparison.OrdinalIgnoreCase)) return AppTheme.Red;
        if (IsCompleteStep(step)) return AppTheme.Green;
        if (string.Equals(step.Status, "Revisar", StringComparison.OrdinalIgnoreCase)) return AppTheme.Amber;
        return AppTheme.Muted;
    }

    private static string StepIcon(WorkflowStepStatusRow step)
    {
        if (step.IsBlocked || string.Equals(step.Status, "Bloqueado", StringComparison.OrdinalIgnoreCase)) return "✕";
        if (IsCompleteStep(step)) return "✓";
        if (string.Equals(step.Status, "Revisar", StringComparison.OrdinalIgnoreCase)) return "!";
        return "•";
    }

    private static string ShortLabel(string step)
    {
        int idx = step.IndexOf(' ');
        return idx >= 0 && idx + 1 < step.Length ? step[(idx + 1)..] : step;
    }
}
