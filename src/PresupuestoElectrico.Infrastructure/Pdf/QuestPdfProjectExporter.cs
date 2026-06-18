using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PresupuestoElectrico;

public sealed class QuestPdfProjectExporter : IPdfProjectExporter
{
    // Paleta corporativa
    private const string CNavy   = "#0B2442";
    private const string CBlue   = "#1565C0";
    private const string CLight  = "#E8F0FE";
    private const string CText   = "#1A2332";
    private const string CMuted  = "#5A6472";
    private const string CLine   = "#C8D8E8";
    private const string CRowAlt = "#F7F9FC";
    private const string CHead   = "#F0F5FB";
    private const string CWhite  = "#FFFFFF";

    private readonly IBudgetCalculationService budgetCalculation;
    private readonly ICurrencyConversionService currencyConversion;

    public QuestPdfProjectExporter(
        IBudgetCalculationService budgetCalculation,
        ICurrencyConversionService currencyConversion)
    {
        this.budgetCalculation = budgetCalculation;
        this.currencyConversion = currencyConversion;
    }

    public void Export(ExportProjectContext ctx, string path)
    {
        if (ctx == null) throw new ArgumentNullException(nameof(ctx));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Ruta vacía.", nameof(path));

        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        QuestPDF.Settings.License = LicenseType.Community;

        var cost = budgetCalculation.CalculateBudget(
            ctx.Cubicacion, ctx.BudgetSettings, ctx.Apus, ctx.Itemizado, ctx.OrdenesCambio);

        decimal netUf = ctx.OfferNetAmountUf > 0m ? ctx.OfferNetAmountUf
                      : cost.TotalVentaNetoUf  > 0m ? cost.TotalVentaNetoUf
                      : cost.TotalVentaUf;

        var offer   = ctx.OfferSettings;
        var project = ctx.Project;
        var date    = offer.OfferDate == default ? DateTime.Today : offer.OfferDate;
        var valid   = date.AddDays(Math.Max(1, offer.ValidityDays));
        string folio = BuildFolio(ctx, date);
        string hash  = BuildHash(ctx, cost, netUf, folio);

        var cultureES = CultureInfo.GetCultureInfo("es-CL");
        string UF(decimal v)  => v.ToString("#,##0.000", cultureES);
        string N(decimal v)   => v.ToString("N0", cultureES);
        string Money(decimal uf) => currencyConversion.FormatMoneyFromUf(
            uf, ctx.CurrencyLabel, project.ValorUfClp, project.TipoCambioUsdClp);
        string S(string? s)   => string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();
        string DateLong(DateTime d) => d.ToString("d 'de' MMMM 'de' yyyy", cultureES);

        var offerRows = BuildOfferRows(ctx, cost, netUf);
        var areas     = budgetCalculation.GetAreaTotals(ctx.Cubicacion).ToList();

        byte[]? logoBytes = null;
        if (!string.IsNullOrWhiteSpace(offer.LogoPath) && File.Exists(offer.LogoPath))
        {
            try { logoBytes = File.ReadAllBytes(offer.LogoPath); }
            catch { logoBytes = null; }
        }

        // ── Helpers de celda para tablas ──────────────────────────────────────
        // Estos helpers toman un IContainer ya decorado (background, padding) y le añaden texto.

        static void TH(IContainer c, string text, bool right = false)
        {
            var container = right ? c.AlignRight() : c;
            container.Text(t => t.Span(text).FontSize(8).Bold().FontColor(CWhite));
        }

        static void TD(IContainer c, string text, bool right = false, bool bold = false)
        {
            var container = right ? c.AlignRight() : c;
            container.Text(t =>
            {
                var span = t.Span(text).FontSize(8).FontColor(CText);
                if (bold) span.Bold();
            });
        }

        static void TDNavy(IContainer c, string text, bool right = false)
        {
            var container = right ? c.AlignRight() : c;
            container.Text(t => t.Span(text).FontSize(8).Bold().FontColor(CWhite));
        }

        // ── Helpers de estructura de página ──────────────────────────────────

        void SetupPage(PageDescriptor page)
        {
            page.Size(PageSizes.A4);
            page.MarginTop(0);
            page.MarginBottom(44);
            page.MarginHorizontal(40);
            page.DefaultTextStyle(s => s.FontSize(9).FontColor(CText));

            page.Header().Height(38).Background(CNavy).Row(row =>
            {
                row.ConstantItem(160).PaddingLeft(40).AlignMiddle().Element(e =>
                {
                    if (logoBytes != null)
                        e.Height(22).Image(logoBytes).FitHeight();
                    else
                        e.Text(t => t.Span(string.IsNullOrWhiteSpace(offer.CompanyName)
                            ? "Presupuesto Eléctrico PRO"
                            : S(offer.CompanyName)).FontSize(8).FontColor(CWhite));
                });
                row.RelativeItem().PaddingRight(40).AlignMiddle().AlignRight()
                    .Text(t => t.Span($"{ctx.ProjectTitle}  ·  {ctx.ClientName}")
                         .FontSize(7.5f).FontColor("#8AADCC"));
            });

            page.Footer().Height(24).Row(row =>
            {
                row.RelativeItem().AlignMiddle()
                    .Text(t => t.Span($"Folio: {folio}").FontSize(7).FontColor(CMuted));
                row.RelativeItem().AlignMiddle().AlignRight().Text(t =>
                {
                    t.CurrentPageNumber().FontSize(7).FontColor(CMuted);
                    t.Span(" / ").FontSize(7).FontColor(CMuted);
                    t.TotalPages().FontSize(7).FontColor(CMuted);
                });
            });
        }

        static void PageTitle(ColumnDescriptor col, string title)
        {
            col.Item().Text(t =>
                t.Span(title.ToUpperInvariant()).FontSize(14).Bold().FontColor(CNavy));
            col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(CNavy);
        }

        // ── Generación del documento ──────────────────────────────────────────

        Document.Create(composer =>
        {
            // ─── PORTADA ──────────────────────────────────────────────────────
            composer.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);

                page.Content().Column(col =>
                {
                    // Banda de cabecera azul marino
                    col.Item().Height(180).Background(CNavy)
                        .PaddingLeft(40).PaddingTop(28).Column(c =>
                    {
                        // Logo si existe, nombre de empresa si no
                        if (logoBytes != null)
                        {
                            c.Item().Height(56).AlignLeft()
                                .Image(logoBytes).FitHeight();
                            c.Item().PaddingTop(10).Text(t =>
                                t.Span(S(offer.CompanyName)).FontSize(11).FontColor("#8AADCC"));
                        }
                        else
                        {
                            c.Item().Text(t =>
                                t.Span(S(offer.CompanyName)).FontSize(18).Bold().FontColor(CWhite));
                        }
                        c.Item().PaddingTop(8).Text(t =>
                            t.Span($"{S(offer.CompanyRut)}  ·  {S(offer.CompanyAddress)}")
                             .FontSize(9).FontColor("#8AADCC"));
                        c.Item().PaddingTop(3).Text(t =>
                            t.Span($"{S(offer.CompanyPhone)}  ·  {S(offer.CompanyEmail)}")
                             .FontSize(9).FontColor("#8AADCC"));
                        if (!string.IsNullOrWhiteSpace(offer.CompanyWebsite))
                            c.Item().PaddingTop(3).Text(t =>
                                t.Span(offer.CompanyWebsite!).FontSize(9).FontColor("#8AADCC"));
                    });

                    // Título de oferta
                    col.Item().PaddingHorizontal(40).PaddingTop(40).Column(c =>
                    {
                        c.Item().Text(t =>
                            t.Span(S(offer.OfferTitle).ToUpperInvariant())
                             .FontSize(22).Bold().FontColor(CNavy));
                        c.Item().PaddingTop(12).LineHorizontal(1).LineColor(CLine);

                        c.Item().PaddingTop(20).Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                CoverField(left, "Proyecto", ctx.ProjectTitle);
                                CoverField(left, "Cliente", ctx.ClientName);
                                CoverField(left, "Ubicación", ctx.Location);
                            });
                            row.ConstantItem(24);
                            row.RelativeItem().Column(right =>
                            {
                                CoverField(right, "N° Oferta", $"{S(offer.OfferNumber)}  ·  {S(offer.RevisionTag)}");
                                CoverField(right, "Fecha", DateLong(date));
                                CoverField(right, "Validez", $"{offer.ValidityDays} días · hasta {valid:dd/MM/yyyy}");
                            });
                        });
                    });

                    // Caja de total
                    col.Item().PaddingTop(32).PaddingHorizontal(40)
                        .Background(CLight).Padding(20).Column(box =>
                    {
                        box.Item().Text(t =>
                            t.Span("TOTAL NETO OFERTA").FontSize(8).Bold().FontColor(CBlue));
                        box.Item().PaddingTop(8).Text(t =>
                            t.Span($"UF {UF(netUf)}").FontSize(26).Bold().FontColor(CNavy));
                        box.Item().PaddingTop(4).Text(t =>
                            t.Span(Money(netUf)).FontSize(12).FontColor(CBlue));
                        if (offer.IncludeIvaNote)
                            box.Item().PaddingTop(10).Text(t =>
                                t.Span("Valores netos · agregar IVA cuando corresponda.")
                                 .FontSize(7.5f).FontColor(CMuted).Italic());
                    });

                    // Trazabilidad
                    col.Item().PaddingTop(20).PaddingHorizontal(40).Column(c =>
                    {
                        c.Item().Text(t => t.Span($"Folio: {folio}").FontSize(7).FontColor(CMuted));
                        c.Item().PaddingTop(2).Text(t => t.Span($"Hash: {hash}").FontSize(7).FontColor(CMuted));
                        c.Item().PaddingTop(2).Text(t =>
                            t.Span($"Versión {ctx.ProductVersion}  ·  Motor de cálculo {ctx.CalculationEngineVersion}")
                             .FontSize(7).FontColor(CMuted));
                    });
                });

                page.Footer().Height(28).Background(CNavy)
                    .PaddingHorizontal(40).AlignMiddle()
                    .Text(t => t.Span("Presupuesto Eléctrico PRO — Oferta técnica y comercial")
                         .FontSize(8).FontColor(CWhite));
            });

            // ─── CARTA DE PRESENTACIÓN ────────────────────────────────────────
            if (offer.IncludePresentationLetter && !string.IsNullOrWhiteSpace(offer.PresentationLetterText))
            {
                var letterTitle = string.IsNullOrWhiteSpace(offer.PresentationLetterTitle)
                    ? "Carta de Presentación"
                    : offer.PresentationLetterTitle.Trim();
                var letterText  = offer.PresentationLetterText!;

                composer.Page(page =>
                {
                    SetupPage(page);
                    page.Content().PaddingTop(16).Column(col =>
                    {
                        PageTitle(col, letterTitle);
                        col.Item().PaddingTop(14).Text(t =>
                            t.Span(letterText).FontSize(9.5f).FontColor(CText).LineHeight(1.6f));
                    });
                });
            }

            // ─── RESUMEN EJECUTIVO ────────────────────────────────────────────
            composer.Page(page =>
            {
                SetupPage(page);
                page.Content().PaddingTop(16).Column(col =>
                {
                    PageTitle(col, "Resumen Ejecutivo");

                    col.Item().PaddingTop(16).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            SummaryField(c, "Proyecto",   ctx.ProjectTitle);
                            SummaryField(c, "Cliente",    ctx.ClientName);
                            SummaryField(c, "Referencia", S(offer.Reference));
                            SummaryField(c, "N° Oferta",  $"{S(offer.OfferNumber)} · {S(offer.RevisionTag)}");
                        });
                        row.ConstantItem(24);
                        row.RelativeItem().Column(c =>
                        {
                            SummaryField(c, "Fecha",          DateLong(date));
                            SummaryField(c, "Validez",        $"{offer.ValidityDays} días · hasta {valid:dd/MM/yyyy}");
                            SummaryField(c, "Plazo ejec.",    S(offer.ProjectDuration));
                            SummaryField(c, "Estado",         ctx.BudgetStatus);
                        });
                    });

                    col.Item().PaddingTop(24).Text(t =>
                        t.Span("Desglose económico").FontSize(11).Bold().FontColor(CNavy));

                    col.Item().PaddingTop(8).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                            c.RelativeColumn(2);
                        });
                        table.Header(h =>
                        {
                            TH(h.Cell().Background(CNavy).Padding(5), "Concepto");
                            TH(h.Cell().Background(CNavy).Padding(5), "UF",             right: true);
                            TH(h.Cell().Background(CNavy).Padding(5), ctx.CurrencyLabel, right: true);
                        });

                        void CostRow(string label, decimal uf, bool alt, bool bold = false, bool highlight = false)
                        {
                            string bg = highlight ? CLight : (alt ? CRowAlt : CWhite);
                            TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), label,      bold: bold);
                            TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), UF(uf),     right: true, bold: bold);
                            TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), Money(uf),  right: true, bold: bold);
                        }

                        CostRow("Materiales",        cost.MaterialesUf,       false);
                        CostRow("Mano de obra",      cost.ManoObraUf,         true);
                        CostRow("Equipos",           cost.EquiposUf,          false);
                        CostRow("Subcontratos",      cost.SubcontratosUf,     true);
                        CostRow("Herramientas/mermas", cost.HerramientasUf + cost.MermasUf, false);
                        CostRow("Costo directo",     cost.CostoDirectoUf,     true,  bold: true);
                        CostRow("Gastos generales",  cost.GastosGeneralesUf,  false);
                        CostRow("Utilidad",          cost.UtilidadUf,         true);
                        CostRow("TOTAL NETO OFERTA", netUf,                   false, bold: true, highlight: true);
                    });

                    if (cost.UfM2 > 0m)
                        col.Item().PaddingTop(6).Text(t =>
                            t.Span($"UF/m² referencial: {cost.UfM2:N3}")
                             .FontSize(8).FontColor(CMuted).Italic());

                    col.Item().PaddingTop(16)
                        .Background(CHead).BorderLeft(3).BorderColor(CNavy).Padding(12)
                        .Text(t => t.Span("Este resumen corresponde a la valorización comercial del alcance indicado. El detalle de cubicación y APU queda como respaldo interno.")
                             .FontSize(8).FontColor(CMuted).LineHeight(1.4f));
                });
            });

            // ─── PÁGINAS DE TEXTO ─────────────────────────────────────────────
            foreach (var section in new[]
            {
                (Title: "Alcance Incluido",         Text: offer.ScopeText),
                (Title: "Exclusiones",              Text: offer.ExclusionsText),
                (Title: "Condiciones Comerciales",  Text: offer.CommercialConditionsText),
                (Title: "Observaciones",            Text: offer.ObservationsText)
            })
            {
                if (string.IsNullOrWhiteSpace(section.Text)) continue;
                var sTitle = section.Title;
                var sText  = section.Text;
                composer.Page(page =>
                {
                    SetupPage(page);
                    page.Content().PaddingTop(16).Column(col =>
                    {
                        PageTitle(col, sTitle);
                        col.Item().PaddingTop(14).Text(t =>
                            t.Span(sText).FontSize(9.5f).FontColor(CText).LineHeight(1.6f));
                    });
                });
            }

            // ─── TABLA DE PARTIDAS ────────────────────────────────────────────
            composer.Page(page =>
            {
                SetupPage(page);
                page.Content().PaddingTop(16).Column(col =>
                {
                    PageTitle(col, "Tabla de Partidas");
                    col.Item().PaddingTop(12).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(38);    // Ítem
                            c.RelativeColumn(4);     // Descripción
                            c.ConstantColumn(28);    // UD
                            c.ConstantColumn(42);    // Cant.
                            c.ConstantColumn(60);    // UF
                            c.ConstantColumn(72);    // CLP
                        });
                        table.Header(h =>
                        {
                            TH(h.Cell().Background(CNavy).Padding(5), "Ítem");
                            TH(h.Cell().Background(CNavy).Padding(5), "Descripción");
                            TH(h.Cell().Background(CNavy).Padding(5), "UD");
                            TH(h.Cell().Background(CNavy).Padding(5), "Cant.",          right: true);
                            TH(h.Cell().Background(CNavy).Padding(5), "UF",             right: true);
                            TH(h.Cell().Background(CNavy).Padding(5), ctx.CurrencyLabel, right: true);
                        });

                        bool alt = false;
                        foreach (var r in offerRows)
                        {
                            if (r.EsTitulo)
                            {
                                // Fila de título de sección
                                table.Cell().ColumnSpan(6)
                                    .Background(CHead).PaddingHorizontal(5).PaddingVertical(4)
                                    .Text(t => t.Span(r.Descripcion).FontSize(8).Bold().FontColor(CNavy));
                                alt = false;
                            }
                            else
                            {
                                string bg = alt ? CRowAlt : CWhite;
                                TD(table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3), r.Item);
                                TD(table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3), r.Descripcion);
                                TD(table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3), r.Unidad);
                                TD(table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3), N(r.Cantidad), right: true);
                                TD(table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3), r.TotalUf > 0m ? UF(r.TotalUf) : "",   right: true);
                                TD(table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3), r.TotalUf > 0m ? Money(r.TotalUf) : "", right: true);
                                alt = !alt;
                            }
                        }

                        // Fila de total
                        table.Cell().ColumnSpan(4).Background(CNavy).PaddingVertical(6)
                            .Text(t => t.Span("TOTAL NETO").FontSize(8).Bold().FontColor(CWhite));
                        TDNavy(table.Cell().Background(CNavy).PaddingHorizontal(5).PaddingVertical(6), $"UF {UF(netUf)}", right: true);
                        TDNavy(table.Cell().Background(CNavy).PaddingHorizontal(5).PaddingVertical(6), Money(netUf),      right: true);
                    });

                    if (offer.IncludeIvaNote)
                        col.Item().PaddingTop(6).Text(t =>
                            t.Span("Valores netos · agregar IVA cuando corresponda.")
                             .FontSize(7.5f).FontColor(CMuted).Italic());
                });
            });

            // ─── ANEXO A — RESUMEN POR ÁREAS ─────────────────────────────────
            if (areas.Count > 0)
            {
                composer.Page(page =>
                {
                    SetupPage(page);
                    page.Content().PaddingTop(16).Column(col =>
                    {
                        PageTitle(col, "Anexo A — Resumen por Áreas");
                        col.Item().PaddingTop(12).Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(3);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                            });
                            table.Header(h =>
                            {
                                TH(h.Cell().Background(CNavy).Padding(5), "Área");
                                TH(h.Cell().Background(CNavy).Padding(5), "UF",             right: true);
                                TH(h.Cell().Background(CNavy).Padding(5), ctx.CurrencyLabel, right: true);
                            });
                            bool alt = false;
                            foreach (var a in areas)
                            {
                                string bg = alt ? CRowAlt : CWhite;
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), a.Area);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), UF(a.Total),    right: true);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), Money(a.Total), right: true);
                                alt = !alt;
                            }
                        });
                    });
                });
            }

            // ─── ANEXO B — MARCAS Y ESPECIFICACIONES ─────────────────────────
            if (offer.Productos.Count > 0)
            {
                composer.Page(page =>
                {
                    SetupPage(page);
                    page.Content().PaddingTop(16).Column(col =>
                    {
                        PageTitle(col, "Anexo B — Marcas y Especificaciones");
                        col.Item().PaddingTop(12).Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(1);
                                c.RelativeColumn(1);
                                c.RelativeColumn(2);
                            });
                            table.Header(h =>
                            {
                                TH(h.Cell().Background(CNavy).Padding(5), "Categoría");
                                TH(h.Cell().Background(CNavy).Padding(5), "Marca");
                                TH(h.Cell().Background(CNavy).Padding(5), "Especificación");
                            });
                            bool alt = false;
                            foreach (var p in offer.Productos)
                            {
                                string bg = alt ? CRowAlt : CWhite;
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Categoria);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Marca);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Especificacion);
                                alt = !alt;
                            }
                        });
                    });
                });
            }

            // ─── ANEXO C — LISTADO DE PLANOS ─────────────────────────────────
            if (offer.Planos.Count > 0)
            {
                composer.Page(page =>
                {
                    SetupPage(page);
                    page.Content().PaddingTop(16).Column(col =>
                    {
                        PageTitle(col, "Anexo C — Listado de Planos");
                        col.Item().PaddingTop(12).Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(36);
                                c.ConstantColumn(88);
                                c.RelativeColumn();
                                c.ConstantColumn(82);
                            });
                            table.Header(h =>
                            {
                                TH(h.Cell().Background(CNavy).Padding(5), "Rev.");
                                TH(h.Cell().Background(CNavy).Padding(5), "Código");
                                TH(h.Cell().Background(CNavy).Padding(5), "Descripción");
                                TH(h.Cell().Background(CNavy).Padding(5), "Disciplina");
                            });
                            bool alt = false;
                            foreach (var p in offer.Planos)
                            {
                                string bg = alt ? CRowAlt : CWhite;
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Revision);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Codigo);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Descripcion);
                                TD(table.Cell().Background(bg).PaddingHorizontal(6).PaddingVertical(4), p.Disciplina);
                                alt = !alt;
                            }
                        });
                    });
                });
            }

            // ─── FIRMA Y ACEPTACIÓN ───────────────────────────────────────────
            composer.Page(page =>
            {
                SetupPage(page);
                page.Content().PaddingTop(16).Column(col =>
                {
                    PageTitle(col, "Aceptación y Firma");

                    col.Item().PaddingTop(14).Text(t =>
                        t.Span("La presente oferta se emite para revisión, aceptación y archivo del cliente. " +
                               "La ejecución de trabajos adicionales o modificaciones deberá formalizarse " +
                               "mediante orden de cambio aprobada por las partes.")
                         .FontSize(9.5f).FontColor(CText).LineHeight(1.5f));

                    col.Item().PaddingTop(60).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().BorderBottom(1f).BorderColor(CLine).Height(1);
                            c.Item().PaddingTop(8).Text(t =>
                                t.Span(S(offer.SignatureName)).FontSize(9).Bold().FontColor(CText));
                            c.Item().PaddingTop(3).Text(t =>
                                t.Span(S(offer.SignatureRole)).FontSize(8).FontColor(CMuted));
                            c.Item().PaddingTop(2).Text(t =>
                                t.Span(S(offer.CompanyName)).FontSize(8).FontColor(CMuted));
                            var contact = string.Join("  ·  ",
                                new[] { offer.SignaturePhone, offer.SignatureEmail }
                                    .Where(x => !string.IsNullOrWhiteSpace(x)));
                            if (!string.IsNullOrWhiteSpace(contact))
                                c.Item().PaddingTop(2).Text(t =>
                                    t.Span(contact).FontSize(8).FontColor(CMuted));
                        });
                        row.ConstantItem(48);
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().BorderBottom(1f).BorderColor(CLine).Height(1);
                            c.Item().PaddingTop(8).Text(t =>
                                t.Span("Recibido conforme").FontSize(9).Bold().FontColor(CText));
                            c.Item().PaddingTop(10).Text(t =>
                                t.Span("Nombre: ________________________").FontSize(8).FontColor(CMuted));
                            c.Item().PaddingTop(8).Text(t =>
                                t.Span("RUT: ___________________________").FontSize(8).FontColor(CMuted));
                            c.Item().PaddingTop(8).Text(t =>
                                t.Span($"Fecha: {date:dd/MM/yyyy}").FontSize(8).FontColor(CMuted));
                        });
                    });

                    col.Item().PaddingTop(48).BorderTop(1).BorderColor(CLine).PaddingTop(10).Column(c =>
                    {
                        c.Item().Text(t => t.Span($"Folio: {folio}").FontSize(7).FontColor(CMuted));
                        c.Item().Text(t => t.Span($"Hash SHA-256: {hash}").FontSize(7).FontColor(CMuted));
                        c.Item().Text(t => t.Span($"Versión {ctx.VersionSummary}").FontSize(7).FontColor(CMuted));
                    });
                });
            });

        }).GeneratePdf(path);
    }

    // ── Helpers de portada ────────────────────────────────────────────────────

    private static void CoverField(ColumnDescriptor col, string label, string value)
    {
        col.Item().PaddingTop(10).Column(c =>
        {
            c.Item().Text(t => t.Span(label).FontSize(7).FontColor(CMuted).Bold());
            c.Item().PaddingTop(3).Text(t => t.Span(value).FontSize(10).FontColor(CText));
        });
    }

    private static void SummaryField(ColumnDescriptor col, string label, string value)
    {
        col.Item().PaddingTop(6).Row(row =>
        {
            row.ConstantItem(108).Text(t => t.Span(label + ":").FontSize(8).FontColor(CMuted));
            row.RelativeItem().Text(t => t.Span(value).FontSize(8).FontColor(CText));
        });
    }

    // ── Lógica de oferta ─────────────────────────────────────────────────────

    private List<OfferRow> BuildOfferRows(ExportProjectContext ctx, CostBreakdown cost, decimal netUf)
    {
        var cubByItem = ctx.Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.UfTotal), StringComparer.OrdinalIgnoreCase);
        var apuByItem = ctx.Apus
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.TotalPartidaUf), StringComparer.OrdinalIgnoreCase);

        decimal baseTotal = 0m;
        foreach (var item in ctx.Itemizado.Where(x => !x.EsTitulo))
        {
            cubByItem.TryGetValue(item.Id, out decimal cub);
            apuByItem.TryGetValue(item.Id, out decimal apu);
            baseTotal += cub > 0m ? cub : apu;
        }
        if (baseTotal <= 0m)
            baseTotal = Math.Max(1m, ctx.Cubicacion.Sum(x => x.UfTotal) + ctx.Apus.Sum(x => x.TotalPartidaUf));

        decimal factor = netUf > 0m ? netUf / baseTotal : 1m;

        var rows = new List<OfferRow>();
        foreach (var item in ctx.Itemizado)
        {
            cubByItem.TryGetValue(item.Id, out decimal cubUf);
            apuByItem.TryGetValue(item.Id, out decimal apuUf);
            rows.Add(new OfferRow
            {
                Item        = item.Item,
                Descripcion = item.Descripcion,
                Unidad      = item.Unidad,
                Cantidad    = item.Cantidad,
                TotalUf     = item.EsTitulo ? 0m : (cubUf > 0m ? cubUf : apuUf) * factor,
                EsTitulo    = item.EsTitulo
            });
        }

        if (rows.Count == 0)
            rows.Add(new OfferRow
            {
                Item = "1", Descripcion = ctx.ProjectTitle,
                Unidad = "GL", Cantidad = 1m, TotalUf = netUf
            });

        return rows;
    }

    private static string BuildFolio(ExportProjectContext ctx, DateTime date)
    {
        string source = string.Join("|",
            ctx.ProjectTitle, ctx.ClientName, ctx.OfferSettings.OfferNumber,
            date.ToString("yyyyMMdd"), ProductVersionInfo.ProductVersion);
        string h = ShortHash(source, 8);
        string d = date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(ctx.OfferSettings.OfferNumber)
            ? $"PE-{d}-{h}"
            : $"PE-{d}-{SanitizeFolio(ctx.OfferSettings.OfferNumber)}-{h}";
    }

    private static string BuildHash(ExportProjectContext ctx, CostBreakdown cost, decimal netUf, string folio)
    {
        string payload = string.Join("|",
            folio, ctx.ProductVersion, ctx.ProjectFormatVersion, ctx.CalculationEngineVersion,
            ctx.ProjectTitle, ctx.ClientName,
            ctx.ExportedAt.ToString("O", CultureInfo.InvariantCulture),
            netUf.ToString(CultureInfo.InvariantCulture),
            cost.TotalVentaUf.ToString(CultureInfo.InvariantCulture),
            ctx.Itemizado.Count, ctx.Cubicacion.Count, ctx.Apus.Count);
        return ShortHash(payload, 16);
    }

    private static string ShortHash(string payload, int length)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload ?? ""));
        return Convert.ToHexString(bytes)[..Math.Min(length, 64)];
    }

    private static string SanitizeFolio(string value)
    {
        var chars = value.Trim()
            .Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_')
            .ToArray();
        string clean = new(chars);
        return string.IsNullOrWhiteSpace(clean) ? "OFERTA" : clean;
    }

    private sealed class OfferRow
    {
        public string  Item        { get; set; } = "";
        public string  Descripcion { get; set; } = "";
        public string  Unidad      { get; set; } = "";
        public decimal Cantidad    { get; set; }
        public decimal TotalUf     { get; set; }
        public bool    EsTitulo    { get; set; }
    }
}
