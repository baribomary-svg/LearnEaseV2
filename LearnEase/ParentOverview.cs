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
        }

        private void ConfigureDynamicDataGrids()
        {
            AddGrid(guna2Panel9, "dgvParentGoals", new Point(16, 86), new Size(guna2Panel9.Width - 32, guna2Panel9.Height - 102),
                new[] { ("goal", "Current goal", 55F), ("achievement", "Progress", 20F), ("updated", "Updated", 25F) }, "label34", "label33");
            AddGrid(guna2Panel10, "dgvParentUpcomingSessions", new Point(16, 86), new Size(guna2Panel10.Width - 32, guna2Panel10.Height - 102),
                new[] { ("date", "Date", 16F), ("time", "Time", 16F), ("program", "Program", 23F), ("therapist", "Therapist", 27F), ("status", "Status", 18F) }, "label47", "label46");

            guna2Panel8.Height = 160;
            foreach (Control child in guna2Panel8.Controls)
                child.Visible = false;
            var notesGrid = CreateGrid("dgvParentProgressNotes", new Point(8, 8), new Size(guna2Panel8.Width - 16, guna2Panel8.Height - 16),
                ("learner", "Learner", 24F), ("date", "Date", 19F), ("note", "Latest note", 57F));
            notesGrid.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex < 0 || notesGrid.Rows[e.RowIndex].Tag is not string recordId) return;
                var record = AppServices.GetRecords("Progress").FirstOrDefault(item => item.Id == recordId);
                if (record != null)
                    MessageBox.Show(this, $"Learner: {record.Name}\nRecorded: {record.CreatedAt:g}\n\n{record.Details}",
                        "Progress note", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            guna2Panel8.Controls.Add(notesGrid);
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

        internal void UpdateDashboardEmptyState(bool hasLearner, bool hasPendingApplication, bool hasChangesRequested)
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
            emptyDashboardPanel.Location = new Point(367, 218);
            emptyDashboardPanel.Size = new Size(Math.Max(500, ClientSize.Width - 400), Math.Max(360, ClientSize.Height - 260));
            emptyDashboardPanel.Visible = true;
            emptyDashboardPanel.BringToFront();

            var layout = (TableLayoutPanel)emptyDashboardPanel.Controls[0];
            var title = (Label)layout.Controls["emptyTitle"]!;
            var detail = (Label)layout.Controls["emptyDetail"]!;
            var action = (Guna.UI2.WinForms.Guna2Button)layout.Controls["emptyAction"]!;
            title.Text = hasPendingApplication
                ? "Your enrollment is being reviewed"
                : hasChangesRequested ? "Your enrollment needs updates" : "Welcome to the Parents Portal";
            detail.Text = hasPendingApplication
                ? "Your learner information was submitted successfully. The center will review it and update your portal when processing is complete."
                : hasChangesRequested
                    ? "The center requested changes to your application. Open Enrollment to review its status before submitting the updated information."
                    : "Your parent account is ready. Submit a learner enrollment to see sessions, progress, and updates here.";
            action.Text = hasPendingApplication || hasChangesRequested ? "Enrollment" : "Enroll a learner";
        }

        private Guna.UI2.WinForms.Guna2Panel CreateEmptyDashboardPanel()
        {
            var card = new Guna.UI2.WinForms.Guna2Panel
            {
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
            Controls.Add(card);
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
    }
}
