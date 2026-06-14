using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private int materialTotalsCacheCubicacionVersion = -1;
    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)>? materialTotalsCache;

    private int areaTotalsCacheCubicacionVersion = -1;
    private List<(string Area, decimal Total)>? areaTotalsCache;

    private int categoryTotalsCacheCubicacionVersion = -1;
    private int categoryTotalsCacheMaterialesVersion = -1;
    private List<(string Categoria, decimal Total)>? categoryTotalsCache;

    private int sCurveCacheCubicacionVersion = -1;
    private int sCurveCacheItemizadoVersion = -1;
    private List<(string Label, decimal Total, decimal Acumulado)>? sCurveCache;

    private void InvalidateAnalisisDatasetCaches()
    {
        materialTotalsCache = null;
        areaTotalsCache = null;
        categoryTotalsCache = null;
        sCurveCache = null;
        materialTotalsCacheCubicacionVersion = -1;
        areaTotalsCacheCubicacionVersion = -1;
        categoryTotalsCacheCubicacionVersion = -1;
        categoryTotalsCacheMaterialesVersion = -1;
        sCurveCacheCubicacionVersion = -1;
        sCurveCacheItemizadoVersion = -1;
    }
}
