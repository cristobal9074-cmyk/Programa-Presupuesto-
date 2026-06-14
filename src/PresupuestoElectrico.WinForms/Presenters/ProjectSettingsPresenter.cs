namespace PresupuestoElectrico;

public sealed class ProjectSettingsPresenter
{
    public BudgetSettings ToBudgetSettings(ProjectFileData data) => BudgetSettings.FromProject(data.Proyecto);

    public string NormalizeStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return "Borrador";
        var value = status.Trim();
        return value is "Borrador" or "En revisión" or "Enviado" or "Aprobado" or "Rechazado" or "Adjudicado" or "Perdido" or "Anulado"
            ? value
            : "Borrador";
    }
}
