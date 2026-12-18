using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminOverview : Form
    {
        public AdminOverview()
        {
            InitializeComponent();
            dgvEnrollesByLearningProgram.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvEnrollesByLearningProgram.Location = new Point(20, 96);
            dgvEnrollesByLearningProgram.Size = new Size(guna2Panel9.ClientSize.Width - 40, guna2Panel9.ClientSize.Height - 112);
            PortalRuntime.Attach(this);
        }

        private void btnParentBilling_Click(object sender, EventArgs e)
        {

        }

        private void label64_Click(object sender, EventArgs e)
        {

        }

        private void label19_Click(object sender, EventArgs e)
        {

        }

        private void label25_Click(object sender, EventArgs e)
        {
        
        }
    }
}
