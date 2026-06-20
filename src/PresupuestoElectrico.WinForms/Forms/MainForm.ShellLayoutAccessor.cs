using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    internal ShellLayoutAccessor ShellLayout { get; }

    internal sealed class ShellLayoutAccessor
    {
        private readonly MainForm _form;

        internal ShellLayoutAccessor(MainForm form) => _form = form;

        internal WorkspaceHostControl Workspace => _form.workspace;
        internal Panel Sidebar => _form.sidebar;
        internal Panel Header => _form.header;
        internal Panel Toolbar => _form.toolbar;
        internal Panel Main => _form.main;
        internal Label Status => _form.status;
        internal AppStatusBar? ModernStatusBar => _form.modernStatusBar;
        internal AppNavigationBar? AppNavigationBar => _form.appNavigationBar;
        internal AppTitleBar AppTitleBar => _form.appTitleBar;
        internal AppToastHost? ToastHost => _form.toastHost;
        internal Button? BtnUndo => _form.btnUndo;
        internal Button? BtnRedo => _form.btnRedo;
        internal Button? BtnStatusAlerts => _form.btnStatusAlerts;
        internal Size ClientSize => _form.ClientSize;
        internal Control.ControlCollection Controls => _form.Controls;
        internal ToolTip SidebarTip => _form.sidebarTip;
        internal ToolTip HeaderTip => _form.headerTip;
        internal ToolTip WorkspaceTip => _form.workspaceTip;

        internal FormWindowState WindowState
        {
            get => _form.WindowState;
            set => _form.WindowState = value;
        }

        internal FormBorderStyle FormBorderStyle => _form.FormBorderStyle;

        internal Rectangle MaximizedBounds
        {
            get => _form.MaximizedBounds;
            set => _form.MaximizedBounds = value;
        }

        internal int SidebarWidth() => _form.SidebarWidth();
        internal int WorkspaceControlCount => _form.workspace.Controls.Count;

        internal void AssignMain(Panel panel) => _form.main = panel;
        internal void AssignSidebar(Panel panel) => _form.sidebar = panel;
        internal void AssignAppTitleBar(AppTitleBar bar) => _form.appTitleBar = bar;
        internal void AssignAppNavigationBar(AppNavigationBar? bar) => _form.appNavigationBar = bar;
        internal void AssignHeader(Panel panel) => _form.header = panel;
        internal void AssignToolbar(Panel panel) => _form.toolbar = panel;
        internal void AssignWorkspace(WorkspaceHostControl panel) => _form.workspace = panel;
        internal void AssignModernStatusBar(AppStatusBar? bar) => _form.modernStatusBar = bar;
        internal void AssignToastHost(AppToastHost host) => _form.toastHost = host;
        internal void RebindWorkspacePageNavigator() => _form.RebindWorkspacePageNavigator();
        internal void DisposeRootControls() => _form.DisposeRootControls();
        internal Control BuildCorporateTitleBarLogoControl() => _form.BuildCorporateTitleBarLogoControl();
        internal void CloseForm() => _form.Close();

        internal void ApplyCustomMaximizedBounds() => _form.ApplyCustomMaximizedBounds();
        internal void ApplyNativeRoundedCorners() => _form.ApplyNativeRoundedCorners();
        internal void ToggleCustomWindowState() => _form.ToggleCustomWindowState();
        internal void UpdateCustomTitleBarState() => _form.UpdateCustomTitleBarState();
        internal void BeginSmoothUpdate(Control control) => _form.BeginSmoothUpdate(control);
        internal void EndSmoothUpdate(Control control) => _form.EndSmoothUpdate(control);
        internal void EnableDoubleBuffer(Control control) => _form.EnableDoubleBuffer(control);
        internal void SaveCurrentUiStateSafe() => _form.SaveCurrentUiStateSafe();
    }
}
