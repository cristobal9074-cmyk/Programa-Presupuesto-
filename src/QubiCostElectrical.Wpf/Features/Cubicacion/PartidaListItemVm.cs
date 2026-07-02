using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed class PartidaListItemVm : ViewModelBase
{
    private bool isActiva;
    private int recursoCount;

    public PartidaListItemVm(ItemizadoRow row, int recursoCount = 0)
    {
        Id = row.Id;
        Codigo = row.Item ?? "";
        Descripcion = row.Descripcion ?? "";
        Unidad = row.Unidad ?? "";
        EsPartida = !row.EsTitulo;
        ExcluidoCubicacion = row.ExcluidoCubicacion;
        RecursoCount = recursoCount;
        Cantidad = row.Cantidad;
    }

    public string Id { get; }
    public string Codigo { get; }
    public string Descripcion { get; }
    public string Unidad { get; }
    public bool EsPartida { get; }
    public bool ExcluidoCubicacion { get; }
    public decimal Cantidad { get; }

    public int RecursoCount
    {
        get => recursoCount;
        set
        {
            if (SetProperty(ref recursoCount, value))
                OnPropertyChanged(nameof(TieneCubicacion));
        }
    }

    public bool TieneCubicacion => recursoCount > 0;

    public bool IsActiva
    {
        get => isActiva;
        set => SetProperty(ref isActiva, value);
    }

    public string DisplayLabel => EsPartida
        ? (string.IsNullOrWhiteSpace(Codigo) ? Descripcion : $"{Codigo}  {Descripcion}")
        : $"  {Descripcion}";
}
