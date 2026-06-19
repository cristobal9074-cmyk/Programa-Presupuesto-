using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

/// <summary>
/// Lógica pura del banco de precios: normalización de códigos, fusión de precios por
/// antigüedad y cálculo de qué precios del banco deberían actualizar un proyecto.
/// No conoce SQLite ni UI, por lo que es totalmente testeable.
/// </summary>
public sealed class PriceBankService
{
    /// <summary>Normaliza un código para usarlo como clave del banco (trim + mayúsculas).</summary>
    public string NormalizeCode(string? codigo)
        => (codigo ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Construye una entrada de banco a partir de un material de proyecto.</summary>
    public PriceBankEntry FromMaterial(MaterialRow material, string proyectoOrigen = "")
    {
        if (material == null) throw new ArgumentNullException(nameof(material));
        return new PriceBankEntry
        {
            Codigo = NormalizeCode(material.Codigo),
            Descripcion = material.Descripcion ?? "",
            Unidad = material.Unidad ?? "",
            Categoria = material.Categoria ?? "",
            MatUf = material.MatUf,
            MoUf = material.MoUf,
            MonedaPrecio = string.IsNullOrWhiteSpace(material.MonedaPrecio) ? "UF" : material.MonedaPrecio,
            Proveedor = material.Proveedor ?? "",
            Marca = material.Marca ?? "",
            FechaPrecio = material.FechaPrecio == default ? DateTime.Today : material.FechaPrecio,
            OrigenPrecio = string.IsNullOrWhiteSpace(material.OrigenPrecio) ? "Banco de precios" : material.OrigenPrecio,
            ProyectoOrigen = proyectoOrigen ?? "",
            ActualizadoEn = DateTime.Now
        };
    }

    /// <summary>
    /// El precio entrante reemplaza al existente solo si su fecha de precio es estrictamente
    /// más reciente. Empates y precios más viejos conservan el banco (evita pisar con datos rancios).
    /// </summary>
    public bool IsNewer(PriceBankEntry incoming, PriceBankEntry? existing)
    {
        if (incoming == null) return false;
        if (existing == null) return true;
        return incoming.FechaPrecio.Date > existing.FechaPrecio.Date;
    }

    /// <summary>
    /// Devuelve la entrada que debe quedar en el banco al combinar la existente con la entrante.
    /// </summary>
    public PriceBankEntry Merge(PriceBankEntry? existing, PriceBankEntry incoming)
    {
        if (incoming == null) throw new ArgumentNullException(nameof(incoming));
        if (existing == null) return incoming;
        if (!IsNewer(incoming, existing)) return existing;

        var merged = incoming.Clone();
        // Conserva descripción/categoría del banco si la entrante viene vacía.
        if (string.IsNullOrWhiteSpace(merged.Descripcion)) merged.Descripcion = existing.Descripcion;
        if (string.IsNullOrWhiteSpace(merged.Categoria)) merged.Categoria = existing.Categoria;
        if (string.IsNullOrWhiteSpace(merged.Unidad)) merged.Unidad = existing.Unidad;
        return merged;
    }

    /// <summary>
    /// Deduplica una lista de materiales por código, conservando el precio más reciente de cada uno.
    /// </summary>
    public IReadOnlyList<PriceBankEntry> Consolidate(IEnumerable<MaterialRow>? materiales, string proyectoOrigen = "")
    {
        var byCode = new Dictionary<string, PriceBankEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var material in materiales ?? Enumerable.Empty<MaterialRow>())
        {
            if (material == null) continue;
            string code = NormalizeCode(material.Codigo);
            if (string.IsNullOrEmpty(code)) continue;

            var incoming = FromMaterial(material, proyectoOrigen);
            byCode[code] = byCode.TryGetValue(code, out var existing) ? Merge(existing, incoming) : incoming;
        }
        return byCode.Values.ToList();
    }

    /// <summary>
    /// Calcula qué materiales del proyecto deberían actualizarse porque el banco tiene un precio
    /// más reciente. No muta el proyecto: devuelve la lista de cambios propuestos para que la UI
    /// los confirme y aplique.
    /// </summary>
    public IReadOnlyList<PriceBankPriceUpdate> BuildProjectUpdates(
        IEnumerable<MaterialRow>? projectMaterials,
        IReadOnlyDictionary<string, PriceBankEntry>? bankByCode,
        decimal valorUfProyecto = 0m)
    {
        var updates = new List<PriceBankPriceUpdate>();
        if (bankByCode == null || bankByCode.Count == 0) return updates;

        foreach (var material in projectMaterials ?? Enumerable.Empty<MaterialRow>())
        {
            if (material == null) continue;
            string code = NormalizeCode(material.Codigo);
            if (string.IsNullOrEmpty(code)) continue;
            if (!bankByCode.TryGetValue(code, out var bank)) continue;

            // El banco solo manda si su precio es más reciente que el del material.
            if (bank.FechaPrecio.Date <= (material.FechaPrecio == default ? DateTime.MinValue : material.FechaPrecio.Date))
                continue;
            if (bank.MatUf == material.MatUf && bank.MoUf == material.MoUf)
                continue;

            decimal ufNuevo = material.UfUsadaClp > 0m ? material.UfUsadaClp : valorUfProyecto;

            updates.Add(new PriceBankPriceUpdate(
                code,
                material.Descripcion ?? "",
                material.MatUf,
                material.MoUf,
                bank.MatUf,
                bank.MoUf,
                material.FechaPrecio == default ? DateTime.MinValue : material.FechaPrecio,
                bank.FechaPrecio,
                material.Proveedor ?? "",
                bank.Proveedor ?? "",
                string.IsNullOrWhiteSpace(material.MonedaPrecio) ? Moneda.UF : material.MonedaPrecio,
                string.IsNullOrWhiteSpace(bank.MonedaPrecio) ? Moneda.UF : bank.MonedaPrecio,
                material.UfUsadaClp,
                ufNuevo));
        }
        return updates;
    }
}
