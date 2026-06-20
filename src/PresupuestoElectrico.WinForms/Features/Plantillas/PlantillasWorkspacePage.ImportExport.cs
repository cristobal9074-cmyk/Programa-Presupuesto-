using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class PlantillasWorkspacePage
{
    private sealed class TemplateLibraryFile
    {
        public string Format { get; set; } = "PresupuestoElectrico.TemplateLibrary";
        public int Version { get; set; } = 1;
        public DateTime ExportedAt { get; set; } = AppClock.Now;
        public string SourceProject { get; set; } = "";
        public string SourceClient { get; set; } = "";
        public List<TemplateRow> Plantillas { get; set; } = new();
    }

    private async Task ExportTemplatesWithDialog()
    {
        try
        {
            if (Plantillas.Count == 0)
            {
                _deps.Host.ShowToast("Exportar plantillas", "No hay plantillas para exportar.", ToastKind.Info);
                return;
            }

            using var dialog = new SaveFileDialog
            {
                Title = "Exportar plantillas",
                Filter = "Biblioteca de plantillas JSON (*.json)|*.json|Biblioteca de plantillas Excel (*.xlsx)|*.xlsx",
                FileName = SafeFileName($"Plantillas_{_deps.Session.ProjectInfo.Nombre}") + ".json",
                OverwritePrompt = true,
                AddExtension = true,
                DefaultExt = "json"
            };

            if (dialog.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return;

            string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            var templatesSnapshot = Plantillas.Select(CloneTemplate).ToList();
            string sourceProject = _deps.Session.ProjectInfo.Nombre;
            string sourceClient = _deps.Session.ProjectInfo.Cliente;

            if (ext == ".xlsx")
                await Task.Run(() => _deps.Services.TemplateSpreadsheet.Export(dialog.FileName, templatesSnapshot, sourceProject, sourceClient));
            else
                await Task.Run(() => ExportTemplatesToJson(dialog.FileName, templatesSnapshot, sourceProject, sourceClient));

            _deps.Host.SetStatus($"Plantillas exportadas: {Path.GetFileName(dialog.FileName)}");
            _deps.Host.ShowToast("Plantillas exportadas", $"Cantidad: {Plantillas.Count:N0}", ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.Host.ReportError(ex, "Exportar plantillas");
        }
    }

    private void ImportTemplatesWithDialog()
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Importar plantillas",
                Filter = "Biblioteca de plantillas (*.json;*.xlsx;*.pepro)|*.json;*.xlsx;*.pepro|JSON / Proyecto (*.json;*.pepro)|*.json;*.pepro|Excel (*.xlsx)|*.xlsx|Todos los archivos (*.*)|*.*",
                Multiselect = false
            };

            if (dialog.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return;

            List<TemplateRow> imported = ImportTemplatesFromFile(dialog.FileName);
            imported = NormalizeImportedTemplates(imported);

            if (imported.Count == 0)
            {
                _deps.Host.ShowToast("Importar plantillas", "No encontré plantillas válidas en el archivo seleccionado.", ToastKind.Warning);
                return;
            }

            DialogResult mode = DialogResult.Yes;
            if (Plantillas.Count > 0)
            {
                mode = MessageBox.Show(
                    $"Se encontraron {imported.Count:N0} plantillas en el archivo.\n\n" +
                    "Sí = fusionar/actualizar con las plantillas actuales.\n" +
                    "No = reemplazar TODAS las plantillas actuales.\n" +
                    "Cancelar = no importar.",
                    "Importar plantillas",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (mode == DialogResult.Cancel) return;
            }

            _deps.Host.PushUndoPoint("Importar plantillas");

            int added = 0;
            int updated = 0;

            if (mode == DialogResult.No)
            {
                Plantillas.Clear();
                foreach (var tpl in imported)
                    Plantillas.Add(CloneTemplate(tpl));
                added = Plantillas.Count;
            }
            else
            {
                foreach (var tpl in imported)
                {
                    var existing = Plantillas.FirstOrDefault(p =>
                        string.Equals((p.Nombre ?? "").Trim(), (tpl.Nombre ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

                    if (existing == null)
                    {
                        Plantillas.Add(CloneTemplate(tpl));
                        added++;
                    }
                    else
                    {
                        existing.Descripcion = tpl.Descripcion;
                        existing.UnidadBase = tpl.UnidadBase;
                        existing.Keywords = tpl.Keywords;
                        existing.Area = tpl.Area;
                        existing.Items = tpl.Items.Select(CloneTemplateItem).ToList();
                        updated++;
                    }
                }
            }

            currentTemplate = imported.FirstOrDefault()?.Nombre ?? Plantillas.FirstOrDefault()?.Nombre ?? "";
            _deps.OnTemplateChanged(currentTemplate);
            LoadPlantillasGrid();
            SelectTemplateRowByName(currentTemplate);
            LoadPlantillaItemsByName(currentTemplate);

            _deps.Host.SetStatus($"Plantillas importadas · +{added:N0} / act. {updated:N0}");
            string warning = BuildImportedTemplateWarning(imported);
            _deps.Host.ShowToast(
                string.IsNullOrWhiteSpace(warning) ? "Plantillas importadas" : "Plantillas importadas con observaciones",
                $"Agregadas: {added:N0} · Actualizadas: {updated:N0}",
                string.IsNullOrWhiteSpace(warning) ? ToastKind.Success : ToastKind.Warning);
        }
        catch (Exception ex)
        {
            _deps.Host.ReportError(ex, "Importar plantillas");
        }
    }

    private void ExportTemplatesToJson(string path, IReadOnlyList<TemplateRow> templates, string sourceProject, string sourceClient)
    {
        var file = new TemplateLibraryFile
        {
            ExportedAt = AppClock.Now,
            SourceProject = sourceProject,
            SourceClient = sourceClient,
            Plantillas = templates.Select(CloneTemplate).ToList()
        };

        string json = JsonSerializer.Serialize(file, ProjectJsonOptions());
        File.WriteAllText(path, json, Encoding.UTF8);
    }

    private List<TemplateRow> ImportTemplatesFromFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".xlsx") return _deps.Services.TemplateSpreadsheet.Import(path);
        return ImportTemplatesFromJson(path);
    }

    private List<TemplateRow> ImportTemplatesFromJson(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        var options = ProjectJsonOptions();

        try
        {
            var library = JsonSerializer.Deserialize<TemplateLibraryFile>(json, options);
            if (library?.Plantillas != null && library.Plantillas.Count > 0)
                return library.Plantillas;
        }
        catch { }

        try
        {
            var project = JsonSerializer.Deserialize<ProjectFileData>(json, options);
            if (project?.Plantillas != null && project.Plantillas.Count > 0)
                return project.Plantillas;
        }
        catch { }

        try
        {
            var direct = JsonSerializer.Deserialize<List<TemplateRow>>(json, options);
            if (direct != null && direct.Count > 0)
                return direct;
        }
        catch { }

        throw new InvalidDataException("El archivo JSON no contiene una biblioteca de plantillas válida.");
    }

    private static string DefaultIfBlank(string value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private List<TemplateRow> NormalizeImportedTemplates(IEnumerable<TemplateRow>? templates)
    {
        var output = new List<TemplateRow>();
        if (templates == null) return output;

        foreach (var source in templates)
        {
            if (source == null) continue;
            string name = (source.Nombre ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) continue;

            var tpl = new TemplateRow
            {
                Nombre = name,
                Descripcion = (source.Descripcion ?? "").Trim(),
                UnidadBase = DefaultIfBlank(source.UnidadBase, "ML"),
                Area = DefaultIfBlank(source.Area, "General"),
                Keywords = (source.Keywords ?? "").Trim(),
                Items = new List<TemplateItemRow>()
            };

            foreach (var item in source.Items ?? new List<TemplateItemRow>())
            {
                var clone = CloneTemplateItem(item);
                clone.Clase = DefaultIfBlank(clone.Clase, "MATERIAL").ToUpperInvariant();
                clone.Codigo = (clone.Codigo ?? "").Trim();
                clone.SubPlantilla = (clone.SubPlantilla ?? "").Trim();
                clone.Tipo = DefaultIfBlank(clone.Tipo, clone.Clase == "PLANTILLA" ? "TPL" : "MAT").ToUpperInvariant();

                if (clone.Clase == "PLANTILLA" || clone.Tipo == "TPL" || !string.IsNullOrWhiteSpace(clone.SubPlantilla))
                {
                    clone.Clase = "PLANTILLA";
                    clone.Tipo = "TPL";
                    if (string.IsNullOrWhiteSpace(clone.SubPlantilla)) clone.SubPlantilla = clone.Codigo;
                    if (string.IsNullOrWhiteSpace(clone.Codigo)) clone.Codigo = clone.SubPlantilla;
                }

                if (string.IsNullOrWhiteSpace(clone.Codigo) && string.IsNullOrWhiteSpace(clone.SubPlantilla))
                    continue;

                if (clone.Factor <= 0m) clone.Factor = 1m;
                if (clone.Minimo < 0m) clone.Minimo = 0m;
                tpl.Items.Add(clone);
            }

            output.Add(tpl);
        }

        return output
            .GroupBy(x => x.Nombre.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last())
            .OrderBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private TemplateRow CloneTemplate(TemplateRow tpl)
        => new TemplateRow
        {
            Nombre = tpl.Nombre,
            Descripcion = tpl.Descripcion,
            UnidadBase = tpl.UnidadBase,
            Keywords = tpl.Keywords,
            Area = tpl.Area,
            Items = (tpl.Items ?? new List<TemplateItemRow>()).Select(CloneTemplateItem).ToList()
        };

    private string BuildImportedTemplateWarning(List<TemplateRow> imported)
    {
        var names = new HashSet<string>(Plantillas.Select(p => (p.Nombre ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
        var missing = imported
            .SelectMany(t => (t.Items ?? new List<TemplateItemRow>()).Where(IsTemplateReference).Select(TemplateReferenceName))
            .Where(x => !string.IsNullOrWhiteSpace(x) && !names.Contains(x.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        if (missing.Count == 0) return "";
        return "Hay sub-plantillas referenciadas que no existen en la biblioteca actual: " + string.Join(", ", missing) + ".";
    }

    private static int FindColumn(List<string> headers, params string[] names)
        => ItemizadoImportParser.FindColumn(headers, names);

    private static string HeaderKey(string value)
        => ItemizadoImportParser.HeaderKey(value);

    private static JsonSerializerOptions ProjectJsonOptions()
    {
        return new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    private static string SafeFileName(string name)
        => AppTextValidator.MakeSafeFileName(name, "Proyecto", 80);
}
