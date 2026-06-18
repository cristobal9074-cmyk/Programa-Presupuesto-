using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

// Automatización del APU (Hist.):
//  Nivel 1 — Generación masiva: "Generar APUs" crea/regenera el APU de todas las partidas
//            que tienen cubicación, de una sola vez.
//  Nivel 2 — Precios vivos: los recursos con código de material se re-vinculan al catálogo;
//            al cambiar un precio en Materiales los APUs se actualizan solos.
//  Nivel 3 — Sincronización: al editar la cubicación de una partida, su APU auto-generado
//            se reconstruye. Los APUs editados a mano (fuente distinta) no se tocan.
// La cubicación C.SC queda fuera a propósito: su resumen se reparte en varias partidas.
public sealed partial class MainForm
{
    private bool syncingAutoApus;

    // Un APU es "auto-gestionado" cuando su fuente declara que nació de la cubicación.
    // Si el usuario lo edita y cambia la fuente, deja de regenerarse automáticamente.
    private static bool IsAutoManagedApu(ApuRow apu) =>
        apu.FuentePrecio.StartsWith("Cubicacion", StringComparison.OrdinalIgnoreCase) ||
        apu.FuentePrecio.StartsWith("Cubicación", StringComparison.OrdinalIgnoreCase);

    // Construye los recursos de un APU a partir de las filas de cubicación de la partida.
    // Lógica única compartida por el botón "Crear desde cubicación", la generación masiva
    // y la sincronización automática.
    private ApuRow BuildApuDesdeCubicacion(ItemizadoRow item)
    {
        var nuevo = services.Apu.CrearDesdeItem(item);
        nuevo.CantidadPartida = item.Cantidad <= 0m ? 1m : item.Cantidad;
        nuevo.FuentePrecio = "Cubicacion valorizada";
        nuevo.FechaPrecio = DateTime.Today;
        nuevo.Recursos.Clear();

        foreach (var row in Cubicacion.Where(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase)))
        {
            if (row.Cantidad <= 0m && row.MatUf <= 0m && row.MoUf <= 0m) continue;
            decimal rendimiento = nuevo.CantidadPartida > 0m ? row.Cantidad / nuevo.CantidadPartida : row.Cantidad;

            nuevo.Recursos.Add(new ApuRecursoRow
            {
                Tipo = ApuTipoRecurso.MAT,
                CodigoMaterial = row.Codigo,
                Descripcion = row.Descripcion,
                Unidad = row.Unidad,
                Rendimiento = rendimiento,
                PrecioUf = row.MatUf,
                FuentePrecio = "Cubicacion",
                FechaPrecio = DateTime.Today,
                Estado = row.MatUf > 0m ? "OK" : "Falta precio"
            });

            if (row.MoUf > 0m)
            {
                nuevo.Recursos.Add(new ApuRecursoRow
                {
                    Tipo = ApuTipoRecurso.MO,
                    CodigoMaterial = row.Codigo,
                    Descripcion = "Instalación " + row.Descripcion,
                    Unidad = "HH",
                    Rendimiento = rendimiento,
                    PrecioUf = row.MoUf,
                    ValorHHUf = row.MoUf,
                    FuentePrecio = "Cubicacion",
                    FechaPrecio = DateTime.Today,
                    Estado = "Revisar rendimiento"
                });
            }
        }

        nuevo.Estado = GetApuProfessionalStatus(nuevo);
        return nuevo;
    }

    // ---- Nivel 1: generación masiva ----

    // Crea el APU de todas las partidas con cubicación. Las que ya tienen APU manual no se
    // tocan; las auto-gestionadas se regeneran con la cubicación vigente.
    private (int Creados, int Regenerados, int Omitidos) GenerateApusFromCubicacionBulk()
    {
        var itemsConCubicacion = new HashSet<string>(
            Cubicacion.Where(c => !string.IsNullOrWhiteSpace(c.ItemId)).Select(c => c.ItemId),
            StringComparer.OrdinalIgnoreCase);

        int creados = 0, regenerados = 0, omitidos = 0;
        foreach (var item in Itemizado.Where(i => !i.EsTitulo && !string.IsNullOrWhiteSpace(i.Id)))
        {
            if (!itemsConCubicacion.Contains(item.Id)) continue;

            var existente = Apus.FirstOrDefault(a => string.Equals(a.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            if (existente == null)
            {
                Apus.Add(BuildApuDesdeCubicacion(item));
                creados++;
            }
            else if (IsAutoManagedApu(existente))
            {
                Apus.Remove(existente);
                Apus.Add(BuildApuDesdeCubicacion(item));
                regenerados++;
            }
            else
            {
                omitidos++; // APU editado a mano: se respeta.
            }
        }

        RefreshApuPricesFromCatalogCore();
        if (creados + regenerados > 0)
            MarkApuDirtySafe();
        return (creados, regenerados, omitidos);
    }

    // ---- Nivel 2: precios vivos desde el catálogo ----

    // Re-vincula cada recurso con código de material al precio vigente del catálogo.
    // Devuelve cuántos recursos cambiaron de precio.
    private int RefreshApuPricesFromCatalogCore()
    {
        var catalogo = Materiales
            .Where(m => !string.IsNullOrWhiteSpace(m.Codigo))
            .GroupBy(m => m.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        if (catalogo.Count == 0) return 0;

        int cambios = 0;
        foreach (var apu in Apus)
        {
            bool apuCambio = false;
            foreach (var recurso in apu.Recursos)
            {
                if (string.IsNullOrWhiteSpace(recurso.CodigoMaterial)) continue;
                if (!catalogo.TryGetValue(recurso.CodigoMaterial, out var mat)) continue;

                bool esManoObra = recurso.Tipo is ApuTipoRecurso.MO or ApuTipoRecurso.HH;
                decimal precioCatalogo = esManoObra ? mat.MoUf : mat.MatUf;
                if (precioCatalogo <= 0m) continue;

                decimal precioActual = esManoObra && recurso.ValorHHUf > 0m ? recurso.ValorHHUf : recurso.PrecioUf;
                if (precioActual == precioCatalogo) continue;

                recurso.PrecioUf = precioCatalogo;
                if (esManoObra) recurso.ValorHHUf = precioCatalogo;
                recurso.FuentePrecio = "Catálogo de materiales";
                recurso.FechaPrecio = mat.FechaPrecio == default ? DateTime.Today : mat.FechaPrecio;
                if (string.Equals(recurso.Estado, "Falta precio", StringComparison.OrdinalIgnoreCase))
                    recurso.Estado = "OK";
                cambios++;
                apuCambio = true;
            }

            if (apuCambio)
            {
                apu.FechaPrecio = DateTime.Today;
                apu.Estado = GetApuProfessionalStatus(apu);
            }
        }

        return cambios;
    }

    private void RefreshApuPricesFromCatalog(bool notify)
    {
        int cambios = RefreshApuPricesFromCatalogCore();
        if (cambios > 0)
            MarkApuDirtySafe();
        if (notify)
            ShowToast(
                cambios > 0 ? "Precios de APU actualizados" : "APUs ya al día",
                cambios > 0
                    ? $"{cambios} recursos tomaron el precio vigente del catálogo de materiales."
                    : "Todos los recursos ya tienen el precio vigente del catálogo.",
                ToastKind.Success);
    }

    // ---- Nivel 3: sincronización cubicación → APU ----

    // Regenera los APUs auto-gestionados cuando cambia la cubicación. Se llama desde
    // MarkProjectDirty("cubicacion"); el flag evita recursión al marcar "apu" sucio.
    private void SyncAutoApusFromCubicacion()
    {
        if (syncingAutoApus || Apus.Count == 0) return;
        syncingAutoApus = true;
        try
        {
            bool cambios = false;
            var items = Itemizado
                .Where(i => !i.EsTitulo && !string.IsNullOrWhiteSpace(i.Id))
                .ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < Apus.Count; i++)
            {
                var apu = Apus[i];
                if (!IsAutoManagedApu(apu)) continue;
                if (!items.TryGetValue(apu.ItemId, out var item)) continue;

                Apus[i] = BuildApuDesdeCubicacion(item);
                cambios = true;
            }

            if (cambios)
            {
                RefreshApuPricesFromCatalogCore();
                MarkApuDirtySafe();
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Sincronización automática de APU", showUser: false);
        }
        finally
        {
            syncingAutoApus = false;
        }
    }

    // Marca el scope "apu" sucio sin volver a disparar la sincronización (recursión).
    private void MarkApuDirtySafe()
    {
        bool previous = syncingAutoApus;
        syncingAutoApus = true;
        try { MarkProjectDirty("apu"); }
        finally { syncingAutoApus = previous; }
    }

    private string GetApuProfessionalStatus(ApuRow? apu)
    {
        if (apu == null || apu.Recursos == null || apu.Recursos.Count == 0) return "Falta precio";
        if (apu.Recursos.Any(r => r.PrecioBaseUf <= 0m || string.Equals(r.Estado, "Falta precio", StringComparison.OrdinalIgnoreCase))) return "Falta precio";
        if (apu.Recursos.Any(r => r.Rendimiento <= 0m || string.Equals(r.Estado, "Revisar rendimiento", StringComparison.OrdinalIgnoreCase))) return "Revisar rendimiento";
        return "OK";
    }
}
