using MessageBox = LearnEase.ThemedMessageBox;

namespace LearnEase;

internal sealed class ForgotPasswordDialog : Form
{
    private readonly TextBox email = new() { Dock = DockStyle.Fill };
    private readonly TextBox phone = new() { Dock = DockStyle.Fill };
    private readonly TextBox password = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly TextBox confirmPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };

    public ForgotPasswordDialog()
    {
        Text = "Reset your LearnEase password";
        ClientSize = new Size(500, 420);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 7 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        for (var row = 1; row <= 4; row++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        var heading = new Label
        {
            Text = "Forgot your password?",
            Dock = DockStyle.Fill,
            Font = new Font("Bahnschrift", 17F, FontStyle.Bold),
            ForeColor = Color.Navy,
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(heading, 0, 0);
        layout.SetColumnSpan(heading, 2);
        var nextRow = 1;
        Add("Account email", email);
        Add("Registered phone", phone);
        Add("New password", password);
        Add("Confirm password", confirmPassword);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var reset = new Button { Text = "Reset password", Width = 120 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        reset.Click += Reset_Click;
        buttons.Controls.Add(reset);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);
        var note = new Label
        {
            Text = "No email or SMS is sent. Recovery works only when the email and phone match the account on file. If no phone is registered, ask an administrator to reset the account.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(65, 75, 92),
            AutoSize = false
        };
        layout.Controls.Add(note, 0, 5);
        layout.SetColumnSpan(note, 2);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = reset;
        CancelButton = cancel;

        void Add(string title, Control control)
        {
            var row = nextRow++;
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }

    private void Reset_Click(object? sender, EventArgs e)
    {
        if (password.Text != confirmPassword.Text)
        {
            MessageBox.Show("The new passwords do not match.", "Check your password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            confirmPassword.Focus();
            return;
        }

        try
        {
            if (!AppServices.ResetPasswordWithPhone(email.Text, phone.Text, password.Text, out var error))
            {
                MessageBox.Show(error, "Password not reset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("Your password has been changed. Sign in using your new password.", "Password reset complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Password reset unavailable", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
