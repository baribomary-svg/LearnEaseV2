using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class TeachersResources : Form
    {
        public TeachersResources()
        {
            InitializeComponent();
            ResourceCatalogController.Configure(this);
            PortalRuntime.Attach(this);
        }
    }
}
