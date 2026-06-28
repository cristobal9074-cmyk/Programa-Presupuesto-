using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private ObservableCollection<MaterialRow> autocompleteResults = new();
    private bool autocompleteVisible;
    private CancellationTokenSource? autocompleteCts;
    private List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> materialIndex = new();

    public ObservableCollection<MaterialRow> AutocompleteResults
    {
        get => autocompleteResults;
        private set => SetProperty(ref autocompleteResults, value);
    }

    public bool AutocompleteVisible
    {
        get => autocompleteVisible;
        set => SetProperty(ref autocompleteVisible, value);
    }

    public MaterialRow? AutocompleteFirstItem => autocompleteResults.Count > 0 ? autocompleteResults[0] : null;

    public async Task SearchMaterialsAsync(string query)
    {
        autocompleteCts?.Cancel();
        autocompleteCts = new CancellationTokenSource();
        var ct = autocompleteCts.Token;

        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            AutocompleteVisible = false;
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
                var inCatalog = session.Materiales.Any(m =>
                    string.Equals(m.Codigo, trimmed, StringComparison.OrdinalIgnoreCase));
                AutocompleteResults = new ObservableCollection<MaterialRow>(results);
                bool showCreate = !inCatalog && trimmed.Length >= 2;
                AutocompleteVisible = results.Count > 0 || showCreate;
                if (showCreate)
                    QuickAddCodigoDraft = trimmed;
                if (results.Count > 0)
                    OnPropertyChanged(nameof(AutocompleteFirstItem));
            }
        }
        catch (OperationCanceledException) { }
    }

    public void HideAutocomplete()
    {
        AutocompleteVisible = false;
        autocompleteCts?.Cancel();
    }

    public async Task NotifyCodigoChangedAsync(CubicacionRowVm row, string query)
    {
        var trimmed = query.Trim();
        var inCatalog = session.Materiales.Any(m =>
            string.Equals(m.Codigo, trimmed, StringComparison.OrdinalIgnoreCase));
        row.HasError = !string.IsNullOrWhiteSpace(row.Codigo) && !session.Materiales.Any(m =>
            string.Equals(m.Codigo, row.Codigo, StringComparison.OrdinalIgnoreCase));
        row.ErrorMessage = row.HasError ? $"Código '{row.Codigo}' no existe en el catálogo." : "";

        await SearchMaterialsAsync(query);
    }
}
