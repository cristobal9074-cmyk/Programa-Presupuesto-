using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Features.Delivery;

public partial class DeliveryView : UserControl
{
    public DeliveryView(DeliveryViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
