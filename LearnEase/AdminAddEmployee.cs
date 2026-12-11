using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminAddEmployee : Form
    {
        public AdminAddEmployee()
        {
            InitializeComponent();
            ConfigureAccountFields();
            PortalRuntime.Attach(this);
        }

        private void ConfigureAccountFields()
        {
            ClientSize = new Size(456, 505);

            var passwordLabel = new Label
            {
                Text = "Temporary password (8+ characters)",
                AutoSize = true,
                Font = new Font("Bahnschrift SemiCondensed", 12F),
                ForeColor = Color.MidnightBlue,
                Location = new Point(32, 249)
            };
            var passwordInput = new Guna.UI2.WinForms.Guna2TextBox
            {
                Name = "txtEmployeePassword",
                PlaceholderText = "Set an initial password for this staff account",
                UseSystemPasswordChar = true,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(32, 277),
                Size = new Size(391, 29),
                TabIndex = 66
            };

            label3.Location = new Point(32, 325);
            guna2ComboBox1.Location = new Point(31, 353);
            guna2Button3.Location = new Point(115, 425);
            guna2Button4.Location = new Point(253, 425);
            Controls.Add(passwordLabel);
            Controls.Add(passwordInput);
            passwordLabel.BringToFront();
            passwordInput.BringToFront();
        }

        private void guna2ComboBox1_SelectedIndexChanged(object sender, EventArgs e)
        {

        }
    }
}
