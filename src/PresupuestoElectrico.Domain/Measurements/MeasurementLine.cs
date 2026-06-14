namespace PresupuestoElectrico;

/// <summary>
/// Línea de medición detallada al estilo Presto / Arquímedes (FIEBDC).
/// Descompone una cantidad en factores legibles:
/// Comentario | Nº uds | Longitud | Anchura | Altura, con signo para descuentos.
/// El parcial resultante alimenta la cantidad de una partida o fila de cubicación.
/// </summary>
public sealed class MeasurementLineRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Partida / ItemId al que pertenece esta línea de medición.</summary>
    public string ItemId { get; set; } = "";

    /// <summary>Orden de presentación dentro de la partida.</summary>
    public int Orden { get; set; }

    /// <summary>Texto descriptivo de la medición (ej. "Sala de tableros piso 3").</summary>
    public string Comentario { get; set; } = "";

    /// <summary>+1 para mediciones que suman, -1 para deducciones (huecos, descuentos).</summary>
    public int Signo { get; set; } = 1;

    /// <summary>Número de unidades iguales (Nº uds). 0 = factor no usado.</summary>
    public decimal Unidades { get; set; }

    public decimal Longitud { get; set; }
    public decimal Anchura { get; set; }
    public decimal Altura { get; set; }

    /// <summary>
    /// Fórmula opcional que, si está presente, reemplaza el cálculo Nº×L×A×H.
    /// Permite expresiones como "largo_pasillo * 1.1" reutilizando QuantityFormulaService.
    /// </summary>
    public string FormulaParcial { get; set; } = "";

    /// <summary>Etiqueta de zona/área para agrupar y filtrar mediciones.</summary>
    public string Area { get; set; } = "General";
}
