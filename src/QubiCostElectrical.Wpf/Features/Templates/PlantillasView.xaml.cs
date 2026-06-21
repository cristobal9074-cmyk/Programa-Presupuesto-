using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Features.Templates;

public partial class PlantillasView : UserControl
{
    public PlantillasView(PlantillasVm vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    public PlantillasView() : this(new PlantillasVm(null!)) { }
}
