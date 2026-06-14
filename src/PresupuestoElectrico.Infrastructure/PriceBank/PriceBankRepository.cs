using System.Collections.Generic;

namespace PresupuestoElectrico;

/// <summary>
/// Adaptador del banco de precios sobre <see cref="PriceBankStore"/> (SQLite central).
/// Permite que la capa Application use el banco sin conocer SQLite.
/// </summary>
public sealed class PriceBankRepository : IPriceBankRepository
{
    public IReadOnlyList<PriceBankEntry> GetAll() => PriceBankStore.GetAll();

    public PriceBankEntry? GetByCodigo(string codigo) => PriceBankStore.GetByCodigo(codigo);

    public IReadOnlyList<PriceBankEntry> Search(string text) => PriceBankStore.Search(text);

    public void Upsert(PriceBankEntry entry) => PriceBankStore.Upsert(entry);

    public int UpsertMany(IEnumerable<PriceBankEntry> entries) => PriceBankStore.UpsertMany(entries);

    public int Count() => PriceBankStore.Count();
}
