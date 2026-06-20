using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Velopack;
using Velopack.Sources;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private static readonly HttpClient _httpClientMonedas = new() { Timeout = TimeSpan.FromSeconds(12) };

    private const string CurrencyUf = "UF";
    private const string CurrencyClp = "CLP";
    private const string CurrencyUsd = "USD";

    private string NormalizeProjectCurrency(string? currency)
    {
        return shell.Currency.Conversion.NormalizeCurrency(currency);
    }

    private string ProjectCurrencyLabel()
    {
        ProjectInfo.MonedaPresupuesto = NormalizeProjectCurrency(ProjectInfo.MonedaPresupuesto);
        return ProjectInfo.MonedaPresupuesto;
    }

    private string ProjectCurrencyNumberFormat()
    {
        return shell.Currency.Conversion.GetNumberFormat(ProjectCurrencyLabel());
    }

    private string CurrencyInfoShort()
    {
        string uf = ProjectInfo.ValorUfClp > 0 ? $"UF {ProjectInfo.ValorUfClp:N0} CLP" : "UF no configurada";
        string usd = ProjectInfo.TipoCambioUsdClp > 0 ? $"USD {ProjectInfo.TipoCambioUsdClp:N2} CLP" : "USD no configurado";
        string fecha = ProjectInfo.FechaTipoCambio == DateTime.MinValue ? "sin fecha" : ProjectInfo.FechaTipoCambio.ToString("dd-MM-yyyy HH:mm");
        return $"{ProjectCurrencyLabel()} · {uf} · {usd} · {fecha}";
    }

    private decimal ConvertUfToClp(decimal uf)
    {
        return shell.Currency.Conversion.ConvertUfToClp(uf, ProjectInfo.ValorUfClp);
    }

    private decimal ConvertClpToUf(decimal clp)
    {
        return shell.Currency.Conversion.ConvertClpToUf(clp, ProjectInfo.ValorUfClp);
    }

    private decimal ConvertUfToUsd(decimal uf)
    {
        return shell.Currency.Conversion.ConvertUfToUsd(uf, ProjectInfo.ValorUfClp, ProjectInfo.TipoCambioUsdClp);
    }

    private decimal ConvertUsdToUf(decimal usd)
    {
        return shell.Currency.Conversion.ConvertUsdToUf(usd, ProjectInfo.ValorUfClp, ProjectInfo.TipoCambioUsdClp);
    }

    private decimal ConvertUfToProjectCurrency(decimal uf)
    {
        return shell.Currency.Conversion.ConvertUfToCurrency(uf, ProjectCurrencyLabel(), ProjectInfo.ValorUfClp, ProjectInfo.TipoCambioUsdClp);
    }

    private decimal ConvertProjectCurrencyToUf(decimal value)
    {
        return shell.Currency.Conversion.ConvertCurrencyToUf(value, ProjectCurrencyLabel(), ProjectInfo.ValorUfClp, ProjectInfo.TipoCambioUsdClp);
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        return shell.Currency.Conversion.FormatMoneyFromUf(uf, ProjectCurrencyLabel(), ProjectInfo.ValorUfClp, ProjectInfo.TipoCambioUsdClp);
    }

    private string FormatMoneyFromUfCompact(decimal uf)
    {
        return shell.Currency.Conversion.FormatMoneyFromUfCompact(uf, ProjectCurrencyLabel(), ProjectInfo.ValorUfClp, ProjectInfo.TipoCambioUsdClp);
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
        if (ProjectInfo.TipoCambioUsdClp > 0 && ProjectInfo.ValorUfClp > 0) return true;

        if (ProjectInfo.ValorUfClp <= 0 && !EnsureUfValueConfigured()) return false;

        decimal value = PromptDecimal("Dólar observado", "Ingresa el valor de 1 USD en CLP para convertir precios USD a UF:", "");
        if (value <= 0)
        {
            ShowToast("USD → UF", "Para convertir USD a UF debes ingresar un dólar observado válido.", ToastKind.Warning);
            return false;
        }

        ProjectInfo.TipoCambioUsdClp = value;
        ProjectInfo.FechaTipoCambio = AppClock.Now;
        return true;
    }

    private async Task RefreshIndicatorsOnStartupAsync()
    {
        PreFillIndicatorsFromCache();

        if (!ProjectInfo.AutoActualizarIndicadores) return;
        if (ProjectInfo.FechaTipoCambio.Date == AppClock.Now.Date && ProjectInfo.ValorUfClp > 0 && ProjectInfo.TipoCambioUsdClp > 0) return;

        await FetchDailyIndicatorsAsync(showUser: false);

        if (ProjectInfo.ValorUfClp > 0 && EconomicIndicatorCache.IsStale(ProjectInfo.FechaTipoCambio))
            ShowToast("Indicadores desactualizados",
                $"UF y dólar no pudieron actualizarse. Usando valores del {ProjectInfo.FechaTipoCambio:dd-MM-yyyy HH:mm}. Revise la conexión.",
                ToastKind.Warning);
    }

    private void PreFillIndicatorsFromCache()
    {
        if (ProjectInfo.ValorUfClp > 0) return;
        var cached = EconomicIndicatorCache.TryRead();
        if (cached == null) return;
        ProjectInfo.ValorUfClp = cached.UfClp;
        if (ProjectInfo.TipoCambioUsdClp <= 0) ProjectInfo.TipoCambioUsdClp = cached.UsdClp;
        if (ProjectInfo.FechaTipoCambio == DateTime.MinValue) ProjectInfo.FechaTipoCambio = cached.FetchedAt;
        MarkProjectDirty();
    }

    private async Task FetchDailyIndicatorsAsync(bool showUser)
    {
        try
        {
            using var response = await _httpClientMonedas.GetAsync("https://mindicador.cl/api");
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            decimal uf = ReadIndicatorValue(root, "uf");
            decimal usd = ReadIndicatorValue(root, "dolar");

            if (uf <= 0 || usd <= 0)
                throw new InvalidOperationException("No se encontraron los indicadores UF y dólar en la respuesta.");

            ProjectInfo.ValorUfClp = uf;
            ProjectInfo.TipoCambioUsdClp = usd;
            ProjectInfo.FechaTipoCambio = AppClock.Now;
            ProjectInfo.AutoActualizarIndicadores = true;
            MarkProjectDirty();

            EconomicIndicatorCache.Write(uf, usd, ProjectInfo.FechaTipoCambio);

            if (showUser)
                ShowToast("Monedas", $"Indicadores actualizados · UF {ProjectInfo.ValorUfClp:N2} CLP · USD {ProjectInfo.TipoCambioUsdClp:N2} CLP", ToastKind.Success);

            status.Text = $"Indicadores actualizados · UF {ProjectInfo.ValorUfClp:N2} CLP · USD {ProjectInfo.TipoCambioUsdClp:N2} CLP";
        }
        catch (Exception ex)
        {
            if (showUser)
                ShowToast("Monedas", "No pude actualizar los indicadores. Ingresa UF y dólar manualmente.", ToastKind.Warning);
            ReportHandledException(ex, "Actualizar UF y dólar observado", showUser: false);
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ProductVersionInfo.GitHubReleasesUrl) ||
                ProductVersionInfo.GitHubReleasesUrl.Contains("smingspa")) // placeholder → no check
                return;

            var mgr = new UpdateManager(new GithubSource(ProductVersionInfo.GitHubReleasesUrl, null, false));
            var updateInfo = await mgr.CheckForUpdatesAsync();
            if (updateInfo == null) return;

            await mgr.DownloadUpdatesAsync(updateInfo);
            ShowToast(
                "Actualización disponible",
                $"La versión {updateInfo.TargetFullRelease.Version} está lista. Cierre y reabra la aplicación para instalarla.",
                ToastKind.Info);

            mgr.ApplyUpdatesAndRestart(updateInfo);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Verificar actualizaciones", showUser: false);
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
