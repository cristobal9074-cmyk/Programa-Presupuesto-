using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void Navigate(NavigationPage page) => Navigate(NavigationService.ToKey(page));

    private void Navigate(string page)
    {
        string? previousBuscadorTab = projectSession.PendingBuscadorTab;
        page = NormalizeNavigationRequest(page);
        dashboardLoadCts?.Cancel();
        if (!NavigationService.TryFromKey(page, out NavigationPage targetPage))
        {
            System.Diagnostics.Debug.WriteLine($"[Navigation] Ruta desconocida rechazada: '{page}'");
            return;
        }
        page = NavigationService.ToKey(targetPage);
        if (internalNavigation || isNavigatingPage) return;
        if (currentPage == page && workspace.Controls.Count > 0)
        {
            if (targetPage == NavigationPage.Buscador && !string.IsNullOrWhiteSpace(projectSession.PendingBuscadorTab)
                && !string.Equals(previousBuscadorTab, projectSession.PendingBuscadorTab, StringComparison.OrdinalIgnoreCase))
            {
                BuildPageHeader();
                ClearWorkspaceControls();
                pageRenderers.RenderOrDefault(NavigationPage.Buscador);
            }
            else if (targetPage == NavigationPage.Dashboard)
            {
                BuildPageHeader();
                ClearWorkspaceControls();
                pageRenderers.RenderOrDefault(NavigationPage.Dashboard);
            }

            UpdateSidebarSelection();
            return;
        }

        isNavigatingPage = true;

        Bitmap? transitionSnapshot = null;
        var navigationWatch = System.Diagnostics.Stopwatch.StartNew();
        bool showSkeleton = ShouldShowNavigationSkeleton(targetPage);
        bool useTransition = ShouldUsePageTransition(targetPage);

        try
        {
            Cursor previousCursor = Cursor.Current ?? Cursors.Default;
            Cursor.Current = showSkeleton ? Cursors.WaitCursor : Cursors.Default;

            SaveCurrentUiStateSafe();
            HideInlineMaterialSuggest();
            CloseNotificationsFlyout(animated: false);
            EnsureProjectWorkspaceShell();
            if (useTransition)
                transitionSnapshot = CaptureWorkspaceTransitionSnapshot();

            BeginSmoothUpdate(main);
            BeginSmoothUpdate(sidebar);
            BeginSmoothUpdate(workspace);

            try
            {
                navigationPresenter.NavigateTo(targetPage);
                UpdateSidebarSelection();
                BuildPageHeader();

                if (showSkeleton)
                {
                    ShowNavigationSkeleton(page);
                    workspace.Refresh();
                }
                ClearWorkspaceControls();

                pageRenderers.RenderOrDefault(targetPage);

                ApplyNavigationVisualPass(targetPage);
                UpdateAlertIndicators();
                if (useTransition)
                {
                    StartWorkspacePageFadeTransition(transitionSnapshot);
                    transitionSnapshot = null;
                }

                navigationWatch.Stop();
                TrackNavigationPerformance(targetPage, navigationWatch.ElapsedMilliseconds);
                UpdateModernStatusBar("Listo", $"Módulo {PageTitle(page)} · Moneda {ProjectCurrencyLabel()}");
            }
            finally
            {
                EndSmoothUpdate(workspace);
                EndSmoothUpdate(sidebar);
                EndSmoothUpdate(main);
                Cursor.Current = previousCursor;
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, $"Cambio de pestaña a {page}", showUser: true);
        }
        finally
        {
            transitionSnapshot?.Dispose();
            isNavigatingPage = false;
        }
    }

    private void ShowNavigationSkeleton(string page)
    {
        if (workspace == null || workspace.IsDisposed) return;
        ClearWorkspaceControls();
        workspace.Controls.Add(new LoadingSkeletonPanel { Caption = $"Cargando {PageTitle(page)}" });
    }

    private void UpdateSidebarSelection()
    {
        appNavigationBar?.SetActivePage(currentPage);
    }
}
