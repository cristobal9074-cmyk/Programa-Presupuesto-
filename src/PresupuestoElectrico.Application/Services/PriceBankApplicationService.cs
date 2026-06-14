using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

/// <summary>
/// Resumen de una importación de precios de proyecto al banco central.
/// </summary>
public sealed record PriceBankImportResult(int MaterialesProcesados, int EntradasGuardadas);

/// <summary>
/// Orquesta el banco de precios reutilizable: combina la lógica pura (<see cref="PriceBankService"/>)
/// con la persistencia (<see cref="IPriceBankRepository"/>). Es el punto de entrada para la UI.
/// </summary>
public sealed class PriceBankApplicationService
{
    private readonly IPriceBankRepository _repository;
    private readonly PriceBankService _domain;

    public PriceBankApplicationService(IPriceBankRepository repository, PriceBankService? domain = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _domain = domain ?? new PriceBankService();
    }

    /// <summary>
    /// Aporta los materiales de un proyecto al banco central: deduplica por código, conserva el
    /// precio más reciente y los persiste en una sola transacción.
    /// </summary>
    public PriceBankImportResult ImportFromProject(IEnumerable<MaterialRow>? materiales, string proyectoOrigen = "")
    {
        var list = (materiales ?? Enumerable.Empty<MaterialRow>()).ToList();
        var entries = _domain.Consolidate(list, proyectoOrigen);
        int saved = entries.Count == 0 ? 0 : _repository.UpsertMany(entries);
        return new PriceBankImportResult(list.Count, saved);
    }

    /// <summary>
    /// Calcula qué materiales del proyecto tienen un precio más reciente en el banco, sin mutarlos.
    /// La UI muestra estos cambios para que el usuario los confirme antes de aplicarlos.
    /// </summary>
    public IReadOnlyList<PriceBankPriceUpdate> PreviewProjectUpdates(IEnumerable<MaterialRow>? projectMaterials)
    {
        var bank = _repository.GetAll()
            .GroupBy(e => e.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        return _domain.BuildProjectUpdates(projectMaterials, bank);
    }

    /// <summary>
    /// Aplica los precios del banco a los materiales del proyecto (in-place) y devuelve cuántos
    /// se actualizaron. Solo toca los que el banco tiene más recientes y con precio distinto.
    /// </summary>
    public int ApplyBankPricesToProject(IList<MaterialRow>? projectMaterials)
    {
        if (projectMaterials == null || projectMaterials.Count == 0) return 0;

        var updates = PreviewProjectUpdates(projectMaterials)
            .ToDictionary(u => u.Codigo, StringComparer.OrdinalIgnoreCase);
        if (updates.Count == 0) return 0;

        int applied = 0;
        foreach (var material in projectMaterials)
        {
            string code = _domain.NormalizeCode(material.Codigo);
            if (!updates.TryGetValue(code, out var update)) continue;

            material.MatUf = update.MatUfNuevo;
            material.MoUf = update.MoUfNuevo;
            material.FechaPrecio = update.FechaPrecioBanco;
            material.OrigenPrecio = "Banco de precios";
            applied++;
        }
        return applied;
    }

    public IReadOnlyList<PriceBankEntry> Search(string text) => _repository.Search(text);

    public int Count() => _repository.Count();
}
