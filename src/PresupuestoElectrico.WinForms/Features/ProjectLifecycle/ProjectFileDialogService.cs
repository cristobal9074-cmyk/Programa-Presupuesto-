using System.IO;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectFileDialogService
{
    private readonly MainForm _owner;

    internal ProjectFileDialogService(MainForm owner) => _owner = owner;

    internal const string OpenProjectFilter =
        "Base de datos SQLite (*.db;*.pepro.db)|*.db;*.pepro.db" +
        "|Proyecto JSON (*.pepro;*.json)|*.pepro;*.json" +
        "|Todos los archivos (*.*)|*.*";

    internal string? PromptOpenProjectPath()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Cargar proyecto",
            Filter = OpenProjectFilter,
            Multiselect = false
        };

        return dialog.ShowDialog(_owner) == DialogResult.OK
            ? dialog.FileName
            : null;
    }

    internal string? PromptSaveProjectPath(string defaultFileName)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Guardar proyecto",
            Filter = "Base de datos SQLite (*.db)|*.db",
            FileName = defaultFileName,
            OverwritePrompt = true
        };

        return dialog.ShowDialog(_owner) == DialogResult.OK
            ? dialog.FileName
            : null;
    }

    internal string? PromptExportJsonPath(string defaultFileName)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar proyecto como JSON",
            Filter = "Proyecto Presupuesto PRO (*.pepro)|*.pepro|JSON (*.json)|*.json",
            FileName = defaultFileName,
            OverwritePrompt = true
        };

        return dialog.ShowDialog(_owner) == DialogResult.OK
            ? dialog.FileName
            : null;
    }
}
