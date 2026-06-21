using System;
using System.IO;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Infrastructure;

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

    private static PriceBankStore StoreEnMemoria()
    {
        string tempDb = Path.Combine(Path.GetTempPath(), $"test_pricebank_delete_{Guid.NewGuid():N}.db");
        return new PriceBankStore(tempDb);
    }
}
