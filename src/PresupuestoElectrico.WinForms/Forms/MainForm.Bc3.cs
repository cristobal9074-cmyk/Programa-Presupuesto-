using System;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    // ─────────────────────────────────────────────────────────────────────
    // Hist.: intercambio FIEBDC-3 (.bc3) con Presto / Arquímedes / bancos
    // de precios. Accesible desde la paleta de comandos (Ctrl+K).
    // ─────────────────────────────────────────────────────────────────────

    private void ExportProjectToBc3WithDialog()
    {
        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar presupuesto a BC3 (FIEBDC-3)",
                Filter = "Archivo FIEBDC-3 (*.bc3)|*.bc3",
                FileName = SanitizeFileName($"{ProjectInfo.Nombre}.bc3")
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            Fiebdc3ProjectExchange.Export(projectSession.Data, dialog.FileName);
            ShowToast("Exportación BC3", $"Presupuesto exportado a {System.IO.Path.GetFileName(dialog.FileName)}", ToastKind.Success);
            status.Text = $"BC3 exportado · {dialog.FileName}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar BC3", showUser: true);
        }
    }

    private void ImportProjectFromBc3WithDialog()
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Importar presupuesto BC3 (FIEBDC-3)",
                Filter = "Archivo FIEBDC-3 (*.bc3)|*.bc3|Todos los archivos (*.*)|*.*"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var result = Fiebdc3ProjectExchange.Import(dialog.FileName);
            if (result.Itemizado.Count == 0)
            {
                MessageBox.Show(this,
                    "El archivo no contiene partidas importables." +
                    (result.Warnings.Count > 0 ? "\n\n" + string.Join("\n", result.Warnings.Take(8)) : ""),
                    "Importación BC3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var choice = MessageBox.Show(this,
                $"Se encontraron {result.Itemizado.Count} partidas/capítulos, {result.Materiales.Count} recursos " +
                $"y {result.Cubicacion.Count} líneas de descomposición en \"{result.ProjectName}\".\n\n" +
                "SÍ: reemplazar el presupuesto actual.\n" +
                "NO: agregar al final del presupuesto actual.",
                "Importación BC3", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (choice == DialogResult.Cancel) return;

            if (choice == DialogResult.Yes)
            {
                Itemizado.Clear();
                Cubicacion.Clear();
            }

            Itemizado.AddRange(result.Itemizado);
            Cubicacion.AddRange(result.Cubicacion);

            // Materiales: solo códigos nuevos, sin pisar el catálogo existente.
            var existing = new HashSet<string>(
                Materiales.Where(m => !string.IsNullOrWhiteSpace(m.Codigo)).Select(m => m.Codigo.Trim()),
                StringComparer.OrdinalIgnoreCase);
            int newMaterials = 0;
            foreach (var mat in result.Materiales)
            {
                if (!existing.Add(mat.Codigo)) continue;
                Materiales.Add(mat);
                newMaterials++;
            }

            MarkProjectDirty("itemizado", "materiales", "cubicacion");
            RebuildCurrentPageAfterHistory();

            string warningSuffix = result.Warnings.Count > 0 ? $" · {result.Warnings.Count} advertencias" : "";
            ShowToast("Importación BC3",
                $"{result.Itemizado.Count} partidas · {newMaterials} materiales nuevos · {result.Cubicacion.Count} líneas{warningSuffix}",
                ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar BC3", showUser: true);
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "presupuesto.bc3" : name;
    }
}
