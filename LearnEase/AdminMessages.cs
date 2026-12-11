using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminMessages : Form
    {
        public AdminMessages()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
            ConfigureInbox();
        }

        private void ConfigureInbox()
        {
            MessageCenterController.Configure(this);
        }

        private void guna2Panel2_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}
