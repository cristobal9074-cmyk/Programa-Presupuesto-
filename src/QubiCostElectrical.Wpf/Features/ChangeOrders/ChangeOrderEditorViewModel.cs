using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Features.ChangeOrders;

/// <summary>
/// ViewModel del diálogo editor de una orden de cambio.
/// Contiene toda la validación y normalización de datos.
/// El code-behind del diálogo solo asigna DataContext y gestiona DialogResult.
/// </summary>
public sealed class ChangeOrderEditorViewModel : INotifyPropertyChanged
{
    private string _numero = "";
    private string _titulo = "";
    private string _creadoPor = "";
    private string _deltaVentaText = "";
    private string _deltaCostoText = "";
    private string _costoBaseText = "";
    private string _nota = "";
    private string? _validationError;

    public string Numero
    {
        get => _numero;
        set { if (Set(ref _numero, value)) ClearError(); }
    }

    public string Titulo
    {
        get => _titulo;
        set { if (Set(ref _titulo, value)) ClearError(); }
    }

    public string CreadoPor
    {
        get => _creadoPor;
        set { if (Set(ref _creadoPor, value)) ClearError(); }
    }

    public string DeltaVentaText
    {
        get => _deltaVentaText;
        set { if (Set(ref _deltaVentaText, value)) ClearError(); }
    }

    public string DeltaCostoText
    {
        get => _deltaCostoText;
        set { if (Set(ref _deltaCostoText, value)) ClearError(); }
    }

    public string CostoBaseText
    {
        get => _costoBaseText;
        set { if (Set(ref _costoBaseText, value)) ClearError(); }
    }

    public string Nota
    {
        get => _nota;
        set { if (Set(ref _nota, value)) ClearError(); }
    }

    public string? ValidationError
    {
        get => _validationError;
        private set => Set(ref _validationError, value);
    }

    /// <summary>Carga los valores de la orden en las propiedades editables.</summary>
    public void LoadFrom(ChangeOrderRow oc)
    {
        Numero        = oc.Numero;
        Titulo        = oc.Titulo;
        CreadoPor     = oc.CreadoPor;
        DeltaVentaText = oc.DeltaVentaUf.ToString("N3", CultureInfo.InvariantCulture);
        DeltaCostoText = oc.DeltaCostoUf.ToString("N3", CultureInfo.InvariantCulture);
        CostoBaseText  = oc.CostoBaseUf.ToString("N3", CultureInfo.InvariantCulture);
        Nota           = oc.Nota;
        ValidationError = null;
    }

    /// <summary>
    /// Valida los campos del ViewModel.
    /// Si válido: escribe los valores en <paramref name="target"/> y devuelve true.
    /// Si inválido: establece <see cref="ValidationError"/> y devuelve false.
    /// No modifica <paramref name="target"/> si la validación falla.
    /// </summary>
    public bool TrySave(ChangeOrderRow target)
    {
        var numero = _numero.Trim();
        var titulo = _titulo.Trim();

        if (string.IsNullOrWhiteSpace(numero))
        {
            ValidationError = "El número de orden es obligatorio.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(titulo))
        {
            ValidationError = "El título es obligatorio.";
            return false;
        }
        if (!ParseDecimal(_deltaVentaText, out var deltaVenta))
        {
            ValidationError = "Delta venta: ingrese un número válido (ej: 12.500).";
            return false;
        }
        if (!ParseDecimal(_deltaCostoText, out var deltaCosto))
        {
            ValidationError = "Delta costo: ingrese un número válido.";
            return false;
        }
        if (!ParseDecimal(_costoBaseText, out var costoBase) || costoBase < 0)
        {
            ValidationError = "Costo base: ingrese un número válido no negativo.";
            return false;
        }

        target.Numero       = numero;
        target.Titulo       = titulo;
        target.CreadoPor    = _creadoPor.Trim();
        target.DeltaVentaUf = deltaVenta;
        target.DeltaCostoUf = deltaCosto;
        target.CostoBaseUf  = costoBase;
        target.Nota         = _nota.Trim();

        ValidationError = null;
        return true;
    }

    internal static bool ParseDecimal(string? text, out decimal value)
    {
        text = (text ?? "").Trim().Replace(',', '.');
        return decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }

    private void ClearError() => ValidationError = null;

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
