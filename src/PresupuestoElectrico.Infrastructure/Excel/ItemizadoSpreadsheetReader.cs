using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed class ItemizadoSpreadsheetReader : IItemizadoSpreadsheetReader
{
    public IReadOnlyList<IReadOnlyList<string>> ReadFirstWorksheet(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Ruta de archivo requerida.", nameof(filePath));

        using var workbook = new XLWorkbook(filePath);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidOperationException("No se encontró ninguna hoja en el Excel.");
        var range = worksheet.RangeUsed();
        if (range == null)
            return Array.Empty<IReadOnlyList<string>>();

        var rows = new List<IReadOnlyList<string>>();
        foreach (var rangeRow in range.RowsUsed())
        {
            var values = new List<string>();
            foreach (var cell in rangeRow.Cells(1, range.ColumnCount()))
                values.Add(cell.GetFormattedString().Trim());
            rows.Add(values);
        }

        return rows;
    }
}
