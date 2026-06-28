using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public partial class ItemizadoImportPreviewDialog : Window
{
    private readonly List<ItemizadoImportRowVm> _rows;

    public ItemizadoImportPreviewDialog(string title, string summary, string note, string? warning, List<ItemizadoImportRowVm> rows)
    {
        _rows = rows;
        InitializeComponent();
        Title = title;
        SummaryText.Text = summary;
        NoteText.Text = note;

        if (!string.IsNullOrWhiteSpace(warning))
        {
            WarningText.Text = warning;
            WarningText.Visibility = Visibility.Visible;
        }

        PreviewGrid.ItemsSource = _rows;
        UpdateState();

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None)
                return;
            if (!AcceptButton.IsEnabled)
                return;
            if (Keyboard.FocusedElement is TextBox)
                return;

            e.Handled = true;
            Accept();
        };
    }

    public IReadOnlyList<ItemizadoRow> AcceptedRows { get; private set; } = [];

    private void OnAcceptClick(object sender, RoutedEventArgs e) => Accept();

    private void Accept()
    {
        if (!AcceptButton.IsEnabled)
            return;

        AcceptedRows = _rows.Where(r => !r.IsRejected).Select(r => r.ToRow()).ToList();
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void OnFixClick(object sender, RoutedEventArgs e)
    {
        foreach (var row in _rows.Where(r => r.IsRejected && string.IsNullOrWhiteSpace(r.Descripcion)))
            row.Descripcion = "(pendiente)";
        UpdateState();
        PreviewGrid.Items.Refresh();
    }

    private void UpdateState()
    {
        int rejected = _rows.Count(r => r.IsRejected);
        int warnings = _rows.Count(r => !r.IsRejected && r.RejectionReason != "");
        int valid = _rows.Count(r => !r.IsRejected && r.RejectionReason == "" && !r.EsTitulo);

        AcceptButton.Content = rejected > 0 ? $"Aceptar ({valid:N0} filas)" : "Aceptar";
        AcceptButton.IsEnabled = valid > 0;

        if (rejected > 0)
        {
            RejectedBanner.Style = (Style)FindResource("Dialog.Banner.Error");
            RejectedText.Foreground = (System.Windows.Media.Brush)FindResource("Brush.Red");
            RejectedText.Text = $"✗ {rejected} fila(s) rechazada(s) — descripción requerida. Edítelas o use Auto-corregir.";
            RejectedBanner.Visibility = Visibility.Visible;
        }
        else if (warnings > 0)
        {
            RejectedBanner.Style = (Style)FindResource("Dialog.Banner.Warning");
            RejectedText.Foreground = (System.Windows.Media.Brush)FindResource("Brush.Amber");
            RejectedText.Text = $"⚠ {warnings} fila(s) con advertencia(s)";
            RejectedBanner.Visibility = Visibility.Visible;
        }
        else
        {
            RejectedBanner.Visibility = Visibility.Collapsed;
        }

        bool hasFixable = _rows.Any(r => r.IsRejected && string.IsNullOrWhiteSpace(r.Descripcion));
        FixButton.Visibility = hasFixable ? Visibility.Visible : Visibility.Collapsed;
    }
}
