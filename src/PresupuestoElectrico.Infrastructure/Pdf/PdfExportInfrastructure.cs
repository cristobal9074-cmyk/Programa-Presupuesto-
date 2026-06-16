using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace PresupuestoElectrico;

/// <summary>
/// Exportador PDF reusable/testeable. No depende de WinForms.
/// </summary>
public sealed class PdfExportInfrastructure : IPdfProjectExporter
{
    private readonly IBudgetCalculationService budgetCalculation;
    private readonly ICurrencyConversionService currencyConversion;

    public PdfExportInfrastructure()
        : this(new BudgetCalculationService(), new CurrencyConversionService())
    {
    }

    public PdfExportInfrastructure(IBudgetCalculationService budgetCalculation, ICurrencyConversionService currencyConversion)
    {
        this.budgetCalculation = budgetCalculation;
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
        var project = ctx.Project;
        var offer = ctx.OfferSettings;
        var settings = ctx.BudgetSettings;
        var cost = budgetCalculation.CalculateBudget(ctx.Cubicacion, settings, ctx.Apus, ctx.Itemizado, ctx.OrdenesCambio);
        decimal netUf = ctx.OfferNetAmountUf > 0m ? ctx.OfferNetAmountUf : (cost.TotalVentaNetoUf > 0m ? cost.TotalVentaNetoUf : cost.TotalVentaUf);
        DateTime offerDate = offer.OfferDate == default ? DateTime.Today : offer.OfferDate;
        DateTime validUntil = offerDate.AddDays(Math.Max(1, offer.ValidityDays));
        string money(decimal uf) => currencyConversion.FormatMoneyFromUf(uf, ctx.CurrencyLabel, project.ValorUfClp, project.TipoCambioUsdClp);
        string clp(decimal uf) => currencyConversion.FormatMoneyFromUf(uf, CurrencyConversionService.CurrencyClp, project.ValorUfClp, project.TipoCambioUsdClp);
        string f(decimal value) => value.ToString("#,##0.000", CultureInfo.GetCultureInfo("es-CL"));
        string folio = BuildOfferFolio(ctx, offerDate);
        string hash = BuildOfferHash(ctx, cost, netUf, folio);

        var pages = new List<List<string>>();

        pages.Add(new List<string>
        {
            "@COVER",
            Safe(offer.OfferTitle),
            Safe(offer.CompanyName),
            $"RUT {Safe(offer.CompanyRut)}",
            Safe(offer.CompanyAddress),
            $"{Safe(offer.CompanyPhone)} | {Safe(offer.CompanyEmail)}",
            Safe(offer.CompanyWebsite),
            "",
            $"Folio interno: {folio}",
            $"Oferta N: {Safe(offer.OfferNumber)} · {Safe(offer.RevisionTag)}",
            $"Version presupuesto: {ctx.ProductVersion} | Formato proyecto {ctx.ProjectFormatVersion} | Motor {ctx.CalculationEngineVersion}",
            $"Hash interno: {hash}",
            $"Fecha: {offerDate:dd/MM/yyyy} | Validez hasta: {validUntil:dd/MM/yyyy}",
            "",
            $"Proyecto: {ctx.ProjectTitle}",
            $"Cliente: {ctx.ClientName}",
            $"Ubicacion: {ctx.Location}",
            "",
            $"TOTAL NETO OFERTA: UF {f(netUf)}",
            $"TOTAL REFERENCIAL CLP: {clp(netUf)}",
            offer.IncludeIvaNote ? "Valores netos, agregar IVA cuando corresponda." : "Valores segun condiciones comerciales indicadas.",
            "",
            "Oferta tecnica y comercial"
        });

        if (offer.IncludePresentationLetter && !string.IsNullOrWhiteSpace(offer.PresentationLetterText))
        {
            var page = NewStandardPage(ctx, "CARTA DE PRESENTACION", folio, hash);
            page.Add(string.IsNullOrWhiteSpace(offer.PresentationLetterTitle) ? "Carta de presentacion" : offer.PresentationLetterTitle);
            page.Add("");
            page.AddRange(WrapParagraphs(offer.PresentationLetterText, 88));
            pages.Add(page);
        }

        pages.Add(NewStandardPage(ctx, "RESUMEN EJECUTIVO", folio, hash,
            $"Proyecto: {ctx.ProjectTitle}",
            $"Cliente: {ctx.ClientName}",
            $"Referencia: {Safe(offer.Reference)}",
            $"N oferta: {Safe(offer.OfferNumber)} · {Safe(offer.RevisionTag)}",
            $"Validez: {offer.ValidityDays} dias, hasta {validUntil:dd/MM/yyyy}",
            $"Plazo ejecucion: {Safe(offer.ProjectDuration)}",
            "",
            $"Materiales: UF {f(cost.MaterialesUf)} | {money(cost.MaterialesUf)}",
            $"Mano de obra: UF {f(cost.ManoObraUf)} | {money(cost.ManoObraUf)}",
            $"Costo directo: UF {f(cost.CostoDirectoUf)} | {money(cost.CostoDirectoUf)}",
            $"Gastos generales: UF {f(cost.GastosGeneralesUf)} | {money(cost.GastosGeneralesUf)}",
            $"Utilidad: UF {f(cost.UtilidadUf)} | {money(cost.UtilidadUf)}",
            $"Total venta neto: UF {f(netUf)}",
            $"Total referencial CLP: {clp(netUf)}",
            $"UF/m2: {(cost.UfM2 > 0m ? cost.UfM2.ToString("N3", CultureInfo.GetCultureInfo("es-CL")) : "No configurado")}",
            "",
            "El presente resumen corresponde a la valorizacion comercial del alcance indicado. Detalles tecnicos, cubicacion y APU quedan como respaldo interno/anexos segun corresponda."));

        pages.Add(BuildTextPage(ctx, "ALCANCE INCLUIDO", offer.ScopeText, folio, hash));
        pages.Add(BuildTextPage(ctx, "EXCLUSIONES", offer.ExclusionsText, folio, hash));
        pages.Add(BuildTextPage(ctx, "CONDICIONES COMERCIALES", offer.CommercialConditionsText, folio, hash));
        pages.Add(BuildTextPage(ctx, "OBSERVACIONES", offer.ObservationsText, folio, hash));

        var offerRows = BuildOfferRows(ctx, cost);
        var itemPage = NewStandardPage(ctx, "TABLA DE PARTIDAS", folio, hash, "Item | Descripcion | UD | Cant. | Total UF | Total CLP");
        foreach (var row in offerRows.Take(34))
        {
            string total = row.TotalUf > 0m ? f(row.TotalUf) : "";
            string totalClp = row.TotalUf > 0m ? clp(row.TotalUf) : "";
            itemPage.Add($"{row.Item} | {Short(row.Descripcion, 46)} | {row.Unidad} | {row.Cantidad:N2} | {total} | {totalClp}");
        }
        if (offerRows.Count > 34)
            itemPage.Add($"Anexo: {offerRows.Count - 34:N0} partidas adicionales disponibles en Excel de respaldo.");
        itemPage.Add("");
        itemPage.Add($"TOTAL NETO | UF {f(netUf)} | {clp(netUf)}");
        if (offer.IncludeIvaNote) itemPage.Add("Nota: valores netos, agregar IVA.");
        pages.Add(itemPage);

        var areaPage = NewStandardPage(ctx, "ANEXO A - RESUMEN POR AREAS", folio, hash, "Area | Total UF | Total " + ctx.CurrencyLabel);
        var areas = budgetCalculation.GetAreaTotals(ctx.Cubicacion).Take(38).ToList();
        if (areas.Count == 0) areaPage.Add($"General | UF {f(netUf)} | {money(netUf)}");
        foreach (var a in areas) areaPage.Add($"{Short(a.Area, 52)} | UF {f(a.Total)} | {money(a.Total)}");
        pages.Add(areaPage);

        var specPage = NewStandardPage(ctx, "ANEXO B - MARCAS Y ESPECIFICACIONES", folio, hash, "Categoria | Marca | Especificacion");
        foreach (var p in offer.Productos.Take(36))
            specPage.Add($"{Short(p.Categoria, 24)} | {Short(p.Marca, 26)} | {Short(p.Especificacion, 40)}");
        if (!offer.Productos.Any()) specPage.Add("Productos | Por definir | Editar en datos de oferta PDF");
        pages.Add(specPage);

        var planPage = NewStandardPage(ctx, "ANEXO C - LISTADO DE PLANOS", folio, hash, "Rev. | Codigo | Descripcion | Disciplina");
        foreach (var p in offer.Planos.Take(40))
            planPage.Add($"{Short(p.Revision, 8)} | {Short(p.Codigo, 22)} | {Short(p.Descripcion, 48)} | {Short(p.Disciplina, 18)}");
        if (!offer.Planos.Any()) planPage.Add(" | | Agregar listado de planos desde la ventana editable de oferta PDF | ");
        pages.Add(planPage);

        pages.Add(NewStandardPage(ctx, "ACEPTACION Y FIRMA", folio, hash,
            "La presente oferta se emite para revision, aceptacion y archivo del cliente.",
            "La ejecucion de trabajos adicionales o modificaciones debera formalizarse mediante orden de cambio aprobada.",
            "",
            "",
            "________________________________________",
            Safe(offer.SignatureName),
            Safe(offer.SignatureRole),
            Safe(offer.CompanyName),
            string.Join(" | ", new[] { offer.SignaturePhone, offer.SignatureEmail }.Where(x => !string.IsNullOrWhiteSpace(x))),
            "",
            $"Folio interno: {folio}",
            $"Hash SHA-256: {hash}",
            $"Version presupuesto: {ctx.VersionSummary}"));

        return pages;
    }

    private static List<string> NewStandardPage(ExportProjectContext ctx, string title, string folio, string hash, params string[] body)
    {
        var page = new List<string>
        {
            "@STANDARD",
            title,
            $"Proyecto: {ctx.ProjectTitle}",
            $"Cliente: {ctx.ClientName}",
            $"Folio: {folio} | Hash: {hash}",
            ""
        };
        page.AddRange(body);
        return page;
    }

    private List<OfferRow> BuildOfferRows(ExportProjectContext ctx, CostBreakdown cost)
    {
        decimal ventaNeta = ctx.OfferNetAmountUf > 0m ? ctx.OfferNetAmountUf : (cost.TotalVentaNetoUf > 0m ? cost.TotalVentaNetoUf : cost.TotalVentaUf);
        var cubicacionByItem = ctx.Cubicacion.Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
        var apuByItem = ctx.Apus.Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.Sum(x => x.TotalPartidaUf), StringComparer.OrdinalIgnoreCase);
        decimal baseTotal = 0m;
        foreach (var item in ctx.Itemizado.Where(x => !x.EsTitulo))
        {
            cubicacionByItem.TryGetValue(item.Id, out decimal cub);
            apuByItem.TryGetValue(item.Id, out decimal apu);
            baseTotal += cub > 0m ? cub : apu;
        }
        if (baseTotal <= 0m) baseTotal = Math.Max(1m, ctx.Cubicacion.Sum(x => x.UfTotal) + ctx.Apus.Sum(x => x.TotalPartidaUf));
        decimal factor = ventaNeta > 0m ? ventaNeta / baseTotal : 1m;
        var rows = new List<OfferRow>();
        foreach (var item in ctx.Itemizado)
        {
            cubicacionByItem.TryGetValue(item.Id, out decimal cubUf);
            apuByItem.TryGetValue(item.Id, out decimal apuUf);
            rows.Add(new OfferRow
            {
                Item = item.Item,
                Descripcion = item.Descripcion,
                Unidad = item.Unidad,
                Cantidad = item.Cantidad,
                TotalUf = item.EsTitulo ? 0m : ((cubUf > 0m ? cubUf : apuUf) * factor)
            });
        }
        if (rows.Count == 0) rows.Add(new OfferRow { Item = "1", Descripcion = ctx.ProjectTitle, Unidad = "GL", Cantidad = 1m, TotalUf = ventaNeta });
        return rows;
    }

    private List<string> BuildTextPage(ExportProjectContext ctx, string title, string text, string folio, string hash)
    {
        var lines = NewStandardPage(ctx, title, folio, hash);
        lines.AddRange(WrapParagraphs(text, 88));
        return lines;
    }

    private static string BuildOfferFolio(ExportProjectContext ctx, DateTime offerDate)
    {
        string source = string.Join("|", ctx.ProjectTitle, ctx.ClientName, ctx.OfferSettings.OfferNumber, offerDate.ToString("yyyyMMdd"), ProductVersionInfo.ProductVersion);
        string hash = ShortHash(source, 8);
        string date = offerDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(ctx.OfferSettings.OfferNumber)
            ? $"PE-{date}-{hash}"
            : $"PE-{date}-{SanitizeFolio(ctx.OfferSettings.OfferNumber)}-{hash}";
    }

    private static string BuildOfferHash(ExportProjectContext ctx, CostBreakdown cost, decimal netUf, string folio)
    {
        string payload = string.Join("|",
            folio,
            ctx.ProductVersion,
            ctx.ProjectFormatVersion,
            ctx.CalculationEngineVersion,
            ctx.ProjectTitle,
            ctx.ClientName,
            ctx.ExportedAt.ToString("O", CultureInfo.InvariantCulture),
            netUf.ToString(CultureInfo.InvariantCulture),
            cost.TotalVentaUf.ToString(CultureInfo.InvariantCulture),
            ctx.Itemizado.Count,
            ctx.Cubicacion.Count,
            ctx.Apus.Count);
        return ShortHash(payload, 16);
    }

    private static string ShortHash(string payload, int length)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload ?? ""));
        return Convert.ToHexString(bytes)[..Math.Min(length, 64)];
    }

    private static string SanitizeFolio(string value)
    {
        var chars = value.Trim().Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_').ToArray();
        string clean = new(chars);
        return string.IsNullOrWhiteSpace(clean) ? "OFERTA" : clean;
    }

    private static List<string> WrapParagraphs(string text, int maxChars)
    {
        var output = new List<string>();
        foreach (string paragraph in (text ?? "").Replace("\r", "").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(paragraph))
            {
                output.Add("");
                continue;
            }
            string remaining = paragraph.Trim();
            while (remaining.Length > maxChars)
            {
                int cut = remaining.LastIndexOf(' ', Math.Min(maxChars, remaining.Length - 1));
                if (cut < 20) cut = maxChars;
                output.Add(remaining[..cut].Trim());
                remaining = remaining[cut..].Trim();
            }
            if (remaining.Length > 0) output.Add(remaining);
        }
        return output;
    }

    private static string Short(string text, int max)
    {
        text = (text ?? "").Trim();
        if (text.Length <= max) return text;
        return text[..Math.Max(0, max - 1)] + "...";
    }

    private static string Safe(string text) => string.IsNullOrWhiteSpace(text) ? "-" : text.Trim();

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
            objects[pageObjNums[i] - 1] = Encoding.Latin1.GetBytes($"<< /Type /Page /Parent {pagesObjIndex} 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 {fontObj} 0 R >> >> /Contents {contentObjNums[i]} 0 R >>");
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
        bool cover = lines.Count > 0 && lines[0] == "@COVER";
        bool standard = lines.Count > 0 && lines[0] == "@STANDARD";
        if (cover) return BuildCoverContent(lines.Skip(1).ToList(), page, totalPages);
        if (standard) return BuildStandardContent(lines.Skip(1).ToList(), page, totalPages);

        var sb = new StringBuilder();
        int y = 800;
        for (int i = 0; i < lines.Count && y > 52; i++)
        {
            bool title = i == 0;
            int size = title ? 15 : 9;
            string text = Escape(RemoveUnsupported(lines[i]));
            sb.Append($"BT /F1 {size} Tf 1 0 0 1 50 {y} Tm ({text}) Tj ET\n");
            y -= title ? 28 : 15;
        }
        sb.Append($"BT /F1 8 Tf 1 0 0 1 50 32 Tm (Pagina {page} de {totalPages}) Tj ET\n");
        return sb.ToString();
    }

    private static string BuildCoverContent(List<string> lines, int page, int totalPages)
    {
        var sb = new StringBuilder();
        DrawRect(sb, 0, 752, 595, 90, "0.02 0.20 0.38");
        DrawRect(sb, 48, 682, 86, 86, "0.02 0.20 0.38");
        AddText(sb, "PE", 68, 712, 26, "1 1 1");
        AddText(sb, SafeAt(lines, 1), 150, 724, 15, "0.02 0.20 0.38");
        AddText(sb, SafeAt(lines, 2), 150, 704, 9, "0.25 0.30 0.36");
        AddText(sb, SafeAt(lines, 3), 150, 690, 9, "0.25 0.30 0.36");
        AddText(sb, SafeAt(lines, 4), 150, 676, 9, "0.25 0.30 0.36");

        AddText(sb, SafeAt(lines, 0).ToUpperInvariant(), 48, 610, 24, "0.02 0.20 0.38");
        AddText(sb, SafeAt(lines, 12), 48, 574, 13, "0.05 0.08 0.12");
        AddText(sb, SafeAt(lines, 13), 48, 552, 13, "0.05 0.08 0.12");
        AddText(sb, SafeAt(lines, 14), 48, 530, 11, "0.25 0.30 0.36");

        DrawRect(sb, 48, 360, 499, 126, "0.94 0.97 1.00");
        AddText(sb, SafeAt(lines, 16), 66, 438, 20, "0.02 0.20 0.38");
        AddText(sb, SafeAt(lines, 17), 66, 410, 14, "0.02 0.20 0.38");
        AddText(sb, SafeAt(lines, 18), 66, 386, 10, "0.45 0.18 0.05");

        int y = 300;
        foreach (string line in lines.Skip(7).Take(5))
        {
            AddText(sb, line, 48, y, 9, "0.25 0.30 0.36");
            y -= 16;
        }
        AddFooter(sb, page, totalPages);
        return sb.ToString();
    }

    private static string BuildStandardContent(List<string> lines, int page, int totalPages)
    {
        var sb = new StringBuilder();
        DrawRect(sb, 0, 804, 595, 38, "0.02 0.20 0.38");
        AddText(sb, "Presupuesto Electrico PRO", 42, 818, 9, "1 1 1");
        AddText(sb, SafeAt(lines, 0).ToUpperInvariant(), 42, 760, 16, "0.02 0.20 0.38");
        DrawLine(sb, 42, 748, 553, 748, "0.80 0.86 0.92", 1);

        int y = 724;
        foreach (string meta in lines.Skip(1).Take(3))
        {
            AddText(sb, meta, 42, y, 8, "0.32 0.36 0.42");
            y -= 13;
        }

        y -= 10;
        foreach (string line in lines.Skip(5))
        {
            if (y < 62) break;
            if (line.Contains('|'))
            {
                DrawRect(sb, 42, y - 4, 511, 16, y % 2 == 0 ? "0.97 0.98 1.00" : "1 1 1");
                AddText(sb, line, 48, y, 8, "0.07 0.10 0.15");
            }
            else
            {
                AddText(sb, line, 48, y, string.IsNullOrWhiteSpace(line) ? 8 : 9, "0.07 0.10 0.15");
            }
            y -= string.IsNullOrWhiteSpace(line) ? 10 : 15;
        }

        AddFooter(sb, page, totalPages);
        return sb.ToString();
    }

    private static void AddFooter(StringBuilder sb, int page, int totalPages)
    {
        DrawLine(sb, 42, 45, 553, 45, "0.80 0.86 0.92", 1);
        AddText(sb, $"Pagina {page} de {totalPages}", 42, 28, 8, "0.36 0.40 0.46");
        AddText(sb, ProductVersionInfo.TechnicalSummary, 330, 28, 7, "0.36 0.40 0.46");
    }

    private static void AddText(StringBuilder sb, string text, int x, int y, int size, string rgb)
    {
        sb.Append($"{rgb} rg BT /F1 {size} Tf 1 0 0 1 {x} {y} Tm ({Escape(RemoveUnsupported(text))}) Tj ET\n");
    }

    private static void DrawRect(StringBuilder sb, int x, int y, int w, int h, string rgb)
    {
        sb.Append($"{rgb} rg {x} {y} {w} {h} re f\n");
    }

    private static void DrawLine(StringBuilder sb, int x1, int y1, int x2, int y2, string rgb, decimal width)
    {
        sb.Append($"{rgb} RG {width.ToString(CultureInfo.InvariantCulture)} w {x1} {y1} m {x2} {y2} l S\n");
    }

    private static string SafeAt(IReadOnlyList<string> lines, int index)
        => index >= 0 && index < lines.Count ? lines[index] : "";

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static string RemoveUnsupported(string value)
    {
        var sb = new StringBuilder();
        foreach (char ch in value ?? "")
        {
            if (ch <= 255) sb.Append(ch);
            else if (ch == '²') sb.Append('2');
            else if (ch == '→') sb.Append("->");
            else if (ch == '—') sb.Append('-');
            else if (ch == '…') sb.Append("...");
            else sb.Append(' ');
        }
        return sb.ToString();
    }

    private sealed class OfferRow
    {
        public string Item { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Unidad { get; set; } = "";
        public decimal Cantidad { get; set; }
        public decimal TotalUf { get; set; }
    }
}
