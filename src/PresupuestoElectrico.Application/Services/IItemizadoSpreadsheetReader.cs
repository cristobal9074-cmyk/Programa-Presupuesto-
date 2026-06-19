namespace PresupuestoElectrico;

public interface IItemizadoSpreadsheetReader
{
    IReadOnlyList<IReadOnlyList<string>> ReadFirstWorksheet(string filePath);
}
