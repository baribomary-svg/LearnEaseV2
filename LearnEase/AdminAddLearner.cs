using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminAddLearner : Form
    {
        public AdminAddLearner()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
        }
    }
}
