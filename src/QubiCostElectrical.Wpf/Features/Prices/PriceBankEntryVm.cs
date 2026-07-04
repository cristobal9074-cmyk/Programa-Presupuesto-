using System;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Prices;

public sealed class PriceBankEntryVm : ViewModelBase
{
    private readonly PriceBankEntry source;
    private string originalCodigo;
    private bool hasChanges;

    public PriceBankEntryVm(PriceBankEntry source)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        originalCodigo = NormalizeCode(source.Codigo);
        hasChanges = false;
    }

    public PriceBankEntry Source => source;

    public bool HasChanges
    {
        get => hasChanges;
        private set => SetProperty(ref hasChanges, value);
    }

    public string OriginalCodigo
    {
        get => originalCodigo;
        private set => originalCodigo = NormalizeCode(value);
    }

    public string Codigo
    {
        get => source.Codigo;
        set
        {
            string normalized = NormalizeCode(value);
            if (string.Equals(source.Codigo, normalized, StringComparison.OrdinalIgnoreCase))
                return;
            source.Codigo = normalized;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Descripcion
    {
        get => source.Descripcion;
        set
        {
            if (source.Descripcion == value) return;
            source.Descripcion = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Unidad
    {
        get => source.Unidad;
        set
        {
            if (source.Unidad == value) return;
            source.Unidad = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Categoria
    {
        get => source.Categoria;
        set
        {
            if (source.Categoria == value) return;
            source.Categoria = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public decimal MatUf
    {
        get => source.MatUf;
        set
        {
            if (source.MatUf == value) return;
            source.MatUf = value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public decimal MoUf
    {
        get => source.MoUf;
        set
        {
            if (source.MoUf == value) return;
            source.MoUf = value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string MonedaPrecio
    {
        get => source.MonedaPrecio;
        set
        {
            if (source.MonedaPrecio == value) return;
            source.MonedaPrecio = string.IsNullOrWhiteSpace(value) ? Moneda.UF : value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Proveedor
    {
        get => source.Proveedor;
        set
        {
            if (source.Proveedor == value) return;
            source.Proveedor = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Marca
    {
        get => source.Marca;
        set
        {
            if (source.Marca == value) return;
            source.Marca = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public DateTime FechaPrecio
    {
        get => source.FechaPrecio;
        set
        {
            if (source.FechaPrecio == value) return;
            source.FechaPrecio = value == default ? DateTime.Today : value;
            MarkChanged();
            OnPropertyChanged();
            OnPropertyChanged(nameof(VigenciaLabel));
            OnPropertyChanged(nameof(VigenciaKind));
        }
    }

    // Vigencia de la cotización: > 60 días se considera vencida (umbral del flujo de revisión).
    private const int VigenciaDias = 60;
    private const int VigenciaAvisoDias = 15;

    private int EdadDias => source.FechaPrecio == default ? 0 : Math.Max(0, (int)(DateTime.Today - source.FechaPrecio.Date).TotalDays);

    public string VigenciaKind =>
        EdadDias > VigenciaDias ? "Vencido"
        : EdadDias > VigenciaDias - VigenciaAvisoDias ? "PorVencer"
        : "Vigente";

    public string VigenciaLabel => VigenciaKind switch
    {
        "Vencido" => "Vencido",
        "PorVencer" => $"Vence {VigenciaDias - EdadDias} d",
        _ => "Vigente",
    };

    public string OrigenPrecio
    {
        get => source.OrigenPrecio;
        set
        {
            if (source.OrigenPrecio == value) return;
            source.OrigenPrecio = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string ProyectoOrigen
    {
        get => source.ProyectoOrigen;
        set
        {
            if (source.ProyectoOrigen == value) return;
            source.ProyectoOrigen = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public DateTime ActualizadoEn => source.ActualizadoEn;

    public string EstadoLabel => HasChanges ? "Pendiente" : "Guardado";

    public void AcceptChanges()
    {
        OriginalCodigo = source.Codigo;
        HasChanges = false;
        OnPropertyChanged(nameof(EstadoLabel));
    }

    public void MarkSavedAs(string? newCodigo = null)
    {
        if (!string.IsNullOrWhiteSpace(newCodigo))
            source.Codigo = NormalizeCode(newCodigo);
        AcceptChanges();
    }

    private void MarkChanged()
    {
        HasChanges = true;
        OnPropertyChanged(nameof(EstadoLabel));
    }

    private static string NormalizeCode(string? value) => (value ?? "").Trim().ToUpperInvariant();
}

public sealed class PriceBankUpdateVm
{
    public PriceBankUpdateVm(PriceBankPriceUpdate source)
    {
        Source = source;
    }

    public PriceBankPriceUpdate Source { get; }
    public string Codigo => Source.Codigo;
    public string Descripcion => Source.Descripcion;
    public decimal MatUfAnterior => Source.MatUfAnterior;
    public decimal MatUfNuevo => Source.MatUfNuevo;
    public decimal MatUfDelta => Source.MatUfNuevo - Source.MatUfAnterior;
    public decimal MoUfAnterior => Source.MoUfAnterior;
    public decimal MoUfNuevo => Source.MoUfNuevo;
    public decimal MoUfDelta => Source.MoUfNuevo - Source.MoUfAnterior;
    public string ProveedorAnterior => Source.ProveedorAnterior;
    public string ProveedorNuevo => Source.ProveedorNuevo;
    public string MonedaAnterior => Source.MonedaAnterior;
    public string MonedaNueva => Source.MonedaNueva;
    public string FechaAnterior => Source.FechaPrecioAnterior == default ? "—" : Source.FechaPrecioAnterior.ToString("dd/MM/yyyy");
    public string FechaNuevo => Source.FechaPrecioNuevo == default ? "—" : Source.FechaPrecioNuevo.ToString("dd/MM/yyyy");
}
