using System.IO;
using System.Windows;
using PresupuestoElectrico;
using Microsoft.Win32;

namespace QubiCostElectrical.Wpf.Features.Project;

public sealed partial class NewProjectDialog : Window
{
    public string ProjectName => NameBox.Text.Trim();
    public string Client => ClientBox.Text.Trim();
    public string Location => LocationBox.Text.Trim();
    public string Currency => (CurrencyBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "UF";
    public string TargetFolder => FolderBox.Text.Trim();
    public string FileName => FileNameBox.Text.Trim();

    public string FullPath
    {
        get
        {
            var folder = TargetFolder;
            var file = FileName;
            if (string.IsNullOrWhiteSpace(file))
                file = ProjectTextValidator.MakeSafeFileName(ProjectName) + ProjectFileTypes.CurrentExtension;
            else if (!file.EndsWith(ProjectFileTypes.CurrentExtension) && !file.EndsWith(ProjectFileTypes.LegacyExtension) && !file.EndsWith(".db") && !file.EndsWith(".json"))
                file += ProjectFileTypes.CurrentExtension;
            return Path.Combine(folder, file);
        }
    }

    public NewProjectDialog()
    {
        InitializeComponent();
        var docs = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
        FolderBox.Text = Path.Combine(docs, "Presupuestos Electricos");
        Directory.CreateDirectory(FolderBox.Text);
        var safe = ProjectTextValidator.MakeSafeFileName(NameBox.Text);
        FileNameBox.Text = safe + ProjectFileTypes.CurrentExtension;
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    private void OnBrowseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar carpeta destino",
            CheckFileExists = false,
            CheckPathExists = true,
            FileName = ".",
            Filter = "Carpeta|.",
            ValidateNames = false,
            InitialDirectory = FolderBox.Text
        };
        if (dialog.ShowDialog() == true)
        {
            var selected = Path.GetDirectoryName(dialog.FileName);
            if (!string.IsNullOrWhiteSpace(selected))
                FolderBox.Text = selected;
        }
    }

    private void OnCreate(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show("Debe ingresar un nombre para el proyecto.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
            NameBox.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(FolderBox.Text) || !Directory.Exists(FolderBox.Text))
        {
            MessageBox.Show("Debe seleccionar una carpeta destino válida.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
            BrowseFolderBtn.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(FileNameBox.Text))
        {
            FileNameBox.Text = ProjectTextValidator.MakeSafeFileName(NameBox.Text) + ProjectFileTypes.CurrentExtension;
        }

        DialogResult = true;
    }
}
