using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class TeacherOverview : Form
    {
        public TeacherOverview()
        {
            InitializeComponent();
            ConfigureUpcomingSessionsGrid();
            ConfigureLearnerProgressGrid();
            PortalRuntime.Attach(this);
        }

        private void ConfigureLearnerProgressGrid()
        {
            foreach (Control child in guna2Panel9.Controls)
                if (!child.Name.Equals("label34", StringComparison.OrdinalIgnoreCase) &&
                    !child.Name.Equals("label33", StringComparison.OrdinalIgnoreCase)) child.Visible = false;

            var grid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                Location = new Point(14, 86),
                MultiSelect = false,
                Name = "dgvTeacherLearnerProgress",
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(guna2Panel9.ClientSize.Width - 28, guna2Panel9.ClientSize.Height - 100)
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "learner", HeaderText = "Learner", FillWeight = 24 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Goal", FillWeight = 33 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 18 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "updated", HeaderText = "Updated", FillWeight = 25 });
            guna2Panel9.Controls.Add(grid);
            grid.BringToFront();
            guna2Panel9.Controls["label34"]?.BringToFront();
            guna2Panel9.Controls["label33"]?.BringToFront();
        }

        private void ConfigureUpcomingSessionsGrid()
        {
            foreach (Control child in guna2Panel10.Controls)
                if (!child.Name.Equals("label47", StringComparison.OrdinalIgnoreCase)) child.Visible = false;

            var grid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                Location = new Point(16, 62),
                MultiSelect = false,
                Name = "dgvTeacherUpcomingSessions",
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(guna2Panel10.ClientSize.Width - 32, guna2Panel10.ClientSize.Height - 78)
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Date", FillWeight = 19 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "time", HeaderText = "Time", FillWeight = 16 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "learner", HeaderText = "Learner", FillWeight = 25 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "program", HeaderText = "Program", FillWeight = 25 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Status", FillWeight = 15 });
            guna2Panel10.Controls.Add(grid);
            grid.BringToFront();
            guna2Panel10.Controls["label47"]?.BringToFront();
        }

        private void panel2_Paint(object sender, PaintEventArgs e)
        {

        }

        private void guna2Panel10_Paint(object sender, PaintEventArgs e)
        {

        }

        private void label50_Click(object sender, EventArgs e)
        {

        }

        private void guna2Panel7_Paint(object sender, PaintEventArgs e)
        {

        }

        private void label17_Click(object sender, EventArgs e)
        {

        }

        private void btnParentResources_Click(object sender, EventArgs e)
        {

        }

        private void label28_Click(object sender, EventArgs e)
        {

        }
    }
}
