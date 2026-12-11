using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class ParentBilling : Form
    {
        public ParentBilling()
        {
            InitializeComponent();
            PortalRuntime.Attach(this);
        }

        private void dgvParentBilling_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || dgvParentBilling.Columns[e.ColumnIndex].Name != "Action") return;

            var row = dgvParentBilling.Rows[e.RowIndex];
            if (!string.Equals(row.Cells[e.ColumnIndex].Value?.ToString(), "Submit reference", StringComparison.OrdinalIgnoreCase) ||
                row.Tag is not string recordId) return;

            using var dialog = new RecordDialog("Payment reference number", "Optional transaction notes");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                if (!AppServices.SubmitPaymentReference(recordId, dialog.RecordName, out var error, dialog.RecordDetails))
                {
                    ThemedMessageBox.Show(error, "Payment reference not saved", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                PortalRuntime.Refresh(this);
                ThemedMessageBox.Show("Your payment reference was submitted for verification.", "Payment submitted", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (IOException ex)
            {
                ThemedMessageBox.Show($"The payment reference could not be saved: {ex.Message}", "Payment reference not saved", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (UnauthorizedAccessException ex)
            {
                ThemedMessageBox.Show($"LearnEase cannot save the payment reference on this device: {ex.Message}", "Payment reference not saved", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException ex)
            {
                ThemedMessageBox.Show($"The payment reference could not be saved: {ex.Message}", "Payment reference not saved", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
