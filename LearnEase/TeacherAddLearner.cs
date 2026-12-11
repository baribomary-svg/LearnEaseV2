using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class TeacherAddLearner : Form
    {
        public TeacherAddLearner()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
        }

        private void TeacherAddLearner_Load(object sender, EventArgs e)
        {

        }
    }
}
