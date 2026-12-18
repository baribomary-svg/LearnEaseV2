using MessageBox = LearnEase.ThemedMessageBox;

namespace LearnEase;

public partial class ParentSignUpDialog : Form
{
    public string Email => email.Text.Trim();

    public ParentSignUpDialog()
    {
        InitializeComponent();
        phone.MaxLength = 11;
        phone.PlaceholderText = "09XXXXXXXXX";
        phone.AccessibleName = "Mobile number, 11 digits starting with 09";
        phone.AccessibleDescription = "Use the format 09XXXXXXXXX with digits only.";
        password.PlaceholderText = "At least 10 characters, upper/lowercase and a number";
        password.AccessibleDescription = "At least 10 characters, including uppercase, lowercase, and a number.";
        confirmPassword.PlaceholderText = "Re-enter your password";
        phone.KeyPress += Phone_KeyPress;
        showPassword.CheckedChanged += ShowPassword_CheckedChanged;
        createAccountButton.Click += CreateAccount_Click;
    }

    private void Phone_KeyPress(object? sender, KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
    }

    private void ShowPassword_CheckedChanged(object? sender, EventArgs e)
    {
        password.UseSystemPasswordChar = !showPassword.Checked;
        confirmPassword.UseSystemPasswordChar = !showPassword.Checked;
    }

    private void BackToSignInLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void CreateAccount_Click(object? sender, EventArgs e)
    {
        try
        {
            if (!AppServices.RegisterParent(fullName.Text, email.Text, phone.Text, password.Text, confirmPassword.Text, out var error))
            {
                MessageBox.Show(error, "Check your details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (TypeInitializationException ex)
        {
            var cause = ex.InnerException ?? ex;
            MessageBox.Show($"LearnEase could not initialize its SQL database. No database data was deleted.\n\n{cause.Message}",
                "LearnEase database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Database sign-up failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (IOException ex)
        {
            MessageBox.Show($"Your account could not be saved: {ex.Message}", "Sign-up failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show($"LearnEase cannot save account data to this device: {ex.Message}", "Sign-up failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
