using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private System.Windows.Forms.Timer? materialGridSearchDebounceTimer;
    private string pendingMaterialGridFilter = "";
    private bool pendingMaterialGridResetPage = true;

    private void ScheduleMaterialGridSearch(string filter, bool resetPage)
    {
        pendingMaterialGridFilter = (filter ?? "").Trim();
        pendingMaterialGridResetPage = resetPage;

        materialGridSearchDebounceTimer ??= new System.Windows.Forms.Timer { Interval = 180 };
        materialGridSearchDebounceTimer.Tick -= MaterialGridSearchDebounceTimer_Tick;
        materialGridSearchDebounceTimer.Tick += MaterialGridSearchDebounceTimer_Tick;
        materialGridSearchDebounceTimer.Stop();
        materialGridSearchDebounceTimer.Start();
    }

    private void MaterialGridSearchDebounceTimer_Tick(object? sender, EventArgs e)
    {
        materialGridSearchDebounceTimer?.Stop();
        LoadMaterialesGrid(pendingMaterialGridFilter, pendingMaterialGridResetPage);
    }

    private void FlushPendingMaterialGridSearch()
    {
        if (materialGridSearchDebounceTimer == null || !materialGridSearchDebounceTimer.Enabled) return;
        materialGridSearchDebounceTimer.Stop();
        LoadMaterialesGrid(pendingMaterialGridFilter, pendingMaterialGridResetPage);
    }
}
