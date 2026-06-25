using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Features.Apu;

public partial class ApuView : UserControl
{
    public ApuView(ApuWorkspaceVm vm)
    {
        InitializeComponent();
        DataContext = vm;
        ResourceGrid.RowEditEnding += ResourceGrid_RowEditEnding;
    }

    public ApuView() : this(new ApuWorkspaceVm(null!, WpfAppHost.Current)) { }

    internal ApuWorkspaceVm Vm => (ApuWorkspaceVm)DataContext;

    public void ApplyNavContext(ApuNavContext ctx)
    {
        Vm.NavigateToItem(ctx.ItemId);
    }

    private void ResourceGrid_RowEditEnding(object? sender, DataGridRowEditEndingEventArgs e)
    {
        if (e.EditAction == DataGridEditAction.Cancel) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Vm.OnRowEdited());
    }
}
