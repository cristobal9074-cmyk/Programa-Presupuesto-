using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

// Automatización del APU (Hist.):
//  Nivel 1 — Generación masiva: "Generar APUs" crea/regenera el APU de todas las partidas
//            que tienen cubicación, de una sola vez.
//  Nivel 2 — Precios vivos: los recursos con código de material se re-vinculan al catálogo;
//            al cambiar un precio en Materiales los APUs se actualizan solos.
//  Nivel 3 — Sincronización: al editar la cubicación de una partida, su APU auto-generado
//            se reconstruye. Los APUs editados a mano (fuente distinta) no se tocan.
// La cubicación C.SC queda fuera a propósito: su resumen se reparte en varias partidas.
internal sealed class ApuAutoSyncService
{
    private readonly IProjectLifecycleShell _shell;
    private bool syncingAutoApus;

    internal ApuAutoSyncService(IProjectLifecycleShell shell) => _shell = shell;

    internal bool SyncingAutoApus => syncingAutoApus;

    internal static bool IsAutoManagedApu(ApuRow apu) =>
        apu.FuentePrecio.StartsWith("Cubicacion", StringComparison.OrdinalIgnoreCase) ||
        apu.FuentePrecio.StartsWith("Cubicación", StringComparison.OrdinalIgnoreCase);

    internal ApuRow BuildApuDesdeCubicacion(ItemizadoRow item)
    {
        var session = _shell.ShellState.Session;
        var nuevo = _shell.ShellState.Shell.Apu.Apu.CrearDesdeItem(item);
        nuevo.CantidadPartida = item.Cantidad <= 0m ? 1m : item.Cantidad;
        nuevo.FuentePrecio = "Cubicacion valorizada";
        nuevo.FechaPrecio = DateTime.Today;
        nuevo.Recursos.Clear();

        foreach (var row in session.Cubicacion.Where(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase)))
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

    internal (int Creados, int Regenerados, int Omitidos) GenerateApusFromCubicacionBulk()
    {
        var session = _shell.ShellState.Session;
        var itemsConCubicacion = new HashSet<string>(
            session.Cubicacion.Where(c => !string.IsNullOrWhiteSpace(c.ItemId)).Select(c => c.ItemId),
            StringComparer.OrdinalIgnoreCase);

        int creados = 0, regenerados = 0, omitidos = 0;
        foreach (var item in session.Itemizado.Where(i => !i.EsTitulo && !string.IsNullOrWhiteSpace(i.Id)))
        {
            if (!itemsConCubicacion.Contains(item.Id)) continue;

            var existente = session.Apus.FirstOrDefault(a => string.Equals(a.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            if (existente == null)
            {
                session.Apus.Add(BuildApuDesdeCubicacion(item));
                creados++;
            }
            else if (IsAutoManagedApu(existente))
            {
                session.Apus.Remove(existente);
                session.Apus.Add(BuildApuDesdeCubicacion(item));
                regenerados++;
            }
            else
            {
                omitidos++;
            }
        }

        RefreshApuPricesFromCatalogCore();
        if (creados + regenerados > 0)
            MarkApuDirtySafe();
        return (creados, regenerados, omitidos);
    }

    internal int RefreshApuPricesFromCatalogCore()
    {
        if (_shell.ShellState.Session.ProjectInfo.PreciosCongelados)
            return 0;

        var session = _shell.ShellState.Session;
        var catalogo = session.Materiales
            .Where(m => !string.IsNullOrWhiteSpace(m.Codigo))
            .GroupBy(m => m.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        if (catalogo.Count == 0) return 0;

        int cambios = 0;
        foreach (var apu in session.Apus)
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

    internal void RefreshApuPricesFromCatalog(bool notify)
    {
        if (_shell.ShellState.Session.ProjectInfo.PreciosCongelados)
        {
            if (notify)
            {
                _shell.ShellPresentation.ShowToast(
                    "Precios congelados",
                    "Este presupuesto tiene precios congelados. Descongela o actualiza desde Materiales con revisión antes/después.",
                    ToastKind.Warning);
            }
            return;
        }

        int cambios = RefreshApuPricesFromCatalogCore();
        if (cambios > 0)
            MarkApuDirtySafe();
        if (notify)
            _shell.ShellPresentation.ShowToast(
                cambios > 0 ? "Precios de APU actualizados" : "APUs ya al día",
                cambios > 0
                    ? $"{cambios} recursos tomaron el precio vigente del catálogo de materiales."
                    : "Todos los recursos ya tienen el precio vigente del catálogo.",
                ToastKind.Success);
    }

    internal void SyncAutoApusFromCubicacion()
    {
        var session = _shell.ShellState.Session;
        if (syncingAutoApus || session.Apus.Count == 0) return;
        syncingAutoApus = true;
        try
        {
            bool cambios = false;
            var items = session.Itemizado
                .Where(i => !i.EsTitulo && !string.IsNullOrWhiteSpace(i.Id))
                .ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < session.Apus.Count; i++)
            {
                var apu = session.Apus[i];
                if (!IsAutoManagedApu(apu)) continue;
                if (!items.TryGetValue(apu.ItemId, out var item)) continue;

                session.Apus[i] = BuildApuDesdeCubicacion(item);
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
            _shell.ShellPresentation.ReportHandledException(ex, "Sincronización automática de APU", showUser: true);
        }
        finally
        {
            syncingAutoApus = false;
        }
    }

    internal void MarkApuDirtySafe()
    {
        bool previous = syncingAutoApus;
        syncingAutoApus = true;
        try { _shell.ShellPersistence.MarkProjectDirty("apu"); }
        finally { syncingAutoApus = previous; }
    }

    internal string GetApuProfessionalStatus(ApuRow? apu)
    {
        if (apu == null || apu.Recursos == null || apu.Recursos.Count == 0) return "Falta precio";
        if (apu.Recursos.Any(r => r.PrecioBaseUf <= 0m || string.Equals(r.Estado, "Falta precio", StringComparison.OrdinalIgnoreCase))) return "Falta precio";
        if (apu.Recursos.Any(r => r.Rendimiento <= 0m || string.Equals(r.Estado, "Revisar rendimiento", StringComparison.OrdinalIgnoreCase))) return "Revisar rendimiento";
        return "OK";
    }
}
