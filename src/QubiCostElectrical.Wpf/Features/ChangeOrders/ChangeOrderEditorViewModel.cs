using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace QubiCostElectrical.Wpf.Features.ChangeOrders;

public sealed partial class ChangeOrderEditorViewModel : ObservableObject
{
    [ObservableProperty]
    private string _numero = "";

    [ObservableProperty]
    private string _titulo = "";

    [ObservableProperty]
    private string _creadoPor = "";

    [ObservableProperty]
    private string _deltaVentaText = "";

    [ObservableProperty]
    private string _deltaCostoText = "";

    [ObservableProperty]
    private string _costoBaseText = "";

    [ObservableProperty]
    private string _nota = "";

    [ObservableProperty]
    private string? _validationError;

    partial void OnNumeroChanged(string value) => ClearError();
    partial void OnTituloChanged(string value) => ClearError();
    partial void OnCreadoPorChanged(string value) => ClearError();
    partial void OnDeltaVentaTextChanged(string value) => ClearError();
    partial void OnDeltaCostoTextChanged(string value) => ClearError();
    partial void OnCostoBaseTextChanged(string value) => ClearError();
    partial void OnNotaChanged(string value) => ClearError();

    public void LoadFrom(ChangeOrderRow oc)
    {
        Numero         = oc.Numero;
        Titulo         = oc.Titulo;
        CreadoPor      = oc.CreadoPor;
        DeltaVentaText = oc.DeltaVentaUf.ToString("N3", CultureInfo.InvariantCulture);
        DeltaCostoText = oc.DeltaCostoUf.ToString("N3", CultureInfo.InvariantCulture);
        CostoBaseText  = oc.CostoBaseUf.ToString("N3", CultureInfo.InvariantCulture);
        Nota           = oc.Nota;
        ValidationError = null;
    }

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
}
