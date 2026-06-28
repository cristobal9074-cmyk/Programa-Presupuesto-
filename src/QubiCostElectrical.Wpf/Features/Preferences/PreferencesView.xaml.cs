using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Preferences;

public partial class PreferencesView : UserControl
{
    public PreferencesView() => InitializeComponent();

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.TrySave();
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.ApplyChanges();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.Cancel();
    }

    private void OnRestoreDefaultsClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        vm.RestoreDefaults(() =>
            WpfDialogService.Confirm("Restaurar predeterminados",
                "Se restablecerán todas las preferencias a los valores de fábrica.\n¿Continuar?",
                isWarning: true));
    }

    private void OnBrowseProjectFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        var dlg = new OpenFolderDialog
        {
            Title = "Seleccionar carpeta predeterminada de proyectos"
        };
        if (dlg.ShowDialog() == true)
            vm.DefaultProjectFolder = dlg.FolderName;
    }

    private void OnClearProjectFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.DefaultProjectFolder = "";
    }

    private void OnBrowsePriceBankDatabaseClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar base de datos del banco de precios",
            Filter = "SQLite (*.db)|*.db|Todos los archivos|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() == true)
            vm.PriceBankDatabasePath = dlg.FileName;
    }

    private void OnClearPriceBankDatabaseClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.PriceBankDatabasePath = "";
    }

    private void OnOpenLogsFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        var host = WpfAppHost.Current;
        vm.OpenLogsFolder(host.FileOpener);
    }

    private void OnOpenRecoveryFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        var host = WpfAppHost.Current;
        vm.OpenRecoveryFolder(host.FileOpener);
    }

    private void OnBrowseLogoClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar logo de membrete",
            Filter = "Logo PNG/JPG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true) return;
        var error = vm.ValidateLogoPath(dlg.FileName);
        if (error != null) { WpfDialogService.Error("Logo no válido", error); return; }
        vm.LogoPath = dlg.FileName;
    }

    private void OnClearLogoClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.LogoPath = "";
    }

    private void OnBrowseSignatureClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PreferencesViewModel vm) return;
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar imagen de firma",
            Filter = "Firma PNG/JPG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true) return;
        var error = vm.ValidateSignaturePath(dlg.FileName);
        if (error != null) { WpfDialogService.Error("Firma no válida", error); return; }
        vm.ProfessionalSignatureImagePath = dlg.FileName;
    }

    private void OnClearSignatureClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is PreferencesViewModel vm) vm.ProfessionalSignatureImagePath = "";
    }
}
