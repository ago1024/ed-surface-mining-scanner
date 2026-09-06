namespace ed_surface_mining_scanner.Dialogs;

/// <summary>Minimal single-line text prompt, used for renaming a POI.</summary>
public sealed class InputBoxForm : Form
{
    private readonly TextBox _textBox;

    public string Value => _textBox.Text;

    private InputBoxForm(string title, string label, string initialValue)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(340, 110);

        var lbl = new Label { Text = label, AutoSize = true, Location = new Point(12, 15) };
        _textBox = new TextBox { Text = initialValue, Location = new Point(12, 38), Width = 316 };
        _textBox.SelectAll();

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(172, 70), Width = 75 };
        var cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(253, 70), Width = 75 };

        Controls.Add(lbl);
        Controls.Add(_textBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    /// <summary>Shows the prompt modally; returns null if the user cancelled or entered nothing.</summary>
    public static string? Prompt(IWin32Window owner, string title, string label, string initialValue)
    {
        using var form = new InputBoxForm(title, label, initialValue);
        return form.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrWhiteSpace(form.Value)
            ? form.Value.Trim()
            : null;
    }
}
