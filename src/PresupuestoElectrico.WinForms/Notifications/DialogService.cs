using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class DialogService : IDialogService
{
    private readonly IWin32Window _owner;

    public DialogService(IWin32Window owner)
    {
        _owner = owner;
    }

    public bool Confirm(string title, string message)
    {
        return MessageBox.Show(_owner, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    public void ShowError(string title, string message)
    {
        MessageBox.Show(_owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    public void ShowInfo(string title, string message)
    {
        MessageBox.Show(_owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public string? Prompt(string title, string message, string defaultValue = "")
    {
        using var dialog = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Width = 400,
            Height = 150
        };

        var label = new Label { Text = message, Left = 12, Top = 12, Width = 360 };
        var input = new TextBox { Text = defaultValue, Left = 12, Top = 36, Width = 360 };
        var ok = new Button { Text = "Aceptar", Left = 216, Top = 70, Width = 75, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Cancelar", Left = 297, Top = 70, Width = 75, DialogResult = DialogResult.Cancel };

        dialog.Controls.AddRange(new Control[] { label, input, ok, cancel });
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;

        return dialog.ShowDialog(_owner) == DialogResult.OK ? input.Text : null;
    }
}
