using MessageBox = LearnEase.ThemedMessageBox;

namespace LearnEase;

internal sealed class AdminResetPasswordDialog : Form
{
    private readonly ComboBox account = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox administratorPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly TextBox newPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly TextBox confirmPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };

    public AdminResetPasswordDialog(IReadOnlyCollection<LearnEaseUser> users)
    {
        Text = "Reset an account password";
        ClientSize = new Size(520, 360);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        account.DisplayMember = nameof(LearnEaseUser.Email);
        account.Items.AddRange(users.Cast<object>().ToArray());
        if (account.Items.Count > 0) account.SelectedIndex = 0;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        for (var row = 1; row <= 4; row++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        var warning = new Label
        {
            Text = "Set a temporary password and share it with the account holder through a private, trusted channel. The administrator password is required to confirm this action.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(65, 75, 92)
        };
        layout.Controls.Add(warning, 0, 0);
        layout.SetColumnSpan(warning, 2);
        var nextRow = 1;
        Add("Account email", account);
        Add("Your admin password", administratorPassword);
        Add("New password", newPassword);
        Add("Confirm password", confirmPassword);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var reset = new Button { Text = "Reset password", Width = 120, Enabled = users.Count > 0 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        reset.Click += Reset_Click;
        buttons.Controls.Add(reset);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 2);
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
        if (account.SelectedItem is not LearnEaseUser selected)
        {
            MessageBox.Show("Select an account to reset.", "Password not reset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (newPassword.Text != confirmPassword.Text)
        {
            MessageBox.Show("The new passwords do not match.", "Check the password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            confirmPassword.Focus();
            return;
        }
        if (MessageBox.Show($"Reset the password for {selected.Email}?", "Confirm password reset", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            if (!AppServices.AdminResetAccountPassword(administratorPassword.Text, selected.Email, newPassword.Text, out var error))
            {
                MessageBox.Show(error, "Password not reset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("The password has been reset. Share it with the account holder through a private, trusted channel.", "Password reset complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Password reset unavailable", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
