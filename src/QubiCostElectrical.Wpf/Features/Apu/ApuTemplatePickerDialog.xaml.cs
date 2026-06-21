using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Features.Apu;

public partial class ApuTemplatePickerDialog : Window
{
    private readonly IApuTemplateStore store;
    private List<ApuTemplateRow> allTemplates = new();

    public ApuTemplatePickerDialog(IApuTemplateStore store)
    {
        this.store = store;
        InitializeComponent();
        Loaded += (_, _) => LoadAll();
    }

    public ApuTemplateRow? SelectedTemplate { get; private set; }
    public bool Reemplazar => RbReemplazar.IsChecked == true;

    private void LoadAll()
    {
        allTemplates = store.GetAll().ToList();
        TemplateList.ItemsSource = allTemplates;
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var text = FilterBox.Text.Trim();
        TemplateList.ItemsSource = string.IsNullOrWhiteSpace(text)
            ? allTemplates
            : allTemplates.Where(t =>
                t.Nombre.Contains(text, System.StringComparison.OrdinalIgnoreCase) ||
                t.Categoria.Contains(text, System.StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void TemplateList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var sel = TemplateList.SelectedItem as ApuTemplateRow;
        BtnAplicar.IsEnabled = sel != null;
        LoadPreview(sel);
    }

    private void LoadPreview(ApuTemplateRow? template)
    {
        if (template == null || string.IsNullOrWhiteSpace(template.JsonRecursos))
        {
            PreviewGrid.ItemsSource = null;
            return;
        }
        try
        {
            var recursos = JsonSerializer.Deserialize<List<ApuRecursoRow>>(template.JsonRecursos,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            PreviewGrid.ItemsSource = recursos;
        }
        catch { PreviewGrid.ItemsSource = null; }
    }

    private void BtnAplicar_Click(object sender, RoutedEventArgs e)
    {
        SelectedTemplate = TemplateList.SelectedItem as ApuTemplateRow;
        if (SelectedTemplate == null) return;
        DialogResult = true;
    }
}
