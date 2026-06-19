using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class ApuWorkspacePage
{
    private sealed class ApuLaborBindings
    {
        public Panel Host = null!;
        public TextBox FactorAltura = null!;
        public CheckBox Nocturno = null!;
        public TextBox RecargoNocturno = null!;
        public CheckBox EdificioOperacion = null!;
        public TextBox RecargoOperacion = null!;
        public ComboBox Dificultad = null!;
        public TextBox Repetitividad = null!;
        public TextBox HorasExtraPct = null!;
        public TextBox RecargoHoraExtra = null!;
        public ComboBox Ubicacion = null!;
        public TextBox FactorUbicacion = null!;
        public TextBox CondicionesEspeciales = null!;
        public TextBox FactorCondiciones = null!;
        public TextBox HorasJornada = null!;
        public TextBox DiasSemana = null!;
        public TextBox DiasEstimados = null!;
        public TextBox RendEstimado = null!;
        public TextBox RendReal = null!;
        public Label FactorResumen = null!;
        public Label DesviacionResumen = null!;
    }

    private (Panel Host, ApuLaborBindings Bindings) BuildApuLaborTab(ApuRow apu)
    {
        apu.CondicionesLaborales ??= new ApuCondicionesLaboralesRow();
        ApuLaborEngine.SyncCalendarioFromProject(apu.CondicionesLaborales, Project.LaborDaySettings);
        ApuLaborEngine.EnsureRendimientoEstimado(apu);

        var c = apu.CondicionesLaborales;
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 6,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(8)
        };
        for (int i = 0; i < 4; i++) panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        for (int i = 0; i < 6; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(52)));

        var bindings = new ApuLaborBindings
        {
            FactorAltura = ApuText(c.FactorAlturaPct),
            Nocturno = new CheckBox { Text = "Trabajo nocturno", Dock = DockStyle.Fill, Checked = c.TrabajoNocturno, Font = AppTheme.Fonts.BodySmall() },
            RecargoNocturno = ApuText(c.RecargoNocturnoPct),
            EdificioOperacion = new CheckBox { Text = "Edificio en operación", Dock = DockStyle.Fill, Checked = c.EdificioEnOperacion, Font = AppTheme.Fonts.BodySmall() },
            RecargoOperacion = ApuText(c.RecargoOperacionPct),
            Dificultad = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.BodySmall() },
            Repetitividad = ApuText(c.FactorRepetitividadPct),
            HorasExtraPct = ApuText(c.HorasExtraordinariasPct),
            RecargoHoraExtra = ApuText(c.RecargoHoraExtraPct),
            Ubicacion = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.BodySmall() },
            FactorUbicacion = ApuText(c.FactorUbicacionPct),
            CondicionesEspeciales = ApuText(c.CondicionesEspeciales),
            FactorCondiciones = ApuText(c.FactorCondicionesEspecialesPct),
            HorasJornada = ApuText(c.HorasPorJornada),
            DiasSemana = ApuText(c.DiasPorSemana),
            DiasEstimados = ApuText(c.DiasEstimados),
            RendEstimado = ApuText(c.RendimientoEstimadoHH),
            RendReal = ApuText(c.RendimientoRealHH),
            FactorResumen = new Label { Dock = DockStyle.Fill, Font = AppTheme.Fonts.BodySmall(FontStyle.Bold), ForeColor = AppTheme.Navy, TextAlign = ContentAlignment.MiddleLeft },
            DesviacionResumen = new Label { Dock = DockStyle.Fill, Font = AppTheme.Fonts.BodySmall(), ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleLeft }
        };

        bindings.Dificultad.Items.AddRange(ApuNivelDificultad.All);
        bindings.Dificultad.SelectedItem = ApuNivelDificultad.All.Contains(c.NivelDificultad) ? c.NivelDificultad : ApuNivelDificultad.Normal;
        bindings.Ubicacion.Items.AddRange(ApuUbicacionLabor.All);
        bindings.Ubicacion.SelectedItem = ApuUbicacionLabor.All.Contains(c.Ubicacion) ? c.Ubicacion : ApuUbicacionLabor.Interior;

        AddApuField(panel, "Factor altura %", bindings.FactorAltura, 0, 0);
        AddApuField(panel, "Recargo nocturno %", bindings.RecargoNocturno, 1, 0);
        AddApuField(panel, "Recargo operación %", bindings.RecargoOperacion, 2, 0);
        AddApuField(panel, "Repetitividad %", bindings.Repetitividad, 3, 0);
        panel.Controls.Add(bindings.Nocturno, 0, 1);
        panel.Controls.Add(bindings.EdificioOperacion, 1, 1);
        AddApuField(panel, "HH extra % del total", bindings.HorasExtraPct, 2, 1);
        AddApuField(panel, "Recargo HH extra %", bindings.RecargoHoraExtra, 3, 1);
        AddApuField(panel, "Ubicación", bindings.Ubicacion, 0, 2);
        AddApuField(panel, "Factor ubicación %", bindings.FactorUbicacion, 1, 2);
        AddApuField(panel, "Dificultad", bindings.Dificultad, 2, 2);
        AddApuField(panel, "Factor cond. esp. %", bindings.FactorCondiciones, 3, 2);
        AddApuField(panel, "Condiciones especiales", bindings.CondicionesEspeciales, 0, 3);
        panel.SetColumnSpan(bindings.CondicionesEspeciales.Parent!, 2);
        AddApuField(panel, "Horas/jornada", bindings.HorasJornada, 2, 3);
        AddApuField(panel, "Días/semana", bindings.DiasSemana, 3, 3);
        AddApuField(panel, "Días estimados", bindings.DiasEstimados, 0, 4);
        AddApuField(panel, "HH estimadas", bindings.RendEstimado, 1, 4);
        AddApuField(panel, "HH reales", bindings.RendReal, 2, 4);
        AddApuField(panel, "Factor MO aplicado", bindings.FactorResumen, 3, 4);
        AddApuField(panel, "Desviación rendimiento", bindings.DesviacionResumen, 0, 5);
        panel.SetColumnSpan(bindings.DesviacionResumen.Parent!, 3);

        void RefreshLaborSummary()
        {
            var tmp = new ApuRow { CondicionesLaborales = new ApuCondicionesLaboralesRow() };
            ReadLaborBindings(bindings, tmp);
            decimal factor = ApuLaborEngine.FactorCompuesto(tmp.CondicionesLaborales);
            bindings.FactorResumen.Text = factor.ToString("0.###", CultureInfo.CurrentCulture);
            var desv = ApuLaborEngine.DesviacionRendimientoPct(tmp.CondicionesLaborales);
            bindings.DesviacionResumen.Text = desv.HasValue
                ? $"{desv.Value:0.#}% (est. {tmp.CondicionesLaborales.RendimientoEstimadoHH:0.###} vs real {tmp.CondicionesLaborales.RendimientoRealHH:0.###})"
                : "Sin comparación (complete HH estimadas y reales)";
            bindings.DesviacionResumen.ForeColor = ApuLaborEngine.RequiereRevisionRendimiento(tmp.CondicionesLaborales)
                ? AppTheme.Orange
                : AppTheme.Muted;
        }

        foreach (Control ctrl in panel.Controls)
        {
            if (ctrl is Panel p && p.Controls.Count > 0 && p.Controls[0] is TextBox tb)
                tb.TextChanged += (_, _) => RefreshLaborSummary();
        }
        bindings.Nocturno.CheckedChanged += (_, _) => RefreshLaborSummary();
        bindings.EdificioOperacion.CheckedChanged += (_, _) => RefreshLaborSummary();
        bindings.Dificultad.SelectedIndexChanged += (_, _) => RefreshLaborSummary();
        bindings.Ubicacion.SelectedIndexChanged += (_, _) => RefreshLaborSummary();
        RefreshLaborSummary();

        bindings.Host = panel;
        return (panel, bindings);
    }

    private void ReadLaborBindings(ApuLaborBindings b, ApuRow apu)
    {
        var c = apu.CondicionesLaborales ??= new ApuCondicionesLaboralesRow();
        c.FactorAlturaPct = ParseDecimalSafe(b.FactorAltura.Text, 0m);
        c.TrabajoNocturno = b.Nocturno.Checked;
        c.RecargoNocturnoPct = ParseDecimalSafe(b.RecargoNocturno.Text, 25m);
        c.EdificioEnOperacion = b.EdificioOperacion.Checked;
        c.RecargoOperacionPct = ParseDecimalSafe(b.RecargoOperacion.Text, 20m);
        c.NivelDificultad = Convert.ToString(b.Dificultad.SelectedItem) ?? ApuNivelDificultad.Normal;
        c.FactorRepetitividadPct = ParseDecimalSafe(b.Repetitividad.Text, 0m);
        c.HorasExtraordinariasPct = ParseDecimalSafe(b.HorasExtraPct.Text, 0m);
        c.RecargoHoraExtraPct = ParseDecimalSafe(b.RecargoHoraExtra.Text, 50m);
        c.Ubicacion = Convert.ToString(b.Ubicacion.SelectedItem) ?? ApuUbicacionLabor.Interior;
        c.FactorUbicacionPct = ParseDecimalSafe(b.FactorUbicacion.Text, 0m);
        c.CondicionesEspeciales = b.CondicionesEspeciales.Text.Trim();
        c.FactorCondicionesEspecialesPct = ParseDecimalSafe(b.FactorCondiciones.Text, 0m);
        c.HorasPorJornada = ParseDecimalSafe(b.HorasJornada.Text, 8m);
        c.DiasPorSemana = ParseDecimalSafe(b.DiasSemana.Text, 5m);
        c.DiasEstimados = ParseDecimalSafe(b.DiasEstimados.Text, 0m);
        c.RendimientoEstimadoHH = ParseDecimalSafe(b.RendEstimado.Text, 0m);
        c.RendimientoRealHH = ParseDecimalSafe(b.RendReal.Text, 0m);
    }
}
