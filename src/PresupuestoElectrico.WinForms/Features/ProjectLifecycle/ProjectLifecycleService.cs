using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectLifecycleService
{
    private readonly IProjectLifecycleShell _shell;

    private static readonly JsonSerializerOptions SharedJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    internal ProjectLifecycleService(IProjectLifecycleShell shell) => _shell = shell;

    internal string UserDisplayName()
    {
        return string.IsNullOrWhiteSpace(_shell.ShellState.CurrentUserName)
            ? Environment.UserName
            : _shell.ShellState.CurrentUserName.Trim();
    }

    internal string UserRole()
    {
        return string.IsNullOrWhiteSpace(_shell.ShellState.CurrentUserRole)
            ? "Usuario"
            : _shell.ShellState.CurrentUserRole.Trim();
    }

    internal string ProjectTitle()
    {
        return string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectName)
            ? "Proyecto sin nombre"
            : _shell.ShellState.CurrentProjectName.Trim();
    }

    internal void RefreshChrome()
    {
        try
        {
            _shell.ShellLayout.UpdateCustomTitleBarState();
            _shell.ShellNavigation.BuildPageHeader();
            _shell.ShellNavigation.BuildSidebar();
            _shell.ShellLayout.Status.Text = $"Listo · Proyecto {ProjectTitle()} · Moneda {_shell.ShellOps.ProjectCurrencyLabel()}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Actualizar encabezado y navegación", showUser: false);
        }
    }

    internal void NavigateAfterProjectLoad()
    {
        NavigationPage target = _shell.ShellState.Session.Itemizado.Count > 0
            ? NavigationPage.Cubicacion
            : NavigationPage.Dashboard;
        _shell.ShellNavigation.NavigationNavigateTo(target);
        _shell.ShellNavigation.ClearWorkspaceControls();
        _shell.ShellLayout.UpdateCustomTitleBarState();
        _shell.ShellNavigation.BuildPageHeader();
        _shell.ShellNavigation.BuildSidebar();
        _shell.ShellNavigation.RenderPage(target);
    }

    internal ProjectFileData CreateProjectSnapshot()
    {
        _shell.ShellState.ProjectModifiedAt = AppClock.Now;
        _shell.ShellOps.EnsureBudgetStatusHistoryInitialized();
        return _shell.ShellState.Session.CreateSnapshot();
    }

    internal void ApplyProjectSnapshot(ProjectFileData data)
    {
        var session = _shell.ShellState.Session;
        session.ApplySnapshot(data, markDirty: false);

        if (!string.IsNullOrWhiteSpace(session.ActiveVersionId)
            && !session.Versiones.Any(v => v.Id == session.ActiveVersionId))
            session.ActiveVersionId = session.Versiones.FirstOrDefault()?.Id ?? "";

        _shell.ShellState.CurrentItemId = _shell.ShellState.FirstNonTitleItemId();
        _shell.ShellNavigation.ResetCubicacionPaging();
        _shell.ShellOps.InvalidateMaterialSearchIndex();
        _shell.ShellOps.InvalidateBudgetCalculationCache("cargar proyecto");
    }

    internal JsonSerializerOptions ProjectJsonOptions() => SharedJsonOptions;

    internal string SafeFileName(string text)
        => AppTextValidator.MakeSafeFileName(text, "Proyecto", 80);

    internal void EditProjectSettings()
        => new ProjectSettingsDialogService(_shell, this).ShowAndApply();


    internal void UpdateAutoSaveStatusBar()
    {
        try
        {
            var modernStatusBar = _shell.ShellLayout.ModernStatusBar;
            if (modernStatusBar == null) return;

            if (_shell.ShellPersistence.HasUnsavedChanges)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Sin guardar",
                    AppTheme.WarningSoft,
                    AppTheme.Orange,
                    AppTheme.WarningFg,
                    animatePulse: true);
                return;
            }

            DateTime bestSaved = _shell.ShellPersistence.LastSQLiteSaveAt > _shell.ShellPersistence.LastAutoSaveAt
                ? _shell.ShellPersistence.LastSQLiteSaveAt
                : _shell.ShellPersistence.LastAutoSaveAt;

            if (bestSaved == DateTime.MinValue)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Preparado",
                    AppTheme.DisabledSurface,
                    AppTheme.Muted,
                    AppTheme.Muted);
            }
            else
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    LastSaveStatusFormatter.FormatSavedOkLabel(bestSaved),
                    AppTheme.SuccessSoft,
                    AppTheme.Green,
                    AppTheme.SuccessFg);
            }
        }
        catch
        {
        }
    }

    internal string NormalizeBudgetStatus(string status)
        => BudgetWorkflowStatusService.Normalize(status);

    internal string RemoveAccents(string text)
    {
        string normalized = text.Normalize(NormalizationForm.FormD);
        var chars = normalized
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars).Normalize(NormalizationForm.FormC);
    }

    internal void SetBudgetWorkflowStatus(string status, bool markDirty)
        => SetBudgetWorkflowStatus(status, markDirty, addHistory: false, note: "");

    internal void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
    {
        var transition = BudgetWorkflowStatusService.TryApplyTransition(
            _shell.ShellState.Session.ProjectInfo,
            status,
            UserDisplayName(),
            note,
            addHistory,
            enforceTransitions: addHistory);

        if (!transition.Ok)
        {
            if (!_shell.ShellLayout.Status.IsDisposed) _shell.ShellLayout.Status.Text = transition.Message;
            _shell.ShellPresentation.ShowToast("Estado del presupuesto", transition.Message, ToastKind.Warning);
            return;
        }

        _shell.ShellState.CurrentBudgetStatus = transition.NextStatus;

        if (markDirty)
            _shell.ShellPersistence.MarkProjectDirty("project_info");

        UpdateBudgetStatusBar();
        if (!_shell.ShellLayout.Status.IsDisposed) _shell.ShellLayout.Status.Text = $"{transition.Message} · {ProjectTitle()}";
    }

    internal void UpdateBudgetStatusBar()
    {
        try
        {
            var modernStatusBar = _shell.ShellLayout.ModernStatusBar;
            if (modernStatusBar != null)
            {
                modernStatusBar.UpdateBudgetStatus(_shell.ShellState.CurrentBudgetStatus);
            }

            UpdateAutoSaveStatusBar();
            UpdateNavBarData();
        }
        catch
        {
        }
    }

    internal void UpdateNavBarData()
    {
        var appNavigationBar = _shell.ShellLayout.AppNavigationBar;
        if (appNavigationBar == null) return;
        try
        {
            var cost = _shell.ShellOps.GetCachedBudgetCostBreakdown();
            appNavigationBar.UpdateTotal(cost.TotalVentaUf);
        }
        catch { appNavigationBar.UpdateTotal(0); }
        try { appNavigationBar.SetProjectTitle(_shell.ShellOps.ProjectTitle()); } catch { }

        if (_shell.ShellPersistence.HasUnsavedChanges)
        {
            appNavigationBar.UpdateSaveState(unsaved: true);
            appNavigationBar.UpdateAutoSaveState(
                _shell.ShellPersistence.AutoSaveEnabled,
                _shell.ShellPersistence.AutoSaveEnabled
                    ? "Autoguardado activo cada 30 minutos"
                    : "Autoguardado desactivado");
            return;
        }

        DateTime bestSaved = _shell.ShellPersistence.LastSQLiteSaveAt > _shell.ShellPersistence.LastAutoSaveAt
            ? _shell.ShellPersistence.LastSQLiteSaveAt
            : _shell.ShellPersistence.LastAutoSaveAt;
        string detail = bestSaved == DateTime.MinValue
            ? "Guardado"
            : LastSaveStatusFormatter.FormatSavedOkLabel(bestSaved);
        appNavigationBar.UpdateSaveState(unsaved: false, detail);
        appNavigationBar.UpdateAutoSaveState(
            _shell.ShellPersistence.AutoSaveEnabled,
            _shell.ShellPersistence.AutoSaveEnabled
                ? "Autoguardado activo cada 30 minutos"
                : "Autoguardado desactivado");
    }

    internal void ShowBudgetStatusMenu(Control anchor)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        foreach (string label in BudgetWorkflowStatusService.Statuses.ToArray())
        {
            var item = new ToolStripMenuItem(label);
            item.Font = AppTheme.Fonts.Body(string.Equals(NormalizeBudgetStatus(label), _shell.ShellState.CurrentBudgetStatus, StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular);
            item.Click += (_, _) => _shell.ShellOps.ChangeBudgetStatusWithDialog(label);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        var history = new ToolStripMenuItem("Ver historial de estados...");
        history.Click += (_, _) => _shell.ShellOps.ShowBudgetStatusHistoryDialog();
        menu.Items.Add(history);

        menu.Show(anchor, new Point(0, anchor.Height));
    }

    internal void RecalculateBudgetNow()
    {
        _shell.ShellOps.InvalidateBudgetCalculationCache("recálculo manual");
        try { _ = _shell.ShellOps.GetCachedBudgetCostBreakdown(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Shell: recálculo manual de presupuesto: {ex.Message}"); }
        RefreshChrome();
        _shell.ShellPresentation.UpdateModernStatusBar("Recalculado", "Presupuesto actualizado");
    }
}
