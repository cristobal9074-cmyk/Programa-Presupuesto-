using System.Windows;
using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Infrastructure;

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
      Filter = "Proyecto Presupuesto Eléctrico (*.pepro)|*.pepro|SQLite (*.db)|*.db|JSON (*.json)|*.json",
      FileName = defaultName,
      AddExtension = true,
      DefaultExt = ".pepro"
    };
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  public static string? PromptOpenFile()
  {
    var dialog = new Microsoft.Win32.OpenFileDialog
    {
      Filter = "Proyecto (*.pepro;*.db;*.json)|*.pepro;*.db;*.json|Todos|*.*"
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
}
