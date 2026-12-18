using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminOperations : Form
    {
        private readonly DataGridView scheduleGrid = new();
        private readonly Label upcomingValue = new();
        private readonly Label completedValue = new();
        private readonly Label reviewValue = new();
        private readonly Panel metricStrip = new();
        private readonly Label activityHeading = new();

        public AdminOperations()
        {
            InitializeComponent();
            ConfigureCapacityGrid();
            ConfigureScheduleActivity();
            ConfigureAuditHistory();
            PortalRuntime.Attach(this);
        }

        internal void UpdateScheduleDashboard(IEnumerable<(string Learner, string Program, string When, string Therapist, string Status)> rows,
            int upcomingCount, int completedCount, int pendingCount)
        {
            upcomingValue.Text = upcomingCount.ToString("N0");
            completedValue.Text = completedCount.ToString("N0");
            reviewValue.Text = pendingCount.ToString("N0");
            scheduleGrid.Rows.Clear();
            foreach (var row in rows)
                scheduleGrid.Rows.Add(row.When, row.Learner, row.Program, row.Therapist, row.Status);
        }

        private void ConfigureScheduleActivity()
        {
            activityHeading.AutoSize = true;
            activityHeading.Font = new Font("Bahnschrift", 12F, FontStyle.Bold);
            activityHeading.ForeColor = Color.Navy;
            activityHeading.Location = new Point(24, 386);
            activityHeading.Text = "Upcoming sessions · next 14 days";
            guna2Panel2.Controls.Add(activityHeading);

            metricStrip.BackColor = Color.Transparent;
            metricStrip.Location = new Point(24, 414);
            metricStrip.Size = new Size(guna2Panel2.ClientSize.Width - 48, 64);
            metricStrip.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            metricStrip.Controls.Add(CreateMetricCard("Scheduled", upcomingValue));
            metricStrip.Controls.Add(CreateMetricCard("Completed this month", completedValue));
            metricStrip.Controls.Add(CreateMetricCard("Awaiting review", reviewValue));
            guna2Panel2.Controls.Add(metricStrip);

            scheduleGrid.AllowUserToAddRows = false;
            scheduleGrid.AllowUserToDeleteRows = false;
            scheduleGrid.AllowUserToResizeRows = false;
            scheduleGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            scheduleGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            scheduleGrid.BackgroundColor = Color.White;
            scheduleGrid.BorderStyle = BorderStyle.None;
            scheduleGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            scheduleGrid.ColumnHeadersHeight = 38;
            scheduleGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.Navy;
            scheduleGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            scheduleGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Bahnschrift", 9F, FontStyle.Bold);
            scheduleGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            scheduleGrid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
            scheduleGrid.DefaultCellStyle.BackColor = Color.White;
            scheduleGrid.DefaultCellStyle.Font = new Font("Segoe UI", 8.5F);
            scheduleGrid.DefaultCellStyle.ForeColor = Color.FromArgb(38, 50, 70);
            scheduleGrid.DefaultCellStyle.Padding = new Padding(6, 5, 4, 5);
            scheduleGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 237, 249);
            scheduleGrid.DefaultCellStyle.SelectionForeColor = Color.Navy;
            scheduleGrid.EnableHeadersVisualStyles = false;
            scheduleGrid.GridColor = Color.FromArgb(230, 237, 244);
            scheduleGrid.MultiSelect = false;
            scheduleGrid.ReadOnly = true;
            scheduleGrid.RowHeadersVisible = false;
            scheduleGrid.RowTemplate.Height = 34;
            scheduleGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            scheduleGrid.Location = new Point(24, 490);
            scheduleGrid.Size = new Size(guna2Panel2.ClientSize.Width - 48, guna2Panel2.ClientSize.Height - 510);
            scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "when", HeaderText = "Date / time", FillWeight = 22 });
            scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "learner", HeaderText = "Learner", FillWeight = 23 });
            scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "program", HeaderText = "Program", FillWeight = 21 });
            scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "therapist", HeaderText = "Therapist", FillWeight = 18 });
            scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Status", FillWeight = 16 });
            guna2Panel2.Controls.Add(scheduleGrid);
            scheduleGrid.BringToFront();
            metricStrip.BringToFront();
            activityHeading.BringToFront();
        }

        private void ConfigureAuditHistory()
        {
            var auditButton = new Button
            {
                Location = new Point(24, 346),
                Size = new Size(190, 32),
                Text = "View audit history",
                BackColor = Color.Navy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            auditButton.FlatAppearance.BorderSize = 0;
            auditButton.Click += (_, _) =>
            {
                AppServices.ReloadFromDatabase();
                using var dialog = new AuditHistoryDialog();
                dialog.ShowDialog(this);
            };
            guna2Panel2.Controls.Add(auditButton);
            auditButton.BringToFront();
        }

        private static Panel CreateMetricCard(string caption, Label value)
        {
            var card = new Panel { Dock = DockStyle.Left, Width = 170, BackColor = Color.AliceBlue, Margin = new Padding(0, 0, 8, 0) };
            var title = new Label
            {
                Dock = DockStyle.Top,
                Height = 23,
                Padding = new Padding(9, 3, 4, 0),
                Text = caption,
                ForeColor = Color.FromArgb(82, 116, 153),
                Font = new Font("Segoe UI", 8F, FontStyle.Bold)
            };
            value.Dock = DockStyle.Fill;
            value.Padding = new Padding(9, 0, 4, 4);
            value.ForeColor = Color.Navy;
            value.Font = new Font("Bahnschrift", 13F, FontStyle.Bold);
            card.Controls.Add(value);
            card.Controls.Add(title);
            return card;
        }

        private void ConfigureCapacityGrid()
        {
            dgvProgramCapacity.AccessibleName = "Enrolled learner capacity by program, with a limit of eight per program";
            dgvProgramCapacity.AllowUserToAddRows = false;
            dgvProgramCapacity.AllowUserToDeleteRows = false;
            dgvProgramCapacity.AllowUserToResizeRows = false;
            dgvProgramCapacity.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgvProgramCapacity.BackgroundColor = Color.FromArgb(224, 234, 245);
            dgvProgramCapacity.BorderStyle = BorderStyle.None;
            dgvProgramCapacity.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvProgramCapacity.ColumnHeadersHeight = 46;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.BackColor = Color.Navy;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 0, 0);
            dgvProgramCapacity.DefaultCellStyle.BackColor = Color.White;
            dgvProgramCapacity.DefaultCellStyle.Font = new Font("Bahnschrift", 11F, FontStyle.Bold);
            dgvProgramCapacity.DefaultCellStyle.ForeColor = Color.Navy;
            dgvProgramCapacity.DefaultCellStyle.Padding = new Padding(16, 8, 12, 8);
            dgvProgramCapacity.DefaultCellStyle.SelectionBackColor = Color.White;
            dgvProgramCapacity.DefaultCellStyle.SelectionForeColor = Color.Navy;
            dgvProgramCapacity.EnableHeadersVisualStyles = false;
            dgvProgramCapacity.GridColor = Color.FromArgb(224, 234, 245);
            dgvProgramCapacity.MultiSelect = false;
            dgvProgramCapacity.ReadOnly = true;
            dgvProgramCapacity.RowHeadersVisible = false;
            dgvProgramCapacity.RowTemplate.Height = 88;
            dgvProgramCapacity.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgvProgramCapacity.CellPainting += PaintCapacityCell;
        }

        private static void PaintCapacityCell(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex != 1 || e.Graphics is not Graphics graphics) return;

            e.Handled = true;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var cardBounds = Rectangle.Inflate(e.CellBounds, -6, -5);
            using var cardPath = RoundedRectangle(cardBounds, 12);
            using var cardBrush = new SolidBrush(Color.White);
            using var cardOutline = new Pen(Color.FromArgb(220, 229, 239));
            graphics.FillPath(cardBrush, cardPath);
            graphics.DrawPath(cardOutline, cardPath);

            var value = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "0 / 8";
            var countText = value.Split('/')[0].Trim();
            var count = int.TryParse(countText, out var parsedCount) ? Math.Max(0, parsedCount) : 0;
            const int capacity = 8;
            var available = Math.Max(0, capacity - count);
            var textBounds = new Rectangle(cardBounds.X + 14, cardBounds.Y + 8, cardBounds.Width - 28, 22);
            using var countFont = new Font("Bahnschrift", 10F, FontStyle.Bold);
            using var detailFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            TextRenderer.DrawText(graphics, $"{count} / {capacity} enrolled", countFont,
                textBounds, Color.Navy, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var availabilityText = count > capacity
                ? $"{count - capacity} over capacity"
                : count == capacity ? "At capacity" : $"{available} spot{(available == 1 ? "" : "s")} available";
            var detailBounds = new Rectangle(textBounds.X, textBounds.Bottom + 1, textBounds.Width, 18);
            var fillColor = count >= capacity ? Color.FromArgb(194, 75, 75)
                : count >= 6 ? Color.FromArgb(221, 151, 46)
                : Color.FromArgb(54, 124, 184);
            TextRenderer.DrawText(graphics, availabilityText, detailFont,
                detailBounds, Color.FromArgb(87, 105, 127), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            var track = new Rectangle(textBounds.X, cardBounds.Bottom - 19, textBounds.Width, 7);
            using var trackPath = RoundedRectangle(track, 4);
            using var trackBrush = new SolidBrush(Color.FromArgb(230, 237, 244));
            graphics.FillPath(trackBrush, trackPath);
            var filledWidth = (int)Math.Round(track.Width * Math.Min(count, capacity) / (double)capacity);
            if (filledWidth > 0)
            {
                var fill = new Rectangle(track.X, track.Y, filledWidth, track.Height);
                using var fillPath = RoundedRectangle(fill, 4);
                using var fillBrush = new SolidBrush(fillColor);
                graphics.FillPath(fillBrush, fillPath);
            }
        }

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var diameter = radius * 2;
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
