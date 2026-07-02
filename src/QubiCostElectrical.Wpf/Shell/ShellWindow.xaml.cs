using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Shell;

public partial class ShellWindow : Window
{
    private readonly ShellViewModel _viewModel;
    private bool _suppressNextProjectPickerToggle;

    public ShellWindow(WpfAppHost host)
    {
        InitializeComponent();
        Closing += (_, _) => Application.Current.Shutdown();
        _viewModel = new ShellViewModel(host);
        DataContext = _viewModel;
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ShellViewModel.CurrentRoute))
            {
                UpdateNavVisuals();
                AnimatePageTransition();
            }
            if (e.PropertyName is nameof(ShellViewModel.IsSearchPaletteOpen))
                QuickSearchPopup.IsOpen = _viewModel.IsSearchPaletteOpen;
            if (e.PropertyName is nameof(ShellViewModel.IsProjectPickerOpen))
                ProjectPickerPopup.IsOpen = _viewModel.IsProjectPickerOpen;
            if (e.PropertyName is nameof(ShellViewModel.IsUserMenuOpen))
                UserMenuPopup.IsOpen = _viewModel.IsUserMenuOpen;
        };
        QuickSearchPopup.IsOpen = _viewModel.IsSearchPaletteOpen;
        ProjectPickerPopup.IsOpen = _viewModel.IsProjectPickerOpen;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NavProjectGroup.Items =
        [
            new NavDropdownItem { Label = "Datos del proyecto", Route = ShellRoute.Project },
            new NavDropdownItem { Label = "Antecedentes", Route = ShellRoute.Documents }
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
            new NavDropdownItem { Label = "Órdenes de cambio", Route = ShellRoute.ChangeOrders },
            new NavDropdownItem { Label = "Oferta y exportación", Route = ShellRoute.OfferDocuments }
        ];
        _viewModel.Navigate(ShellRoute.Dashboard);
        UpdateNavVisuals();
    }

    private void UpdateNavVisuals()
    {
        var route = _viewModel.CurrentRoute;
        NavigationVisuals.SetIsActive(DashboardButton, route == ShellRoute.Dashboard);
        NavProjectGroup.SetActiveState(ShellRouteNavigation.IsProjectRoute(route));
        NavigationVisuals.SetIsActive(NavItemizadoTab, route == ShellRoute.Itemized);
        NavigationVisuals.SetIsActive(NavTakeoffTab, route == ShellRoute.Takeoff);
        NavigationVisuals.SetIsActive(NavCubicacionScTab, route == ShellRoute.CubicacionSc);
        NavigationVisuals.SetIsActive(NavApuTab, route == ShellRoute.Apu);
        NavigationVisuals.SetIsActive(NavTemplatesTab, route == ShellRoute.Templates);
        NavPricesGroup.SetActiveState(ShellRouteNavigation.IsPricesRoute(route));
        NavCloseGroup.SetActiveState(ShellRouteNavigation.IsCloseRoute(route));
    }

    private void OnBudgetTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ShellRoute route })
            _viewModel.Navigate(route);
    }

    // ─── Window controls ──────────────────────────────────────────────────

    private void OnMinimizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnMaxRestoreClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        MaxRestoreIcon.Text = WindowState == WindowState.Maximized ? "" : "";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    // ─── Navigation ───────────────────────────────────────────────────────

    private void OnDashboardClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Dashboard);
    private void OnReviewClick(object sender, RoutedEventArgs e) => _viewModel.Navigate(ShellRoute.Review);
    private void OnSaveClick(object sender, RoutedEventArgs e) => _ = _viewModel.SaveProjectAsync();
    private void OnSaveAsClick(object sender, RoutedEventArgs e) => _ = _viewModel.SaveProjectAsAsync();
    private void OnUndoClick(object sender, RoutedEventArgs e) => _viewModel.Undo();
    private void OnRedoClick(object sender, RoutedEventArgs e) => _viewModel.Redo();

    // ─── Project Picker ────────────────────────────────────────────────────

    private void OnProjectPickerClick(object sender, RoutedEventArgs e)
    {
        if (_suppressNextProjectPickerToggle)
        {
            _suppressNextProjectPickerToggle = false;
            return;
        }
        _viewModel.IsProjectPickerOpen = !_viewModel.IsProjectPickerOpen;
    }

    private void OnProjectPickerPopupClosed(object? sender, EventArgs e)
    {
        if (_viewModel.IsProjectPickerOpen)
        {
            _viewModel.IsProjectPickerOpen = false;
            // Suppress reopening if the click on the button itself triggered the close
            _suppressNextProjectPickerToggle = true;
            Dispatcher.BeginInvoke(
                () => _suppressNextProjectPickerToggle = false,
                System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    private void OnProjectPickerPopupOpened(object? sender, EventArgs e)
    {
        // Synchronous focus on border prevents Tab from escaping before BeginInvoke fires
        ProjectPickerRoot.Focus();
        Keyboard.Focus(ProjectPickerRoot);
        Dispatcher.BeginInvoke(() =>
        {
            if (NewProjectBtn.IsVisible && NewProjectBtn.IsEnabled)
            {
                NewProjectBtn.Focus();
                Keyboard.Focus(NewProjectBtn);
                return;
            }

            if (OpenProjectBtn.IsVisible && OpenProjectBtn.IsEnabled)
            {
                OpenProjectBtn.Focus();
                Keyboard.Focus(OpenProjectBtn);
                return;
            }
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnProjectPickerKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _viewModel.IsProjectPickerOpen = false;
            Dispatcher.BeginInvoke(
                () => ProjectPickerButton.Focus(),
                System.Windows.Threading.DispatcherPriority.Input);
            e.Handled = true;
        }
    }

    private void OnNewProjectClick(object sender, RoutedEventArgs e)
        => _ = _viewModel.NewProjectAsync();

    private void OnOpenProjectFromPickerClick(object sender, RoutedEventArgs e)
        => _ = _viewModel.OpenProjectAsync();

    private void OnCloseProjectFromPickerClick(object sender, RoutedEventArgs e)
        => _ = _viewModel.CloseProjectAsync();

    private void OnOpenRecentClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string path)
            return;
        _ = _viewModel.OpenRecentProjectAsync(path);
    }

    private void OnRemoveRecentClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string path)
            return;
        _viewModel.RemoveRecentProject(path);
    }

    // ─── Quick Search ───────────────────────────────────────────────────────

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+Z y Ctrl+Y se delegan al historial solo si no hay un TextBox/RichTextBox activo
        // (los controles de texto tienen su propio Undo/Redo local no confirmado)
        bool textBoxHasFocus = Keyboard.FocusedElement is System.Windows.Controls.TextBox or System.Windows.Controls.RichTextBox;

        if (!textBoxHasFocus && e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            _viewModel.Undo();
            e.Handled = true;
            return;
        }

        if (!textBoxHasFocus && e.Key == Key.Y && Keyboard.Modifiers == ModifierKeys.Control)
        {
            _viewModel.Redo();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.K && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            _viewModel.OpenQuickSearch();
            TopSearchBox.Focus();
            TopSearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F1)
        {
            KeyboardShortcutsDialog.Show(this);
            e.Handled = true;
            return;
        }

        if (!textBoxHasFocus && !_viewModel.IsSearchPaletteOpen && TryNavigateAltShortcut(e))
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_viewModel.IsProjectPickerOpen)
            {
                _viewModel.IsProjectPickerOpen = false;
                e.Handled = true;
                return;
            }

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

    private void OnUserAvatarClick(object sender, RoutedEventArgs e)
    {
        _viewModel.IsUserMenuOpen = !_viewModel.IsUserMenuOpen;
        UserMenuPopup.IsOpen = _viewModel.IsUserMenuOpen;
    }

    private void OnUserMenuPopupClosed(object? sender, EventArgs e)
    {
        if (_viewModel.IsUserMenuOpen)
            _viewModel.IsUserMenuOpen = false;
    }

    private void AnimatePageTransition()
    {
        PageContent.Opacity = 0;
        var story = new Storyboard();
        var anim = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = new Duration(TimeSpan.FromSeconds(0.3)),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(anim, PageContent);
        Storyboard.SetTargetProperty(anim, new PropertyPath("Opacity"));
        story.Children.Add(anim);
        story.Begin();
    }

    private void CloseAllDropdowns()
    {
        NavProjectGroup.ClosePopup();
        NavPricesGroup.ClosePopup();
        NavCloseGroup.ClosePopup();
    }

    private bool TryNavigateAltShortcut(KeyEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            return false;

        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        ShellRoute? route = e.Key switch
        {
            Key.D1 or Key.NumPad1 => ShellRoute.Dashboard,
            Key.D2 or Key.NumPad2 => ShellRoute.Itemized,
            Key.D3 or Key.NumPad3 when shift => ShellRoute.CubicacionSc,
            Key.D3 or Key.NumPad3 => ShellRoute.Takeoff,
            Key.D4 or Key.NumPad4 => ShellRoute.Apu,
            Key.D5 or Key.NumPad5 => ShellRoute.Templates,
            Key.D6 or Key.NumPad6 => ShellRoute.Prices,
            Key.D7 or Key.NumPad7 => ShellRoute.Quotes,
            Key.D8 or Key.NumPad8 => ShellRoute.Purchases,
            Key.D9 or Key.NumPad9 => ShellRoute.Review,
            Key.D0 or Key.NumPad0 => ShellRoute.Versions,
            Key.P => ShellRoute.Project,
            Key.O => ShellRoute.OfferDocuments,
            Key.M => ShellRoute.Currency,
            Key.C => ShellRoute.ChangeOrders,
            _ => null
        };

        if (route == null)
            return false;

        _viewModel.Navigate(route.Value);
        return true;
    }
}
