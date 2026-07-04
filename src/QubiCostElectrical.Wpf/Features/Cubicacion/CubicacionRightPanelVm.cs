using System;
using System.Collections.Generic;
using System.Linq;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed class CubicacionRightPanelVm : ViewModelBase
{
    private CubicacionRowVm? currentRow;
    private MaterialRow? linkedMaterial;
    private string comentario = "";
    private string zona = "General";
    private string redondeoModo = "Ninguno";
    private decimal redondeoMultiplo = 0m;
    private decimal mermaPctOverride = -1m;
    private decimal herramientasPctOverride = -1m;
    private string activeTab = "Detalle";
    private List<string> alertas = new();

    private readonly BudgetProjectSession session;
    private readonly CubicacionViewModel parent;

    public CubicacionRightPanelVm(BudgetProjectSession session, CubicacionViewModel parent)
    {
        this.session = session;
        this.parent = parent;
        Mediciones = new CubicacionMedicionesVm(session, parent);

        // Inicializar los 300 ítems una sola vez para alto rendimiento
        var list = new List<ZoneDistributionItem>();
        for (int i = 0; i < 300; i++)
        {
            list.Add(new ZoneDistributionItem(this, i + 1, $"Sector {i + 1:000}", string.Empty));
        }
        ZoneDistribution = list;
    }

    public CubicacionMedicionesVm Mediciones { get; }

    public CubicacionRowVm? CurrentRow => currentRow;
    public bool HasCurrentRow => currentRow != null;
    public string CurrentRowTitle => currentRow == null ? "Sin recurso seleccionado" : $"{currentRow.Codigo} · {currentRow.Descripcion}";
    public string CurrentRowSubtitle => currentRow == null
        ? "Seleccione una fila para ver el contexto, las mediciones y los controles."
        : $"{currentRow.Unidad} · Cant. {currentRow.CantidadDisplay} · Área {currentRow.Area}";
    public string CurrentRowStatus => currentRow == null
        ? "Contexto"
        : HasAlertas ? $"Revisar · {Alertas.Count} alertas" : (currentRow.HasFormula ? "Con fórmula" : "Correcto");
    public string CurrentRowTotals => currentRow == null
        ? "—"
        : $"Mat {currentRow.MatUfDisplay} · MO {currentRow.MoUfDisplay} · Total {currentRow.UfTotalDisplay}";

    public string ActiveTab
    {
        get => activeTab;
        set => SetProperty(ref activeTab, value);
    }

    public string Comentario
    {
        get => comentario;
        set
        {
            if (SetProperty(ref comentario, value) && currentRow != null)
            {
                SaveComment(currentRow.Source, value);
                PersistCurrentRowEdit();
            }
        }
    }

    public string Zona
    {
        get => zona;
        set
        {
            if (SetProperty(ref zona, value) && currentRow != null)
            {
                currentRow.Area = value;
                OnPropertyChanged(nameof(CurrentRowSubtitle));
                PersistCurrentRowEdit();
            }
        }
    }

    public string RedondeoModo
    {
        get => redondeoModo;
        set
        {
            if (SetProperty(ref redondeoModo, value) && currentRow != null)
            {
                currentRow.Source.RedondeoModo = value;
                PersistCurrentRowEdit();
            }
        }
    }

    public decimal RedondeoMultiplo
    {
        get => redondeoMultiplo;
        set
        {
            if (SetProperty(ref redondeoMultiplo, value) && currentRow != null)
            {
                currentRow.Source.RedondeoMultiplo = value;
                PersistCurrentRowEdit();
            }
        }
    }

    public decimal MermaPctOverride
    {
        get => mermaPctOverride;
        set
        {
            if (SetProperty(ref mermaPctOverride, value) && currentRow != null)
            {
                currentRow.Source.MermaPctOverride = value;
                PersistCurrentRowEdit();
            }
        }
    }

    public decimal HerramientasPctOverride
    {
        get => herramientasPctOverride;
        set
        {
            if (SetProperty(ref herramientasPctOverride, value) && currentRow != null)
            {
                currentRow.Source.HerramientasPctOverride = value;
                PersistCurrentRowEdit();
            }
        }
    }

    // Los setters de arriba mutaban currentRow.Source directamente pero nunca avisaban al
    // ViewModel dueño: el proyecto no quedaba "con cambios sin guardar", los totales no se
    // recalculaban, y si la fila era un placeholder aún no persistido (isSessionBacked=false)
    // el cambio se perdía al cambiar de partida. OnRowEdited hace todo eso de una vez.
    private void PersistCurrentRowEdit()
    {
        if (currentRow != null)
            parent.OnRowEdited(currentRow);
    }

    public string MermaPctOverrideDisplay => mermaPctOverride < 0 ? "(hereda proyecto)" : $"{mermaPctOverride:N2}%";
    public string HerramientasPctOverrideDisplay => herramientasPctOverride < 0 ? "(hereda proyecto)" : $"{herramientasPctOverride:N2}%";

    // Datos del material vinculado (proveedor, vigencia, fuente)
    public string ProveedorNombre => linkedMaterial?.Proveedor ?? "—";
    public string FechaPrecio => linkedMaterial != null ? linkedMaterial.FechaPrecio.ToString("dd/MM/yyyy") : "—";
    public string FuentePrecio => string.IsNullOrWhiteSpace(linkedMaterial?.OrigenPrecio) ? "—" : linkedMaterial.OrigenPrecio;
    public bool PrecioVencido => linkedMaterial != null && linkedMaterial.FechaPrecio < DateTime.Today.AddDays(-180);

    public List<string> Alertas
    {
        get => alertas;
        private set => SetProperty(ref alertas, value);
    }

    public bool HasAlertas => alertas.Count > 0;

    // Zonas
    public string[] QtyExpressions { get; private set; } = Array.Empty<string>();
    public string[] QtyHeaders { get; private set; } = Array.Empty<string>();
    public List<ZoneDistributionItem> ZoneDistribution { get; private set; } = new();

    public void LoadRow(CubicacionRowVm? row)
    {
        currentRow = row;
        if (row == null)
        {
            ClearAll();
            return;
        }

        SetIfChanged(ref zona, row.Area, nameof(Zona));
        SetIfChanged(ref redondeoModo, row.Source.RedondeoModo ?? "Ninguno", nameof(RedondeoModo));
        SetIfChanged(ref redondeoMultiplo, row.Source.RedondeoMultiplo, nameof(RedondeoMultiplo));
        SetIfChanged(ref mermaPctOverride, row.Source.MermaPctOverride, nameof(MermaPctOverride), nameof(MermaPctOverrideDisplay));
        SetIfChanged(ref herramientasPctOverride, row.Source.HerramientasPctOverride, nameof(HerramientasPctOverride), nameof(HerramientasPctOverrideDisplay));

        QtyExpressions = row.Source.QtyExpressions ?? Array.Empty<string>();
        QtyHeaders = GetHeaders(row.ItemId);

        var zonasActivas = session.ZonasProyecto
            .Where(z => z.Activa && !string.IsNullOrWhiteSpace(z.Nombre))
            .OrderBy(z => z.Orden)
            .Select(z => z.Nombre.Trim())
            .ToList();

        // Actualizar los 300 ítems preexistentes en lugar de recrear la lista
        for (int i = 0; i < 300; i++)
        {
            string expr = i < QtyExpressions.Length ? QtyExpressions[i] : "";
            string headerName;
            if (i < QtyHeaders.Length && !string.IsNullOrWhiteSpace(QtyHeaders[i]))
                headerName = QtyHeaders[i].Trim();
            else if (i < zonasActivas.Count)
                headerName = zonasActivas[i];
            else
                headerName = $"Sector {i + 1:000}";
            ZoneDistribution[i].Update(headerName, expr);
        }

        SetIfChanged(ref comentario, LoadComment(row.Source), nameof(Comentario));
        SetIfChanged(ref linkedMaterial, FindMaterial(row.Codigo), nameof(ProveedorNombre), nameof(FechaPrecio), nameof(FuentePrecio), nameof(PrecioVencido));

        BuildAlertas(row);
        Mediciones.LoadForRow(row);

        // Estas dependen directamente de la fila seleccionada, siempre cambian entre filas.
        OnPropertyChanged(nameof(CurrentRow));
        OnPropertyChanged(nameof(HasCurrentRow));
        OnPropertyChanged(nameof(CurrentRowTitle));
        OnPropertyChanged(nameof(CurrentRowSubtitle));
        OnPropertyChanged(nameof(CurrentRowStatus));
        OnPropertyChanged(nameof(CurrentRowTotals));
        OnPropertyChanged(nameof(Alertas));
        OnPropertyChanged(nameof(HasAlertas));
        OnPropertyChanged(nameof(QtyExpressions));
        OnPropertyChanged(nameof(QtyHeaders));
    }

    private void ClearAll()
    {
        currentRow = null;
        SetIfChanged(ref zona, "General", nameof(Zona));
        SetIfChanged(ref redondeoModo, "Ninguno", nameof(RedondeoModo));
        SetIfChanged(ref redondeoMultiplo, 0m, nameof(RedondeoMultiplo));
        SetIfChanged(ref mermaPctOverride, -1m, nameof(MermaPctOverride), nameof(MermaPctOverrideDisplay));
        SetIfChanged(ref herramientasPctOverride, -1m, nameof(HerramientasPctOverride), nameof(HerramientasPctOverrideDisplay));
        SetIfChanged(ref comentario, "", nameof(Comentario));
        SetIfChanged(ref linkedMaterial, null, nameof(ProveedorNombre), nameof(FechaPrecio), nameof(PrecioVencido));
        QtyExpressions = Array.Empty<string>();
        QtyHeaders = Array.Empty<string>();
        for (int i = 0; i < 300; i++)
        {
            ZoneDistribution[i].Update($"Sector {i + 1:000}", string.Empty);
        }
        alertas = new List<string>();
        Mediciones.LoadForRow(null);

        OnPropertyChanged(nameof(CurrentRow));
        OnPropertyChanged(nameof(HasCurrentRow));
        OnPropertyChanged(nameof(CurrentRowTitle));
        OnPropertyChanged(nameof(CurrentRowSubtitle));
        OnPropertyChanged(nameof(CurrentRowStatus));
        OnPropertyChanged(nameof(CurrentRowTotals));
        OnPropertyChanged(nameof(Alertas));
        OnPropertyChanged(nameof(HasAlertas));
        OnPropertyChanged(nameof(QtyExpressions));
        OnPropertyChanged(nameof(QtyHeaders));
    }

    private void SetIfChanged<T>(ref T field, T value, params string[] propertyNames)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        foreach (var name in propertyNames)
            OnPropertyChanged(name);
    }

    internal void UpdateZoneExpression(int index, string value)
    {
        if (currentRow == null) return;
        parent.SetSectorExpressionDirect(currentRow, index, value);
    }

    private string[] GetHeaders(string itemId)
    {
        if (!string.IsNullOrWhiteSpace(itemId) && session.QtyHeadersByItem.TryGetValue(itemId, out var stored))
            return stored ?? Array.Empty<string>();
        return Array.Empty<string>();
    }

    private string LoadComment(CubicacionRow row)
    {
        var comment = session.CubicacionCellComments
            .FirstOrDefault(c => string.Equals(c.CubicacionRowId, row.Id, StringComparison.OrdinalIgnoreCase)
                && string.Equals(c.ColumnKey, "row", StringComparison.OrdinalIgnoreCase));
        return comment?.Comment ?? "";
    }

    private void SaveComment(CubicacionRow row, string text)
    {
        var existing = session.CubicacionCellComments
            .FirstOrDefault(c => string.Equals(c.CubicacionRowId, row.Id, StringComparison.OrdinalIgnoreCase)
                && string.Equals(c.ColumnKey, "row", StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(text))
        {
            if (existing != null) session.CubicacionCellComments.Remove(existing);
            return;
        }

        var now = AppClock.Now;
        if (existing != null)
        {
            existing.Comment = text;
            existing.UpdatedAt = now;
        }
        else
        {
            session.CubicacionCellComments.Add(new CubicacionCellCommentRow
            {
                Id = Guid.NewGuid().ToString("N"),
                ItemId = row.ItemId,
                VisualRow = GetVisualIndex(row),
                CubicacionRowId = row.Id,
                ColumnKey = "row",
                Comment = text,
                Author = session.ProjectInfo.UsuarioNombre ?? "",
                CreatedAt = now,
                UpdatedAt = now
            });
        }
    }

    private int GetVisualIndex(CubicacionRow row)
    {
        var rows = session.Cubicacion
            .Where(r => string.Equals(r.ItemId, row.ItemId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return rows.IndexOf(row);
    }

    private MaterialRow? FindMaterial(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return null;
        return session.Materiales.FirstOrDefault(m =>
            string.Equals(m.Codigo, codigo, StringComparison.OrdinalIgnoreCase));
    }

    private void BuildAlertas(CubicacionRowVm row)
    {
        var list = new List<string>();

        if (string.IsNullOrWhiteSpace(row.Codigo))
            list.Add("Sin código de material asignado.");

        if (row.Cantidad == 0m && !row.HasFormula)
            list.Add("Cantidad es cero.");

        if (row.MatUf == 0m && row.MoUf == 0m)
            list.Add("Precio unitario es cero.");

        if (linkedMaterial == null && !string.IsNullOrWhiteSpace(row.Codigo))
            list.Add("Código no encontrado en el catálogo de materiales.");

        if (linkedMaterial != null && linkedMaterial.FechaPrecio < DateTime.Today.AddDays(-180))
            list.Add($"Precio con más de 180 días de antigüedad ({linkedMaterial.FechaPrecio:dd/MM/yyyy}).");

        alertas = list;
    }
}

public sealed class ZoneDistributionItem : ViewModelBase
{
    private readonly CubicacionRightPanelVm owner;
    private string zoneName = "";
    private string expression = "";

    public ZoneDistributionItem(CubicacionRightPanelVm owner, int index, string zoneName, string expression)
    {
        this.owner = owner;
        Index = index;
        this.zoneName = zoneName;
        this.expression = expression;
    }

    public int Index { get; }

    public string ZoneName
    {
        get => zoneName;
        private set => SetProperty(ref zoneName, value);
    }

    public string Expression
    {
        get => expression;
        set
        {
            if (SetProperty(ref expression, value))
            {
                owner.UpdateZoneExpression(Index - 1, value);
            }
        }
    }

    public void Update(string newZoneName, string newExpression)
    {
        if (zoneName != newZoneName)
        {
            zoneName = newZoneName;
            OnPropertyChanged(nameof(ZoneName));
        }
        if (expression != newExpression)
        {
            expression = newExpression;
            OnPropertyChanged(nameof(Expression));
        }
    }
}
