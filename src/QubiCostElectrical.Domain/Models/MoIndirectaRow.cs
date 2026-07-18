using System;

namespace QubiCostElectrical;

public sealed class MoIndirectaRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Cargo { get; set; } = "";
    public int Dotacion { get; set; }
    public decimal SueldoMensualClp { get; set; }
}
