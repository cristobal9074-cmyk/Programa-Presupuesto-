using System;
using System.IO;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PlanPdfGenerator;

class Program
{
    static void Main(string[] args)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var pdfPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Matriz_Roles_y_Pestanas_QubiCost.pdf");
        if (args.Length > 0)
        {
            pdfPath = args[0];
        }

        try
        {
            GenerateDocument(pdfPath);
            Console.WriteLine($"PDF generado con éxito en: {pdfPath}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error al generar el PDF: {ex.Message}");
            Console.Error.WriteLine(ex.StackTrace);
        }
    }

    private static void GenerateDocument(string path)
    {
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape()); // Formato horizontal para la matriz de 6 columnas
                page.Margin(1.5f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily(Fonts.Arial).FontSize(9).FontColor(Colors.Grey.Darken4));

                // Header
                page.Header().Column(column =>
                {
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Column(titleCol =>
                        {
                            titleCol.Item().Text("Qubi Cost Electrical").FontSize(16).Bold().FontColor("#0B2447");
                            titleCol.Item().Text("MATRIZ DE PERMISOS, ROLES Y PESTAÑAS ACTIVAS").FontSize(10).Medium().FontColor("#19376D");
                        });

                        row.ConstantItem(120).AlignRight().Column(metaCol =>
                        {
                            metaCol.Item().Text("CONFIGURACIÓN DE SEGURIDAD").FontSize(7).Bold().FontColor("#0B2447");
                            metaCol.Item().Text(DateTime.Now.ToString("dd/MM/yyyy")).FontSize(8).FontColor(Colors.Grey.Medium);
                        });
                    });

                    column.Item().PaddingTop(6).PaddingBottom(10).LineHorizontal(1).LineColor("#19376D");
                });

                // Content
                page.Content().Column(column =>
                {
                    column.Item().Text("1. MATRIZ GENERAL DE ACCESOS POR ROL").FontSize(11).Bold().FontColor("#0B2447");
                    column.Item().PaddingTop(2).Text(
                        "La siguiente tabla define la visibilidad de las pestañas principales del sistema según la responsabilidad de cada perfil:"
                    ).FontSize(8.5f);

                    column.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2); // Pestaña
                            columns.RelativeColumn(1); // Gerentes
                            columns.RelativeColumn(1.2f); // Jefe Adq.
                            columns.RelativeColumn(1); // Adq.
                            columns.RelativeColumn(1.2f); // Enc. Presup.
                            columns.RelativeColumn(1); // Superv.
                            columns.RelativeColumn(1.2f); // Of. Técnica
                        });

                        // Cabeceras
                        table.Header(header =>
                        {
                            header.Cell().Background("#0B2447").Padding(4).Text("Pestaña / Módulo").Bold().FontColor(Colors.White).FontSize(8.5f);
                            header.Cell().Background("#0B2447").Padding(4).AlignCenter().Text("Gerentes").Bold().FontColor(Colors.White).FontSize(8.5f);
                            header.Cell().Background("#0B2447").Padding(4).AlignCenter().Text("Jefe Adq.").Bold().FontColor(Colors.White).FontSize(8.5f);
                            header.Cell().Background("#0B2447").Padding(4).AlignCenter().Text("Adquisic.").Bold().FontColor(Colors.White).FontSize(8.5f);
                            header.Cell().Background("#0B2447").Padding(4).AlignCenter().Text("Enc. Presup.").Bold().FontColor(Colors.White).FontSize(8.5f);
                            header.Cell().Background("#0B2447").Padding(4).AlignCenter().Text("Supervis.").Bold().FontColor(Colors.White).FontSize(8.5f);
                            header.Cell().Background("#0B2447").Padding(4).AlignCenter().Text("Of. Técnica").Bold().FontColor(Colors.White).FontSize(8.5f);
                        });

                        // Filas de Datos (Pestañas)
                        AddRow(table, "Resumen (Dashboard)", "✔", "✔", "✗", "✔", "✗", "✔", true);
                        AddRow(table, "Datos del Proyecto", "✔", "✗", "✗", "✔", "✔", "✔", false);
                        AddRow(table, "Antecedentes (Docs)", "✔", "✗", "✗", "✔", "✔", "✔", true);
                        AddRow(table, "Itemizado", "✗", "✗", "✗", "✔", "✗", "✔", false);
                        AddRow(table, "Cubicación (Takeoff)", "✗", "✗", "✗", "✔", "✔", "✔", true);
                        AddRow(table, "Cubicación SC (Comunes)", "✗", "✗", "✗", "✔", "✔", "✔", false);
                        AddRow(table, "APU", "✗", "✗", "✗", "✔", "✗", "✗", true);
                        AddRow(table, "Plantillas", "✗", "✗", "✗", "✔", "✗", "✗", false);
                        AddRow(table, "Resumen x Piso", "✔", "✗", "✗", "✔", "✗", "✔", true);
                        AddRow(table, "Solicitudes (Material/EPP)", "✔ (Lect.)", "✔ (Aprob.)", "✔ (OC)", "✗", "✔ (Crea)", "✔ (Rev.)", false);
                        AddRow(table, "Banco de Precios", "✗", "✔", "✔", "✔", "✗", "✗", true);
                        AddRow(table, "Cotizaciones", "✗", "✔", "✔", "✔", "✗", "✗", false);
                        AddRow(table, "Lista de Compra", "✗", "✔", "✔", "✗", "✗", "✗", true);
                        AddRow(table, "Revisión Final", "✔", "✗", "✗", "✔", "✗", "✔", false);
                        AddRow(table, "Versiones", "✔", "✗", "✗", "✔", "✗", "✔", true);
                        AddRow(table, "Órdenes de Cambio", "✔", "✗", "✗", "✔", "✗", "✔", false);
                        AddRow(table, "Oferta y Exportación", "✔", "✗", "✗", "✔", "✗", "✗", true);
                    });

                    column.Item().PageBreak(); // Salto de página para el detalle explicativo

                    // 2. Detalle de Permisos por Rol
                    column.Item().Text("2. DETALLE OPERATIVO POR PERFIL").FontSize(11).Bold().FontColor("#0B2447");

                    column.Item().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text("A. Gerentes (Directores de Proyecto)").Bold().FontSize(9.5f).FontColor("#19376D");
                            col.Item().Text("Foco: Supervisión financiera, aprobación macro y cierre comercial.\n• Pestañas activas: Resumen (Dashboard), Datos del Proyecto, Antecedentes, Resumen x Piso, Solicitudes (modo consulta), Revisión Final, Versiones, Órdenes de Cambio y Oferta y Exportación.").FontSize(8.5f);
                            
                            col.Item().PaddingTop(10).Text("B. Jefe de Adquisiciones").Bold().FontSize(9.5f).FontColor("#19376D");
                            col.Item().Text("Foco: Aprobación de presupuestos de compras, negociación y contratos.\n• Pestañas activas: Resumen (Dashboard), Solicitudes (módulo de aprobación definitiva), Banco de Precios, Cotizaciones y Lista de Compra.").FontSize(8.5f);
                            
                            col.Item().PaddingTop(10).Text("C. Adquisiciones").Bold().FontSize(9.5f).FontColor("#19376D");
                            col.Item().Text("Foco: Gestión diaria de compras, abastecimiento y despacho a obra.\n• Pestañas activas: Solicitudes (importación de pedidos aprobados), Banco de Precios (consulta), Cotizaciones y Lista de Compra.").FontSize(8.5f);
                        });

                        row.ConstantItem(20); // Separador

                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text("D. Encargado de Presupuestos (Estimador)").Bold().FontSize(9.5f).FontColor("#19376D");
                            col.Item().Text("Foco: Estudio de propuestas, valorización y cálculo de costos técnicos.\n• Pestañas activas: Resumen, Datos del Proyecto, Antecedentes, Itemizado, Cubicación, Cubicación SC, APU, Plantillas, Resumen x Piso, Banco de Precios, Cotizaciones, Revisión Final, Versiones, Órdenes de Cambio y Oferta y Exportación.").FontSize(8.5f);
                            
                            col.Item().PaddingTop(10).Text("E. Supervisores (En Terreno)").Bold().FontSize(9.5f).FontColor("#19376D");
                            col.Item().Text("Foco: Reporte de avances, cubicaciones físicas y pedidos de materiales.\n• Pestañas activas: Datos del Proyecto (local), Antecedentes (planos), Cubicación (avances), Cubicación SC (servicios comunes de obra) y Solicitudes (generación de borradores y exportación de paquetes .qcreq).").FontSize(8.5f);
                            
                            col.Item().PaddingTop(10).Text("F. Oficina Técnica (Control de Proyecto)").Bold().FontSize(9.5f).FontColor("#19376D");
                            col.Item().Text("Foco: Planificación, seguimiento de versiones y control de órdenes de cambio.\n• Pestañas activas: Resumen, Datos del Proyecto, Antecedentes, Itemizado, Cubicación, Cubicación SC, Resumen x Piso, Solicitudes (revisión técnica de pedidos), Revisión Final, Versiones y Órdenes de Cambio.").FontSize(8.5f);
                        });
                    });
                });

                // Footer
                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("Qubi Cost Electrical - Matriz de Permisos Confidencial").FontSize(8).FontColor(Colors.Grey.Medium);
                    row.RelativeItem().AlignRight().Text(x =>
                    {
                        x.Span("Página ").FontSize(8).FontColor(Colors.Grey.Medium);
                        x.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Medium);
                        x.Span(" de ").FontSize(8).FontColor(Colors.Grey.Medium);
                        x.TotalPages().FontSize(8).FontColor(Colors.Grey.Medium);
                    });
                });
            });
        }).GeneratePdf(path);
    }

    private static void AddRow(TableDescriptor table, string label, string c1, string c2, string c3, string c4, string c5, string c6, bool alternate)
    {
        var bg = alternate ? "#F9FAFB" : "#FFFFFF";

        table.Cell().Background(bg).Padding(4).Text(label).FontSize(8);
        table.Cell().Background(bg).Padding(4).AlignCenter().Text(c1).FontSize(8).FontColor(c1 == "✗" ? Colors.Grey.Lighten1 : (c1.Contains("✔") ? Colors.Green.Darken2 : Colors.Blue.Darken2));
        table.Cell().Background(bg).Padding(4).AlignCenter().Text(c2).FontSize(8).FontColor(c2 == "✗" ? Colors.Grey.Lighten1 : Colors.Green.Darken2);
        table.Cell().Background(bg).Padding(4).AlignCenter().Text(c3).FontSize(8).FontColor(c3 == "✗" ? Colors.Grey.Lighten1 : Colors.Green.Darken2);
        table.Cell().Background(bg).Padding(4).AlignCenter().Text(c4).FontSize(8).FontColor(c4 == "✗" ? Colors.Grey.Lighten1 : Colors.Green.Darken2);
        table.Cell().Background(bg).Padding(4).AlignCenter().Text(c5).FontSize(8).FontColor(c5 == "✗" ? Colors.Grey.Lighten1 : Colors.Green.Darken2);
        table.Cell().Background(bg).Padding(4).AlignCenter().Text(c6).FontSize(8).FontColor(c6 == "✗" ? Colors.Grey.Lighten1 : Colors.Green.Darken2);
    }
}
