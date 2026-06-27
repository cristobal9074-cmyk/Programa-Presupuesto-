using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public sealed partial class ItemizadoImportRowVm : ObservableObject
{
    private readonly ItemizadoRow _source;

    public ItemizadoImportRowVm(ItemizadoRow source)
    {
        _source = source;
        item = source.Item ?? "";
        descripcion = source.Descripcion ?? "";
        unidad = source.Unidad ?? "";
        cantidad = source.Cantidad;
        EsTitulo = source.EsTitulo;
        Revalidate();
    }

    public ItemizadoRow Source => _source;
    public bool EsTitulo { get; }

    [ObservableProperty]
    private string item = "";

    [ObservableProperty]
    private string descripcion = "";

    [ObservableProperty]
    private string unidad = "";

    [ObservableProperty]
    private decimal cantidad;

    partial void OnItemChanged(string value) { if (item != value) Revalidate(); }
    partial void OnDescripcionChanged(string value) { if (descripcion != value) Revalidate(); }
    partial void OnUnidadChanged(string value) { if (unidad != value) Revalidate(); }
    partial void OnCantidadChanged(decimal value) { if (cantidad != value) Revalidate(); }

    public bool IsRejected { get; private set; }
    public string RejectionReason { get; private set; } = "";
    public string StatusIcon => EsTitulo ? "" : IsRejected ? "✗" : RejectionReason != "" ? "⚠" : "✓";
    public string StatusColor => EsTitulo ? "Gray" : IsRejected ? "#C24141" : RejectionReason != "" ? "#B45309" : "#15803D";

    public void Revalidate()
    {
        if (EsTitulo)
        {
            IsRejected = false;
            RejectionReason = "";
            OnPropertyChanged(nameof(IsRejected));
            OnPropertyChanged(nameof(RejectionReason));
            OnPropertyChanged(nameof(StatusIcon));
            OnPropertyChanged(nameof(StatusColor));
            return;
        }

        if (string.IsNullOrWhiteSpace(descripcion))
        {
            IsRejected = true;
            RejectionReason = "Descripción requerida";
        }
        else if (string.IsNullOrWhiteSpace(item))
        {
            IsRejected = false;
            RejectionReason = "Sin código — se importará igual";
        }
        else if (cantidad <= 0)
        {
            IsRejected = false;
            RejectionReason = "Cantidad debe ser > 0";
        }
        else
        {
            IsRejected = false;
            RejectionReason = "";
        }

        OnPropertyChanged(nameof(StatusIcon));
        OnPropertyChanged(nameof(StatusColor));
        OnPropertyChanged(nameof(IsRejected));
        OnPropertyChanged(nameof(RejectionReason));
    }

    public void FixEmptyCode() { if (string.IsNullOrWhiteSpace(item)) item = "(sin código)"; Revalidate(); }
    public void FixQuantity() { if (cantidad <= 0) cantidad = 1; Revalidate(); }

    public ItemizadoRow ToRow() => new()
    {
        Id = _source.Id,
        Item = item,
        Descripcion = descripcion,
        Unidad = unidad,
        Cantidad = cantidad,
        EsTitulo = EsTitulo,
        ParentId = _source.ParentId,
        NivelJerarquico = _source.NivelJerarquico,
        WBSCode = _source.WBSCode,
        ExcluidoCubicacion = _source.ExcluidoCubicacion,
        Observaciones = _source.Observaciones,
    };
}
