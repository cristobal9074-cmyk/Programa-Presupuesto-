using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;
using System.IO.Compression;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly ImportarItemizadoUseCase _importarItemizadoUseCase = new();

    private void ImportItemizadoFromExcel()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Importar itemizado desde Excel",
            Filter = "Excel (*.xlsx)|*.xlsx",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var rows = ReadFirstXlsxSheet(dialog.FileName);
            if (rows.Count == 0)
            {
                ShowToast("Importar itemizado", "El Excel no tiene datos.", ToastKind.Warning);
                return;
            }

            var parseResult = _importarItemizadoUseCase.Execute(rows);
            if (!string.IsNullOrEmpty(parseResult.Error))
            {
                MessageBox.Show(parseResult.Error, "Importar itemizado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (Itemizado.Count > 0)
            {
                var resp = MessageBox.Show(
                    "Esto reemplazará el itemizado actual y borrará la cubicación asociada.\n\n¿Continuar?",
                    "Importar itemizado",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (resp != DialogResult.Yes) return;
            }

            PushUndoPoint("Importar itemizado desde Excel");
            Itemizado.Clear();
            Cubicacion.Clear();
            qtyHeadersByItem.Clear();
            Itemizado.AddRange(parseResult.Rows);
            MarkProjectDirty("itemizado", "cubicacion", "qty_headers");

            LoadItemizadoGrid();
            status.Text = $"Itemizado importado: {parseResult.Rows.Count:N0} filas.";
            ShowToast("Itemizado importado", $"Filas cargadas: {parseResult.Rows.Count:N0}", ToastKind.Success);

            Navigate("Cubicacion");
        }
        catch (OperationCanceledException)
        {
            status.Text = "Importación de itemizado cancelada.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar itemizado", showUser: true);
        }
    }



    private static bool TryParseMaterialDate(string value, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        string text = value.Trim();
        if (DateTime.TryParse(text, CultureInfo.GetCultureInfo("es-CL"), DateTimeStyles.AssumeLocal, out date)) return true;
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out date)) return true;
        if (double.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out double oa) && oa > 1)
        {
            try { date = DateTime.FromOADate(oa); return true; } catch { return false; }
        }
        return false;
    }

    private void ImportMaterialesFromExcel()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Importar lista de precios desde Excel o CSV",
            Filter = "Listas de precios (*.xlsx;*.csv)|*.xlsx;*.csv|Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var rows = ReadMaterialImportRows(dialog.FileName);
            if (rows.Count == 0)
            {
                ShowToast("Importar lista de precios", "El archivo no tiene datos.", ToastKind.Warning);
                return;
            }

            int headerRow = FindHeaderRow(rows, "materiales");
            if (headerRow < 0)
            {
                MessageBox.Show(
                    "No encontré encabezados válidos.\n\nEl Excel debe tener columnas como:\nCÓDIGO, DESCRIPCIÓN, UNIDAD, MAT UF, M/O UF",
                    "Importar lista de precios",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var headers = rows[headerRow];
            int cCodigo = FindColumn(headers, "CODIGO", "CÓDIGO", "COD", "CODE");
            int cDesc = FindColumn(headers, "DESCRIPCION", "DESCRIPCIÓN", "DETALLE", "NOMBRE", "MATERIAL");
            int cUnidad = FindColumn(headers, "UNIDAD", "UD", "UN", "UND");
            int cCat = FindColumn(headers, "CATEGORIA", "CATEGORÍA", "FAMILIA", "GRUPO", "TIPO");
            int cSubCat = FindColumn(headers, "SUBCATEGORIA", "SUBCATEGORÍA", "SUBFAMILIA", "SUBGRUPO", "SUBTIPO", "LINEA", "LÍNEA");
            int cSubCat2 = FindColumn(headers, "SUBCATEGORIA2", "SUBCATEGORÍA2", "FAMILIAMATERIAL", "MATERIALIDAD", "MATERIALBASE", "CLASE", "CLASEMATERIAL");
            int cInstalacion = FindColumn(headers, "TIPOINSTALACION", "TIPO INSTALACION", "INSTALACION", "INSTALACIÓN", "USO", "AMBIENTE", "INTERIOREXTERIOR", "CONDICIONINSTALACION");
            int cEspecificacion = FindColumn(headers, "ESPECIFICACIONTECNICA", "ESPECIFICACIÓN TÉCNICA", "ESPECIFICACION", "ESPECIFICACIÓN", "EETT", "NORMA", "DETALLETECNICO", "FICHATECNICA");
            int cMarca = FindColumn(headers, "MARCA", "BRAND", "FABRICANTE", "MANUFACTURER");
            int cEquivalencia = FindColumn(headers, "EQUIVALENCIA", "EQUIVALENCIAKEY", "CODIGOEQUIVALENTE", "SKU_EQUIVALENTE", "ALTERNATIVA", "HOMOLOGACION", "HOMOLOGACIÓN");
            int cProveedor = FindColumn(headers, "PROVEEDOR", "SUPPLIER", "DISTRIBUIDOR", "VENDOR");
            int cFechaPrecio = FindColumn(headers, "FECHAPRECIO", "FECHA PRECIO", "FECHA", "ULTIMAACTUALIZACION", "ULTIMA ACTUALIZACION", "ACTUALIZADO");
            int cMat = FindColumn(headers, "MATUF", "MATERIALUF", "PRECIOUF", "PUUF", "VALORUF", "PRECIO", "VALOR", "PUNITARIO", "PRECIOCLP", "VALORCLP", "PUNITARIOCLP", "PUCLP", "MATCLP", "MATERIALCLP", "PRECIOUSD", "VALORUSD", "PUUSD", "MATUSD", "MATERIALUSD", "PRICEUSD");
            int cMo = FindColumn(headers, "MOUF", "MO", "MANODEOBRA", "MANODEOBRAUF", "HHUF", "INSTALACION", "INSTALACIÓN", "MOCLP", "MANODEOBRACLP", "HHCLP", "INSTALACIONCLP", "MOUSD", "MANODEOBRAUSD", "HHUSD", "INSTALACIONUSD");

            bool matColumnIsClp = ColumnLooksClp(headers, cMat);
            bool moColumnIsClp = ColumnLooksClp(headers, cMo);
            bool matColumnIsUsd = ColumnLooksUsd(headers, cMat);
            bool moColumnIsUsd = ColumnLooksUsd(headers, cMo);

            if ((matColumnIsClp || moColumnIsClp) && !EnsureUfValueConfigured())
                return;
            if ((matColumnIsUsd || moColumnIsUsd) && !EnsureUsdValueConfigured())
                return;

            if (cCodigo < 0 && cDesc < 0)
            {
                ShowToast("Importar lista de precios", "No encontré columna CÓDIGO ni DESCRIPCIÓN.", ToastKind.Warning);
                return;
            }

            if (Materiales.Count > 0)
            {
                var resp = MessageBox.Show(
                    "Esto reemplazará la lista de precios actual.\n\n¿Continuar?",
                    "Importar lista de precios",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (resp != DialogResult.Yes) return;
            }

            PushUndoPoint("Importar lista de precios desde Excel");

            var previousPriceByCode = Materiales
                .Where(m => !string.IsNullOrWhiteSpace(m.Codigo))
                .GroupBy(m => m.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().MatUf + g.First().MoUf, StringComparer.OrdinalIgnoreCase);

            var imported = new List<MaterialRow>();
            int autoCode = 1;

            for (int i = headerRow + 1; i < rows.Count; i++)
            {
                var row = rows[i];
                string codigo = GetCell(row, cCodigo).Trim();
                string desc = GetCell(row, cDesc).Trim();

                if (string.IsNullOrWhiteSpace(codigo) && string.IsNullOrWhiteSpace(desc))
                    continue;

                if (HeaderKey(codigo).Contains("CODIGO") || HeaderKey(desc).Contains("DESCRIPCION"))
                    continue;

                if (string.IsNullOrWhiteSpace(codigo))
                    codigo = $"MAT-{autoCode:0000}";

                if (string.IsNullOrWhiteSpace(desc))
                    desc = codigo;

                string unidad = GetCell(row, cUnidad).Trim();
                string categoria = GetCell(row, cCat).Trim();
                string subcategoria = GetCell(row, cSubCat).Trim();
                string subcategoria2 = GetCell(row, cSubCat2).Trim();
                string tipoInstalacion = GetCell(row, cInstalacion).Trim();
                string especificacionTecnica = GetCell(row, cEspecificacion).Trim();
                string marca = GetCell(row, cMarca).Trim();
                string equivalencia = GetCell(row, cEquivalencia).Trim();
                string proveedor = GetCell(row, cProveedor).Trim();
                DateTime fechaPrecio = TryParseMaterialDate(GetCell(row, cFechaPrecio), out var parsedDate) ? parsedDate : DateTime.Today;

                if (string.IsNullOrWhiteSpace(unidad)) unidad = "UN";
                if (string.IsNullOrWhiteSpace(categoria)) categoria = "General";

                decimal matValue = ParseDecimal(GetCell(row, cMat));
                decimal moValue = ParseDecimal(GetCell(row, cMo));
                if (matColumnIsClp) matValue = ConvertClpToUf(matValue);
                if (moColumnIsClp) moValue = ConvertClpToUf(moValue);
                if (matColumnIsUsd) matValue = ConvertUsdToUf(matValue);
                if (moColumnIsUsd) moValue = ConvertUsdToUf(moValue);

                imported.Add(new MaterialRow
                {
                    Codigo = codigo,
                    Descripcion = desc,
                    Unidad = unidad,
                    Categoria = categoria,
                    Subcategoria = subcategoria,
                    Subcategoria2 = subcategoria2,
                    TipoInstalacion = tipoInstalacion,
                    EspecificacionTecnica = especificacionTecnica,
                    Marca = marca,
                    EquivalenciaKey = equivalencia,
                    Proveedor = proveedor,
                    FechaPrecio = fechaPrecio,
                    UltimaActualizacionPrecio = DateTime.Now,
                    MatUf = matValue,
                    MoUf = moValue
                });

                autoCode++;
            }

            var priceAlerts = BuildImportedPriceAlerts(imported, previousPriceByCode);
            Materiales.Clear();
            Materiales.AddRange(imported);
            InvalidateMaterialSearchIndex();
            ReloadMaterialAdvancedFilterOptions(force: true);
            ResetMaterialGridFiltersAfterImport();
            MarkProjectDirty("materiales");

            if (priceAlerts.Count > 0)
            {
                TrackNotificationHistory(priceAlerts);
                UpdateAlertIndicators();
            }

            LoadMaterialesGrid("", resetPage: true);
            string conversionNote = ((matColumnIsClp || moColumnIsClp) ? " · CLP convertido a UF" : "") + ((matColumnIsUsd || moColumnIsUsd) ? " · USD convertido a UF" : "");
            string alertNote = priceAlerts.Count > 0 ? $" · {priceAlerts.Count:N0} alertas de alza" : "";
            status.Text = $"Lista de precios importada: {imported.Count:N0} materiales{conversionNote}{alertNote}.";
            MessageBox.Show(
                $"Lista de precios importada correctamente.\n\nMateriales: {imported.Count:N0}\nAlertas de precio: {priceAlerts.Count:N0}",
                "Importar lista de precios",
                MessageBoxButtons.OK,
                priceAlerts.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            status.Text = "Importación de lista de precios cancelada.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar lista de precios", showUser: true);
        }
    }


    private List<List<string>> ReadMaterialImportRows(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        if (extension.Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return ReadCsvRows(fileName);

        return ReadFirstXlsxSheet(fileName);
    }


    private List<List<string>> ReadCsvRows(string fileName)
    {
        var rows = new List<List<string>>();
        string[] lines = File.ReadAllLines(fileName, DetectTextEncoding(fileName));
        char delimiter = DetectCsvDelimiter(lines);

        foreach (string line in lines)
            rows.Add(ParseDelimitedLine(line, delimiter));

        status.Text = $"CSV leido: {Path.GetFileName(fileName)}";
        return rows;
    }


    private static Encoding DetectTextEncoding(string fileName)
    {
        using var stream = File.OpenRead(fileName);
        if (stream.Length >= 3)
        {
            int b1 = stream.ReadByte();
            int b2 = stream.ReadByte();
            int b3 = stream.ReadByte();
            if (b1 == 0xEF && b2 == 0xBB && b3 == 0xBF)
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        }

        return Encoding.Default;
    }


    private static char DetectCsvDelimiter(IEnumerable<string> lines)
    {
        string sample = lines.FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? "";
        if (string.IsNullOrWhiteSpace(sample)) return ';';

        var candidates = new[] { ';', ',', '\t' };
        return candidates
            .Select(c => new { Delimiter = c, Count = CountDelimiterOutsideQuotes(sample, c) })
            .OrderByDescending(x => x.Count)
            .First().Delimiter;
    }


    private static int CountDelimiterOutsideQuotes(string line, char delimiter)
    {
        bool quoted = false;
        int count = 0;

        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                quoted = !quoted;
                continue;
            }

            if (!quoted && ch == delimiter)
                count++;
        }

        return count;
    }


    private static List<string> ParseDelimitedLine(string line, char delimiter)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;

        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                    continue;
                }

                quoted = !quoted;
                continue;
            }

            if (!quoted && ch == delimiter)
            {
                cells.Add(cell.ToString());
                cell.Clear();
                continue;
            }

            cell.Append(ch);
        }

        cells.Add(cell.ToString());
        return cells;
    }


    private void ResetMaterialGridFiltersAfterImport()
    {
        materialGridFilter = "";
        materialGridPageIndex = 0;

        updatingMaterialFilterControls = true;
        try
        {
            if (cboMaterialCategoria != null && cboMaterialCategoria.Items.Count > 0) cboMaterialCategoria.SelectedIndex = 0;
            if (cboMaterialSubcategoria != null && cboMaterialSubcategoria.Items.Count > 0) cboMaterialSubcategoria.SelectedIndex = 0;
            if (cboMaterialSubcategoria2 != null && cboMaterialSubcategoria2.Items.Count > 0) cboMaterialSubcategoria2.SelectedIndex = 0;
            if (cboMaterialTipoInstalacion != null && cboMaterialTipoInstalacion.Items.Count > 0) cboMaterialTipoInstalacion.SelectedIndex = 0;
            if (txtMaterialSpecFilter != null) txtMaterialSpecFilter.Text = "";
            if (txtMaterialGridSearch != null) txtMaterialGridSearch.Text = "";
        }
        finally
        {
            updatingMaterialFilterControls = false;
        }
    }


    private List<BudgetAlertItem> BuildImportedPriceAlerts(List<MaterialRow> imported, Dictionary<string, decimal> previousPriceByCode)
    {
        var alerts = new List<BudgetAlertItem>();
        decimal threshold = _prefs.PriceIncreaseAlertThresholdPct <= 0m ? 8m : _prefs.PriceIncreaseAlertThresholdPct;
        foreach (var material in imported)
        {
            if (material == null || string.IsNullOrWhiteSpace(material.Codigo)) continue;
            if (!previousPriceByCode.TryGetValue(material.Codigo.Trim(), out decimal previous)) continue;
            decimal next = material.MatUf + material.MoUf;
            if (previous <= 0m || next <= previous) continue;
            decimal pct = (next - previous) * 100m / previous;
            if (pct < threshold) continue;

            material.EstadoPrecio = "AlzaPrecio";
            alerts.Add(new BudgetAlertItem
            {
                Severity = pct >= threshold * 2m ? "Alta" : "Media",
                Page = "Buscador",
                TargetId = material.Codigo,
                Title = "Alza de precio detectada",
                Detail = $"{material.Codigo} · {material.Descripcion}: subió {pct:N1}% ({previous:N4} → {next:N4} UF)."
            });
        }

        return alerts;
    }

    private List<List<string>> ReadFirstXlsxSheet(string filePath)
    {
        using var archive = ZipFile.OpenRead(filePath);
        var sharedStrings = ReadSharedStrings(archive);
        var sheets = GetWorksheetInfos(archive);

        if (sheets.Count == 0)
            throw new InvalidOperationException("No se encontró ninguna hoja en el Excel.");

        var selectedSheet = sheets.Count == 1
            ? sheets[0]
            : SelectWorksheet(filePath, sheets);

        var sheetEntry = archive.GetEntry(selectedSheet.Path)
            ?? throw new InvalidOperationException($"No se encontró la hoja: {selectedSheet.Path}");

        using var stream = sheetEntry.Open();
        var doc = XDocument.Load(stream);

        var output = new List<List<string>>();

        foreach (var row in doc.Descendants().Where(e => e.Name.LocalName == "row"))
        {
            var cells = new Dictionary<int, string>();
            int maxCol = -1;

            foreach (var cell in row.Elements().Where(e => e.Name.LocalName == "c"))
            {
                string reference = Convert.ToString(cell.Attribute("r")?.Value) ?? "";
                int colIndex = CellReferenceColumnIndex(reference);
                if (colIndex < 0) continue;

                string value = GetXlsxCellText(cell, sharedStrings);
                cells[colIndex] = value;
                maxCol = Math.Max(maxCol, colIndex);
            }

            if (maxCol < 0)
            {
                output.Add(new List<string>());
                continue;
            }

            var line = new List<string>();
            for (int c = 0; c <= maxCol; c++)
                line.Add(cells.TryGetValue(c, out var value) ? value : "");

            output.Add(line);
        }

        status.Text = $"Excel leído · hoja: {selectedSheet.Name}";
        return output;
    }


    private sealed class XlsxSheetInfo
    {
        public int Index { get; set; }
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public override string ToString() => $"{Index}. {Name}";
    }


    private List<XlsxSheetInfo> GetWorksheetInfos(ZipArchive archive)
    {
        var workbookEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidOperationException("No se encontró xl/workbook.xml.");

        var relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidOperationException("No se encontró xl/_rels/workbook.xml.rels.");

        XDocument workbook;
        XDocument rels;

        using (var s = workbookEntry.Open()) workbook = XDocument.Load(s);
        using (var s = relsEntry.Open()) rels = XDocument.Load(s);

        var relTargets = rels.Descendants()
            .Where(e => e.Name.LocalName == "Relationship")
            .ToDictionary(
                e => Convert.ToString(e.Attribute("Id")?.Value) ?? "",
                e => Convert.ToString(e.Attribute("Target")?.Value) ?? "",
                StringComparer.OrdinalIgnoreCase);

        var result = new List<XlsxSheetInfo>();
        int index = 1;

        foreach (var sheet in workbook.Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            string name = Convert.ToString(sheet.Attribute("name")?.Value) ?? $"Hoja {index}";
            string relId = sheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value ?? "";

            if (string.IsNullOrWhiteSpace(relId) || !relTargets.TryGetValue(relId, out string? target) || string.IsNullOrWhiteSpace(target))
                continue;

            result.Add(new XlsxSheetInfo
            {
                Index = index,
                Name = name,
                Path = NormalizeWorkbookTargetPath(target)
            });

            index++;
        }

        return result;
    }


    private string NormalizeWorkbookTargetPath(string target)
    {
        target = (target ?? "").Replace("\\", "/").Trim();
        if (target.StartsWith("/", StringComparison.Ordinal))
            return target.TrimStart('/');

        if (target.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
            return target;

        return "xl/" + target.TrimStart('/');
    }


    private XlsxSheetInfo SelectWorksheet(string filePath, List<XlsxSheetInfo> sheets)
    {
        using var form = new Form
        {
            Text = "Seleccionar hoja Excel",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(500, 430),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = Color.White
        };

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 64,
            Text = $"Selecciona la hoja que quieres importar\n{Path.GetFileName(filePath)}",
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(16, 0, 16, 0),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = Color.White
        };

        var list = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Subtitle(),
            BorderStyle = BorderStyle.FixedSingle
        };
        foreach (var sheet in sheets) list.Items.Add(sheet);
        if (list.Items.Count > 0) list.SelectedIndex = 0;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        var ok = ActionButton("Importar hoja", AppTheme.Navy, Color.White, 135);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 105);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        form.Controls.Add(list);
        form.Controls.Add(buttons);
        form.Controls.Add(title);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        list.DoubleClick += (_, _) => form.DialogResult = DialogResult.OK;

        if (form.ShowDialog(this) != DialogResult.OK || list.SelectedItem is not XlsxSheetInfo selected)
            throw new OperationCanceledException("Importación cancelada por el usuario.");

        return selected;
    }


    private string GetFirstWorksheetPath(ZipArchive archive)
    {
        var workbookEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidOperationException("No se encontró xl/workbook.xml.");

        var relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidOperationException("No se encontró xl/_rels/workbook.xml.rels.");

        XDocument workbook;
        XDocument rels;

        using (var s = workbookEntry.Open())
            workbook = XDocument.Load(s);

        using (var s = relsEntry.Open())
            rels = XDocument.Load(s);

        var firstSheet = workbook.Descendants().FirstOrDefault(e => e.Name.LocalName == "sheet")
            ?? throw new InvalidOperationException("No se encontró ninguna hoja en el libro.");

        string relId = firstSheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value ?? "";
        if (string.IsNullOrWhiteSpace(relId))
            throw new InvalidOperationException("No se encontró relación de la primera hoja.");

        var rel = rels.Descendants().FirstOrDefault(e =>
            string.Equals(Convert.ToString(e.Attribute("Id")?.Value), relId, StringComparison.OrdinalIgnoreCase));

        string target = Convert.ToString(rel?.Attribute("Target")?.Value) ?? "";
        if (string.IsNullOrWhiteSpace(target))
            throw new InvalidOperationException("No se encontró ruta de la primera hoja.");

        target = target.Replace("\\", "/");

        if (target.StartsWith("/"))
            return target.TrimStart('/');

        return "xl/" + target.TrimStart('/');
    }


    private List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        var values = new List<string>();

        if (entry == null) return values;

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);

        foreach (var si in doc.Descendants().Where(e => e.Name.LocalName == "si"))
        {
            string text = string.Concat(si.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value));
            values.Add(text);
        }

        return values;
    }


    private string GetXlsxCellText(XElement cell, List<string> sharedStrings)
    {
        string type = Convert.ToString(cell.Attribute("t")?.Value) ?? "";

        if (type == "inlineStr")
        {
            return string.Concat(cell.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value));
        }

        string value = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? "";

        if (type == "s")
        {
            if (int.TryParse(value, out int index) && index >= 0 && index < sharedStrings.Count)
                return sharedStrings[index];
            return "";
        }

        return value;
    }


    private int CellReferenceColumnIndex(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) return -1;

        int result = 0;
        int letters = 0;

        foreach (char ch in reference)
        {
            if (!char.IsLetter(ch)) break;

            result *= 26;
            result += char.ToUpperInvariant(ch) - 'A' + 1;
            letters++;
        }

        return letters == 0 ? -1 : result - 1;
    }


    // Parseo delegado a ItemizadoImportParser (Application layer)
    private int FindHeaderRow(List<List<string>> rows, string kind) => ItemizadoImportParser.FindHeaderRow(rows, kind);
    private int FindColumn(List<string> headers, params string[] names) => ItemizadoImportParser.FindColumn(headers, names);
    private string HeaderKey(string value) => ItemizadoImportParser.HeaderKey(value);
    private string GetCell(List<string> row, int column) => ItemizadoImportParser.GetCell(row, column);
    private bool IsImportedTitleCode(string itemCode) => ItemizadoImportParser.IsImportedTitleCode(itemCode);
    private string BuildImportedTitleId(string itemCode, int fallback) => ItemizadoImportParser.BuildImportedTitleId(itemCode, fallback);

    // ── Importación Excel inteligente ────────────────────────────────────────

    private void ShowIntelligentExcelImportPreview()
    {
        try
        {
            using var dialog = new OpenFileDialog { Title = "Importación Excel inteligente", Filter = "Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            using var wb = new XLWorkbook(dialog.FileName);
            var ws = wb.Worksheets.First();
            var range = ws.RangeUsed();
            if (range == null) { MessageBox.Show("El archivo no tiene datos.", "Importación", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var rows = range.RowsUsed().Take(120).ToList();
            if (rows.Count == 0) return;
            var headers = rows.First().Cells().Select(c => c.GetString().Trim()).ToList();
            var map = BuildExcelColumnMap(headers);
            using var preview = new Form { Text = "Preview de importación inteligente", StartPosition = FormStartPosition.CenterParent, Size = new Size(1100, 720), BackColor = AppTheme.Panel };
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            preview.Controls.Add(root);
            root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"Hoja: {ws.Name} · columnas detectadas: {string.Join(", ", map.Select(kv => kv.Key + "=" + kv.Value))}", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel }, 0, 0);
            var grid = MakeGrid();
            grid.Dock = DockStyle.Fill;
            foreach (var h in headers.Take(12)) grid.Columns.Add(SafeColumnName(h), h);
            foreach (var r in rows.Skip(1).Take(80)) grid.Rows.Add(r.Cells(1, Math.Min(headers.Count, 12)).Select(c => c.GetString()).Cast<object>().ToArray());
            root.Controls.Add(grid, 0, 1);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
            var importItem = ActionButton("Importar como itemizado", AppTheme.Navy, Color.White, 180);
            var importMat = ActionButton("Importar como materiales", AppTheme.Green, Color.White, 180);
            var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 100);
            cancel.Click += (_, _) => preview.Close();
            importItem.Click += (_, _) => { ImportPreviewAsItemizado(rows, headers, map); preview.Close(); };
            importMat.Click += (_, _) => { ImportPreviewAsMaterials(rows, headers, map); preview.Close(); };
            footer.Controls.Add(importMat); footer.Controls.Add(importItem); footer.Controls.Add(cancel);
            root.Controls.Add(footer, 0, 2);
            preview.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importación Excel inteligente", showUser: true);
        }
    }

    private Dictionary<string, int> BuildExcelColumnMap(List<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Count; i++)
        {
            string h = (headers[i] ?? "").ToLowerInvariant();
            if (!map.ContainsKey("item") && (h.Contains("item") || h.Contains("ítem") || h.Contains("wbs"))) map["item"] = i + 1;
            if (!map.ContainsKey("descripcion") && (h.Contains("desc") || h.Contains("glosa") || h.Contains("partida"))) map["descripcion"] = i + 1;
            if (!map.ContainsKey("unidad") && (h.Contains("unidad") || h == "ud" || h == "u")) map["unidad"] = i + 1;
            if (!map.ContainsKey("cantidad") && h.Contains("cant")) map["cantidad"] = i + 1;
            if (!map.ContainsKey("codigo") && (h.Contains("codigo") || h.Contains("código") || h == "cod")) map["codigo"] = i + 1;
            if (!map.ContainsKey("precio") && (h.Contains("precio") || h.Contains("uf") || h.Contains("valor"))) map["precio"] = i + 1;
        }
        return map;
    }

    private void ImportPreviewAsItemizado(List<IXLRangeRow> rows, List<string> headers, Dictionary<string, int> map)
    {
        int imported = 0;
        var existing = new HashSet<string>(Itemizado.Select(x => (x.Item + "|" + x.Descripcion).ToLowerInvariant()));
        foreach (var r in rows.Skip(1))
        {
            string desc = CellString(r, map, "descripcion");
            if (string.IsNullOrWhiteSpace(desc)) continue;
            string item = CellString(r, map, "item");
            string key = (item + "|" + desc).ToLowerInvariant();
            if (existing.Contains(key)) continue;
            Itemizado.Add(new ItemizadoRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Item = string.IsNullOrWhiteSpace(item) ? (Itemizado.Count + 1).ToString(CultureInfo.InvariantCulture) : item,
                WBSCode = item,
                Descripcion = desc,
                Unidad = string.IsNullOrWhiteSpace(CellString(r, map, "unidad")) ? "GL" : CellString(r, map, "unidad").ToUpperInvariant(),
                Cantidad = Math.Max(0m, ParseDecimal(CellString(r, map, "cantidad")))
            });
            imported++;
        }
        MarkProjectDirty("itemizado");
        status.Text = $"Importación inteligente: {imported:N0} partidas agregadas.";
        MessageBox.Show($"Se importaron {imported:N0} partidas nuevas. Duplicados fueron omitidos.", "Importación inteligente", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ImportPreviewAsMaterials(List<IXLRangeRow> rows, List<string> headers, Dictionary<string, int> map)
    {
        int added = 0, merged = 0;
        foreach (var r in rows.Skip(1))
        {
            string code = CellString(r, map, "codigo");
            string desc = CellString(r, map, "descripcion");
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc)) continue;
            var existing = Materiales.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(code));
            decimal price = ParseDecimal(CellString(r, map, "precio"));
            if (existing != null)
            {
                existing.Descripcion = string.IsNullOrWhiteSpace(desc) ? existing.Descripcion : desc;
                if (price > 0m) existing.MatUf = price;
                existing.FechaPrecio = DateTime.Today;
                merged++;
            }
            else
            {
                Materiales.Add(new MaterialRow
                {
                    Codigo = string.IsNullOrWhiteSpace(code) ? "MAT-" + (Materiales.Count + 1).ToString("0000") : code,
                    Descripcion = string.IsNullOrWhiteSpace(desc) ? "Material importado" : desc,
                    Unidad = string.IsNullOrWhiteSpace(CellString(r, map, "unidad")) ? "UN" : CellString(r, map, "unidad").ToUpperInvariant(),
                    MatUf = price,
                    FechaPrecio = DateTime.Today,
                    OrigenPrecio = "Importación inteligente"
                });
                added++;
            }
        }
        InvalidateMaterialSearchIndex();
        MarkProjectDirty("materiales");
        MessageBox.Show($"Materiales agregados: {added:N0}\nMateriales actualizados/merge: {merged:N0}", "Importación inteligente", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static string SafeColumnName(string value)
    {
        string s = new string((value ?? "Col").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
        return string.IsNullOrWhiteSpace(s) ? "Col" : s;
    }

    private static string CellString(IXLRangeRow row, Dictionary<string, int> map, string key)
        => map.TryGetValue(key, out int col) ? row.Cell(col).GetString().Trim() : "";
}
