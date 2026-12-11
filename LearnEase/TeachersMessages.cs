using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class TeachersMessages : Form
    {
        public TeachersMessages()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
            MessageCenterController.Configure(this);
        }
    }
}
