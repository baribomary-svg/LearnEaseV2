using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class ParentOverview : Form
    {
        private Guna.UI2.WinForms.Guna2Panel? emptyDashboardPanel;

        public ParentOverview()
        {
            InitializeComponent();
            ConfigureDynamicDataGrids();
            PortalRuntime.Attach(this);
            FillProgressNotesPanel();
            guna2Panel7.Resize += (_, _) => FillProgressNotesPanel();
            foreach (var metric in new Control[] { label16, label17, guna2Panel4 })
            {
                metric.Cursor = Cursors.Hand;
                metric.AccessibleName = "Open sessions for all learners";
                metric.Click += (_, _) => PortalRuntime.Activate(this, btnParentSession);
            }
        }

        private void FillProgressNotesPanel()
        {
            panelthatyouneedtohavethedgvsitrightit.Bounds = new Rectangle(16, 93,
                Math.Max(1, guna2Panel7.ClientSize.Width - 32),
                Math.Max(1, guna2Panel7.ClientSize.Height - 93 - 16));
            panelthatyouneedtohavethedgvsitrightit.Padding = Padding.Empty;
            if (panelthatyouneedtohavethedgvsitrightit.Controls.OfType<DataGridView>()
                .FirstOrDefault(grid => grid.Name == "dgvParentProgressNotes") is not { } notesGrid) return;

            notesGrid.Margin = Padding.Empty;
            notesGrid.Dock = DockStyle.Fill;
            panelthatyouneedtohavethedgvsitrightit.PerformLayout();
            notesGrid.BringToFront();
        }

        private void ConfigureDynamicDataGrids()
        {
            AddGrid(guna2Panel9, "dgvParentGoals", new Point(16, 86), new Size(guna2Panel9.Width - 32, guna2Panel9.Height - 102),
                new[] { ("goal", "Current goal", 55F), ("achievement", "Progress", 20F), ("updated", "Updated", 25F) }, "label34", "label33");
            AddGrid(guna2Panel10, "dgvParentUpcomingSessions", new Point(16, 86), new Size(guna2Panel10.Width - 32, guna2Panel10.Height - 102),
                new[] { ("date", "Date", 16F), ("time", "Time", 16F), ("program", "Program", 23F), ("therapist", "Therapist", 27F), ("status", "Status", 18F) }, "label47", "label46");

            panelthatyouneedtohavethedgvsitrightit.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            panelthatyouneedtohavethedgvsitrightit.Location = new Point(16, 93);
            panelthatyouneedtohavethedgvsitrightit.Size = new Size(guna2Panel7.ClientSize.Width - 32,
                Math.Max(1, guna2Panel7.ClientSize.Height - 93 - 16));
            panelthatyouneedtohavethedgvsitrightit.Padding = Padding.Empty;
            foreach (Control child in panelthatyouneedtohavethedgvsitrightit.Controls)
                child.Visible = false;
            var notesGrid = CreateGrid("dgvParentProgressNotes", Point.Empty, panelthatyouneedtohavethedgvsitrightit.ClientSize,
                ("learner", "Learner", 24F), ("date", "Date", 19F), ("note", "Latest note", 57F));
            notesGrid.Dock = DockStyle.Fill;
            notesGrid.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex < 0 || notesGrid.Rows[e.RowIndex].Tag is not string recordId) return;
                var record = AppServices.GetRecords("Progress").FirstOrDefault(item => item.Id == recordId);
                if (record != null)
                    MessageBox.Show(this, $"Learner: {record.Name}\nRecorded: {record.CreatedAt:g}\n\n{record.Details}",
                        "Progress note", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            panelthatyouneedtohavethedgvsitrightit.Controls.Add(notesGrid);
        }

        private static void AddGrid(Control panel, string name, Point location, Size size,
            (string Name, string Header, float Weight)[] columns, params string[] preservedControls)
        {
            var preserved = preservedControls.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (Control child in panel.Controls)
                if (!preserved.Contains(child.Name)) child.Visible = false;

            var grid = CreateGrid(name, location, size, columns);
            if (name.Equals("dgvParentGoals", StringComparison.OrdinalIgnoreCase))
                ProgressHistoryController.ConfigureProgressColumn(grid, "achievement");
            panel.Controls.Add(grid);
            foreach (var header in panel.Controls.OfType<Control>().Where(control => preserved.Contains(control.Name)))
                header.BringToFront();
        }

        private static DataGridView CreateGrid(string name, Point location, Size size,
            params (string Name, string Header, float Weight)[] columns)
        {
            var grid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = Color.Navy,
                    ForeColor = Color.White,
                    Font = new Font("Bahnschrift", 9F, FontStyle.Bold),
                    SelectionBackColor = Color.Navy,
                    SelectionForeColor = Color.White
                },
                ColumnHeadersHeight = 34,
                EnableHeadersVisualStyles = false,
                Location = location,
                MultiSelect = false,
                Name = name,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = size
            };
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(242, 247, 252);
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(216, 231, 244);
            grid.DefaultCellStyle.SelectionForeColor = Color.Navy;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            foreach (var column in columns)
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = column.Name, HeaderText = column.Header, FillWeight = column.Weight });
            return grid;
        }

        internal void UpdateDashboardEmptyState(bool hasLearner, bool hasPendingApplication, bool hasApprovedAwaitingPayment, bool hasChangesRequested)
        {
            guna2CustomGradientPanel1.Visible = hasLearner;
            guna2Panel3.Visible = hasLearner;
            guna2Panel4.Visible = hasLearner;
            guna2Panel5.Visible = hasLearner;
            guna2Panel6.Visible = hasLearner;
            guna2Panel7.Visible = hasLearner;
            guna2Panel9.Visible = hasLearner;
            guna2Panel10.Visible = hasLearner;

            if (hasLearner)
            {
                if (emptyDashboardPanel != null) emptyDashboardPanel.Visible = false;
                return;
            }

            emptyDashboardPanel ??= CreateEmptyDashboardPanel();
            LayoutEmptyDashboardPanel();
            emptyDashboardPanel.Visible = true;
            emptyDashboardPanel.BringToFront();

            var layout = (TableLayoutPanel)emptyDashboardPanel.Controls[0];
            var title = (Label)layout.Controls["emptyTitle"]!;
            var detail = (Label)layout.Controls["emptyDetail"]!;
            var action = (Guna.UI2.WinForms.Guna2Button)layout.Controls["emptyAction"]!;
            title.Text = hasApprovedAwaitingPayment
                ? "Application approved — payment due"
                : hasPendingApplication
                    ? "Your enrollment is being reviewed"
                    : hasChangesRequested ? "Your enrollment needs updates" : "Welcome to the Parents Portal";
            detail.Text = hasApprovedAwaitingPayment
                ? "The center approved the application and created an invoice. Open Billing, select this learner, and submit your payment reference. Enrollment is finalized after staff verify the payment."
                : hasPendingApplication
                    ? "Your learner information and required documents were submitted. The center will review them and update your portal."
                    : hasChangesRequested
                        ? "The center requested changes to your application or documents. Open Enrollment to review the request and resubmit the application."
                        : "Your parent account is ready. Submit a learner enrollment to see sessions, progress, and updates here.";
            action.Text = hasApprovedAwaitingPayment ? "Billing" : hasPendingApplication || hasChangesRequested ? "Enrollment" : "Enroll a learner";
        }

        private void LayoutEmptyDashboardPanel()
        {
            if (emptyDashboardPanel == null || emptyDashboardPanel.IsDisposed) return;
            var host = emptyDashboardPanel.Parent;
            if (host == null) return;
            var sidebarWidth = host == this
                ? Controls.Cast<Control>().FirstOrDefault(control => control.Name.Equals("panel1", StringComparison.OrdinalIgnoreCase))?.Right ?? 340
                : 0;
            var left = sidebarWidth + 24;
            const int top = 128;
            emptyDashboardPanel.Bounds = new Rectangle(left, top,
                Math.Max(1, host.ClientSize.Width - left - 24),
                Math.Max(1, host.ClientSize.Height - top - 24));
        }

        private Guna.UI2.WinForms.Guna2Panel CreateEmptyDashboardPanel()
        {
            var card = new Guna.UI2.WinForms.Guna2Panel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BorderRadius = 16,
                FillColor = Color.White,
                Padding = new Padding(48),
                ShadowDecoration = { Enabled = true, Depth = 8 }
            };
            var layout = new TableLayoutPanel
            {
                ColumnCount = 1,
                Dock = DockStyle.Fill,
                RowCount = 3
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));
            var title = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Perpetua Titling MT", 24F, FontStyle.Bold),
                ForeColor = Color.Navy,
                Name = "emptyTitle",
                TextAlign = ContentAlignment.BottomCenter
            };
            var detail = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 12F),
                ForeColor = Color.FromArgb(65, 75, 92),
                Name = "emptyDetail",
                TextAlign = ContentAlignment.MiddleCenter
            };
            var action = new Guna.UI2.WinForms.Guna2Button
            {
                Anchor = AnchorStyles.None,
                BorderRadius = 10,
                FillColor = Color.Navy,
                Font = new Font("Bahnschrift", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                Name = "emptyAction",
                Size = new Size(240, 52),
                Text = "Enroll a learner"
            };
            action.Click += (_, _) => PortalRuntime.Activate(this, action);
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(detail, 0, 1);
            layout.Controls.Add(action, 0, 2);
            card.Controls.Add(layout);
            var host = Controls.Cast<Control>().FirstOrDefault(control => control.Name == "learnEaseScrollableContent") ?? this;
            host.Controls.Add(card);
            host.Resize += (_, _) => LayoutEmptyDashboardPanel();
            return card;
        }

        private void panel2_Paint(object sender, PaintEventArgs e)
        {

        }

        private void label6_Click(object sender, EventArgs e)
        {

        }

        private void guna2CustomGradientPanel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void guna2Panel3_Paint(object sender, PaintEventArgs e)
        {

        }

        private void label15_Click(object sender, EventArgs e)
        {

        }

        private void guna2Panel3_Paint_1(object sender, PaintEventArgs e)
        {

        }

        private void label13_Click(object sender, EventArgs e)
        {

        }

        private void label3_Click(object sender, EventArgs e)
        {

        }

        private void ParentOverview_Load(object sender, EventArgs e)
        {

        }

        private void guna2Panel6_Paint(object sender, PaintEventArgs e)
        {

        }

        private void guna2CustomGradientPanel3_Paint(object sender, PaintEventArgs e)
        {

        }

        private void panel2_Paint_1(object sender, PaintEventArgs e)
        {

        }

        private void panel2_Paint_2(object sender, PaintEventArgs e)
        {

        }

        private void guna2Panel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void guna2Panel4_Paint(object sender, PaintEventArgs e)
        {

        }

        private void guna2Panel5_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}
