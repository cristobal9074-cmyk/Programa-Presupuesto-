using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private sealed class TemplateLibraryFile
    {
        public string Format { get; set; } = "PresupuestoElectrico.TemplateLibrary";
        public int Version { get; set; } = 1;
        public DateTime ExportedAt { get; set; } = DateTime.Now;
        public string SourceProject { get; set; } = "";
        public string SourceClient { get; set; } = "";
        public List<TemplateRow> Plantillas { get; set; } = new();
    }

    private async void ExportTemplatesWithDialog()
    {
        try
        {
            if (Plantillas.Count == 0)
            {
                ShowToast("Exportar plantillas", "No hay plantillas para exportar.", ToastKind.Info);
                return;
            }

            using var dialog = new SaveFileDialog
            {
                Title = "Exportar plantillas",
                Filter = "Biblioteca de plantillas JSON (*.json)|*.json|Biblioteca de plantillas Excel (*.xlsx)|*.xlsx",
                FileName = SafeFileName($"Plantillas_{ProjectTitle()}") + ".json",
                OverwritePrompt = true,
                AddExtension = true,
                DefaultExt = "json"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            SaveCurrentUiStateSafe();
            string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();

            var templatesSnapshot = Plantillas.Select(CloneTemplate).ToList();
            string sourceProject = ProjectTitle();
            string sourceClient = currentClientName;
            using (BeginBusyOperation("Exportando biblioteca de plantillas..."))
            {
                if (ext == ".xlsx")
                    await RunBackgroundAsync("Exportar plantillas XLSX", () => ExportTemplatesToXlsx(dialog.FileName, templatesSnapshot, sourceProject, sourceClient), showProgressDialog: true);
                else
                    await RunBackgroundAsync("Exportar plantillas JSON", () => ExportTemplatesToJson(dialog.FileName, templatesSnapshot, sourceProject, sourceClient), showProgressDialog: true);
            }

            status.Text = $"Plantillas exportadas: {Path.GetFileName(dialog.FileName)}";
            ShowToast("Plantillas exportadas", $"Cantidad: {Plantillas.Count:N0}", ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar plantillas", showUser: true);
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

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            List<TemplateRow> imported = ImportTemplatesFromFile(dialog.FileName);
            imported = NormalizeImportedTemplates(imported);

            if (imported.Count == 0)
            {
                ShowToast("Importar plantillas", "No encontré plantillas válidas en el archivo seleccionado.", ToastKind.Warning);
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

            PushUndoPoint("Importar plantillas");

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
            LoadPlantillasGrid();
            SelectTemplateRowByName(currentTemplate);
            LoadPlantillaItemsByName(currentTemplate);
            MarkProjectDirty("Plantillas");

            status.Text = $"Plantillas importadas · +{added:N0} / act. {updated:N0}";
            string warning = BuildImportedTemplateWarning(imported);
            ShowToast(
                string.IsNullOrWhiteSpace(warning) ? "Plantillas importadas" : "Plantillas importadas con observaciones",
                $"Agregadas: {added:N0} · Actualizadas: {updated:N0}",
                string.IsNullOrWhiteSpace(warning) ? ToastKind.Success : ToastKind.Warning);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar plantillas", showUser: true);
        }
    }

    private void ExportTemplatesToJson(string path)
    {
        ExportTemplatesToJson(path, Plantillas.Select(CloneTemplate).ToList(), ProjectTitle(), currentClientName);
    }

    private void ExportTemplatesToJson(string path, IReadOnlyList<TemplateRow> templates, string sourceProject, string sourceClient)
    {
        var file = new TemplateLibraryFile
        {
            ExportedAt = DateTime.Now,
            SourceProject = sourceProject,
            SourceClient = sourceClient,
            Plantillas = templates.Select(CloneTemplate).ToList()
        };

        string json = JsonSerializer.Serialize(file, ProjectJsonOptions());
        File.WriteAllText(path, json, Encoding.UTF8);
    }

    private void ExportTemplatesToXlsx(string path)
    {
        ExportTemplatesToXlsx(path, Plantillas.Select(CloneTemplate).ToList(), ProjectTitle(), currentClientName);
    }

    private void ExportTemplatesToXlsx(string path, IReadOnlyList<TemplateRow> templates, string sourceProject, string sourceClient)
    {
        using var wb = new XLWorkbook();

        var wsTpl = wb.Worksheets.Add("Plantillas");
        string[] tplHeaders = { "Nombre", "Descripcion", "UnidadBase", "Area", "Keywords", "Componentes" };
        for (int c = 0; c < tplHeaders.Length; c++)
            wsTpl.Cell(1, c + 1).Value = tplHeaders[c];

        int r = 2;
        foreach (var tpl in templates.OrderBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase))
        {
            wsTpl.Cell(r, 1).Value = tpl.Nombre;
            wsTpl.Cell(r, 2).Value = tpl.Descripcion;
            wsTpl.Cell(r, 3).Value = tpl.UnidadBase;
            wsTpl.Cell(r, 4).Value = tpl.Area;
            wsTpl.Cell(r, 5).Value = tpl.Keywords;
            wsTpl.Cell(r, 6).Value = tpl.Items.Count;
            r++;
        }
        FormatTemplateWorksheet(wsTpl, tplHeaders.Length);

        var wsItems = wb.Worksheets.Add("Componentes");
        string[] itemHeaders = { "Plantilla", "Clase", "Codigo", "SubPlantilla", "Tipo", "Factor", "Minimo" };
        for (int c = 0; c < itemHeaders.Length; c++)
            wsItems.Cell(1, c + 1).Value = itemHeaders[c];

        r = 2;
        foreach (var tpl in templates.OrderBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var item in tpl.Items)
            {
                wsItems.Cell(r, 1).Value = tpl.Nombre;
                wsItems.Cell(r, 2).Value = string.IsNullOrWhiteSpace(item.Clase) ? "MATERIAL" : item.Clase;
                wsItems.Cell(r, 3).Value = item.Codigo;
                wsItems.Cell(r, 4).Value = item.SubPlantilla;
                wsItems.Cell(r, 5).Value = item.Tipo;
                wsItems.Cell(r, 6).SetValue(D(item.Factor));
                wsItems.Cell(r, 7).SetValue(D(item.Minimo));
                r++;
            }
        }
        FormatTemplateWorksheet(wsItems, itemHeaders.Length);
        wsItems.Column(6).Style.NumberFormat.Format = "#,##0.000";
        wsItems.Column(7).Style.NumberFormat.Format = "#,##0.00";

        var wsInfo = wb.Worksheets.Add("Info");
        wsInfo.Cell(1, 1).Value = "Formato";
        wsInfo.Cell(1, 2).Value = "PresupuestoElectrico.TemplateLibrary";
        wsInfo.Cell(2, 1).Value = "Version";
        wsInfo.Cell(2, 2).Value = 1;
        wsInfo.Cell(3, 1).Value = "Proyecto origen";
        wsInfo.Cell(3, 2).Value = sourceProject;
        wsInfo.Cell(4, 1).Value = "Cliente origen";
        wsInfo.Cell(4, 2).Value = sourceClient;
        wsInfo.Cell(5, 1).Value = "Exportado";
        wsInfo.Cell(5, 2).Value = DateTime.Now;
        FormatTemplateWorksheet(wsInfo, 2);

        wb.SaveAs(path);
    }

    private void FormatTemplateWorksheet(IXLWorksheet ws, int headerColumns)
    {
        var header = ws.Range(1, 1, 1, headerColumns);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F2742");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();

        foreach (var col in ws.ColumnsUsed())
            if (col.Width < 12) col.Width = 12;
    }

    private List<TemplateRow> ImportTemplatesFromFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".xlsx") return ImportTemplatesFromXlsx(path);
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
        catch
        {
            // Sigue intentando otros formatos compatibles.
        }

        try
        {
            var project = JsonSerializer.Deserialize<ProjectFileData>(json, options);
            if (project?.Plantillas != null && project.Plantillas.Count > 0)
                return project.Plantillas;
        }
        catch
        {
            // Sigue intentando lista directa.
        }

        try
        {
            var direct = JsonSerializer.Deserialize<List<TemplateRow>>(json, options);
            if (direct != null && direct.Count > 0)
                return direct;
        }
        catch
        {
            // Se lanza error genérico abajo.
        }

        throw new InvalidDataException("El archivo JSON no contiene una biblioteca de plantillas válida.");
    }

    private List<TemplateRow> ImportTemplatesFromXlsx(string path)
    {
        using var wb = new XLWorkbook(path);
        var wsTpl = wb.Worksheets.FirstOrDefault(w => string.Equals(w.Name.Trim(), "Plantillas", StringComparison.OrdinalIgnoreCase))
                    ?? wb.Worksheets.FirstOrDefault();
        var wsItems = wb.Worksheets.FirstOrDefault(w => string.Equals(w.Name.Trim(), "Componentes", StringComparison.OrdinalIgnoreCase))
                      ?? wb.Worksheets.FirstOrDefault(w => HeaderRowContains(w, "Plantilla") && HeaderRowContains(w, "Codigo"));

        if (wsTpl == null)
            throw new InvalidDataException("El Excel no contiene hoja de plantillas.");

        var templates = new List<TemplateRow>();
        var map = new Dictionary<string, TemplateRow>(StringComparer.OrdinalIgnoreCase);
        var tplHeaders = ReadClosedXmlHeader(wsTpl);

        int cNombre = FindColumn(tplHeaders, "NOMBRE", "PLANTILLA", "TEMPLATE");
        int cDesc = FindColumn(tplHeaders, "DESCRIPCION", "DESCRIPCIÓN", "DETALLE");
        int cUnidad = FindColumn(tplHeaders, "UNIDADBASE", "UNIDAD", "UD", "UNI");
        int cArea = FindColumn(tplHeaders, "AREA", "ÁREA", "FAMILIA");
        int cKeywords = FindColumn(tplHeaders, "KEYWORDS", "PALABRASCLAVE", "BUSQUEDA", "BÚSQUEDA");

        if (cNombre < 0)
            throw new InvalidDataException("La hoja Plantillas debe tener una columna Nombre.");

        foreach (var row in wsTpl.RowsUsed().Skip(1))
        {
            string nombre = GetClosedXmlCell(row, cNombre).Trim();
            if (string.IsNullOrWhiteSpace(nombre)) continue;
            if (HeaderKey(nombre) == "NOMBRE") continue;

            var tpl = new TemplateRow
            {
                Nombre = nombre,
                Descripcion = GetClosedXmlCell(row, cDesc).Trim(),
                UnidadBase = DefaultIfBlank(GetClosedXmlCell(row, cUnidad), "ML"),
                Area = DefaultIfBlank(GetClosedXmlCell(row, cArea), "General"),
                Keywords = GetClosedXmlCell(row, cKeywords).Trim(),
                Items = new List<TemplateItemRow>()
            };

            templates.Add(tpl);
            map[tpl.Nombre] = tpl;
        }

        if (wsItems != null)
        {
            var itemHeaders = ReadClosedXmlHeader(wsItems);
            int cPlantilla = FindColumn(itemHeaders, "PLANTILLA", "NOMBREPLANTILLA", "TEMPLATE");
            int cClase = FindColumn(itemHeaders, "CLASE", "TIPOREFERENCIA");
            int cCodigo = FindColumn(itemHeaders, "CODIGO", "CÓDIGO", "MATERIAL", "CODE");
            int cSub = FindColumn(itemHeaders, "SUBPLANTILLA", "SUBPLANTILLA", "PLANTILLAHIJA", "HIJA");
            int cTipo = FindColumn(itemHeaders, "TIPO", "RECURSO");
            int cFactor = FindColumn(itemHeaders, "FACTOR", "RENDIMIENTO", "CANTIDAD");
            int cMinimo = FindColumn(itemHeaders, "MINIMO", "MÍNIMO", "MIN");

            if (cPlantilla >= 0)
            {
                foreach (var row in wsItems.RowsUsed().Skip(1))
                {
                    string parentName = GetClosedXmlCell(row, cPlantilla).Trim();
                    if (string.IsNullOrWhiteSpace(parentName) || HeaderKey(parentName) == "PLANTILLA") continue;

                    if (!map.TryGetValue(parentName, out var tpl))
                    {
                        tpl = new TemplateRow
                        {
                            Nombre = parentName,
                            Descripcion = "Importada desde Excel",
                            UnidadBase = "ML",
                            Area = "General",
                            Items = new List<TemplateItemRow>()
                        };
                        templates.Add(tpl);
                        map[tpl.Nombre] = tpl;
                    }

                    string clase = DefaultIfBlank(GetClosedXmlCell(row, cClase), "MATERIAL");
                    string sub = GetClosedXmlCell(row, cSub).Trim();
                    string codigo = GetClosedXmlCell(row, cCodigo).Trim();
                    string tipo = DefaultIfBlank(GetClosedXmlCell(row, cTipo), "MAT");

                    if (string.Equals(clase.Trim(), "PLANTILLA", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(sub))
                    {
                        clase = "PLANTILLA";
                        if (string.IsNullOrWhiteSpace(sub)) sub = codigo;
                        if (string.IsNullOrWhiteSpace(codigo)) codigo = sub;
                        tipo = "TPL";
                    }

                    if (string.IsNullOrWhiteSpace(codigo) && string.IsNullOrWhiteSpace(sub)) continue;

                    decimal factor = ParseDecimal(GetClosedXmlCell(row, cFactor));
                    decimal minimo = ParseDecimal(GetClosedXmlCell(row, cMinimo));

                    tpl.Items.Add(new TemplateItemRow
                    {
                        Clase = clase.Trim(),
                        Codigo = codigo,
                        SubPlantilla = sub,
                        Tipo = tipo.Trim(),
                        Factor = factor <= 0m ? 1m : factor,
                        Minimo = minimo < 0m ? 0m : minimo
                    });
                }
            }
        }

        return templates;
    }

    private bool HeaderRowContains(IXLWorksheet ws, string header)
    {
        string wanted = HeaderKey(header);
        var firstRow = ws.FirstRowUsed();
        if (firstRow == null) return false;

        return firstRow.CellsUsed().Any(c => HeaderKey(c.GetFormattedString()).Contains(wanted));
    }

    private List<string> ReadClosedXmlHeader(IXLWorksheet ws)
    {
        var firstRow = ws.FirstRowUsed();
        if (firstRow == null) return new List<string>();

        int lastColumn = firstRow.LastCellUsed()?.Address.ColumnNumber ?? 0;
        var headers = new List<string>();
        for (int c = 1; c <= lastColumn; c++)
            headers.Add(firstRow.Cell(c).GetFormattedString());

        return headers;
    }

    private string GetClosedXmlCell(IXLRow row, int zeroBasedColumn)
    {
        if (row == null || zeroBasedColumn < 0) return "";
        return row.Cell(zeroBasedColumn + 1).GetFormattedString() ?? "";
    }

    private string DefaultIfBlank(string value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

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
    {
        return new TemplateRow
        {
            Nombre = tpl.Nombre,
            Descripcion = tpl.Descripcion,
            UnidadBase = tpl.UnidadBase,
            Keywords = tpl.Keywords,
            Area = tpl.Area,
            Items = (tpl.Items ?? new List<TemplateItemRow>()).Select(CloneTemplateItem).ToList()
        };
    }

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
}
