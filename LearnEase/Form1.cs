using MessageBox = LearnEase.ThemedMessageBox;

namespace LearnEase
{
    public partial class Form1 : Form
    {
        private string selectedRole = "Parent";
        private bool _portalOpened;

        public Form1()
        {
            InitializeComponent();
            FormClosed += (_, _) =>
            {
                if (!_portalOpened) Application.ExitThread();
            };
            Shown += (_, _) => RestoreRememberedSession();
            btnParent.Click += (_, _) => SelectRole("Parent");
            btnTeacher.Click += (_, _) => SelectRole("Teacher");
            btnAdmin.Click += (_, _) => SelectRole("Admin");
            guna2Button1.Click += Login_Click;
            linkLabel1.LinkClicked += (_, _) =>
            {
                using var dialog = new ForgotPasswordDialog();
                dialog.ShowDialog(this);
            };
            var signUpButton = new Guna.UI2.WinForms.Guna2Button
            {
                Name = "btnParentSignUp",
                BorderRadius = 10,
                BorderThickness = 1,
                FillColor = Color.White,
                ForeColor = Color.Navy,
                Font = new Font("Bahnschrift", 12F, FontStyle.Regular),
                Text = "Sign up as a Parent",
                Location = new Point(39, 663),
                Size = new Size(687, 52),
                Cursor = Cursors.Hand
            };
            signUpButton.Click += ParentSignUp_Click;
            guna2Panel2.Controls.Add(signUpButton);
            signUpButton.BringToFront();
            checkBox1.CheckedChanged += (_, _) => txtPassword.UseSystemPasswordChar = !checkBox1.Checked;
            txtPassword.UseSystemPasswordChar = true;
        }

        private void SelectRole(string role)
        {
            selectedRole = role;
            btnParent.FillColor = role == "Parent" ? Color.Navy : Color.White;
            btnParent.ForeColor = role == "Parent" ? Color.White : Color.Black;
            btnTeacher.FillColor = role == "Teacher" ? Color.Navy : Color.White;
            btnTeacher.ForeColor = role == "Teacher" ? Color.White : Color.Black;
            btnAdmin.FillColor = role == "Admin" ? Color.Navy : Color.White;
            btnAdmin.ForeColor = role == "Admin" ? Color.White : Color.Black;
        }

        private void ParentSignUp_Click(object? sender, EventArgs e)
        {
            SelectRole("Parent");
            using var dialog = new ParentSignUpDialog();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            txtEmail.Text = dialog.Email;
            txtPassword.Clear();
            SelectRole("Parent");
            MessageBox.Show("Your parent account is ready. Sign in to continue; you can submit a learner enrollment after signing in.",
                "Account created", MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtPassword.Focus();
        }

        private void Login_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtEmail.Text) || string.IsNullOrWhiteSpace(txtPassword.Text))
            {
                MessageBox.Show("Enter your email address and password.", "Login", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                if (!AppServices.SignIn(txtEmail.Text, txtPassword.Text, selectedRole, out var message))
                {
                    MessageBox.Show(message, "Login failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            catch (TypeInitializationException ex)
            {
                var cause = ex.InnerException ?? ex;
                MessageBox.Show($"LearnEase could not initialize its SQL database. No database data was deleted.\n\n{cause.Message}",
                    "LearnEase database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "LearnEase database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            catch (IOException ex)
            {
                MessageBox.Show(ex.Message, "LearnEase could not access data", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "LearnEase could not access data", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            try
            {
                AppServices.SaveRememberedSession();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                MessageBox.Show($"You are signed in, but this device could not save the session for next time.\n\n{ex.Message}",
                    "Session not remembered", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            OpenSignedInPortal(selectedRole);
        }

        private void RestoreRememberedSession()
        {
            try
            {
                if (AppServices.TryRestoreRememberedSession(out var role))
                    OpenSignedInPortal(role);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Data.SqlClient.SqlException)
            {
                MessageBox.Show($"LearnEase could not restore the saved session. Please sign in normally.\n\n{ex.Message}",
                    "Session restore unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenSignedInPortal(string role)
        {
            selectedRole = role;
            SelectRole(role);
            Form destination = role switch
            {
                "Admin" => new AdminOverview(),
                "Teacher" => new TeacherOverview(),
                _ => new ParentOverview()
            };
            destination.StartPosition = FormStartPosition.CenterScreen;
            destination.Show();
            _portalOpened = true;
            Close();
        }
    }
}
