using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.CubicacionSc;

// Wrapper mutable para listas de un solo texto (Conductores, Secciones, Tipos de tubería,
// Diámetros, Bandejas, Cajas): un DataGridTextColumn no puede editar un string suelto por
// Binding="{Binding}" (los string son inmutables), necesita una propiedad settable.
public sealed class CatalogTextItem
{
    public string Value { get; set; } = "";
}

public partial class CubicacionScCatalogoDialog : Window
{
    public CubicacionScConfig? Result { get; private set; }

    // "Tipos" (abreviaciones A/E/CL/C/F de Sist.) y "TiposRecorrido" (Tubería/Bandeja) no se
    // editan desde este catálogo — no forman parte de las 9 categorías expuestas acá. Se
    // conservan del config original para no perderlos al guardar.
    private readonly System.Collections.Generic.List<string> tiposOriginal;
    private readonly System.Collections.Generic.List<string> tiposRecorridoOriginal;

    private readonly ObservableCollection<CatalogTextItem> conductores = new();
    private readonly ObservableCollection<CatalogTextItem> secciones = new();
    private readonly ObservableCollection<CatalogTextItem> tiposTuberia = new();
    private readonly ObservableCollection<CatalogTextItem> diametros = new();
    private readonly ObservableCollection<CatalogTextItem> bandejas = new();
    private readonly ObservableCollection<CatalogTextItem> cajas = new();
    private readonly ObservableCollection<SistemaSC> sistemas = new();
    private readonly ObservableCollection<FlexibleMapSC> flexibles = new();
    private readonly ObservableCollection<ArtefactoCatalogoItem> artefactos = new();

    public CubicacionScCatalogoDialog(CubicacionScConfig config)
    {
        InitializeComponent();

        tiposOriginal = config.Tipos;
        tiposRecorridoOriginal = config.TiposRecorrido;

        FillSimple(conductores, config.TiposConductor);
        FillSimple(secciones, config.SeccionesConductor);
        FillSimple(tiposTuberia, config.TiposTuberia);
        FillSimple(diametros, config.DiametrosTuberia);
        FillSimple(bandejas, config.TiposBandeja);
        FillSimple(cajas, config.TiposCaja);
        foreach (var s in config.Sistemas)
            sistemas.Add(new SistemaSC { Nombre = s.Nombre, NumConductores = s.NumConductores, MermaPct = s.MermaPct });
        foreach (var f in config.Flexibles)
            flexibles.Add(new FlexibleMapSC { Diametro = f.Diametro, TipoFlexible = f.TipoFlexible, MetrosPorCaja = f.MetrosPorCaja });
        foreach (var a in config.Artefactos)
            artefactos.Add(new ArtefactoCatalogoItem { Nombre = a.Nombre, Categoria = a.Categoria });

        CategoriaList.SelectedIndex = 0;
    }

    private static void FillSimple(ObservableCollection<CatalogTextItem> target, System.Collections.Generic.List<string> source)
    {
        foreach (var value in source)
            target.Add(new CatalogTextItem { Value = value });
    }

    private void OnCategoriaChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CategoriaList.SelectedItem is not ListBoxItem item || item.Tag is not string tag)
            return;

        SimpleGrid.Visibility = Visibility.Collapsed;
        SistemasGrid.Visibility = Visibility.Collapsed;
        FlexiblesGrid.Visibility = Visibility.Collapsed;
        ArtefactosGrid.Visibility = Visibility.Collapsed;

        switch (tag)
        {
            case "Conductores":
                CategoriaTitulo.Text = "Conductores";
                SimpleGrid.ItemsSource = conductores;
                SimpleGrid.Visibility = Visibility.Visible;
                break;
            case "Secciones":
                CategoriaTitulo.Text = "Secciones de conductor";
                SimpleGrid.ItemsSource = secciones;
                SimpleGrid.Visibility = Visibility.Visible;
                break;
            case "TiposTuberia":
                CategoriaTitulo.Text = "Tipos de tubería";
                SimpleGrid.ItemsSource = tiposTuberia;
                SimpleGrid.Visibility = Visibility.Visible;
                break;
            case "Diametros":
                CategoriaTitulo.Text = "Diámetros de tubería";
                SimpleGrid.ItemsSource = diametros;
                SimpleGrid.Visibility = Visibility.Visible;
                break;
            case "Bandejas":
                CategoriaTitulo.Text = "Tipos de bandeja";
                SimpleGrid.ItemsSource = bandejas;
                SimpleGrid.Visibility = Visibility.Visible;
                break;
            case "Cajas":
                CategoriaTitulo.Text = "Cajas";
                SimpleGrid.ItemsSource = cajas;
                SimpleGrid.Visibility = Visibility.Visible;
                break;
            case "Sistemas":
                CategoriaTitulo.Text = "Sistemas / Fases";
                SistemasGrid.ItemsSource = sistemas;
                SistemasGrid.Visibility = Visibility.Visible;
                break;
            case "Flexibles":
                CategoriaTitulo.Text = "Terminales flexibles";
                FlexiblesGrid.ItemsSource = flexibles;
                FlexiblesGrid.Visibility = Visibility.Visible;
                break;
            case "Artefactos":
                CategoriaTitulo.Text = "Artefactos";
                ArtefactosGrid.ItemsSource = artefactos;
                ArtefactosGrid.Visibility = Visibility.Visible;
                break;
        }
    }

    private void OnAgregarFilaClick(object sender, RoutedEventArgs e)
    {
        if (SimpleGrid.Visibility == Visibility.Visible)
            ((ObservableCollection<CatalogTextItem>)SimpleGrid.ItemsSource).Add(new CatalogTextItem());
        else if (SistemasGrid.Visibility == Visibility.Visible)
            sistemas.Add(new SistemaSC { Nombre = "" });
        else if (FlexiblesGrid.Visibility == Visibility.Visible)
            flexibles.Add(new FlexibleMapSC { Diametro = "" });
        else if (ArtefactosGrid.Visibility == Visibility.Visible)
            artefactos.Add(new ArtefactoCatalogoItem { Nombre = "" });
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e)
    {
        Result = new CubicacionScConfig
        {
            Tipos = tiposOriginal,
            TiposRecorrido = tiposRecorridoOriginal,
            TiposBandeja = ToStrings(bandejas),
            TiposTuberia = ToStrings(tiposTuberia),
            DiametrosTuberia = ToStrings(diametros),
            TiposConductor = ToStrings(conductores),
            SeccionesConductor = ToStrings(secciones),
            TiposCaja = ToStrings(cajas),
            Sistemas = sistemas.Where(s => !string.IsNullOrWhiteSpace(s.Nombre)).ToList(),
            Flexibles = flexibles.Where(f => !string.IsNullOrWhiteSpace(f.Diametro)).ToList(),
            Artefactos = artefactos.Where(a => !string.IsNullOrWhiteSpace(a.Nombre)).ToList(),
        };
        DialogResult = true;
    }

    private static System.Collections.Generic.List<string> ToStrings(ObservableCollection<CatalogTextItem> items) =>
        items.Select(i => i.Value?.Trim() ?? "").Where(v => !string.IsNullOrWhiteSpace(v)).ToList();

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }
}
