using System.Drawing;
using System.Windows.Forms;

namespace LearnEase;

internal static class ProgramCatalogController
{
    private const string GridName = "dgvProgramCatalog";
    private const string SearchName = "txtProgramCatalogSearch";

    private static readonly (string Name, string AgeRange, string Outcomes)[] Programs =
    {
        ("ABA Communication", "Ages 3-12", "Requesting, responding, and expressive language"),
        ("Learning Readiness", "Ages 4-10", "Focus, following directions, independent work, and classroom routines"),
        ("Social Skills", "Ages 4-10", "Turn-taking, shared play, and social communication"),
        ("Adaptive Skills", "Ages 4-10", "Self-care, daily routines, and independence")
    };

    public static void Configure(Form form)
    {
        if (form is not Prrograms) return;

        foreach (var name in new[] { "guna2Panel2", "guna2Panel4", "guna2Panel6", "guna2Panel8" })
            if (FindControl(form, name) is Control card) card.Visible = false;

        if (FindControl(form, "label11") is Label description)
            description.Text = "Browse learning pathways and start an enrollment application.";

        var search = new Guna.UI2.WinForms.Guna2TextBox
        {
            AccessibleName = "Search programs by name, age range, or learning outcome",
            BorderRadius = 8,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(366, 224),
            Name = SearchName,
            PlaceholderText = "Search programs...",
            Size = new Size(420, 36)
        };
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
                Font = new Font("Bahnschrift", 10F, FontStyle.Bold),
                SelectionBackColor = Color.Navy,
                SelectionForeColor = Color.White
            },
            ColumnHeadersHeight = 42,
            EnableHeadersVisualStyles = false,
            Location = new Point(366, 273),
            MultiSelect = false,
            Name = GridName,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Size = new Size(1524, 740)
        };
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(242, 247, 252);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(216, 231, 244);
        grid.DefaultCellStyle.SelectionForeColor = Color.Navy;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "program", HeaderText = "Program", FillWeight = 20 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ageRange", HeaderText = "Age range", FillWeight = 12 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "outcomes", HeaderText = "Learning outcomes", FillWeight = 38 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "requests", HeaderText = "Your applications", FillWeight = 14 });
        grid.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "startEnrollment",
            HeaderText = "",
            Text = "Start enrollment",
            UseColumnTextForButtonValue = true,
            FillWeight = 16
        });
        grid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "startEnrollment") return;
            if (grid.Rows[e.RowIndex].Tag is string programName)
            {
                PortalRuntime.StartParentEnrollment(form, programName);
                Refresh(form);
            }
        };
        form.Controls.Add(search);
        form.Controls.Add(grid);
        grid.BringToFront();
        search.BringToFront();
        search.TextChanged += (_, _) => Refresh(form);
    }

    public static void Refresh(Form form)
    {
        if (FindControl(form, GridName) is not DataGridView grid || grid.IsDisposed) return;
        var query = FindControl(form, SearchName)?.Text.Trim() ?? "";
        var applications = AppServices.GetRecords("Enrollment");
        grid.Rows.Clear();
        foreach (var program in Programs.Where(program => string.IsNullOrWhiteSpace(query) ||
            program.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            program.AgeRange.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            program.Outcomes.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            var applicationCount = applications.Count(record => ProgramValue(record.Details).Equals(program.Name, StringComparison.OrdinalIgnoreCase));
            var rowIndex = grid.Rows.Add(program.Name, program.AgeRange, program.Outcomes, applicationCount, "Start enrollment");
            grid.Rows[rowIndex].Tag = program.Name;
        }
    }

    private static string ProgramValue(string details)
    {
        foreach (var part in details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf(':');
            if (separator > 0 && part[..separator].Trim().Equals("Program", StringComparison.OrdinalIgnoreCase))
                return part[(separator + 1)..].Trim();
        }
        return "";
    }

    private static Control? FindControl(Control parent, string name)
    {
        foreach (Control child in parent.Controls)
        {
            if (child.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return child;
            var nested = FindControl(child, name);
            if (nested != null) return nested;
        }
        return null;
    }
}