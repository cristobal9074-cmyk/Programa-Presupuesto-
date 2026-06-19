using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

public sealed record CubicacionPageState(
    string ItemId,
    IReadOnlyList<CubicacionRow> Rows,
    int TotalRows,
    int PageIndex,
    int PageSize,
    PartidaCompletionSummary Completion);

/// <summary>
/// MVP Hist.: concentra reglas de filtrado, paginación y edición de Cubicación.
/// MainForm conserva los DataGridView, pero la lógica deja de vivir en eventos de celda.
/// </summary>
public sealed class CubicacionPresenter
{
    private readonly CubicacionPageServices services;
    private readonly BudgetProjectSession? session;
    private readonly CubicacionCompositionService _composition = new();

    public CubicacionPresenter(CubicacionPageServices services) : this(services, null)
    {
    }

    public CubicacionPresenter(CubicacionPageServices services, BudgetProjectSession? session)
    {
        this.services = services;
        this.session = session;
    }

    public IReadOnlyList<CubicacionRow> GetRowsForPartida(IEnumerable<CubicacionRow> rows, string itemId)
        => services.Cubicacion.GetRowsForItem(rows, itemId, onlyWithCode: false);

    public CubicacionPageState BuildPageState(string itemId, int pageIndex, int pageSize)
    {
        var data = session?.Data ?? new ProjectFileData();
        var allRows = GetRowsForPartida(data.Cubicacion, itemId).ToList();
        int safePageSize = Math.Max(50, pageSize <= 0 ? 200 : pageSize);
        int maxPage = allRows.Count == 0 ? 0 : (allRows.Count - 1) / safePageSize;
        int safePageIndex = Math.Min(Math.Max(0, pageIndex), maxPage);
        var pageRows = allRows.Skip(safePageIndex * safePageSize).Take(safePageSize).ToList();
        var completion = services.PartidaCompletion.Build(data.Itemizado, data.Cubicacion);
        return new CubicacionPageState(itemId ?? string.Empty, pageRows, allRows.Count, safePageIndex, safePageSize, completion);
    }

    public PartidaCompletionSummary GetCompletion(IEnumerable<ItemizadoRow> itemizado, IEnumerable<CubicacionRow> cubicacion)
        => services.PartidaCompletion.Build(itemizado, cubicacion);

    public string GetCompletionTooltip(PartidaCompletionState state)
        => services.PartidaCompletion.GetTooltip(state);

    public CubicacionRow AddMaterialToCurrentItem(string itemId, MaterialRow material, decimal cantidad = 1m)
    {
        if (session == null) throw new InvalidOperationException("CubicacionPresenter requiere ProjectSession para modificar datos.");
        if (material == null) throw new ArgumentNullException(nameof(material));

        var row = new CubicacionRow
        {
            ItemId = itemId ?? string.Empty,
            Tipo = "MAT",
            Codigo = material.Codigo,
            Descripcion = material.Descripcion,
            Unidad = material.Unidad,
            Cantidad = cantidad,
            MatUf = material.MatUf,
            MoUf = material.MoUf,
            Area = string.IsNullOrWhiteSpace(material.Categoria) ? "General" : material.Categoria,
            QtyExpressions = Array.Empty<string>()
        };

        session.Cubicacion.Add(row);
        _composition.SyncNormalizedFromLegacyRow(session.Data, row);
        _composition.SyncLegacyFromNormalized(session.Data);
        session.MarkDirty("cubicacion");
        return row;
    }

    public void ApplyMaterial(CubicacionRow row, MaterialRow material)
    {
        if (row == null) throw new ArgumentNullException(nameof(row));
        if (material == null) throw new ArgumentNullException(nameof(material));

        if (session != null)
        {
            _composition.ApplyMaterial(session.Data, row, material);
            session.MarkDirty("cubicacion");
            return;
        }

        services.Cubicacion.ApplyMaterial(row, material);
    }

    public void UpdateQuantityExpression(CubicacionRow row, int columnIndex, string expression, decimal calculatedValue)
    {
        if (row == null) throw new ArgumentNullException(nameof(row));
        if (columnIndex < 0) throw new ArgumentOutOfRangeException(nameof(columnIndex));

        var expressions = row.QtyExpressions ?? Array.Empty<string>();
        if (expressions.Length <= columnIndex)
            Array.Resize(ref expressions, columnIndex + 1);

        expressions[columnIndex] = expression ?? string.Empty;
        row.QtyExpressions = expressions;
        row.Cantidad = calculatedValue;

        if (session != null)
        {
            _composition.SyncNormalizedFromLegacyRow(session.Data, row);
            _composition.SyncLegacyFromNormalized(session.Data);
            session.MarkDirty("cubicacion", "qty_headers");
            return;
        }
    }
}
