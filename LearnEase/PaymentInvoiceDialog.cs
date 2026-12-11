using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LearnEase;

internal sealed record PaymentInvoiceCandidate(string RecordId, string LearnerName, string ParentEmail, string ParentName, string ProgramName)
{
    public string DisplayName => $"{LearnerName} — {ProgramName} ({ParentName})";
}

internal sealed class PaymentInvoiceDialog : Form
{
    private readonly ComboBox learner = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown amount = new()
    {
        Dock = DockStyle.Fill,
        DecimalPlaces = 2,
        Minimum = 0.01m,
        Maximum = 999999999.99m,
        Value = 100m,
        ThousandsSeparator = true
    };
    private readonly TextBox description = new() { Dock = DockStyle.Fill, MaxLength = 200 };

    public PaymentInvoiceCandidate? SelectedLearner => learner.SelectedItem as PaymentInvoiceCandidate;
    public decimal Amount => amount.Value;
    public string Description => description.Text.Trim();

    public PaymentInvoiceDialog(IEnumerable<PaymentInvoiceCandidate> candidates)
    {
        Text = "Create payment invoice";
        Width = 560;
        Height = 300;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        learner.DisplayMember = nameof(PaymentInvoiceCandidate.DisplayName);
        learner.Items.AddRange(candidates.OrderBy(item => item.LearnerName, StringComparer.OrdinalIgnoreCase).Cast<object>().ToArray());
        if (learner.Items.Count > 0) learner.SelectedIndex = 0;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        AddField("Learner / parent", learner, 0);
        AddField("Amount (PHP)", amount, 1);
        AddField("Description", description, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var create = new Button { Text = "Create invoice", Width = 120 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        create.Click += (_, _) =>
        {
            if (SelectedLearner == null)
            {
                ThemedMessageBox.Show("Select an enrolled learner first.", "Invoice details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(Description))
            {
                ThemedMessageBox.Show("Enter a short description for this invoice.", "Invoice details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                description.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        };
        buttons.Controls.Add(create);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 1, 3);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = create;
        CancelButton = cancel;

        void AddField(string title, Control control, int row)
        {
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }
}