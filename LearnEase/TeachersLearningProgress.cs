using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class TeachersLearningProgress : Form
    {
        public TeachersLearningProgress()
        {
            InitializeComponent();
            ProgressHistoryController.Configure(this);
            PortalRuntime.Attach(this);
        }

        private void label37_Click(object sender, EventArgs e)
        {

        }

        private void guna2Separator2_Click(object sender, EventArgs e)
        {

        }
    }
}
