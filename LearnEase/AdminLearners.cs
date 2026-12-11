using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminLearners : Form
    {
        public AdminLearners()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
            ConfigureStatusCard(lblNumIncomplete, label18, "Incomplete");
            ConfigureStatusCard(lblNumInReview, label19, "In Review");
            ConfigureStatusCard(lblNumOfChangesRequested, label21, "Changes Requested");
            ConfigureStatusCard(lblNumOfConfirmed, label23, "Confirmed / Enrolled");
        }

        private void ConfigureStatusCard(Control count, Control title, string status)
        {
            foreach (var control in new[] { count, title })
            {
                control.Cursor = Cursors.Hand;
                control.Click += (_, _) =>
                {
                    guna2ComboBox2.SelectedItem = status;
                    guna2TextBox1.Clear();
                    PortalRuntime.Refresh(this);
                };
            }
        }

        private void label17_Click(object sender, EventArgs e)
        {

        }

        private void label22_Click(object sender, EventArgs e)
        {

        }
    }
}
