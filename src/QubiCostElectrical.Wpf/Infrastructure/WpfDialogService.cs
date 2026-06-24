using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace QubiCostElectrical.Wpf.Infrastructure;

public enum ThreeWayResult { Save, Discard, Cancel }

public static class WpfDialogService
{
  public static string? PromptText(string title, string label, string defaultValue = "")
  {
    var win = new Window
    {
      Title = title, Width = 400, Height = 150,
      WindowStartupLocation = WindowStartupLocation.CenterOwner,
      ResizeMode = ResizeMode.NoResize,
      ShowInTaskbar = false,
    };
    if (Application.Current?.MainWindow != null)
      win.Owner = Application.Current.MainWindow;

    var tb = new TextBox { Text = defaultValue, Margin = new Thickness(8, 4, 8, 4), SelectionStart = 0, SelectionLength = defaultValue.Length };
    var ok = new Button { Content = "Aceptar", IsDefault = true, Width = 90, Margin = new Thickness(0, 0, 8, 0) };
    var cancel = new Button { Content = "Cancelar", IsCancel = true, Width = 90 };

    string? result = null;
    ok.Click += (_, _) => { result = tb.Text; win.DialogResult = true; };
    cancel.Click += (_, _) => win.DialogResult = false;

    var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8) };
    btnRow.Children.Add(ok); btnRow.Children.Add(cancel);

    var panel = new StackPanel { Margin = new Thickness(8) };
    panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4) });
    panel.Children.Add(tb);
    panel.Children.Add(btnRow);

    win.Content = panel;
    win.Loaded += (_, _) => { tb.Focus(); tb.SelectAll(); };
    return win.ShowDialog() == true ? result : null;
  }

  public static bool Confirm(string title, string message, bool isWarning = false)
  {
    var icon = isWarning ? MessageBoxImage.Warning : MessageBoxImage.Question;
    var result = MessageBox.Show(message, title, MessageBoxButton.YesNo, icon);
    return result == MessageBoxResult.Yes;
  }

  public static void Warning(string title, string message) =>
      MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

  public static void Info(string title, string message) =>
      MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

  public static void Error(string title, string message) =>
      MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

  public static string? PromptSaveFile(string defaultName)
  {
    var dialog = new Microsoft.Win32.SaveFileDialog
    {
      Filter = "Proyecto de Qubi Cost Electrical (*.qce)|*.qce|Proyecto heredado (*.pepro)|*.pepro|SQLite (*.db)|*.db|JSON (*.json)|*.json",
      FileName = defaultName,
      AddExtension = true,
      DefaultExt = ".qce"
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  public static ThreeWayResult ConfirmSaveDiscardCancel(string title, string message)
  {
    var win = new Window
    {
      Title = title,
      Width = 460,
      SizeToContent = SizeToContent.Height,
      WindowStartupLocation = WindowStartupLocation.CenterOwner,
      ResizeMode = ResizeMode.NoResize,
      ShowInTaskbar = false,
      Background = Brushes.White,
      FontFamily = new FontFamily("Segoe UI")
    };
    if (Application.Current?.MainWindow != null)
      win.Owner = Application.Current.MainWindow;

    var icon = new Border
    {
      Width = 32,
      Height = 32,
      CornerRadius = new CornerRadius(16),
      Background = new SolidColorBrush(Color.FromRgb(254, 242, 242)),
      Child = new TextBlock
      {
        Text = "!",
        FontSize = 18,
        FontWeight = FontWeights.Bold,
        Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38)),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
      }
    };

    var messageBlock = new TextBlock
    {
      Text = message,
      TextWrapping = TextWrapping.Wrap,
      FontSize = 11,
      Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
    };

    var saveButton = new Button { Content = "Guardar", Width = 96, Height = 30, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
    var discardButton = new Button { Content = "Descartar", Width = 96, Height = 30, Margin = new Thickness(0, 0, 8, 0) };
    var cancelButton = new Button { Content = "Cancelar", Width = 96, Height = 30, IsCancel = true };

    ThreeWayResult result = ThreeWayResult.Cancel;
    saveButton.Click += (_, _) => { result = ThreeWayResult.Save; win.DialogResult = true; };
    discardButton.Click += (_, _) => { result = ThreeWayResult.Discard; win.DialogResult = true; };
    cancelButton.Click += (_, _) => { result = ThreeWayResult.Cancel; win.DialogResult = false; };

    var buttons = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      HorizontalAlignment = HorizontalAlignment.Right,
      Margin = new Thickness(0, 18, 0, 0)
    };
    buttons.Children.Add(saveButton);
    buttons.Children.Add(discardButton);
    buttons.Children.Add(cancelButton);

    var textColumn = new StackPanel();
    textColumn.Children.Add(messageBlock);
    textColumn.Children.Add(buttons);

    var row = new DockPanel { Margin = new Thickness(22, 20, 22, 18), LastChildFill = true };
    DockPanel.SetDock(icon, Dock.Left);
    icon.Margin = new Thickness(0, 0, 14, 0);
    row.Children.Add(icon);
    row.Children.Add(textColumn);

    win.Content = row;
    win.Loaded += (_, _) => saveButton.Focus();
    win.ShowDialog();
    return result;
  }

  public static string? PromptOpenFile()
  {
    var dialog = new Microsoft.Win32.OpenFileDialog
    {
      Filter = "Archivos de Qubi Cost Electrical (*.qce;*.pepro)|*.qce;*.pepro|Proyectos actuales (*.qce)|*.qce|Proyectos heredados (*.pepro)|*.pepro|Todos los archivos (*.*)|*.*"
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  public static string? PromptOpenDocument()
  {
    var dialog = new Microsoft.Win32.OpenFileDialog
    {
      Filter = "Documentos|*.pdf;*.dwg;*.dxf;*.doc;*.docx;*|*.*"
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  public static string? PromptOpenExcel()
  {
    var dialog = new Microsoft.Win32.OpenFileDialog
    {
      Filter = "Excel (*.xlsx;*.xls)|*.xlsx;*.xls|Todos|*.*"
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  public static string? PromptOpenJson(string title = "Abrir archivo JSON")
  {
    var dialog = new Microsoft.Win32.OpenFileDialog
    {
      Title = title,
      Filter = "Biblioteca JSON (*.json)|*.json|Todos los archivos (*.*)|*.*"
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  public static string? PromptSaveJson(string defaultName)
  {
    var dialog = new Microsoft.Win32.SaveFileDialog
    {
      Title = "Guardar biblioteca JSON",
      Filter = "Biblioteca JSON (*.json)|*.json",
      FileName = defaultName,
      AddExtension = true,
      DefaultExt = ".json",
      OverwritePrompt = true
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }
}
