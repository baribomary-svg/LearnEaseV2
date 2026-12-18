using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminReports : Form
    {
        private readonly PaymentStatusChart paymentStatusChart = new();
        private readonly Label reportSessionsValue = new();
        private readonly Label reportProgressValue = new();
        private readonly Label reportUpcomingValue = new();
        private readonly Label reportAverageValue = new();
        private readonly Label reportBalanceValue = new();

        public AdminReports()
        {
            InitializeComponent();
            ConfigureReportVisuals();
            PortalRuntime.Attach(this);
        }

        internal void UpdatePaymentStatusChart(IEnumerable<LearnEaseRecord> payments)
        {
            var records = payments.ToArray();
            paymentStatusChart.SetValues(
                ("Paid", records.Count(record => record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)), Color.SeaGreen),
                ("Due", records.Count(record => record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase)), Color.RoyalBlue),
                ("Overdue", records.Count(record => record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)), Color.IndianRed),
                ("Submitted", records.Count(record => record.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase)), Color.DarkOrange));
        }

        private void ConfigureReportVisuals()
        {
            const int tableWidth = 900;
            const int reportHeight = 386;
            var summary = new Panel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                Location = new Point(17, 82),
                Name = "pnlReportActivitySummary",
                Size = new Size(1470, 62)
            };
            AddSummaryMetric(summary, reportSessionsValue, "Sessions recorded", 12);
            AddSummaryMetric(summary, reportProgressValue, "Progress updates", 306);
            AddSummaryMetric(summary, reportUpcomingValue, "Upcoming sessions", 600);
            AddSummaryMetric(summary, reportAverageValue, "Average goal progress", 894);
            AddSummaryMetric(summary, reportBalanceValue, "Outstanding balance", 1188);
            guna2Panel9.Controls.Add(summary);

            dgvAdminReports.Columns.Clear();
            dgvAdminReports.Columns.Add(new DataGridViewTextBoxColumn { Name = "learner", HeaderText = "Learner", FillWeight = 22 });
            dgvAdminReports.Columns.Add(new DataGridViewTextBoxColumn { Name = "program", HeaderText = "Program", FillWeight = 19 });
            dgvAdminReports.Columns.Add(new DataGridViewTextBoxColumn { Name = "sessions", HeaderText = "Sessions", FillWeight = 13 });
            dgvAdminReports.Columns.Add(new DataGridViewTextBoxColumn { Name = "progress", HeaderText = "Avg. progress", FillWeight = 15 });
            dgvAdminReports.Columns.Add(new DataGridViewTextBoxColumn { Name = "paid", HeaderText = "Paid", FillWeight = 15 });
            dgvAdminReports.Columns.Add(new DataGridViewTextBoxColumn { Name = "balance", HeaderText = "Outstanding", FillWeight = 16 });
            dgvAdminReports.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvAdminReports.Dock = DockStyle.Fill;
            dgvAdminReports.RowHeadersVisible = false;
            dgvAdminReports.ReadOnly = true;
            dgvAdminReports.AllowUserToAddRows = false;
            dgvAdminReports.AllowUserToResizeRows = false;

            var tableHost = new Panel
            {
                BackColor = Color.White,
                Location = new Point(17, 154),
                Name = "pnlReportCollectionsTable",
                Size = new Size(tableWidth, reportHeight),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left
            };
            guna2Panel9.Controls.Remove(dgvAdminReports);
            tableHost.Controls.Add(dgvAdminReports);
            guna2Panel9.Controls.Add(tableHost);

            paymentStatusChart.Location = new Point(940, 154);
            paymentStatusChart.Name = "paymentStatusChart";
            paymentStatusChart.Size = new Size(546, reportHeight);
            paymentStatusChart.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            paymentStatusChart.AccessibleName = "Bar chart showing invoice counts by payment status";
            guna2Panel9.Controls.Add(paymentStatusChart);
            SetControlText(guna2Panel9, "label34", "Learner finance and activity");
            SetControlText(guna2Panel9, "label33", "Enrolled learners, their programs, session volume, progress, and payment position.");
        }

        private static void AddSummaryMetric(Control host, Label value, string caption, int left)
        {
            value.AutoSize = true;
            value.Font = new Font("Segoe UI", 17F, FontStyle.Bold);
            value.ForeColor = LearnEaseTheme.Navy;
            value.Location = new Point(left, 4);
            value.Text = "0";
            var title = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = LearnEaseTheme.MutedText,
                Location = new Point(left, 36),
                Text = caption
            };
            host.Controls.Add(value);
            host.Controls.Add(title);
        }

        internal void UpdateReportSummary(int sessionCount, int progressCount, int upcomingSessionCount, string averageProgress, decimal outstandingBalance)
        {
            reportSessionsValue.Text = sessionCount.ToString("N0");
            reportProgressValue.Text = progressCount.ToString("N0");
            reportUpcomingValue.Text = upcomingSessionCount.ToString("N0");
            reportAverageValue.Text = averageProgress;
            reportBalanceValue.Text = $"₱{outstandingBalance:N2}";
        }

        internal void UpdateLearnerReport(IEnumerable<(string Learner, string Program, int Sessions, string Progress, decimal Paid, decimal Balance)> rows)
        {
            dgvAdminReports.Rows.Clear();
            foreach (var row in rows)
                dgvAdminReports.Rows.Add(row.Learner, row.Program, row.Sessions, row.Progress,
                    $"₱{row.Paid:N2}", $"₱{row.Balance:N2}");
        }

        private static void SetControlText(Control parent, string name, string text)
        {
            var control = parent.Controls.Find(name, true).FirstOrDefault();
            if (control != null) control.Text = text;
        }

        private void AdminEnrolledlearners_Click(object sender, EventArgs e)
        {
            var learners = AppServices.GetRecords("Learners")
                .Where(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) ||
                    record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase))
                .OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (learners.Length == 0)
            {
                ThemedMessageBox.Show("There are no enrolled learners to display.", "Enrolled learners", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dialog = new Form
            {
                Text = "Enrolled learners",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(900, 480),
                MinimizeBox = false,
                MaximizeBox = true
            };
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            grid.Columns.Add("learnerName", "Learner");
            grid.Columns.Add("details", "Enrollment details");
            grid.Columns.Add("status", "Status");
            grid.Columns.Add("registered", "Registered");
            foreach (var learner in learners)
                grid.Rows.Add(learner.Name, learner.Details, learner.Status, learner.CreatedAt.ToString("d"));
            dialog.Controls.Add(grid);
            LearnEaseTheme.StyleDialog(dialog);
            dialog.ShowDialog(this);
        }

        private void AdminReports_Load(object sender, EventArgs e)
        {

        }

        private void label37_Click(object sender, EventArgs e)
        {

        }

        private void panel2_Paint(object sender, PaintEventArgs e)
        {

        }

        private void guna2Panel9_Paint(object sender, PaintEventArgs e)
        {

        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void guna2Panel3_Paint(object sender, PaintEventArgs e)
        {

        }

        private sealed class PaymentStatusChart : Control
        {
            private (string Label, int Value, Color Color)[] values = Array.Empty<(string, int, Color)>();

            public PaymentStatusChart()
            {
                BackColor = Color.White;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            public void SetValues(params (string Label, int Value, Color Color)[] nextValues)
            {
                values = nextValues;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.Clear(BackColor);
                using var titleFont = new Font("Bahnschrift", 13F, FontStyle.Bold);
                using var labelFont = new Font("Segoe UI", 9F);
                using var valueFont = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var trackBrush = new SolidBrush(Color.FromArgb(235, 240, 246));

                TextRenderer.DrawText(e.Graphics, "Invoices by status", titleFont,
                    new Rectangle(18, 18, ClientSize.Width - 36, 28), Color.Navy,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                var total = values.Sum(item => item.Value);
                if (total == 0)
                {
                    TextRenderer.DrawText(e.Graphics, "No invoices to chart yet.", labelFont,
                        new Rectangle(18, 70, ClientSize.Width - 36, 36), Color.DimGray,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }

                var maximum = Math.Max(1, values.Max(item => item.Value));
                const int barStart = 110;
                var barWidth = Math.Max(40, ClientSize.Width - barStart - 82);
                for (var index = 0; index < values.Length; index++)
                {
                    var item = values[index];
                    var rowY = 76 + index * 70;
                    TextRenderer.DrawText(e.Graphics, item.Label, labelFont,
                        new Rectangle(18, rowY + 13, 84, 24), Color.FromArgb(55, 69, 84),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                    var track = new Rectangle(barStart, rowY + 17, barWidth, 16);
                    e.Graphics.FillRectangle(trackBrush, track);
                    var filledWidth = (int)Math.Round(barWidth * (double)item.Value / maximum);
                    if (filledWidth > 0)
                    {
                        using var barBrush = new SolidBrush(item.Color);
                        e.Graphics.FillRectangle(barBrush, new Rectangle(track.X, track.Y, filledWidth, track.Height));
                    }
                    TextRenderer.DrawText(e.Graphics, item.Value.ToString(), valueFont,
                        new Rectangle(barStart + barWidth + 8, rowY + 13, 46, 24), Color.Navy,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }

                TextRenderer.DrawText(e.Graphics, $"Total invoices: {total}", valueFont,
                    new Rectangle(18, ClientSize.Height - 42, ClientSize.Width - 36, 24), Color.Navy,
                    TextFormatFlags.VerticalCenter);
            }
        }
    }
}
