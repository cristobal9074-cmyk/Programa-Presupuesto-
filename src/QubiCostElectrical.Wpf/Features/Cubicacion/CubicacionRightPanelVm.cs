using System;
using System.Collections.Generic;
using System.Linq;
using PresupuestoElectrico;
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

    public CubicacionRightPanelVm(BudgetProjectSession session)
    {
        this.session = session;
        Mediciones = new CubicacionMedicionesVm(session);
    }

    public CubicacionMedicionesVm Mediciones { get; }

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
                SaveComment(currentRow.Source, value);
        }
    }

    public string Zona
    {
        get => zona;
        set
        {
            if (SetProperty(ref zona, value) && currentRow != null)
                currentRow.Area = value;
        }
    }

    public string RedondeoModo
    {
        get => redondeoModo;
        set
        {
            if (SetProperty(ref redondeoModo, value) && currentRow != null)
                currentRow.Source.RedondeoModo = value;
        }
    }

    public decimal RedondeoMultiplo
    {
        get => redondeoMultiplo;
        set
        {
            if (SetProperty(ref redondeoMultiplo, value) && currentRow != null)
                currentRow.Source.RedondeoMultiplo = value;
        }
    }

    public decimal MermaPctOverride
    {
        get => mermaPctOverride;
        set
        {
            if (SetProperty(ref mermaPctOverride, value) && currentRow != null)
                currentRow.Source.MermaPctOverride = value;
        }
    }

    public decimal HerramientasPctOverride
    {
        get => herramientasPctOverride;
        set
        {
            if (SetProperty(ref herramientasPctOverride, value) && currentRow != null)
                currentRow.Source.HerramientasPctOverride = value;
        }
    }

    public string MermaPctOverrideDisplay => mermaPctOverride < 0 ? "(hereda proyecto)" : $"{mermaPctOverride:N2}%";
    public string HerramientasPctOverrideDisplay => herramientasPctOverride < 0 ? "(hereda proyecto)" : $"{herramientasPctOverride:N2}%";

    // Datos del material vinculado (proveedor, vigencia, fuente)
    public string ProveedorNombre => linkedMaterial?.Proveedor ?? "—";
    public string FechaPrecio => linkedMaterial != null ? linkedMaterial.FechaPrecio.ToString("dd/MM/yyyy") : "—";
    public string FuentePrecio => "—";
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

    public void LoadRow(CubicacionRowVm? row)
    {
        currentRow = row;
        if (row == null)
        {
            ClearAll();
            return;
        }

        zona = row.Area;
        redondeoModo = row.Source.RedondeoModo ?? "Ninguno";
        redondeoMultiplo = row.Source.RedondeoMultiplo;
        mermaPctOverride = row.Source.MermaPctOverride;
        herramientasPctOverride = row.Source.HerramientasPctOverride;

        QtyExpressions = row.Source.QtyExpressions ?? Array.Empty<string>();
        QtyHeaders = GetHeaders(row.ItemId);

        comentario = LoadComment(row.Source);
        linkedMaterial = FindMaterial(row.Codigo);

        BuildAlertas(row);
        Mediciones.LoadForRow(row);

        NotifyAllChanged();
    }

    private void ClearAll()
    {
        zona = "General";
        redondeoModo = "Ninguno";
        redondeoMultiplo = 0m;
        mermaPctOverride = -1m;
        herramientasPctOverride = -1m;
        comentario = "";
        linkedMaterial = null;
        QtyExpressions = Array.Empty<string>();
        QtyHeaders = Array.Empty<string>();
        alertas = new List<string>();
        Mediciones.LoadForRow(null);
        NotifyAllChanged();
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
            .FirstOrDefault(c => string.Equals(c.ItemId, row.ItemId, StringComparison.OrdinalIgnoreCase)
                && c.VisualRow == GetVisualIndex(row)
                && string.Equals(c.ColumnKey, "row", StringComparison.OrdinalIgnoreCase));
        return comment?.Comment ?? "";
    }

    private void SaveComment(CubicacionRow row, string text)
    {
        int visualRow = GetVisualIndex(row);
        var existing = session.CubicacionCellComments
            .FirstOrDefault(c => string.Equals(c.ItemId, row.ItemId, StringComparison.OrdinalIgnoreCase)
                && c.VisualRow == visualRow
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
                VisualRow = visualRow,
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

    private void NotifyAllChanged()
    {
        OnPropertyChanged(nameof(Zona));
        OnPropertyChanged(nameof(RedondeoModo));
        OnPropertyChanged(nameof(RedondeoMultiplo));
        OnPropertyChanged(nameof(MermaPctOverride));
        OnPropertyChanged(nameof(HerramientasPctOverride));
        OnPropertyChanged(nameof(MermaPctOverrideDisplay));
        OnPropertyChanged(nameof(HerramientasPctOverrideDisplay));
        OnPropertyChanged(nameof(Comentario));
        OnPropertyChanged(nameof(ProveedorNombre));
        OnPropertyChanged(nameof(FechaPrecio));
        OnPropertyChanged(nameof(FuentePrecio));
        OnPropertyChanged(nameof(PrecioVencido));
        OnPropertyChanged(nameof(Alertas));
        OnPropertyChanged(nameof(HasAlertas));
        OnPropertyChanged(nameof(QtyExpressions));
        OnPropertyChanged(nameof(QtyHeaders));
    }
}
