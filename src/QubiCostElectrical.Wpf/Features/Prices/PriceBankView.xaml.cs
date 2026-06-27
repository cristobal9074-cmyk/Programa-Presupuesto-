using System.Windows.Controls;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Prices;

public partial class PriceBankView : UserControl
{
    public PriceBankView()
    {
        InitializeComponent();
        DataContext = new PriceBankViewModel(WpfAppHost.Current);
    }

    public void ApplyNavContext(PriceBankNavigationContext ctx)
    {
        if (DataContext is PriceBankViewModel vm)
            vm.SearchText = ctx.SearchTerm;
    }
}
