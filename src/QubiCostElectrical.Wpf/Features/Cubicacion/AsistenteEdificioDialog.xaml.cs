using System;
using System.Collections.Generic;
using System.Windows;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public partial class AsistenteEdificioDialog : Window
{
    public AsistenteEdificioDialog()
    {
        InitializeComponent();
    }

    public List<string> ZonasGeneradas { get; } = new();

    private void OnGenerarClick(object sender, RoutedEventArgs e)
    {
        int subterraneos = 0;
        int pisos = 0;
        int cubiertas = 0;

        if (!int.TryParse(TxtSubterraneos.Text, out subterraneos) || subterraneos < 0 || subterraneos > 50)
        {
            MessageBox.Show("Ingrese una cantidad válida de subterráneos (0 - 50).", "Valor incorrecto", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(TxtPisos.Text, out pisos) || pisos < 0 || pisos > 100)
        {
            MessageBox.Show("Ingrese una cantidad válida de pisos (0 - 100).", "Valor incorrecto", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(TxtCubiertas.Text, out cubiertas) || cubiertas < 0 || cubiertas > 10)
        {
            MessageBox.Show("Ingrese una cantidad válida de cubiertas (0 - 10).", "Valor incorrecto", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ZonasGeneradas.Clear();

        // 1. Agregar subterráneos (de mayor a menor, ej: Subterráneo 7 a Subterráneo 1)
        for (int s = subterraneos; s >= 1; s--)
        {
            ZonasGeneradas.Add($"Subterráneo {s}");
        }

        // 2. Agregar pisos (de menor a mayor, ej: Piso 1 a Piso 20)
        for (int p = 1; p <= pisos; p++)
        {
            ZonasGeneradas.Add($"Piso {p}");
        }

        // 3. Agregar cubiertas (ej: Cubierta, Cubierta 2)
        if (cubiertas == 1)
        {
            ZonasGeneradas.Add("Cubierta");
        }
        else if (cubiertas > 1)
        {
            for (int c = 1; c <= cubiertas; c++)
            {
                ZonasGeneradas.Add($"Cubierta {c}");
            }
        }

        DialogResult = true;
    }
}
