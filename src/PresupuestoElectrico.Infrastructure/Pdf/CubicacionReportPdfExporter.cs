using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PresupuestoElectrico;

/// <summary>
/// PDF ligero de memoria de cálculo por partida/área, sin dependencia de WinForms.
/// </summary>
public sealed class CubicacionReportPdfExporter : ICubicacionReportPdfExporter
{
    private readonly ICurrencyConversionService currencyConversion;

    public CubicacionReportPdfExporter()
        : this(new CurrencyConversionService())
    {
    }

    public CubicacionReportPdfExporter(ICurrencyConversionService currencyConversion)
    {
        this.currencyConversion = currencyConversion;
    }

    public void Export(ExportProjectContext context, string path)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Ruta de exportación vacía.", nameof(path));
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        WritePdf(path, BuildPages(context));
    }

    private List<List<string>> BuildPages(ExportProjectContext ctx)
    {
        var pages = new List<List<string>>();
        string f(decimal value) => value.ToString("#,##0.###", CultureInfo.GetCultureInfo("es-CL"));
        string uf(decimal value) => "UF " + value.ToString("#,##0.000", CultureInfo.GetCultureInfo("es-CL"));
        string money(decimal value) => currencyConversion.FormatMoneyFromUf(value, ctx.CurrencyLabel, ctx.Project.ValorUfClp, ctx.Project.TipoCambioUsdClp);

        pages.Add(new List<string>
        {
            "MEMORIA DE CUBICACION",
            $"Proyecto: {ctx.ProjectTitle}",
            $"Cliente: {ctx.ClientName}",
            $"Ubicacion: {ctx.Location}",
            $"Fecha emision: {ctx.ExportedAt:dd/MM/yyyy HH:mm}",
            $"Moneda: {ctx.CurrencyLabel}",
            "",
            "Este reporte resume, por partida y area, los materiales y cantidades considerados en la cubicacion.",
            "Es un documento de revision tecnica para constructora/mandante."
        });

        var rowsByItem = ctx.Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && (!string.IsNullOrWhiteSpace(x.Codigo) || x.Cantidad != 0m))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in ctx.Itemizado.Where(x => !x.EsTitulo))
        {
            rowsByItem.TryGetValue(item.Id, out var cubRows);
            cubRows ??= new();
            if (cubRows.Count == 0) continue;

            var page = new List<string>
            {
                $"PARTIDA {Safe(item.Item)} · {Short(item.Descripcion, 72)}",
                $"Unidad: {Safe(item.Unidad)}   Cantidad partida: {f(item.Cantidad)}   Subtotal: {uf(cubRows.Sum(x => x.UfTotal))}",
                "",
                "Area | Codigo | Material | UD | Cant. | Unit UF | Total UF",
            };

            foreach (var line in cubRows.OrderBy(x => x.Area).ThenBy(x => x.Codigo).Take(28))
            {
                page.Add($"{Short(line.Area, 14)} | {Short(line.Codigo, 12)} | {Short(line.Descripcion, 38)} | {line.Unidad} | {f(line.Cantidad)} | {f(line.UfUnit)} | {f(line.UfTotal)}");
                string expr = BuildExpressionSummary(ctx, line);
                if (!string.IsNullOrWhiteSpace(expr) && expr != "Cantidad directa")
                    page.Add("  Calc: " + Short(expr, 108));
                string rules = BuildRuleSummary(line);
                if (!string.IsNullOrWhiteSpace(rules) && rules != "Global")
                    page.Add("  Reglas: " + Short(rules, 108));
            }

            if (cubRows.Count > 28)
                page.Add($"... {cubRows.Count - 28:N0} lineas adicionales disponibles en el Excel de memoria de cubicacion.");

            pages.Add(page);
        }

        var areaPage = new List<string> { "RESUMEN POR AREA", "", "Area | Lineas | Materiales | Total UF | Total " + ctx.CurrencyLabel };
        foreach (var area in ctx.Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) || x.Cantidad != 0m)
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim())
            .OrderByDescending(g => g.Sum(x => x.UfTotal))
            .Take(40))
        {
            decimal totalUf = area.Sum(x => x.UfTotal);
            areaPage.Add($"{Short(area.Key, 40)} | {area.Count():N0} | {area.Select(x => x.Codigo).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count():N0} | {uf(totalUf)} | {money(totalUf)}");
        }
        pages.Add(areaPage);

        if (pages.Count == 1)
            pages.Add(new List<string> { "SIN CUBICACION", "", "No existen lineas de cubicacion para emitir una memoria." });

        return pages;
    }

    private static string BuildExpressionSummary(ExportProjectContext ctx, CubicacionRow line)
    {
        var expressions = line.QtyExpressions ?? Array.Empty<string>();
        if ((expressions.Length == 0 || expressions.All(string.IsNullOrWhiteSpace)) && string.IsNullOrWhiteSpace(line.TotalExpression)) return "Cantidad directa";
        ctx.QtyHeadersByItem.TryGetValue(line.ItemId, out var headers);
        var parts = expressions
            .Select((expr, i) => new { Expr = (expr ?? "").Trim(), Index = i })
            .Where(x => !string.IsNullOrWhiteSpace(x.Expr))
            .Take(8)
            .Select(x =>
            {
                string label = headers != null && x.Index < headers.Length && !string.IsNullOrWhiteSpace(headers[x.Index]) ? headers[x.Index] : $"Q{x.Index + 1}";
                return $"{label}: {x.Expr}";
            }).ToList();
        if (!string.IsNullOrWhiteSpace(line.TotalExpression))
            parts.Add("Total: " + line.TotalExpression.Trim());
        return string.Join(" | ", parts);
    }

    private static string BuildRuleSummary(CubicacionRow line)
    {
        var rules = new List<string>();
        if (line.MermaPctOverride >= 0m) rules.Add($"Merma {line.MermaPctOverride:0.##}%");
        if (line.HerramientasPctOverride >= 0m) rules.Add($"Herr. {line.HerramientasPctOverride:0.##}%");
        if (line.RedondeoMultiplo > 0m) rules.Add($"Redondeo {line.RedondeoModo} {line.RedondeoMultiplo:0.###}");
        return rules.Count == 0 ? "Global" : string.Join(" · ", rules);
    }

    private static void WritePdf(string path, List<List<string>> pages)
    {
        var objects = new List<byte[]>();
        void AddObj(string value) => objects.Add(Encoding.Latin1.GetBytes(value));
        AddObj("<< /Type /Catalog /Pages 2 0 R >>");
        int pagesObjIndex = 2;
        int fontObj = 3;
        AddObj("<< /Type /Pages /Kids [] /Count 0 >>");
        AddObj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");

        var pageObjNums = new List<int>();
        var contentObjNums = new List<int>();
        foreach (var _ in pages)
        {
            pageObjNums.Add(objects.Count + 1);
            AddObj("");
            contentObjNums.Add(objects.Count + 1);
            AddObj("");
        }

        objects[pagesObjIndex - 1] = Encoding.Latin1.GetBytes($"<< /Type /Pages /Kids [{string.Join(" ", pageObjNums.Select(n => n + " 0 R"))}] /Count {pages.Count} >>");

        for (int i = 0; i < pages.Count; i++)
        {
            string content = BuildPdfContent(pages[i], i + 1, pages.Count);
            int len = Encoding.Latin1.GetByteCount(content);
            objects[pageObjNums[i] - 1] = Encoding.Latin1.GetBytes($"<< /Type /Page /Parent {pagesObjIndex} 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 {fontObj} 0 R >> >> /Contents {contentObjNums[i]} 0 R >>");
            objects[contentObjNums[i] - 1] = Encoding.Latin1.GetBytes($"<< /Length {len} >>\nstream\n{content}\nendstream");
        }

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        var header = Encoding.Latin1.GetBytes("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n");
        fs.Write(header, 0, header.Length);
        var offsets = new List<long> { 0 };
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(fs.Position);
            var objHeader = Encoding.ASCII.GetBytes($"{i + 1} 0 obj\n");
            fs.Write(objHeader, 0, objHeader.Length);
            fs.Write(objects[i], 0, objects[i].Length);
            var objFooter = Encoding.ASCII.GetBytes("\nendobj\n");
            fs.Write(objFooter, 0, objFooter.Length);
        }
        long xref = fs.Position;
        using var writer = new StreamWriter(fs, Encoding.ASCII, 1024, leaveOpen: true);
        writer.Write($"xref\n0 {objects.Count + 1}\n");
        writer.Write("0000000000 65535 f \n");
        foreach (long off in offsets.Skip(1)) writer.Write($"{off:0000000000} 00000 n \n");
        writer.Write($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        writer.Flush();
    }

    private static string BuildPdfContent(List<string> lines, int page, int totalPages)
    {
        var sb = new StringBuilder();
        int y = 555;
        for (int i = 0; i < lines.Count && y > 36; i++)
        {
            bool title = i == 0;
            int size = title ? 14 : 8;
            string text = Escape(RemoveUnsupported(lines[i]));
            sb.Append($"BT /F1 {size} Tf 1 0 0 1 36 {y} Tm ({text}) Tj ET\n");
            y -= title ? 24 : 13;
        }
        sb.Append($"BT /F1 7 Tf 1 0 0 1 36 20 Tm (Pagina {page} de {totalPages}) Tj ET\n");
        return sb.ToString();
    }

    private static string Safe(string text) => string.IsNullOrWhiteSpace(text) ? "-" : text.Trim();
    private static string Short(string text, int max)
    {
        text = (text ?? "").Trim();
        return text.Length <= max ? text : text[..Math.Max(0, max - 1)] + "...";
    }
    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    private static string RemoveUnsupported(string value)
    {
        var sb = new StringBuilder();
        foreach (char ch in value ?? "")
        {
            if (ch <= 255) sb.Append(ch);
            else if (ch == '²') sb.Append('2');
            else if (ch == '→' || ch == '›') sb.Append('>');
            else if (ch == '—') sb.Append('-');
            else if (ch == '…') sb.Append("...");
            else sb.Append(' ');
        }
        return sb.ToString();
    }
}
