using System;
using System.Collections.Generic;
using System.Linq;

namespace QubiCostElectrical;

/// <summary>
/// L�gica pura del banco de precios: normalizaci�n de c�digos, fusi�n de precios por
/// antig�edad y c�lculo de qu� precios del banco deber�an actualizar un proyecto.
/// No conoce SQLite ni UI, por lo que es totalmente testeable.
/// </summary>
public sealed class PriceBankService
{
    /// <summary>Normaliza un c�digo para usarlo como clave del banco (trim + may�sculas).</summary>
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
            MatClp = material.MatClp,
            MoClp = material.MoClp,
            MatUf = material.MatUf,
            MoUf = material.MoUf,
            MonedaPrecio = string.IsNullOrWhiteSpace(material.MonedaPrecio) ? "CLP" : material.MonedaPrecio,
            Proveedor = material.Proveedor ?? "",
            Marca = material.Marca ?? "",
            FechaPrecio = material.FechaPrecio == default ? DateTime.Today : material.FechaPrecio,
            OrigenPrecio = string.IsNullOrWhiteSpace(material.OrigenPrecio) ? "Banco de precios" : material.OrigenPrecio,
            ProyectoOrigen = proyectoOrigen ?? "",
            ActualizadoEn = AppClock.Now
        };
    }

    /// <summary>
    /// El precio entrante reemplaza al existente solo si su fecha de precio es estrictamente
    /// m�s reciente. Empates y precios m�s viejos conservan el banco (evita pisar con datos rancios).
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
        // Conserva descripci�n/categor�a del banco si la entrante viene vac�a.
        if (string.IsNullOrWhiteSpace(merged.Descripcion)) merged.Descripcion = existing.Descripcion;
        if (string.IsNullOrWhiteSpace(merged.Categoria)) merged.Categoria = existing.Categoria;
        if (string.IsNullOrWhiteSpace(merged.Unidad)) merged.Unidad = existing.Unidad;
        return merged;
    }

    /// <summary>
    /// Deduplica una lista de materiales por c�digo, conservando el precio m�s reciente de cada uno.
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
    /// Calcula qu� materiales del proyecto deber�an actualizarse porque el banco tiene un precio
    /// m�s reciente. No muta el proyecto: devuelve la lista de cambios propuestos para que la UI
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

            // El banco solo manda si su precio es m�s reciente que el del material.
            if (bank.FechaPrecio.Date <= (material.FechaPrecio == default ? DateTime.MinValue : material.FechaPrecio.Date))
                continue;
            if (bank.MatUf == material.MatUf && bank.MoUf == material.MoUf)
                continue;

            decimal ufNuevo = material.UfUsadaClp > 0m ? material.UfUsadaClp : valorUfProyecto;

            // Migración perezosa a nivel de dominio: una entrada del banco cargada antes de este
            // cambio (o creada directo sin pasar por la UI, que migra al vuelo) puede traer
            // MatUf/MoUf pero MatClp/MoClp en 0. Se deriva el CLP desde la UF del banco para que
            // el precio aplicado al proyecto no quede en 0.
            decimal matClpNuevo = bank.MatClp > 0m || bank.MoClp > 0m
                ? bank.MatClp
                : Math.Round(bank.MatUf * ufNuevo, 0, MidpointRounding.AwayFromZero);
            decimal moClpNuevo = bank.MatClp > 0m || bank.MoClp > 0m
                ? bank.MoClp
                : Math.Round(bank.MoUf * ufNuevo, 0, MidpointRounding.AwayFromZero);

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
                ufNuevo,
                matClpNuevo,
                moClpNuevo,
                material.MatClp,
                material.MoClp));
        }
        return updates;
    }
}
