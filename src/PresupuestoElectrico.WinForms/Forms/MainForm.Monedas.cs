using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const string CurrencyUf = "UF";
    private const string CurrencyClp = "CLP";
    private const string CurrencyUsd = "USD";

    private string NormalizeProjectCurrency(string? currency)
    {
        return services.CurrencyConversion.NormalizeCurrency(currency);
    }

    private string ProjectCurrencyLabel()
    {
        projectCurrency = NormalizeProjectCurrency(projectCurrency);
        return projectCurrency;
    }

    private string ProjectCurrencyNumberFormat()
    {
        return services.CurrencyConversion.GetNumberFormat(ProjectCurrencyLabel());
    }

    private string CurrencyInfoShort()
    {
        string uf = valorUfClp > 0 ? $"UF {valorUfClp:N0} CLP" : "UF no configurada";
        string usd = tipoCambioUsdClp > 0 ? $"USD {tipoCambioUsdClp:N2} CLP" : "USD no configurado";
        string fecha = fechaTipoCambio == DateTime.MinValue ? "sin fecha" : fechaTipoCambio.ToString("dd-MM-yyyy HH:mm");
        return $"{ProjectCurrencyLabel()} · {uf} · {usd} · {fecha}";
    }

    private decimal ConvertUfToClp(decimal uf)
    {
        return services.CurrencyConversion.ConvertUfToClp(uf, valorUfClp);
    }

    private decimal ConvertClpToUf(decimal clp)
    {
        return services.CurrencyConversion.ConvertClpToUf(clp, valorUfClp);
    }

    private decimal ConvertUfToUsd(decimal uf)
    {
        return services.CurrencyConversion.ConvertUfToUsd(uf, valorUfClp, tipoCambioUsdClp);
    }

    private decimal ConvertUsdToUf(decimal usd)
    {
        return services.CurrencyConversion.ConvertUsdToUf(usd, valorUfClp, tipoCambioUsdClp);
    }

    private decimal ConvertUfToProjectCurrency(decimal uf)
    {
        return services.CurrencyConversion.ConvertUfToCurrency(uf, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }

    private decimal ConvertProjectCurrencyToUf(decimal value)
    {
        return services.CurrencyConversion.ConvertCurrencyToUf(value, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        return services.CurrencyConversion.FormatMoneyFromUf(uf, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }

    private string FormatMoneyFromUfCompact(decimal uf)
    {
        return services.CurrencyConversion.FormatMoneyFromUfCompact(uf, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }


    private bool ColumnLooksUsd(List<string> headers, int column)
    {
        if (headers == null || column < 0 || column >= headers.Count) return false;
        string h = HeaderKey(headers[column]);
        if (string.IsNullOrWhiteSpace(h)) return false;
        return h.Contains("USD") || h.Contains("DOLAR") || h.Contains("DÓLAR") || h.Contains("US");
    }

    private bool EnsureUsdValueConfigured()
    {
        if (tipoCambioUsdClp > 0 && valorUfClp > 0) return true;

        if (valorUfClp <= 0 && !EnsureUfValueConfigured()) return false;

        decimal value = PromptDecimal("Dólar observado", "Ingresa el valor de 1 USD en CLP para convertir precios USD a UF:", "");
        if (value <= 0)
        {
            MessageBox.Show("Para convertir USD a UF debes ingresar un dólar observado válido.", "USD → UF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        tipoCambioUsdClp = value;
        fechaTipoCambio = DateTime.Now;
        return true;
    }

    private async Task RefreshIndicatorsOnStartupAsync()
    {
        if (!autoActualizarIndicadores) return;
        if (fechaTipoCambio.Date == DateTime.Now.Date && valorUfClp > 0 && tipoCambioUsdClp > 0) return;
        await FetchDailyIndicatorsAsync(showUser: false);
    }

    private async Task FetchDailyIndicatorsAsync(bool showUser)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            using var response = await client.GetAsync("https://mindicador.cl/api");
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            decimal uf = ReadIndicatorValue(root, "uf");
            decimal usd = ReadIndicatorValue(root, "dolar");

            if (uf <= 0 || usd <= 0)
                throw new InvalidOperationException("No se encontraron los indicadores UF y dólar en la respuesta.");

            valorUfClp = uf;
            tipoCambioUsdClp = usd;
            fechaTipoCambio = DateTime.Now;
            autoActualizarIndicadores = true;
            MarkProjectDirty();

            if (showUser)
            {
                MessageBox.Show(
                    $"Indicadores actualizados correctamente.\n\nUF: {valorUfClp:N2} CLP\nDólar: {tipoCambioUsdClp:N2} CLP",
                    "Monedas",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            status.Text = $"Indicadores actualizados · UF {valorUfClp:N2} CLP · USD {tipoCambioUsdClp:N2} CLP";
        }
        catch (Exception ex)
        {
            if (showUser)
            {
                MessageBox.Show(
                    "No pude actualizar los indicadores automáticamente. Puedes ingresar UF y dólar manualmente.\n\n" + ex.Message,
                    "Monedas",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            ReportHandledException(ex, "Actualizar UF y dólar observado", showUser: false);
        }
    }

    private decimal ReadIndicatorValue(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var indicator)) return 0m;
        if (!indicator.TryGetProperty("valor", out var valueElement)) return 0m;
        if (valueElement.ValueKind == JsonValueKind.Number && valueElement.TryGetDecimal(out var value)) return value;
        if (valueElement.ValueKind == JsonValueKind.String) return ParseDecimal(valueElement.GetString() ?? "0");
        return 0m;
    }
}
