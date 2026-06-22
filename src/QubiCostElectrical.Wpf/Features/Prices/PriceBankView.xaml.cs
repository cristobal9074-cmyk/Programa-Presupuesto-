using System.Windows.Controls;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Features.Prices;

public partial class PriceBankView : UserControl
{
    public PriceBankView()
    {
        InitializeComponent();
        DataContext = new PriceBankViewModel();
    }

    public void ApplyNavContext(PriceBankNavigationContext ctx)
    {
        if (DataContext is PriceBankViewModel vm)
            vm.SearchText = ctx.SearchTerm;
    }
}
