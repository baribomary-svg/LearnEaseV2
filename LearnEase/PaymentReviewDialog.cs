using System.Drawing;
using System.Windows.Forms;

namespace LearnEase;

internal sealed class PaymentReviewDialog : Form
{
    private readonly LearnEaseRecord invoice;
    private readonly IReadOnlyDictionary<string, string> details;

    public string? UpdatedStatus { get; private set; }

    public PaymentReviewDialog(LearnEaseRecord invoice)
    {
        this.invoice = invoice;
        details = AppServices.ParseDetails(invoice.Details);
        Text = "Review payment";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        MinimumSize = new Size(700, 500);
        ClientSize = new Size(820, 570);

        var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = LearnEaseTheme.Navy };
        header.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 10, 18, 8),
            Text = $"Payment review  ·  {invoice.Name}\nCheck the submitted details before changing the invoice status.",
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        });

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(22, 18, 22, 16),
            ColumnCount = 1,
            RowCount = 4
        };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

        var metricStrip = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = LearnEaseTheme.Canvas, Padding = new Padding(8) };
        for (var index = 0; index < 3; index++) metricStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        metricStrip.Controls.Add(Metric("INVOICE AMOUNT", $"₱{Amount():N2}"), 0, 0);
        metricStrip.Controls.Add(Metric("CURRENT STATUS", invoice.Status), 1, 0);
        metricStrip.Controls.Add(Metric("DUE DATE", AppServices.DetailValue(details, "Due", "Due date")), 2, 0);
        content.Controls.Add(metricStrip, 0, 0);

        var reference = AppServices.DetailValue(details, "Reference", "Payment reference", "Reference number");
        var proofFile = AppServices.DetailValue(details, "Payment proof file");
        var note = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(2, 10, 2, 8),
            Text = invoice.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                ? $"Reference: {reference}\nProof attachment: {proofFile}\nVerify the submitted information before approving."
                : "Await the parent's payment reference or proof of payment before verifying this invoice.",
            ForeColor = LearnEaseTheme.Text
        };
        content.Controls.Add(note, 0, 1);

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            ColumnHeadersHeight = 38,
            EnableHeadersVisualStyles = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = LearnEaseTheme.Navy,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                SelectionBackColor = LearnEaseTheme.Navy,
                SelectionForeColor = Color.White
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Font = new Font("Segoe UI", 9F),
                Padding = new Padding(8, 5, 6, 5),
                SelectionBackColor = Color.FromArgb(225, 237, 249),
                SelectionForeColor = LearnEaseTheme.Navy
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(245, 248, 252) }
        };
        grid.Columns.Add("field", "Invoice detail");
        grid.Columns.Add("value", "Value");
        grid.Columns[0].FillWeight = 35;
        grid.Columns[1].FillWeight = 65;
        AddDetail(grid, "Learner", "Learner", "Student");
        AddDetail(grid, "Program", "Program");
        AddDetail(grid, "Payment method", "Method", "Payment method");
        AddDetail(grid, "Submitted on", "Submitted", "Reference date");
        AddDetail(grid, "Proof attachment", proofFile);
        AddDetail(grid, "Invoice created", invoice.CreatedAt.ToString("MMM d, yyyy h:mm tt"));
        var description = AppServices.DetailValue(details, "Description", "Notes");
        AddDetail(grid, "Invoice notes", description == "—" ? invoice.Details.Split(';', StringSplitOptions.TrimEntries)[0] : description);
        content.Controls.Add(grid, 0, 2);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = Color.White
        };
        var cancel = new Button { Text = "Cancel", Width = 100, DialogResult = DialogResult.Cancel };
        actions.Controls.Add(cancel);
        if (invoice.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase))
        {
            if (proofFile != "—")
            {
                var openProof = new Button { Text = "Open proof", Width = 110 };
                openProof.Click += (_, _) =>
                {
                    try { AppServices.OpenPaymentProof(invoice.Id); }
                    catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException)
                    { MessageBox.Show(this, ex.Message, "Could not open payment proof", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };
                actions.Controls.Add(openProof);
            }
            var returnReference = new Button { Text = "Request correction", Width = 154 };
            returnReference.Click += (_, _) => SetDecision("Due");
            var verify = new Button { Text = "Verify & mark paid", Width = 160 };
            verify.Click += (_, _) => SetDecision("Paid");
            actions.Controls.Add(returnReference);
            actions.Controls.Add(verify);
        }
        content.Controls.Add(actions, 0, 3);

        Controls.Add(content);
        Controls.Add(header);
        CancelButton = cancel;
        LearnEaseTheme.StyleDialog(this);
        header.BackColor = LearnEaseTheme.Navy;
        var headerTitle = header.Controls.OfType<Label>().First();
        headerTitle.BackColor = Color.Transparent;
        headerTitle.ForeColor = Color.White;
        foreach (var card in metricStrip.Controls.OfType<Panel>())
        {
            var labels = card.Controls.OfType<Label>().OrderBy(label => label.Font.Size).ToArray();
            if (labels.Length >= 2)
            {
                labels[0].ForeColor = LearnEaseTheme.MutedText;
                labels[^1].ForeColor = LearnEaseTheme.Navy;
            }
        }
    }

    private Control Metric(string caption, string value)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(4) };
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(10, 4, 6, 0),
            Text = caption,
            ForeColor = LearnEaseTheme.MutedText,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold)
        });
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 0, 6, 4),
            Text = value,
            ForeColor = LearnEaseTheme.Navy,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        });
        return panel;
    }

    private decimal Amount() => decimal.TryParse(AppServices.DetailValue(details, "Amount", "Total"),
        System.Globalization.NumberStyles.Currency, System.Globalization.CultureInfo.InvariantCulture, out var amount) ? amount : 0m;

    private void AddDetail(DataGridView grid, string label, params string[] keys) =>
        grid.Rows.Add(label, AppServices.DetailValue(details, keys));

    private void AddDetail(DataGridView grid, string label, string value) => grid.Rows.Add(label, value);

    private void SetDecision(string status)
    {
        UpdatedStatus = status;
        DialogResult = DialogResult.OK;
        Close();
    }
}
