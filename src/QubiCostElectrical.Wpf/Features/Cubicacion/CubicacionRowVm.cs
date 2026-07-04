using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed class CubicacionRowVm : ViewModelBase, IGridCellValidationSource
{
    private string tipo;
    private string codigo;
    private string descripcion;
    private string unidad;
    private decimal cantidad;
    private decimal matUf;
    private decimal moUf;
    private string area;
    private bool hasError;
    private string errorMessage = "";
    private bool isSelected;
    private bool isLoadingSectorWindow;
    private bool isSessionBacked = true;
    private int rowNumber;

    public CubicacionRowVm(CubicacionRow source, bool isSessionBacked = true)
    {
        Source = source;
        this.isSessionBacked = isSessionBacked;
        tipo = source.Tipo ?? "MAT";
        codigo = source.Codigo ?? "";
        descripcion = source.Descripcion ?? "";
        unidad = source.Unidad ?? "";
        cantidad = source.Cantidad;
        matUf = source.MatUf;
        moUf = source.MoUf;
        area = string.IsNullOrWhiteSpace(source.Area) ? "General" : source.Area;
        SectorValues = new ObservableCollection<string>(Enumerable.Repeat(string.Empty, CubicacionViewModel.SectorWindowSize));
        SectorValues.CollectionChanged += OnSectorValuesChanged;
    }

    internal CubicacionRow Source { get; }
    internal Action<CubicacionRowVm, int, string>? SectorExpressionChanged { get; set; }

    public ObservableCollection<string> SectorValues { get; }

    public string Id => Source.Id;
    public string ItemId => Source.ItemId;

    public bool IsSessionBacked
    {
        get => isSessionBacked;
        internal set => SetProperty(ref isSessionBacked, value);
    }

    /// <summary>
    /// Número correlativo de la fila (1-based). Lo asigna el ViewModel cada vez que
    /// se agregan, insertan, eliminan o mueven filas. Solo se muestra en filas con contenido
    /// real (IsSessionBacked); las filas placeholder muestran cadena vacía.
    /// </summary>
    public int RowNumber
    {
        get => rowNumber;
        internal set
        {
            if (SetProperty(ref rowNumber, value))
                OnPropertyChanged(nameof(RowNumberDisplay));
        }
    }

    /// <summary>Número correlativo para mostrar en la columna #. Siempre visible en todas las filas.</summary>
    public string RowNumberDisplay => rowNumber > 0 ? rowNumber.ToString() : "";

    public bool IsSelected
    {
        get => isSelected;
        set => SetProperty(ref isSelected, value);
    }

    public string Tipo
    {
        get => tipo;
        set
        {
            if (SetProperty(ref tipo, value))
                Source.Tipo = value;
        }
    }

    public string Codigo
    {
        get => codigo;
        set
        {
            var normalized = CodeHelper.Normalize(value);
            if (SetProperty(ref codigo, normalized))
            {
                Source.Codigo = normalized;
                OnPropertyChanged(nameof(HasContent));
            }
        }
    }

    public string Descripcion
    {
        get => descripcion;
        set
        {
            if (SetProperty(ref descripcion, value))
                Source.Descripcion = value;
        }
    }

    public string Unidad
    {
        get => unidad;
        set
        {
            if (SetProperty(ref unidad, value))
                Source.Unidad = value;
        }
    }

    public decimal Cantidad
    {
        get => cantidad;
        set
        {
            if (SetProperty(ref cantidad, value))
            {
                Source.Cantidad = value;
                OnPropertyChanged(nameof(UfTotal));
                OnPropertyChanged(nameof(CantidadDisplay));
            }
        }
    }

    public decimal MatUf
    {
        get => matUf;
        set
        {
            if (SetProperty(ref matUf, value))
            {
                Source.MatUf = value;
                OnPropertyChanged(nameof(UfUnit));
                OnPropertyChanged(nameof(UfTotal));
            }
        }
    }

    public decimal MoUf
    {
        get => moUf;
        set
        {
            if (SetProperty(ref moUf, value))
            {
                Source.MoUf = value;
                OnPropertyChanged(nameof(UfUnit));
                OnPropertyChanged(nameof(UfTotal));
            }
        }
    }

    public string Area
    {
        get => area;
        set
        {
            string v = string.IsNullOrWhiteSpace(value) ? "General" : value.Trim();
            if (SetProperty(ref area, v))
                Source.Area = v;
        }
    }

    public decimal UfUnit => matUf + moUf;
    public decimal UfTotal => cantidad * UfUnit;

    public bool HasFormula =>
        (Source.QtyExpressions != null && Source.QtyExpressions.Any(x => !string.IsNullOrWhiteSpace(x)))
        || !string.IsNullOrWhiteSpace(Source.TotalExpression);

    public bool HasContent => !string.IsNullOrWhiteSpace(codigo) || cantidad != 0m;

    public bool HasError
    {
        get => hasError;
        set
        {
            if (SetProperty(ref hasError, value))
                OnPropertyChanged(nameof(ShowPrecioVencidoBadge));
        }
    }

    public string ErrorMessage
    {
        get => errorMessage;
        set => SetProperty(ref errorMessage, value);
    }

    private bool precioVencido;

    public bool PrecioVencido
    {
        get => precioVencido;
        set
        {
            if (SetProperty(ref precioVencido, value))
                OnPropertyChanged(nameof(ShowPrecioVencidoBadge));
        }
    }

    public bool ShowPrecioVencidoBadge => precioVencido && !hasError;

    public string? CodigoCellError { get; private set; }
    public string? DescripcionCellError { get; private set; }
    public string? CantidadCellError { get; private set; }
    public string? UnidadCellError { get; private set; }
    public string? AreaCellError { get; private set; }

    public string? GetCellError(string columnKey) => columnKey switch
    {
        "CÓDIGO" or "Codigo" => CodigoCellError,
        "DESCRIPCIÓN" or "Descripcion" => DescripcionCellError,
        "CANTIDAD" or "Cantidad" => CantidadCellError,
        "UNIDAD" or "Unidad" => UnidadCellError,
        "ÁREA" or "Area" => AreaCellError,
        _ => null
    };

    public void ApplyCellValidation(string? codigoError, string? descripcionError, string? cantidadError, string? unidadError, string? areaError)
    {
        CodigoCellError = codigoError;
        DescripcionCellError = descripcionError;
        CantidadCellError = cantidadError;
        UnidadCellError = unidadError;
        AreaCellError = areaError;
        OnPropertyChanged(nameof(CodigoCellError));
        OnPropertyChanged(nameof(DescripcionCellError));
        OnPropertyChanged(nameof(CantidadCellError));
        OnPropertyChanged(nameof(UnidadCellError));
        OnPropertyChanged(nameof(AreaCellError));
    }

    public string CantidadDisplay => FormatDecimal(cantidad);

    public string UfUnitDisplay => FormatUf(UfUnit);
    public string UfTotalDisplay => FormatUf(UfTotal);
    public string MatUfDisplay => FormatUf(matUf);
    public string MoUfDisplay => FormatUf(moUf);

    public void RefreshDisplayProperties()
    {
        OnPropertyChanged(nameof(HasFormula));
        OnPropertyChanged(nameof(CantidadDisplay));
        OnPropertyChanged(nameof(UfUnit));
        OnPropertyChanged(nameof(UfTotal));
        OnPropertyChanged(nameof(UfUnitDisplay));
        OnPropertyChanged(nameof(UfTotalDisplay));
    }

    internal void LoadSectorWindow(int start)
    {
        isLoadingSectorWindow = true;
        try
        {
            var expressions = Source.QtyExpressions;
            for (int slot = 0; slot < CubicacionViewModel.SectorWindowSize; slot++)
            {
                int offset = start + slot;
                SectorValues[slot] = expressions != null && offset < expressions.Length
                    ? expressions[offset] ?? string.Empty
                    : string.Empty;
            }
        }
        finally
        {
            isLoadingSectorWindow = false;
        }
    }

    private void OnSectorValuesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (isLoadingSectorWindow || e.Action != NotifyCollectionChangedAction.Replace || e.NewStartingIndex < 0)
            return;

        SectorExpressionChanged?.Invoke(
            this,
            e.NewStartingIndex,
            e.NewItems?[0]?.ToString() ?? string.Empty);
    }

    private static string FormatDecimal(decimal v)
    {
        if (v == Math.Floor(v) && Math.Abs(v) < 1_000_000m)
            return v.ToString("N0", CultureInfo.CurrentCulture);
        return v.ToString("N4", CultureInfo.CurrentCulture).TrimEnd('0').TrimEnd(',').TrimEnd('.');
    }

    private static string FormatUf(decimal v) => v.ToString("N4", CultureInfo.CurrentCulture);
}
