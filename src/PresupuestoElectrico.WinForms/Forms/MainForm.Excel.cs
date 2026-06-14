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

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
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

            int headerRow = FindHeaderRow(rows, "itemizado");
            if (headerRow < 0)
            {
                MessageBox.Show(
                    "No encontré encabezados válidos.\n\nEl Excel debe tener columnas como:\nITEM, DESCRIPCIÓN, UNIDAD, CANTIDAD",
                    "Importar itemizado",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var headers = rows[headerRow];
            int cItem = FindColumn(headers, "ITEM", "ÍTEM", "NITEM", "NUMEROITEM", "PARTIDA");
            int cDesc = FindColumn(headers, "DESCRIPCION", "DESCRIPCIÓN", "DETALLE", "NOMBRE", "PARTIDADESCRIPCION");
            int cUnidad = FindColumn(headers, "UNIDAD", "UD", "UN", "UND");
            int cCant = FindColumn(headers, "CANTIDAD", "CANT", "QTY", "CANTIDADITEM");

            if (cDesc < 0)
            {
                ShowToast("Importar itemizado", "No encontré columna DESCRIPCIÓN en el Excel.", ToastKind.Warning);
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

            var imported = new List<ItemizadoRow>();
            string currentParentId = "";
            int childSeq = 1;
            int fallbackTitle = 1;

            for (int i = headerRow + 1; i < rows.Count; i++)
            {
                var row = rows[i];
                string itemCode = GetCell(row, cItem).Trim();
                string desc = GetCell(row, cDesc).Trim();
                string unidad = GetCell(row, cUnidad).Trim();
                string cantText = GetCell(row, cCant).Trim();

                if (string.IsNullOrWhiteSpace(itemCode) && string.IsNullOrWhiteSpace(desc))
                    continue;

                if (HeaderKey(desc).Contains("DESCRIPCION"))
                    continue;

                if (string.IsNullOrWhiteSpace(desc))
                    desc = itemCode;

                if (string.IsNullOrWhiteSpace(unidad))
                    unidad = "GL";

                decimal cant = string.IsNullOrWhiteSpace(cantText) ? 1 : ParseDecimal(cantText);

                bool esTitulo = IsImportedTitleCode(itemCode);
                string id;

                if (esTitulo)
                {
                    id = BuildImportedTitleId(itemCode, fallbackTitle);
                    currentParentId = id;
                    childSeq = 1;
                    fallbackTitle++;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(currentParentId))
                    {
                        currentParentId = $"{fallbackTitle}.0";
                        fallbackTitle++;
                    }

                    id = $"{currentParentId}.{childSeq:00000}";
                    childSeq++;
                }

                imported.Add(new ItemizadoRow
                {
                    Id = id,
                    Item = itemCode,
                    Descripcion = desc,
                    Unidad = unidad,
                    Cantidad = cant,
                    EsTitulo = esTitulo
                });
            }

            Itemizado.Clear();
            Cubicacion.Clear();
            qtyHeadersByItem.Clear();
            Itemizado.AddRange(imported);
            MarkProjectDirty("itemizado", "cubicacion", "qty_headers");

            LoadItemizadoGrid();
            status.Text = $"Itemizado importado: {imported.Count:N0} filas.";
            ShowToast("Itemizado importado", $"Filas cargadas: {imported.Count:N0}", ToastKind.Success);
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


    private int FindHeaderRow(List<List<string>> rows, string kind)
    {
        int maxRows = Math.Min(rows.Count, 40);

        for (int r = 0; r < maxRows; r++)
        {
            var row = rows[r];

            if (kind == "itemizado")
            {
                bool hasDesc = FindColumn(row, "DESCRIPCION", "DESCRIPCIÓN", "DETALLE", "NOMBRE") >= 0;
                bool hasItem = FindColumn(row, "ITEM", "ÍTEM", "PARTIDA", "NITEM", "NUMEROITEM") >= 0;
                if (hasDesc && hasItem) return r;
            }
            else
            {
                bool hasDesc = FindColumn(row, "DESCRIPCION", "DESCRIPCIÓN", "DETALLE", "NOMBRE", "MATERIAL") >= 0;
                bool hasCode = FindColumn(row, "CODIGO", "CÓDIGO", "COD", "CODE") >= 0;
                if (hasDesc && (hasCode || FindColumn(row, "PRECIO", "MATUF", "VALOR") >= 0)) return r;
            }
        }

        return -1;
    }


    private int FindColumn(List<string> headers, params string[] names)
    {
        if (headers == null || headers.Count == 0) return -1;

        var wanted = names.Select(HeaderKey).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();

        for (int i = 0; i < headers.Count; i++)
        {
            string h = HeaderKey(headers[i]);
            if (string.IsNullOrWhiteSpace(h)) continue;

            foreach (var w in wanted)
            {
                if (h == w || h.Contains(w) || w.Contains(h))
                    return i;
            }
        }

        return -1;
    }


    private string HeaderKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";

        string normalized = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();

        foreach (char c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark) continue;

            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToUpperInvariant(c));
        }

        return sb.ToString();
    }


    private string GetCell(List<string> row, int column)
    {
        if (row == null || column < 0 || column >= row.Count) return "";
        return row[column] ?? "";
    }


    private bool IsImportedTitleCode(string itemCode)
    {
        if (string.IsNullOrWhiteSpace(itemCode)) return false;

        string raw = itemCode.Trim().Replace(",", ".");
        return Regex.IsMatch(raw, @"^\d+(\.0)?$");
    }


    private string BuildImportedTitleId(string itemCode, int fallback)
    {
        string raw = (itemCode ?? "").Trim().Replace(",", ".");

        if (string.IsNullOrWhiteSpace(raw))
            return $"{fallback}.0";

        if (Regex.IsMatch(raw, @"^\d+$"))
            return raw + ".0";

        if (Regex.IsMatch(raw, @"^\d+\.0$"))
            return raw;

        return $"{fallback}.0";
    }
}
