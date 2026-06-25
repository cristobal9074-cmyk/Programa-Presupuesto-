using System.Windows.Controls;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Templates;

public partial class PlantillasView : UserControl
{
    public PlantillasView(PlantillasVm vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    public PlantillasView() : this(new PlantillasVm(null!, WpfAppHost.Current)) { }
}
