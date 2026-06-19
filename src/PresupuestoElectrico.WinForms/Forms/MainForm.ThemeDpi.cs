using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ApplyThemeFromPreferences()
    {
        if (_prefs.DarkMode || string.Equals(_prefs.ThemeName, "Dark", StringComparison.OrdinalIgnoreCase))
            AppTheme.ApplyDarkMode();
        else if (_prefs.CorporateTheme?.Enabled == true || string.Equals(_prefs.ThemeName, "Corporate", StringComparison.OrdinalIgnoreCase))
            AppTheme.ApplyCorporateTheme(_prefs.CorporateTheme);
        else
            AppTheme.ApplyDefaultTheme();

        ClosedXmlExportStyler.ConfigureCorporateTheme(_prefs.CorporateTheme);
        BackColor = AppTheme.Bg;


        if (main != null && !main.IsDisposed)
        {
            main.BackColor = AppTheme.Bg;
            ApplyCurrentVisualTheme(main);
        }
    }

    private void SetDarkModePreference(bool enabled)
    {
        _prefs.DarkMode = enabled;
        _prefs.ThemeName = enabled ? "Dark" : "Default";
        ApplyThemeFromPreferences();
        UserPreferencesStore.Save(_prefs);
        RefreshChrome();
        RebuildCurrentPageAfterHistory();
        status.Text = enabled ? "Modo oscuro activado" : "Modo claro activado";
    }

    // Hist.: re-tematizador recursivo unificado.
    // - En modo claro es conservador (no altera superficies bien construidas): solo normaliza
    //   inputs/grillas y corrige texto negro accidental.
    // - En modo oscuro es la red de seguridad que captura colores claros "quemados"
    //   (Color.White y similares) que de otra forma quedarían blancos.
    // - Respeta el sidebar (tiene su propio tema) y conserva acentos (Navy/Blue/Green/Red/Amber).
    private void ApplyCurrentVisualTheme(Control root)
    {
        if (root == null || root.IsDisposed) return;
        bool dark = AppTheme.IsDarkMode;

        try
        {
            foreach (Control control in EnumerateVisualTree(root))
            {
                if (control == null || control.IsDisposed) continue;
                if (IsSidebarControl(control)) continue;

                switch (control)
                {
                    case DataGridView grid:
                        ApplyGridTheme(grid);
                        break;

                    case NumericUpDown:
                    case TextBox:
                    case MaskedTextBox:
                    case RichTextBox:
                    case ComboBox:
                    case ListBox:
                    case TreeView:
                        control.BackColor = AppTheme.PanelSoft;
                        control.ForeColor = AppTheme.TextDark;
                        break;

                    case CheckBox:
                    case RadioButton:
                        if (control.ForeColor == Color.Black || IsHardcodedDark(control.ForeColor))
                            control.ForeColor = AppTheme.TextDark;
                        if (dark && IsHardcodedLight(control.BackColor))
                            control.BackColor = AppTheme.Panel;
                        break;

                    case GroupBox groupBox:
                        if (groupBox.ForeColor == Color.Black || IsHardcodedDark(groupBox.ForeColor))
                            groupBox.ForeColor = AppTheme.TextDark;
                        if (dark && IsHardcodedLight(groupBox.BackColor))
                            groupBox.BackColor = AppTheme.Panel;
                        break;

                    case TabControl tabControl:
                        tabControl.BackColor = AppTheme.Panel;
                        tabControl.ForeColor = AppTheme.TextDark;
                        break;

                    case TabPage tabPage:
                        if (dark && IsHardcodedLight(tabPage.BackColor))
                            tabPage.BackColor = AppTheme.Panel;
                        tabPage.ForeColor = AppTheme.TextDark;
                        break;

                    case ToolStrip toolStrip: // cubre MenuStrip y StatusStrip
                        toolStrip.BackColor = AppTheme.Panel;
                        toolStrip.ForeColor = AppTheme.TextDark;
                        foreach (ToolStripItem item in toolStrip.Items)
                        {
                            item.BackColor = AppTheme.Panel;
                            item.ForeColor = AppTheme.TextDark;
                        }
                        break;

                    case Button button:
                        if (IsHardcodedLight(button.BackColor)) button.BackColor = AppTheme.PanelSoft;
                        if (button.ForeColor == Color.Black || IsHardcodedDark(button.ForeColor)) button.ForeColor = AppTheme.TextDark;
                        button.FlatAppearance.BorderColor = AppTheme.BorderSoft;
                        break;

                    case Label label:
                        if (label.ForeColor == Color.Black || IsHardcodedDark(label.ForeColor))
                            label.ForeColor = AppTheme.TextDark;
                        if (dark && IsHardcodedLight(label.BackColor))
                            label.BackColor = AppTheme.Panel;
                        break;

                    case SplitContainer splitContainer:
                        splitContainer.BackColor = AppTheme.Border;
                        if (dark && IsHardcodedLight(splitContainer.Panel1.BackColor)) splitContainer.Panel1.BackColor = AppTheme.Panel;
                        if (dark && IsHardcodedLight(splitContainer.Panel2.BackColor)) splitContainer.Panel2.BackColor = AppTheme.Panel;
                        break;

                    // Panel cubre TableLayoutPanel, FlowLayoutPanel, SplitterPanel y los Panel
                    // personalizados (SmoothPanel, etc.).
                    case Panel:
                    case UserControl:
                        if (dark && IsHardcodedLight(control.BackColor) && control.BackColor != AppTheme.SidebarDark)
                            control.BackColor = AppTheme.Panel;
                        break;
                }
            }
        }
        catch
        {
        }
    }

    private static bool IsSidebarControl(Control control)
    {
        Control? current = control;
        while (current != null)
        {
            if (string.Equals(current.Name, "sidebar", StringComparison.OrdinalIgnoreCase)) return true;
            if (current.BackColor == AppTheme.SidebarDark) return true;
            current = current.Parent;
        }
        return false;
    }

    private static bool IsHardcodedLight(Color color)
    {
        if (color == Color.Transparent || color == Color.Empty) return false;
        return color == AppTheme.Panel
            || color == Color.FromArgb(250, 252, 255)
            || color == Color.FromArgb(248, 250, 253)
            || color == Color.FromArgb(245, 247, 251)
            || color == Color.FromArgb(240, 244, 249)
            || (color.R > 235 && color.G > 235 && color.B > 235);
    }

    private static bool IsHardcodedDark(Color color)
    {
        if (color == Color.Empty || color == Color.Transparent) return false;
        return color == AppTheme.Navy
            || color == Color.FromArgb(5, 35, 75)
            || color == Color.FromArgb(18, 54, 105)
            || color == Color.FromArgb(15, 28, 50)
            || color == Color.FromArgb(18, 32, 56)
            || (color.R < 45 && color.G < 55 && color.B < 80);
    }

    private void ApplyGridTheme(DataGridView grid)
    {
        AppTheme.ApplyProfessionalGridTheme(grid);
    }

    private static System.Collections.Generic.IEnumerable<Control> EnumerateVisualTree(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
        foreach (Control nested in EnumerateVisualTree(child))
            yield return nested;
    }
}
