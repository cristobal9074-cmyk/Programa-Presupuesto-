using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Features.CubicacionSc;

public partial class CubicacionScView : UserControl
{
    public CubicacionScView(CubicacionScViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
