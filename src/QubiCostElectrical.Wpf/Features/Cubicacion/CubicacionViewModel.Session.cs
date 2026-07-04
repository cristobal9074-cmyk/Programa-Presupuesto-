using System;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private EventHandler<ProjectSessionChangedEventArgs>? sessionChangedHandler;
    private EventHandler<ProjectSessionChangedEventArgs>? sessionSavedHandler;

    partial void InitializeSessionHandlers()
    {
        sessionChangedHandler = OnSessionChanged;
        sessionSavedHandler = (_, _) =>
        {
            hasPendingUndoForEdit = false;
            if (!HasPendingChanges)
                SaveStatusText = "Guardado";
        };
        session.Changed += sessionChangedHandler;
        session.Saved += sessionSavedHandler;
    }

    public void Dispose()
    {
        if (sessionChangedHandler != null)
            session.Changed -= sessionChangedHandler;
        if (sessionSavedHandler != null)
            session.Saved -= sessionSavedHandler;
        totalsRefreshCts?.Cancel();
        totalsRefreshCts?.Dispose();
        totalsRefreshCts = null;
    }

    private void OnSessionChanged(object? sender, ProjectSessionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsReadOnly));
        if (e.Scope is "role_access" or "lock_access")
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();

        switch (e.Kind)
        {
            case ProjectSessionChangeKind.Itemizado:
            case ProjectSessionChangeKind.ProjectInfo:
                ReloadPartidasFromSession();
                break;
            case ProjectSessionChangeKind.Cubicacion:
            case ProjectSessionChangeKind.QtyHeaders:
            case ProjectSessionChangeKind.Zonas:
                RefreshCubicacionFromSession();
                break;
        }
    }

    private void ReloadPartidasFromSession()
    {
        string? prevId = selectedPartida?.Id;
        LoadPartidas();

        if (string.IsNullOrWhiteSpace(prevId))
        {
            SelectFirstPartida();
            return;
        }

        var still = Partidas.FirstOrDefault(p => string.Equals(p.Id, prevId, StringComparison.OrdinalIgnoreCase));
        if (still != null && still.EsPartida)
            SelectPartida(still);
        else
            SelectFirstPartida();
    }

    private void RefreshCubicacionFromSession()
    {
        // Eco del propio cambio de esta instancia: Rows ya está al día, recargar solo
        // produciría el parpadeo de "Cargando partida…" en cada edición.
        if (suppressSessionReload > 0)
            return;

        if (selectedPartida == null)
        {
            LoadPartidas();
            return;
        }

        string prevId = selectedPartida.Id;
        LoadPartidas();
        var still = Partidas.FirstOrDefault(p => string.Equals(p.Id, prevId, StringComparison.OrdinalIgnoreCase));
        if (still != null && still.EsPartida)
            SelectPartida(still);
        else
            SelectFirstPartida();
    }
}
