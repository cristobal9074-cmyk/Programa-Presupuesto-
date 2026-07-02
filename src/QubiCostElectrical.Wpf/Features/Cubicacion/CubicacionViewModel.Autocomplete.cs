using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed class AutocompleteSuggestionVm
{
    public AutocompleteSuggestionVm(MaterialRow material, string matchReason)
    {
        Material = material;
        MatchReason = matchReason;
    }

    public MaterialRow Material { get; }
    public string MatchReason { get; }
    public string Codigo => Material.Codigo;
    public string Descripcion => Material.Descripcion;
    public string Unidad => Material.Unidad;
    public string Proveedor => Material.Proveedor;
    public decimal MatUf => Material.MatUf;
}

public sealed partial class CubicacionViewModel
{
    private ObservableCollection<AutocompleteSuggestionVm> autocompleteResults = new();
    private bool autocompleteVisible;
    private CancellationTokenSource? autocompleteCts;
    private List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> materialIndex = new();
    private string autocompleteStatusText = "Escribe c\u00f3digo o descripci\u00f3n para buscar materiales.";
    private string autocompleteQueryText = "";

    public ObservableCollection<AutocompleteSuggestionVm> AutocompleteResults
    {
        get => autocompleteResults;
        private set => SetProperty(ref autocompleteResults, value);
    }

    public bool AutocompleteVisible
    {
        get => autocompleteVisible;
        set => SetProperty(ref autocompleteVisible, value);
    }

    public AutocompleteSuggestionVm? AutocompleteFirstItem => autocompleteResults.Count > 0 ? autocompleteResults[0] : null;

    public string AutocompleteStatusText
    {
        get => autocompleteStatusText;
        private set => SetProperty(ref autocompleteStatusText, value);
    }

    public string AutocompleteQueryText
    {
        get => autocompleteQueryText;
        private set => SetProperty(ref autocompleteQueryText, value);
    }

    public async Task SearchMaterialsAsync(string query)
    {
        autocompleteCts?.Cancel();
        autocompleteCts?.Dispose();
        autocompleteCts = new CancellationTokenSource();
        var ct = autocompleteCts.Token;

        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            AutocompleteQueryText = query ?? "";
            AutocompleteVisible = false;
            AutocompleteStatusText = "Escribe al menos 2 caracteres para ver sugerencias.";
            return;
        }

        if (materialIndex.Count == 0 && session.Materiales.Count > 0)
            materialIndex = materialSearch.BuildIndex(session.Materiales);

        try
        {
            var results = await Task.Run(() =>
                materialSearch.FindMatches(query, session.Materiales, materialIndex, limit: 12), ct);

            if (!ct.IsCancellationRequested)
            {
                var trimmed = query.Trim();
                AutocompleteQueryText = trimmed;
                var inCatalog = session.Materiales.Any(m =>
                    string.Equals(m.Codigo, trimmed, StringComparison.OrdinalIgnoreCase));

                AutocompleteResults = new ObservableCollection<AutocompleteSuggestionVm>(
                    results.Select(m => new AutocompleteSuggestionVm(m, GetMatchReason(trimmed, m))));

                bool showCreate = !inCatalog && trimmed.Length >= 2;
                AutocompleteVisible = results.Count > 0 || showCreate;
                bool exactCodeMatch = results.Count == 1 &&
                    string.Equals(results[0].Codigo, trimmed, StringComparison.OrdinalIgnoreCase);

                AutocompleteStatusText = results.Count > 0
                    ? exactCodeMatch
                        ? "Coincidencia exacta · Enter aplica · Tab confirma y sigue"
                        : $"{results.Count:N0} sugerencia(s) · Enter aplica · Tab confirma y sigue"
                    : showCreate
                        ? "Sin coincidencias. Puedes crear un material nuevo con este código."
                        : "Sin coincidencias.";

                if (showCreate)
                    QuickAddCodigoDraft = trimmed;
                else
                    QuickAddCodigoDraft = null;

                OnPropertyChanged(nameof(AutocompleteFirstItem));
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void HideAutocomplete()
    {
        AutocompleteVisible = false;
        autocompleteCts?.Cancel();
    }

    public async Task NotifyCodigoChangedAsync(CubicacionRowVm row, string query)
    {
        var trimmed = query.Trim();
        row.HasError = !string.IsNullOrWhiteSpace(row.Codigo) && !session.Materiales.Any(m =>
            string.Equals(m.Codigo, row.Codigo, StringComparison.OrdinalIgnoreCase));
        row.ErrorMessage = row.HasError ? $"C\u00f3digo '{row.Codigo}' no existe en el cat\u00e1logo." : "";

        await SearchMaterialsAsync(query);
    }

    private string GetMatchReason(string query, MaterialRow material)
    {
        string q = materialSearch.Normalize(query);
        if (string.IsNullOrWhiteSpace(q))
            return "Sugerido";

        string code = materialSearch.Normalize(material.Codigo);
        string desc = materialSearch.Normalize(material.Descripcion);

        if (code.Equals(q, StringComparison.OrdinalIgnoreCase))
            return "Código exacto";
        if (code.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            return "Código";
        if (desc.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            return "Descripción";
        if (code.Contains(q, StringComparison.OrdinalIgnoreCase))
            return "Código parcial";
        if (desc.Contains(q, StringComparison.OrdinalIgnoreCase))
            return "Descripción parcial";
        return "Catálogo";
    }
}
