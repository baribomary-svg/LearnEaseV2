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
    private readonly ComboBox category = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown amount = new()
    {
        Dock = DockStyle.Fill,
        DecimalPlaces = 2,
        Minimum = 0m,
        Maximum = 999999999.99m,
        Value = 0m,
        ThousandsSeparator = true
    };
    private readonly TextBox description = new() { Dock = DockStyle.Fill, MaxLength = 200, PlaceholderText = "e.g. Replacement learning materials" };

    public PaymentInvoiceCandidate? SelectedLearner => learner.SelectedItem as PaymentInvoiceCandidate;
    public string Category => category.SelectedItem?.ToString() ?? "";
    public decimal Amount => amount.Value;
    public string Description => description.Text.Trim();

    public PaymentInvoiceDialog(IEnumerable<PaymentInvoiceCandidate> candidates)
    {
        Text = "Create additional learner charge";
        Width = 600;
        Height = 400;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        learner.DisplayMember = nameof(PaymentInvoiceCandidate.DisplayName);
        learner.Items.AddRange(candidates.OrderBy(item => item.LearnerName, StringComparer.OrdinalIgnoreCase).Cast<object>().ToArray());
        if (learner.Items.Count > 0) learner.SelectedIndex = 0;
        category.Items.AddRange(new object[] { "Materials", "Assessment", "Registration", "Other" });
        category.SelectedIndex = 0;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var note = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = LearnEaseTheme.Navy,
            Text = "Enrollment invoices are already created during approval. This is a separate optional charge for an enrolled learner.",
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(note, 0, 0);
        layout.SetColumnSpan(note, 2);
        AddField("Enrolled learner", learner, 1);
        AddField("Additional charge type", category, 2);
        AddField("Additional amount (PHP)", amount, 3);
        AddField("Reason / description", description, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var create = new Button { Text = "Create charge", Width = 120 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        create.Click += (_, _) =>
        {
            if (SelectedLearner == null)
            {
                ThemedMessageBox.Show("Select an enrolled learner first.", "Invoice details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(Category))
            {
                ThemedMessageBox.Show("Choose the category for this additional charge.", "Invoice category required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                category.Focus();
                return;
            }
            if (Amount <= 0m)
            {
                ThemedMessageBox.Show("Enter the agreed additional amount, greater than zero.", "Invoice amount required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                amount.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(Description))
            {
                ThemedMessageBox.Show("Enter a clear reason for this additional invoice.", "Invoice details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                description.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        };
        buttons.Controls.Add(create);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 1, 5);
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