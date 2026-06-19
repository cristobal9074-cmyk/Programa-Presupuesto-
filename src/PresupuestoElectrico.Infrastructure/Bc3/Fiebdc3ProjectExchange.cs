using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: intercambio FIEBDC-3 (.bc3), el formato estándar usado por Presto,
/// Arquímedes (CYPE) y los bancos de precios.
///   ~V cabecera · ~C conceptos · ~D descomposición · ~T textos
/// Precios en UF con InvariantCulture; al importar se aceptan coma y punto.
/// </summary>
public static class Fiebdc3ProjectExchange
{
    private const string RootCode = "PE_RAIZ##";
    private static readonly char[] FieldSep = { '|' };

    // BC3 clásico usa ANSI; Latin1 está en .NET sin CodePagesEncodingProvider.
    private static Encoding Bc3Encoding => Encoding.Latin1;

    public static void Export(ProjectFileData data, string path)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Ruta BC3 vacía.", nameof(path));

        var sb = new StringBuilder(64 * 1024);
        string projectName = Clean(data.Proyecto?.Nombre ?? "Proyecto");

        sb.Append("~V|PresupuestoElectrico|FIEBDC-3/2016|")
          .Append(projectName)
          .Append('|').Append(DateTime.Today.ToString("ddMMyyyy"))
          .Append("||ANSI|\r\n");

        sb.Append("~C|").Append(RootCode).Append("||")
          .Append(projectName).Append("|0|")
          .Append(DateTime.Today.ToString("ddMMyyyy")).Append("|0|\r\n");

        var itemizado = data.Itemizado ?? new List<ItemizadoRow>();
        var cubicacion = data.Cubicacion ?? new List<CubicacionRow>();
        var materiales = data.Materiales ?? new List<MaterialRow>();
        var materialByCode = materiales
            .Where(m => !string.IsNullOrWhiteSpace(m.Codigo))
            .GroupBy(m => m.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var codeById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var usedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int seq = 0;
        foreach (var item in itemizado)
        {
            string baseCode = FirstNonEmpty(item.WBSCode, item.Item, $"P{++seq:0000}");
            string code = SanitizeCode(baseCode);
            while (!usedCodes.Add(code)) code = SanitizeCode(baseCode + "_" + (++seq));
            codeById[item.Id] = code;
        }

        var chapterChildren = new List<string>();
        foreach (var item in itemizado)
        {
            string code = codeById[item.Id];
            bool isChapter = item.EsTitulo;
            string bc3Code = code + (isChapter ? "#" : "");

            decimal price = 0m;
            if (!isChapter)
            {
                price = cubicacion
                    .Where(c => string.Equals(c.ItemId, item.Id, StringComparison.OrdinalIgnoreCase))
                    .Sum(c => c.UfTotal);
                if (item.Cantidad != 0m) price /= item.Cantidad;
            }

            sb.Append("~C|").Append(bc3Code).Append('|')
              .Append(Clean(isChapter ? "" : item.Unidad)).Append('|')
              .Append(Clean(item.Descripcion)).Append('|')
              .Append(Num(price)).Append('|')
              .Append(DateTime.Today.ToString("ddMMyyyy")).Append("|0|\r\n");

            if (!string.IsNullOrWhiteSpace(item.Descripcion))
                sb.Append("~T|").Append(bc3Code).Append('|').Append(Clean(item.Descripcion)).Append("|\r\n");
        }

        var usedMaterialCodes = cubicacion
            .Where(c => !string.IsNullOrWhiteSpace(c.Codigo))
            .Select(c => c.Codigo.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (string matCode in usedMaterialCodes)
        {
            materialByCode.TryGetValue(matCode, out var mat);
            var sample = cubicacion.First(c => string.Equals(c.Codigo?.Trim(), matCode, StringComparison.OrdinalIgnoreCase));
            decimal unitPrice = mat != null ? (mat.MatUf + mat.MoUf) : sample.UfUnit;
            sb.Append("~C|").Append(SanitizeCode(matCode)).Append('|')
              .Append(Clean(mat?.Unidad ?? sample.Unidad)).Append('|')
              .Append(Clean(mat?.Descripcion ?? sample.Descripcion)).Append('|')
              .Append(Num(unitPrice)).Append('|')
              .Append(DateTime.Today.ToString("ddMMyyyy")).Append("|1|\r\n");
        }

        string? currentChapter = null;
        var childrenByParent = new Dictionary<string, List<(string Code, decimal Qty)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in itemizado)
        {
            string code = codeById[item.Id];
            if (item.EsTitulo)
            {
                currentChapter = code + "#";
                chapterChildren.Add(currentChapter);
                continue;
            }

            string parent = currentChapter ?? RootCode;
            if (!childrenByParent.TryGetValue(parent, out var list))
                childrenByParent[parent] = list = new List<(string, decimal)>();
            list.Add((code, item.Cantidad == 0m ? 1m : item.Cantidad));
        }

        if (chapterChildren.Count > 0)
        {
            sb.Append("~D|").Append(RootCode).Append('|');
            foreach (string chapter in chapterChildren)
                sb.Append(chapter).Append('\\').Append("1\\").Append("1\\");
            sb.Append("|\r\n");
        }

        foreach (var kv in childrenByParent)
        {
            sb.Append("~D|").Append(kv.Key).Append('|');
            foreach (var (code, qty) in kv.Value)
                sb.Append(code).Append('\\').Append("1\\").Append(Num(qty)).Append('\\');
            sb.Append("|\r\n");
        }

        foreach (var item in itemizado.Where(i => !i.EsTitulo))
        {
            var rows = cubicacion
                .Where(c => string.Equals(c.ItemId, item.Id, StringComparison.OrdinalIgnoreCase)
                            && !string.IsNullOrWhiteSpace(c.Codigo))
                .ToList();
            if (rows.Count == 0) continue;

            decimal itemQty = item.Cantidad == 0m ? 1m : item.Cantidad;
            sb.Append("~D|").Append(codeById[item.Id]).Append('|');
            foreach (var row in rows)
                sb.Append(SanitizeCode(row.Codigo.Trim())).Append('\\').Append("1\\").Append(Num(row.Cantidad / itemQty)).Append('\\');
            sb.Append("|\r\n");
        }

        File.WriteAllText(path, sb.ToString(), Bc3Encoding);
    }

    public sealed class Bc3ImportResult
    {
        public List<ItemizadoRow> Itemizado { get; } = new();
        public List<MaterialRow> Materiales { get; } = new();
        public List<CubicacionRow> Cubicacion { get; } = new();
        public List<MeasurementLineRow> Mediciones { get; } = new();
        public string ProjectName { get; set; } = "";
        public int ConceptCount { get; set; }
        public List<string> Warnings { get; } = new();
    }

    private sealed class Bc3Concept
    {
        public string Code = "";
        public string Unit = "";
        public string Summary = "";
        public decimal Price;
        public string Type = "";
        public bool IsChapter => Code.EndsWith("#", StringComparison.Ordinal);
        public bool IsRoot => Code.EndsWith("##", StringComparison.Ordinal);
        public string CleanCode => Code.TrimEnd('#');
    }

    public static Bc3ImportResult Import(string path)
    {
        if (!File.Exists(path))
        {
            throw new ProjectOperationException(
                ProjectOperationKind.Bc3Import,
                "No existe el archivo BC3 seleccionado.");
        }

        try
        {
            return ImportCore(path);
        }
        catch (ProjectOperationException)
        {
            throw;
        }
        catch (DecoderFallbackException ex)
        {
            throw new ProjectOperationException(
                ProjectOperationKind.Bc3Import,
                "El archivo BC3 usa una codificación no compatible. Exporta de nuevo desde Presto o Arquímedes en formato FIEBDC-3 estándar.",
                ex);
        }
        catch (IOException ex)
        {
            throw new ProjectOperationException(
                ProjectOperationKind.Bc3Import,
                "No se pudo leer el archivo BC3. Verifica que no esté abierto en otra aplicación y que tengas permiso de lectura.",
                ex);
        }
        catch (Exception ex)
        {
            throw new ProjectOperationException(
                ProjectOperationKind.Bc3Import,
                "El archivo BC3 no se pudo interpretar. Verifica que sea un FIEBDC-3 válido y no esté corrupto.",
                ex);
        }
    }

    private static Bc3ImportResult ImportCore(string path)
    {
        var result = new Bc3ImportResult();
        var concepts = new Dictionary<string, Bc3Concept>(StringComparer.OrdinalIgnoreCase);
        var decomposition = new Dictionary<string, List<(string Child, decimal Yield)>>(StringComparer.OrdinalIgnoreCase);
        var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var rawMeasurements = new Dictionary<string, List<(string ParentCode, decimal N, decimal L, decimal A, decimal H, string Comentario, string Plano)>>(StringComparer.OrdinalIgnoreCase);

        foreach (string record in ReadRecords(path))
        {
            if (record.Length < 2 || record[0] != '~') continue;
            char kind = char.ToUpperInvariant(record[1]);
            string body = record.Length > 3 ? record[3..] : "";
            var fields = body.Split(FieldSep);

            switch (kind)
            {
                case 'C':
                {
                    if (fields.Length < 2) break;
                    var c = new Bc3Concept
                    {
                        Code = fields[0].Trim(),
                        Unit = fields.Length > 1 ? fields[1].Trim() : "",
                        Summary = fields.Length > 2 ? fields[2].Trim() : "",
                        Price = fields.Length > 3 ? ParseNum(FirstSubfield(fields[3])) : 0m,
                        Type = fields.Length > 5 ? fields[5].Trim() : ""
                    };
                    if (!string.IsNullOrEmpty(c.Code)) concepts[c.Code] = c;
                    break;
                }
                case 'D':
                case 'Y':
                {
                    if (fields.Length < 2) break;
                    string parent = fields[0].Trim();
                    var children = new List<(string, decimal)>();
                    var sub = fields[1].Split('\\');
                    for (int i = 0; i < sub.Length; i += 3)
                    {
                        string child = sub[i].Trim();
                        if (string.IsNullOrEmpty(child)) continue;
                        decimal factor = i + 1 < sub.Length ? ParseNum(sub[i + 1], 1m) : 1m;
                        decimal yield = i + 2 < sub.Length ? ParseNum(sub[i + 2], 1m) : 1m;
                        if (factor == 0m) factor = 1m;
                        if (yield == 0m) yield = 1m;
                        children.Add((child, factor * yield));
                    }
                    if (children.Count > 0) decomposition[parent] = children;
                    break;
                }
                case 'T':
                {
                    if (fields.Length < 2) break;
                    texts[fields[0].Trim()] = fields[1].Trim();
                    break;
                }
                case 'M':
                {
                    if (fields.Length < 2) break;
                    string parentCode = fields[0].Trim();
                    string nStr = fields.Length > 1 ? FirstSubfield(fields[1]) : "";
                    string longStr = fields.Length > 2 ? FirstSubfield(fields[2]) : "";
                    string anchStr = fields.Length > 3 ? FirstSubfield(fields[3]) : "";
                    string altStr = fields.Length > 4 ? FirstSubfield(fields[4]) : "";
                    string comentario = fields.Length > 5 ? fields[5].Trim() : "";
                    string plano = fields.Length > 6 ? fields[6].Trim() : "";

                    decimal n = ParseNum(nStr);
                    decimal longitud = ParseNum(longStr);
                    decimal anchura = ParseNum(anchStr);
                    decimal altura = ParseNum(altStr);

                    if (!rawMeasurements.TryGetValue(parentCode, out var list))
                        rawMeasurements[parentCode] = list = new List<(string ParentCode, decimal N, decimal L, decimal A, decimal H, string Comentario, string Plano)>();
                    list.Add((parentCode, n, longitud, anchura, altura, comentario, plano));
                    break;
                }
            }
        }

        result.ConceptCount = concepts.Count;
        if (concepts.Count == 0)
        {
            result.Warnings.Add("El archivo no contiene conceptos (~C). ¿Es un BC3 válido?");
            return result;
        }

        var root = concepts.Values.FirstOrDefault(c => c.IsRoot)
                   ?? concepts.Values.FirstOrDefault(c => decomposition.ContainsKey(c.Code));
        result.ProjectName = root?.Summary ?? Path.GetFileNameWithoutExtension(path);

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var materialCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var conceptToItemId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string NewItemId(string conceptCode)
        {
            string id = Guid.NewGuid().ToString("N");
            conceptToItemId[conceptCode] = id;
            return id;
        }

        void WalkChapter(string code, int level)
        {
            if (!visited.Add(code)) return;
            if (!decomposition.TryGetValue(code, out var children)) return;

            foreach (var (childCode, qty) in children)
            {
                if (!concepts.TryGetValue(childCode, out var child) &&
                    !concepts.TryGetValue(childCode + "#", out child) &&
                    !concepts.TryGetValue(childCode.TrimEnd('#'), out child))
                {
                    result.Warnings.Add($"Concepto no encontrado: {childCode}");
                    continue;
                }

                bool hasChildren = decomposition.ContainsKey(child.Code);
                bool childrenAreLeaves = hasChildren && decomposition[child.Code]
                    .All(x => !decomposition.ContainsKey(x.Child) && !decomposition.ContainsKey(x.Child + "#"));

                if (child.IsChapter && !child.IsRoot)
                {
                    string childId = NewItemId(child.Code);
                    result.Itemizado.Add(new ItemizadoRow
                    {
                        Id = childId,
                        Item = child.CleanCode,
                        WBSCode = child.CleanCode,
                        Descripcion = TextFor(child, texts),
                        Unidad = "",
                        Cantidad = 1m,
                        EsTitulo = true,
                        NivelJerarquico = level
                    });
                    WalkChapter(child.Code, level + 1);
                }
                else if (hasChildren && childrenAreLeaves)
                {
                    string partidaId = NewItemId(child.Code);
                    var partida = new ItemizadoRow
                    {
                        Id = partidaId,
                        Item = child.CleanCode,
                        WBSCode = child.CleanCode,
                        Descripcion = TextFor(child, texts),
                        Unidad = string.IsNullOrWhiteSpace(child.Unit) ? "GL" : child.Unit,
                        Cantidad = qty,
                        EsTitulo = false,
                        NivelJerarquico = level
                    };
                    result.Itemizado.Add(partida);

                    foreach (var (resCode, yieldQty) in decomposition[child.Code])
                    {
                        if (!concepts.TryGetValue(resCode, out var res)) continue;
                        AddMaterial(result, materialCodes, res, texts);
                        bool isLabor = res.Type == "2" || res.Type == "3";
                        result.Cubicacion.Add(new CubicacionRow
                        {
                            ItemId = partidaId,
                            Tipo = isLabor ? "MO" : "MAT",
                            Codigo = res.CleanCode,
                            Descripcion = TextFor(res, texts),
                            Unidad = res.Unit,
                            Cantidad = Math.Round(yieldQty * (qty == 0m ? 1m : qty), 4),
                            MatUf = isLabor ? 0m : res.Price,
                            MoUf = isLabor ? res.Price : 0m
                        });
                    }
                }
                else if (hasChildren)
                {
                    string childId = NewItemId(child.Code);
                    result.Itemizado.Add(new ItemizadoRow
                    {
                        Id = childId,
                        Item = child.CleanCode,
                        WBSCode = child.CleanCode,
                        Descripcion = TextFor(child, texts),
                        Cantidad = 1m,
                        EsTitulo = true,
                        NivelJerarquico = level
                    });
                    WalkChapter(child.Code, level + 1);
                }
                else
                {
                    string partidaId = NewItemId(child.Code);
                    var partida = new ItemizadoRow
                    {
                        Id = partidaId,
                        Item = child.CleanCode,
                        WBSCode = child.CleanCode,
                        Descripcion = TextFor(child, texts),
                        Unidad = string.IsNullOrWhiteSpace(child.Unit) ? "GL" : child.Unit,
                        Cantidad = qty,
                        EsTitulo = false,
                        NivelJerarquico = level
                    };
                    result.Itemizado.Add(partida);

                    if (child.Price != 0m)
                    {
                        result.Cubicacion.Add(new CubicacionRow
                        {
                            ItemId = partidaId,
                            Tipo = "MAT",
                            Codigo = child.CleanCode,
                            Descripcion = TextFor(child, texts),
                            Unidad = partida.Unidad,
                            Cantidad = qty == 0m ? 1m : qty,
                            MatUf = child.Price,
                            MoUf = 0m
                        });
                        AddMaterial(result, materialCodes, child, texts);
                    }
                }
            }
        }

        if (root != null) WalkChapter(root.Code, 1);
        else result.Warnings.Add("No se encontró concepto raíz; no se importó la estructura.");

        foreach (var kv in rawMeasurements)
        {
            string parentCode = kv.Key.TrimEnd('#');
            if (!conceptToItemId.TryGetValue(parentCode, out var itemId) &&
                !conceptToItemId.TryGetValue(parentCode + "#", out itemId))
            {
                result.Warnings.Add($"Medición sin partida destino: {kv.Key}");
                continue;
            }
            int orden = 0;
            foreach (var m in kv.Value)
            {
                result.Mediciones.Add(new MeasurementLineRow
                {
                    ItemId = itemId,
                    Orden = ++orden,
                    Comentario = m.Comentario,
                    Unidades = m.N,
                    Longitud = m.L,
                    Anchura = m.A,
                    Altura = m.H,
                    Plano = m.Plano
                });
            }
        }

        return result;
    }

    private static void AddMaterial(Bc3ImportResult result, HashSet<string> seen, Bc3Concept concept, Dictionary<string, string> texts)
    {
        string code = concept.CleanCode;
        if (string.IsNullOrWhiteSpace(code) || !seen.Add(code)) return;
        bool isLabor = concept.Type == "2" || concept.Type == "3";
        result.Materiales.Add(new MaterialRow
        {
            Codigo = code,
            Descripcion = TextFor(concept, texts),
            Unidad = concept.Unit,
            Categoria = isLabor ? "Mano de obra" : "Importado BC3",
            MatUf = isLabor ? 0m : concept.Price,
            MoUf = isLabor ? concept.Price : 0m,
            OrigenPrecio = "Importación BC3",
            FechaPrecio = DateTime.Today
        });
    }

    private static string TextFor(Bc3Concept c, Dictionary<string, string> texts)
        => texts.TryGetValue(c.Code, out string? t) && !string.IsNullOrWhiteSpace(t) ? t : c.Summary;

    private static IEnumerable<string> ReadRecords(string path)
    {
        string content = File.ReadAllText(path, Bc3Encoding);
        var sb = new StringBuilder();
        foreach (string raw in content.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.StartsWith("~", StringComparison.Ordinal))
            {
                if (sb.Length > 0) yield return sb.ToString();
                sb.Clear();
            }
            sb.Append(line);
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    private static string FirstSubfield(string field)
    {
        int idx = field.IndexOf('\\');
        return idx < 0 ? field : field[..idx];
    }

    private static decimal ParseNum(string value, decimal fallback = 0m)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        value = value.Trim();
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal r)) return r;
        if (decimal.TryParse(value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
        return fallback;
    }

    private static string Num(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Clean(string? value)
        => (value ?? "").Replace("|", "/").Replace("~", "-").Replace("\\", "/").Replace("\r", " ").Replace("\n", " ").Trim();

    private static string SanitizeCode(string code)
    {
        var sb = new StringBuilder(code.Length);
        foreach (char ch in code.Trim())
            sb.Append(ch is '|' or '~' or '\\' or '#' ? '_' : ch);
        string result = sb.ToString();
        return string.IsNullOrWhiteSpace(result) ? "SIN_CODIGO" : result;
    }

    private static string FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";
}
