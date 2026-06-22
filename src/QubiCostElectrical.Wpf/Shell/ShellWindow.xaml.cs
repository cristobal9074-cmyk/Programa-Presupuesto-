using System.Windows;
using System.Windows.Controls;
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
            if (e.PropertyName is nameof(ShellViewModel.IsSearchPaletteOpen))
                QuickSearchPopup.IsOpen = _viewModel.IsSearchPaletteOpen;
        };
        QuickSearchPopup.IsOpen = _viewModel.IsSearchPaletteOpen;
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
            new NavDropdownItem { Label = "Versiones", Route = ShellRoute.Versions },
            new NavDropdownItem { Label = "Preparación de oferta", Route = ShellRoute.Delivery }
        ];
        _viewModel.Navigate(ShellRoute.Dashboard);
        UpdateNavVisuals();
    }

    private void UpdateNavVisuals()
    {
        NavigationVisuals.SetIsActive(DashboardButton, _viewModel.CurrentRoute == ShellRoute.Dashboard);
        NavigationVisuals.SetIsActive(DeliveryButton, _viewModel.CurrentRoute == ShellRoute.Delivery);
        NavigationVisuals.SetIsActive(ExportButton, _viewModel.CurrentRoute == ShellRoute.Export);
    }

    private void OnDashboardClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Dashboard);
    private void OnDeliveryClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Delivery);
    private void OnExportClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Export);
    private void OnReviewClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Review);
    private void OnOpenProjectClick(object sender, RoutedEventArgs e) => _ = _viewModel.OpenProjectAsync();
    private void OnSaveClick(object sender, RoutedEventArgs e) => _ = _viewModel.SaveProjectAsync();
    private void OnSaveAsClick(object sender, RoutedEventArgs e) => _ = _viewModel.SaveProjectAsAsync();

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.K && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            _viewModel.OpenQuickSearch();
            TopSearchBox.Focus();
            TopSearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_viewModel.IsSearchPaletteOpen)
            {
                _viewModel.CloseQuickSearch();
                e.Handled = true;
                return;
            }

            CloseAllDropdowns();
        }
    }

    private void OnSearchBoxGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => _viewModel.OpenQuickSearch();

    private void OnSearchBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            if (!_viewModel.IsSearchPaletteOpen)
                _viewModel.OpenQuickSearch();

            _viewModel.SelectQuickSearchIndex(1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Up)
        {
            if (!_viewModel.IsSearchPaletteOpen)
                _viewModel.OpenQuickSearch();

            _viewModel.SelectQuickSearchIndex(-1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            _ = _viewModel.ExecuteQuickSearchAsync();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            _viewModel.CloseQuickSearch();
            e.Handled = true;
        }
    }

    private void OnQuickSearchItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not ShellViewModel.QuickSearchItemVm item)
            return;

        _viewModel.SelectedQuickSearchItem = item;
        _ = _viewModel.ExecuteQuickSearchAsync();
    }

    private void OnQuickSearchSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox listBox)
            return;

        _viewModel.SelectedQuickSearchItem = listBox.SelectedItem as ShellViewModel.QuickSearchItemVm;
    }

    private void OnQuickSearchPopupClosed(object? sender, EventArgs e)
    {
        if (_viewModel.IsSearchPaletteOpen)
            _viewModel.CloseQuickSearch();
    }

    private void CloseAllDropdowns()
    {
        NavProjectGroup.ClosePopup();
        NavBudgetGroup.ClosePopup();
        NavPricesGroup.ClosePopup();
        NavCloseGroup.ClosePopup();
    }
}
