using System.Windows;
using System.Windows.Input;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Shell;

public partial class ShellWindow : Window
{
    private readonly ShellViewModel _viewModel;

    public ShellWindow()
    {
        InitializeComponent();
        _viewModel = new ShellViewModel();
        DataContext = _viewModel;
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ShellViewModel.CurrentRoute))
                UpdateNavVisuals();
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NavProjectGroup.Items =
        [
            new NavDropdownItem { Label = "Datos del proyecto", Route = ShellRoute.Project },
            new NavDropdownItem { Label = "Antecedentes", Route = ShellRoute.Documents }
        ];
        NavBudgetGroup.Items =
        [
            new NavDropdownItem { Label = "Itemizado", Route = ShellRoute.Itemized },
            new NavDropdownItem { Label = "Cubicación", Route = ShellRoute.Takeoff },
            new NavDropdownItem { Label = "APU", Route = ShellRoute.Apu },
            new NavDropdownItem { Label = "Plantillas", Route = ShellRoute.Templates }
        ];
        NavPricesGroup.Items =
        [
            new NavDropdownItem { Label = "Banco de precios", Route = ShellRoute.Prices },
            new NavDropdownItem { Label = "Cotizaciones", Route = ShellRoute.Quotes },
            new NavDropdownItem { Label = "Lista de compra", Route = ShellRoute.Purchases }
        ];
        NavCloseGroup.Items =
        [
            new NavDropdownItem { Label = "Revisión final", Route = ShellRoute.Review },
            new NavDropdownItem { Label = "Versiones", Route = ShellRoute.Versions }
        ];
        _viewModel.Navigate(ShellRoute.Dashboard);
        UpdateNavVisuals();
    }

    private void UpdateNavVisuals()
    {
        NavigationVisuals.SetIsActive(DashboardButton, _viewModel.CurrentRoute == ShellRoute.Dashboard);
        NavigationVisuals.SetIsActive(ExportButton, _viewModel.CurrentRoute == ShellRoute.Export);
    }

    private void OnDashboardClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Dashboard);
    private void OnExportClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Export);
    private void OnReviewClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Review);
    private void OnOpenProjectClick(object sender, RoutedEventArgs e) => _ = _viewModel.OpenProjectAsync();
    private void OnSaveClick(object sender, RoutedEventArgs e) => _ = _viewModel.SaveProjectAsync();
    private void OnSaveAsClick(object sender, RoutedEventArgs e) => _ = _viewModel.SaveProjectAsAsync();

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            CloseAllDropdowns();
    }

    private void CloseAllDropdowns()
    {
        NavProjectGroup.ClosePopup();
        NavBudgetGroup.ClosePopup();
        NavPricesGroup.ClosePopup();
        NavCloseGroup.ClosePopup();
    }
}
