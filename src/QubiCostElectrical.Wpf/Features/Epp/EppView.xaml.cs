using System.Windows.Controls;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Epp;

public partial class EppView : UserControl
{
    public EppView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (DataContext is EppViewModel vm)
                vm.Load();
        };
    }
}
