using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

[System.Obsolete("Legacy. Estados de pago fue retirado del producto estable.")]
public interface IEstadoPagoService
{
    EstadoPagoRow CreateNext(ProjectInfoRow projectInfo, IEnumerable<ItemizadoRow> itemizado, IEnumerable<CubicacionRow> cubicacion);
    IReadOnlyList<string> Validate(EstadoPagoRow estado, ProjectInfoRow projectInfo);
    void Commit(EstadoPagoRow estado, ProjectInfoRow projectInfo);
    (decimal ContratoUf, decimal AcumuladoUf, decimal PeriodoUf, decimal RetenidoTotalUf, decimal AvancePct) GetResumen(ProjectInfoRow projectInfo, IEnumerable<ItemizadoRow> itemizado, IEnumerable<CubicacionRow> cubicacion);
}

/// <summary>
/// Hist.: lógica de estados de pago. Sin dependencias de UI.
/// El avance es acumulado y monótono: un estado nuevo parte del % certificado
/// en el último estado aprobado/facturado/pagado y no permite retroceder.
/// </summary>
[System.Obsolete("Legacy. Estados de pago fue retirado del producto estable.")]
public sealed class EstadoPagoService : IEstadoPagoService
{
    private static readonly string[] CommittedStates = { "Presentado", "Aprobado", "Facturado", "Pagado" };

    public EstadoPagoRow CreateNext(ProjectInfoRow projectInfo, IEnumerable<ItemizadoRow> itemizado, IEnumerable<CubicacionRow> cubicacion)
    {
        if (projectInfo == null) throw new ArgumentNullException(nameof(projectInfo));
        var items = (itemizado ?? Enumerable.Empty<ItemizadoRow>()).Where(i => !i.EsTitulo).ToList();
        var cubRows = (cubicacion ?? Enumerable.Empty<CubicacionRow>()).ToList();

        var lastPctByItem = GetLastCommittedPctByItem(projectInfo);
        var estadosExistentes = projectInfo.EstadosPago ?? new List<EstadoPagoRow>();
        int nextNumber = estadosExistentes.Count == 0 ? 1 : estadosExistentes.Max(e => e.Numero) + 1;

        var estado = new EstadoPagoRow
        {
            Numero = nextNumber,
            Glosa = $"Estado de pago N°{nextNumber}",
            RetencionPct = projectInfo.RetencionPctDefault
        };

        foreach (var item in items)
        {
            decimal monto = cubRows
                .Where(c => string.Equals(c.ItemId, item.Id, StringComparison.OrdinalIgnoreCase))
                .Sum(c => c.UfTotal);

            lastPctByItem.TryGetValue(item.Id, out decimal prevPct);
            estado.Lineas.Add(new EstadoPagoLineaRow
            {
                ItemId = item.Id,
                ItemCodigo = string.IsNullOrWhiteSpace(item.WBSCode) ? item.Item : item.WBSCode,
                Descripcion = item.Descripcion,
                MontoContratoUf = monto,
                AvanceAnteriorPct = prevPct,
                AvanceActualPct = prevPct
            });
        }

        return estado;
    }

    public IReadOnlyList<string> Validate(EstadoPagoRow estado, ProjectInfoRow projectInfo)
    {
        var errors = new List<string>();
        if (estado == null) { errors.Add("Estado de pago nulo."); return errors; }

        foreach (var linea in estado.Lineas)
        {
            if (linea.AvanceActualPct < 0m || linea.AvanceActualPct > 100m)
                errors.Add($"{linea.ItemCodigo}: avance fuera de rango (0-100%).");
            if (linea.AvanceActualPct < linea.AvanceAnteriorPct)
                errors.Add($"{linea.ItemCodigo}: el avance acumulado no puede retroceder ({linea.AvanceActualPct:N1}% < {linea.AvanceAnteriorPct:N1}%).");
        }

        if (estado.RetencionPct < 0m || estado.RetencionPct > 100m)
            errors.Add("Retención fuera de rango (0-100%).");

        if (projectInfo?.EstadosPago != null &&
            projectInfo.EstadosPago.Any(e => e.Numero == estado.Numero && !ReferenceEquals(e, estado) && e.Id != estado.Id))
            errors.Add($"Ya existe un estado de pago N°{estado.Numero}.");

        return errors;
    }

    public void Commit(EstadoPagoRow estado, ProjectInfoRow projectInfo)
    {
        if (estado == null) throw new ArgumentNullException(nameof(estado));
        if (projectInfo == null) throw new ArgumentNullException(nameof(projectInfo));

        projectInfo.EstadosPago ??= new List<EstadoPagoRow>();
        int idx = projectInfo.EstadosPago.FindIndex(e => e.Id == estado.Id);
        if (idx >= 0) projectInfo.EstadosPago[idx] = estado;
        else projectInfo.EstadosPago.Add(estado);
    }

    public (decimal ContratoUf, decimal AcumuladoUf, decimal PeriodoUf, decimal RetenidoTotalUf, decimal AvancePct) GetResumen(
        ProjectInfoRow projectInfo, IEnumerable<ItemizadoRow> itemizado, IEnumerable<CubicacionRow> cubicacion)
    {
        decimal contrato = (cubicacion ?? Enumerable.Empty<CubicacionRow>()).Sum(c => c.UfTotal);
        var committed = (projectInfo?.EstadosPago ?? new List<EstadoPagoRow>())
            .Where(e => CommittedStates.Contains(e.Estado, StringComparer.OrdinalIgnoreCase))
            .OrderBy(e => e.Numero)
            .ToList();

        var last = committed.LastOrDefault();
        decimal acumulado = last?.MontoAcumuladoUf ?? 0m;
        decimal periodo = last?.MontoAvancePeriodoUf ?? 0m;
        decimal retenido = committed.Sum(e => e.RetencionPeriodoUf);
        decimal avancePct = contrato == 0m ? 0m : Math.Round(acumulado / contrato * 100m, 2);
        return (contrato, acumulado, periodo, retenido, avancePct);
    }

    private static Dictionary<string, decimal> GetLastCommittedPctByItem(ProjectInfoRow projectInfo)
    {
        var result = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var committed = (projectInfo.EstadosPago ?? new List<EstadoPagoRow>())
            .Where(e => CommittedStates.Contains(e.Estado, StringComparer.OrdinalIgnoreCase))
            .OrderBy(e => e.Numero);

        foreach (var estado in committed)
            foreach (var linea in estado.Lineas)
                result[linea.ItemId] = linea.AvanceActualPct;

        return result;
    }
}
