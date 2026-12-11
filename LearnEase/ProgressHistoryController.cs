using System.Drawing;
using System.Windows.Forms;

namespace LearnEase;

internal static class ProgressHistoryController
{
    private const string GridName = "dgvProgressHistory";
    private const string GoalsGridName = "dgvCurrentGoals";

    public static void Configure(Form form)
    {
        var panelName = form switch
        {
            LearningProgress => "guna2Panel2",
            TeachersLearningProgress => "guna2Panel10",
            _ => null
        };
        if (panelName == null || FindControl(form, panelName) is not Control historyPanel) return;

        foreach (Control child in historyPanel.Controls)
            child.Visible = false;

        var title = new Label
        {
            AutoSize = true,
            Font = new Font("Bahnschrift", 16F, FontStyle.Bold),
            ForeColor = Color.Navy,
            Location = new Point(20, 16),
            Text = "Saved progress history"
        };
        var search = FindControl(form, "guna2TextBox1") as Guna.UI2.WinForms.Guna2TextBox;
        if (search != null)
        {
            search.PlaceholderText = "Search progress records...";
            search.AccessibleName = "Search progress history by learner, goal, attendance, or notes";
            var searchWidth = Math.Min(320, Math.Max(200, historyPanel.ClientSize.Width / 3));
            search.Location = new Point(historyPanel.ClientSize.Width - searchWidth - 18, 12);
            search.Size = new Size(searchWidth, 36);
            search.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            search.TextChanged += (_, _) => Refresh(form);
        }
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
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
            ColumnHeadersHeight = 40,
            EnableHeadersVisualStyles = false,
            Location = new Point(18, 62),
            MultiSelect = false,
            Name = GridName,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Size = new Size(Math.Max(320, historyPanel.ClientSize.Width - 36), Math.Max(180, historyPanel.ClientSize.Height - 80))
        };
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(242, 247, 252);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(216, 231, 244);
        grid.DefaultCellStyle.SelectionForeColor = Color.Navy;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Recorded", FillWeight = 15 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "learner", HeaderText = "Learner", FillWeight = 18 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Goal", FillWeight = 18 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 12 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "attendance", HeaderText = "Attendance", FillWeight = 12 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "observation", HeaderText = "Observation", FillWeight = 35 });
        ConfigureProgressColumn(grid, "achievement");
        grid.CellDoubleClick += (_, e) => ShowProgressDetails(grid, e.RowIndex);

        historyPanel.Controls.Add(title);
        historyPanel.Controls.Add(grid);
        grid.BringToFront();
        if (search != null)
        {
            historyPanel.Controls.Add(search);
            search.Visible = true;
            search.BringToFront();
        }
        title.BringToFront();
        ConfigureCurrentGoals(form);
    }

    public static void Refresh(Form form)
    {
        RefreshCurrentGoals(form);
        if (FindControl(form, GridName) is not DataGridView grid || grid.IsDisposed) return;
        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var selectedLearner = FindLearnerDropdown(form)?.Tag as string;
        var records = AppServices.GetRecords("Progress")
            .Where(record => string.IsNullOrWhiteSpace(selectedLearner) || record.Name.Equals(selectedLearner, StringComparison.OrdinalIgnoreCase))
            .Where(record => string.IsNullOrWhiteSpace(query) || record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                record.Details.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.CreatedAt)
            .ToArray();

        grid.Rows.Clear();
        foreach (var record in records)
        {
            var details = ParseDetails(record.Details);
            var rowIndex = grid.Rows.Add(record.CreatedAt.ToString("d"), record.Name,
                DetailValue(details, "Goal"), DetailValue(details, "Achievement"),
                DetailValue(details, "Attendance"), DetailValue(details, "Observation", "Notes"));
            grid.Rows[rowIndex].Tag = record.Id;
        }
        if (grid.Rows.Count == 0)
            grid.Rows.Add("—", "—", "—", "—", "—", "No matching progress records");
    }

    private static void ConfigureCurrentGoals(Form form)
    {
        if (form is not LearningProgress || FindControl(form, "guna2Panel9") is not Control goalsPanel) return;

        var headerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "label34", "label33" };
        foreach (Control child in goalsPanel.Controls)
            if (!headerNames.Contains(child.Name)) child.Visible = false;

        var grid = CreateGrid(GoalsGridName, new Point(16, 86), new Size(goalsPanel.ClientSize.Width - 32, goalsPanel.ClientSize.Height - 102));
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Current goal", FillWeight = 50 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 20 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "updated", HeaderText = "Last updated", FillWeight = 30 });
        ConfigureProgressColumn(grid, "achievement");
        goalsPanel.Controls.Add(grid);
        foreach (var header in goalsPanel.Controls.OfType<Control>().Where(control => headerNames.Contains(control.Name)))
            header.BringToFront();
    }

    private static void RefreshCurrentGoals(Form form)
    {
        if (FindControl(form, GoalsGridName) is not DataGridView grid || grid.IsDisposed) return;
        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var selectedLearner = FindLearnerDropdown(form)?.Tag as string;
        var goals = AppServices.GetRecords("Progress")
            .Where(record => string.IsNullOrWhiteSpace(selectedLearner) || record.Name.Equals(selectedLearner, StringComparison.OrdinalIgnoreCase))
            .Where(record => string.IsNullOrWhiteSpace(query) || record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                record.Details.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(record => (Record: record, Goal: DetailValue(ParseDetails(record.Details), "Goal"),
                Achievement: DetailValue(ParseDetails(record.Details), "Achievement").TrimEnd('%').Trim()))
            .Where(item => item.Goal != "—" && decimal.TryParse(item.Achievement, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out _))
            .GroupBy(item => item.Goal, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(item => item.Record.CreatedAt).First())
            .OrderByDescending(item => item.Record.CreatedAt)
            .ToArray();

        grid.Rows.Clear();
        foreach (var item in goals)
        {
            var rowIndex = grid.Rows.Add(item.Goal, $"{decimal.Parse(item.Achievement, System.Globalization.CultureInfo.InvariantCulture):0}%",
                item.Record.CreatedAt.ToString("MMM d, yyyy"));
            grid.Rows[rowIndex].Tag = item.Record.Id;
        }
        if (grid.Rows.Count == 0)
            grid.Rows.Add("No current goals recorded", "—", "—");
    }

    private static DataGridView CreateGrid(string name, Point location, Size size) => new()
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
        ColumnHeadersHeight = 40,
        EnableHeadersVisualStyles = false,
        Location = location,
        MultiSelect = false,
        Name = name,
        ReadOnly = true,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        Size = size
    };

    internal static void ConfigureProgressColumn(DataGridView grid, string columnName)
    {
        if (grid.Columns[columnName] == null) return;
        grid.RowTemplate.Height = Math.Max(grid.RowTemplate.Height, 38);
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns[columnName].Index || e.Value == null) return;
            var valueText = Convert.ToString(e.Value, System.Globalization.CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(valueText) ||
                !decimal.TryParse(valueText.TrimEnd('%').Trim(), System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out var value)) return;

            value = Math.Clamp(value, 0m, 100m);
            e.PaintBackground(e.CellBounds, true);
            var textHeight = Math.Clamp(e.CellBounds.Height / 2, 12, 17);
            var textBounds = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y, e.CellBounds.Width - 8, textHeight);
            TextRenderer.DrawText(e.Graphics, $"{value:0}%", e.CellStyle.Font ?? grid.Font, textBounds,
                Color.Navy, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var track = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Bottom - 9, Math.Max(0, e.CellBounds.Width - 16), 6);
            if (track.Width > 0)
            {
                using var trackBrush = new SolidBrush(Color.FromArgb(226, 234, 243));
                using var progressBrush = new SolidBrush(Color.FromArgb(48, 117, 184));
                e.Graphics.FillRectangle(trackBrush, track);
                var fillWidth = (int)Math.Round(track.Width * value / 100m);
                if (fillWidth > 0)
                    e.Graphics.FillRectangle(progressBrush, new Rectangle(track.X, track.Y, fillWidth, track.Height));
            }
            e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
            e.Handled = true;
        };
    }

    private static void ShowProgressDetails(DataGridView grid, int rowIndex)
    {
        if (rowIndex < 0 || grid.Rows[rowIndex].Tag is not string recordId) return;
        var record = AppServices.GetRecords("Progress").FirstOrDefault(item => item.Id == recordId);
        if (record == null) return;
        MessageBox.Show($"Learner: {record.Name}\nRecorded: {record.CreatedAt:g}\n\n{record.Details}",
            "Progress record", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static Dictionary<string, string> ParseDetails(string details)
    {
        var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf(':');
            if (separator <= 0) continue;
            parsed[part[..separator].Trim()] = part[(separator + 1)..].Trim();
        }
        return parsed;
    }

    private static string DetailValue(IReadOnlyDictionary<string, string> details, params string[] keys)
    {
        foreach (var key in keys)
            if (details.TryGetValue(key, out var value)) return value;
        return "—";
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

    private static Control? FindLearnerDropdown(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (child.Name.Contains("LearnerDropdown", StringComparison.OrdinalIgnoreCase)) return child;
            var nested = FindLearnerDropdown(child);
            if (nested != null) return nested;
        }
        return null;
    }
}