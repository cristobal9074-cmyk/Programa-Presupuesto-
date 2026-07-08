using System;
using System.IO;
using QubiCostElectrical;
using Xunit;

namespace QubiCostElectrical.Tests.Infrastructure;

public sealed class PriceBankStoreTests
{
    [Fact]
    public void Delete_RowExists_EliminaElRegistro()
    {
        var store = StoreEnMemoria();
        store.Upsert(new PriceBankEntry
        {
            Codigo = "CABLE-1",
            Descripcion = "Cable",
            Unidad = "m",
            Categoria = "Conductores",
            MatUf = 1m,
            FechaPrecio = DateTime.Today
        });

        bool deleted = store.Delete("CABLE-1");

        Assert.True(deleted);
        Assert.Empty(store.GetAll());
    }

    [Fact]
    public void Delete_EntryMissing_ReturnsFalse()
    {
        var store = StoreEnMemoria();

        bool deleted = store.Delete("INEXISTENTE");

        Assert.False(deleted);
    }

    // Regresión de bug encontrado en esta sesión: el fallback de Search() (cuando FTS5 lanza
    // SqliteException) usaba SQL UPPER()/LIKE — ASCII-only sin extensión ICU, no encontraba
    // texto acentuado. Se extrajo a FilterByNormalizedText (internal) para poder testearlo sin
    // forzar una SqliteException real desde FTS5.
    [Fact]
    public void FilterByNormalizedText_MatchesAccentedText_RegardlessOfAccentsInQuery()
    {
        var entries = new[]
        {
            new PriceBankEntry { Codigo = "COND-1", Descripcion = "Canalización eléctrica", Categoria = "Tuberías" }
        };

        Assert.Single(PriceBankStore.FilterByNormalizedText(entries, "tuberias"));
        Assert.Single(PriceBankStore.FilterByNormalizedText(entries, "CANALIZACIÓN"));
        Assert.Empty(PriceBankStore.FilterByNormalizedText(entries, "no-existe"));
    }

    private static PriceBankStore StoreEnMemoria()
    {
        string tempDb = Path.Combine(Path.GetTempPath(), $"test_pricebank_delete_{Guid.NewGuid():N}.db");
        return new PriceBankStore(tempDb);
    }
}
