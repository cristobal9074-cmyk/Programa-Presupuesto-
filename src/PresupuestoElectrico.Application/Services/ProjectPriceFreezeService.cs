using System;
using System.Linq;

namespace PresupuestoElectrico;

public sealed class ProjectPriceFreezeService
{
    public bool IsFrozen(ProjectInfoRow? proyecto) => proyecto?.PreciosCongelados == true;

    public bool BlocksAutomaticPriceSync(ProjectInfoRow? proyecto) => IsFrozen(proyecto);

    public void Freeze(ProjectFileData data, string usuario)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        var proyecto = data.Proyecto ??= new ProjectInfoRow();
        var now = DateTime.Now;

        proyecto.PreciosCongelados = true;
        proyecto.FechaCongelamientoPrecios = now;
        proyecto.UsuarioCongelamientoPrecios = usuario ?? "";
        proyecto.ValorUfClpCongelado = proyecto.ValorUfClp;
        proyecto.TipoCambioUsdClpCongelado = proyecto.TipoCambioUsdClp;
        proyecto.FechaTipoCambioCongelado = proyecto.FechaTipoCambio;

        foreach (var material in data.Materiales.Where(m => !string.IsNullOrWhiteSpace(m.Codigo)))
            material.PrecioCongelado = SnapshotMaterial(material, proyecto, now);
    }

    public void Unfreeze(ProjectInfoRow proyecto)
    {
        if (proyecto == null) throw new ArgumentNullException(nameof(proyecto));
        proyecto.PreciosCongelados = false;
    }

    public PrecioCongeladoRow SnapshotMaterial(MaterialRow material, ProjectInfoRow proyecto, DateTime? congeladoEn = null)
    {
        if (material == null) throw new ArgumentNullException(nameof(material));
        if (proyecto == null) throw new ArgumentNullException(nameof(proyecto));

        decimal uf = material.UfUsadaClp > 0m ? material.UfUsadaClp : proyecto.ValorUfClp;
        return new PrecioCongeladoRow
        {
            MatUf = material.MatUf,
            MoUf = material.MoUf,
            Proveedor = material.Proveedor ?? "",
            FechaPrecio = material.FechaPrecio == default ? DateTime.Today : material.FechaPrecio,
            MonedaPrecio = string.IsNullOrWhiteSpace(material.MonedaPrecio) ? Moneda.UF : material.MonedaPrecio,
            UfUsadaClp = uf,
            TipoCambioUsdClp = proyecto.TipoCambioUsdClp,
            CongeladoEn = congeladoEn ?? DateTime.Now
        };
    }
}
