using System.IO;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectFileDialogService
{
    private readonly IWin32Window _owner;

    internal ProjectFileDialogService(IWin32Window owner) => _owner = owner;

    internal const string OpenProjectFilter =
        "Proyecto Presupuesto Eléctrico PRO (*.pepro)|*.pepro" +
        "|Base de datos SQLite — legado (*.db;*.pepro.db)|*.db;*.pepro.db" +
        "|JSON — diagnóstico (*.json)|*.json" +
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
            Filter = "Proyecto Presupuesto Eléctrico PRO (*.pepro)|*.pepro",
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
            Filter = "JSON (*.json)|*.json",
            FileName = defaultFileName,
            OverwritePrompt = true
        };

        return dialog.ShowDialog(_owner) == DialogResult.OK
            ? dialog.FileName
            : null;
    }
}
