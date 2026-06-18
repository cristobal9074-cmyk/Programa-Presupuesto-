namespace PresupuestoElectrico;

public interface IDialogService
{
    bool Confirm(string title, string message);
    void ShowError(string title, string message);
    void ShowInfo(string title, string message);
    string? Prompt(string title, string message, string defaultValue = "");
}
