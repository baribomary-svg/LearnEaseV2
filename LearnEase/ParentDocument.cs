using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class ParentDocument : Form
    {
        public ParentDocument()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
        }

        private void dgvParentSession_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            PortalRuntime.ViewDocumentDetails(this, dgvParentDocu, e.RowIndex);
        }
    }
}
