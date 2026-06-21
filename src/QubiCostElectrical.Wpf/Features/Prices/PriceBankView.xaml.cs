using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Features.Prices;

public partial class PriceBankView : UserControl
{
    public PriceBankView()
    {
        InitializeComponent();
        DataContext = new PriceBankViewModel();
    }
}
