using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class Prrograms : Form
    {
        public Prrograms()
        {
            InitializeComponent();
            ProgramCatalogController.Configure(this);
            PortalRuntime.Attach(this);
        }

        private void label25_Click(object sender, EventArgs e)
        {

        }

        private void guna2Panel4_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}
