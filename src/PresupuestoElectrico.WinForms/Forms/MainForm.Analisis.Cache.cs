using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private int materialTotalsCacheCubicacionVersion = -1;
    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)>? materialTotalsCache;

    private int areaTotalsCacheCubicacionVersion = -1;
    private List<(string Area, decimal Total)>? areaTotalsCache;

    private void InvalidateAnalisisDatasetCaches()
    {
        materialTotalsCache = null;
        areaTotalsCache = null;
        materialTotalsCacheCubicacionVersion = -1;
        areaTotalsCacheCubicacionVersion = -1;
    }
}
