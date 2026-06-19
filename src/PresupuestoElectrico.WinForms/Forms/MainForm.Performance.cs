using System;
using System.Globalization;
using System.Linq;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private string BuildCubicacionItemSignature(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return string.Empty;

        static string D(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

        return string.Join("\n", Cubicacion
            .Where(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
            .Select((x, index) => string.Join("|", new[]
            {
                index.ToString(CultureInfo.InvariantCulture),
                x.Id ?? "",
                x.Tipo ?? "",
                x.Codigo ?? "",
                x.Descripcion ?? "",
                x.Unidad ?? "",
                D(x.Cantidad),
                D(x.MatUf),
                D(x.MoUf),
                x.Area ?? "",
                string.Join(";", cubicacionPage.NormalizeQtyExpressions(x.QtyExpressions).Select(v => v ?? "")),
                x.TotalExpression ?? "",
                D(x.MermaPctOverride),
                D(x.HerramientasPctOverride),
                D(x.RedondeoMultiplo),
                x.RedondeoModo ?? ""
            })));
    }
}
