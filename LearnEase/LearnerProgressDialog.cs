using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LearnEase;

internal sealed class LearnerProgressDialog : Form
{
    private readonly LearnEaseRecord learner;
    private readonly TextBox search = new();
    private readonly DataGridView historyGrid = new();
    private readonly Label updateCountValue = new();
    private readonly Label goalCountValue = new();
    private readonly Label averageValue = new();
    private readonly Label latestValue = new();
    private IReadOnlyList<LearnEaseRecord> records;

    public event EventHandler? LogProgressRequested;

    public LearnerProgressDialog(LearnEaseRecord learner, IReadOnlyList<LearnEaseRecord> progress)
    {
        this.learner = learner;
        records = progress;
        Text = $"Learning profile — {learner.Name}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = true;
        ShowInTaskbar = false;
        MinimumSize = new Size(800, 560);
        ClientSize = new Size(1040, 700);

        var learnerDetails = AppServices.ParseDetails(learner.Details);
        var header = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = LearnEaseTheme.Navy };
        header.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 10, 20, 8),
            Text = $"{learner.Name}\n{AppServices.DetailValue(learnerDetails, "Program")}  ·  Learner record: {learner.Status}",
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        });

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 18, 22, 14),
            BackColor = Color.White,
            ColumnCount = 1,
            RowCount = 4
        };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

        var metrics = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = LearnEaseTheme.Canvas, Padding = new Padding(7) };
        for (var index = 0; index < 4; index++) metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        metrics.Controls.Add(CreateMetric("PROGRESS UPDATES", updateCountValue), 0, 0);
        metrics.Controls.Add(CreateMetric("GOALS TRACKED", goalCountValue), 1, 0);
        metrics.Controls.Add(CreateMetric("AVERAGE ACHIEVEMENT", averageValue), 2, 0);
        metrics.Controls.Add(CreateMetric("LATEST UPDATE", latestValue), 3, 0);
        body.Controls.Add(metrics, 0, 0);

        search.Dock = DockStyle.Fill;
        search.Margin = new Padding(0, 6, 0, 6);
        search.Font = new Font("Segoe UI", 10F);
        search.PlaceholderText = "Search goal, attendance, observation, or notes...";
        search.AccessibleName = "Search this learner's progress history";
        search.TextChanged += (_, _) => PopulateGrid();
        body.Controls.Add(search, 0, 1);

        ConfigureGrid();
        body.Controls.Add(historyGrid, 0, 2);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = Color.White
        };
        var close = new Button { Text = "Close", Width = 100, DialogResult = DialogResult.Cancel };
        var export = new Button { Text = "Export history", Width = 136 };
        export.Click += (_, _) => ExportHistory();
        footer.Controls.Add(close);
        footer.Controls.Add(export);
        if (AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
            (learner.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) || learner.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase)))
        {
            var log = new Button { Text = "Log progress", Width = 136 };
            log.Click += (_, _) => LogProgressRequested?.Invoke(this, EventArgs.Empty);
            footer.Controls.Add(log);
        }
        body.Controls.Add(footer, 0, 3);

        Controls.Add(body);
        Controls.Add(header);
        CancelButton = close;
        LearnEaseTheme.StyleDialog(this);
        header.BackColor = LearnEaseTheme.Navy;
        var headerTitle = header.Controls.OfType<Label>().First();
        headerTitle.BackColor = Color.Transparent;
        headerTitle.ForeColor = Color.White;
        foreach (var card in metrics.Controls.OfType<Panel>())
        {
            var labels = card.Controls.OfType<Label>().OrderBy(label => label.Font.Size).ToArray();
            if (labels.Length >= 2)
            {
                labels[0].ForeColor = LearnEaseTheme.MutedText;
                labels[^1].ForeColor = LearnEaseTheme.Navy;
            }
        }
        UpdateMetricValues();
        PopulateGrid();
    }

    public void UpdateProgress(IReadOnlyList<LearnEaseRecord> progress)
    {
        records = progress;
        UpdateMetricValues();
        PopulateGrid();
    }

    private void UpdateMetricValues()
    {
        updateCountValue.Text = records.Count.ToString("N0");
        goalCountValue.Text = GoalCount(records).ToString("N0");
        averageValue.Text = AverageAchievement(records);
        latestValue.Text = records.Count == 0 ? "—" : records.Max(record => record.CreatedAt).ToString("MMM d, yyyy");
    }

    private void ConfigureGrid()
    {
        historyGrid.Dock = DockStyle.Fill;
        historyGrid.AllowUserToAddRows = false;
        historyGrid.AllowUserToDeleteRows = false;
        historyGrid.AllowUserToResizeRows = false;
        historyGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        historyGrid.BackgroundColor = Color.White;
        historyGrid.BorderStyle = BorderStyle.None;
        historyGrid.ColumnHeadersHeight = 42;
        historyGrid.EnableHeadersVisualStyles = false;
        historyGrid.ReadOnly = true;
        historyGrid.RowHeadersVisible = false;
        historyGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        historyGrid.MultiSelect = false;
        historyGrid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = LearnEaseTheme.Navy,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            SelectionBackColor = LearnEaseTheme.Navy,
            SelectionForeColor = Color.White
        };
        historyGrid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 9F),
            Padding = new Padding(8, 6, 6, 6),
            SelectionBackColor = Color.FromArgb(225, 237, 249),
            SelectionForeColor = LearnEaseTheme.Navy,
            WrapMode = DataGridViewTriState.True
        };
        historyGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(245, 248, 252);
        historyGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Recorded", FillWeight = 15 });
        historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Goal", FillWeight = 18 });
        historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 12 });
        historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "attendance", HeaderText = "Attendance", FillWeight = 12 });
        historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "observation", HeaderText = "Observation", FillWeight = 28 });
        historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "notes", HeaderText = "Notes", FillWeight = 20 });
    }

    private void PopulateGrid()
    {
        if (historyGrid.IsDisposed) return;
        var query = search.Text.Trim();
        historyGrid.Rows.Clear();
        foreach (var record in records.OrderByDescending(item => item.CreatedAt)
            .Where(item => string.IsNullOrWhiteSpace(query) || item.Details.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            var detail = AppServices.ParseDetails(record.Details);
            var row = historyGrid.Rows.Add(record.CreatedAt.ToString("MMM d, yyyy"),
                AppServices.DetailValue(detail, "Goal"), AppServices.DetailValue(detail, "Achievement"),
                AppServices.DetailValue(detail, "Attendance"), AppServices.DetailValue(detail, "Observation"),
                AppServices.DetailValue(detail, "Notes"));
            historyGrid.Rows[row].Tag = record.Id;
        }
        if (historyGrid.Rows.Count == 0)
            historyGrid.AccessibleDescription = "No progress records match the current search.";
        else
            historyGrid.AccessibleDescription = $"Showing {historyGrid.Rows.Count} progress records for {learner.Name}.";
    }

    private static Control CreateMetric(string caption, Label value)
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
        value.Dock = DockStyle.Fill;
        value.Padding = new Padding(10, 0, 6, 4);
        value.ForeColor = LearnEaseTheme.Navy;
        value.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        panel.Controls.Add(value);
        return panel;
    }

    private static int GoalCount(IEnumerable<LearnEaseRecord> progress) => progress
        .Select(record => AppServices.DetailValue(AppServices.ParseDetails(record.Details), "Goal"))
        .Where(goal => goal != "—")
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Count();

    private static string AverageAchievement(IEnumerable<LearnEaseRecord> progress)
    {
        var values = progress.Select(record => AppServices.DetailValue(AppServices.ParseDetails(record.Details), "Achievement").TrimEnd('%').Trim())
            .Where(value => decimal.TryParse(value, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out _))
            .Select(value => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        return values.Length == 0 ? "—" : $"{Math.Round(values.Average(), MidpointRounding.AwayFromZero):0}%";
    }

    private void ExportHistory()
    {
        using var save = new SaveFileDialog
        {
            Filter = "CSV file (*.csv)|*.csv",
            FileName = $"{learner.Name.Replace(' ', '_')}_Progress_{DateTime.Now:yyyyMMdd}.csv"
        };
        if (save.ShowDialog(this) != DialogResult.OK) return;
        var csv = new StringBuilder("Recorded,Goal,Achievement,Attendance,Observation,Notes\r\n");
        foreach (var record in records.OrderByDescending(item => item.CreatedAt))
        {
            var detail = AppServices.ParseDetails(record.Details);
            var fields = new[]
            {
                record.CreatedAt.ToString("yyyy-MM-dd"), AppServices.DetailValue(detail, "Goal"),
                AppServices.DetailValue(detail, "Achievement"), AppServices.DetailValue(detail, "Attendance"),
                AppServices.DetailValue(detail, "Observation"), AppServices.DetailValue(detail, "Notes")
            };
            csv.AppendLine(string.Join(",", fields.Select(EscapeCsv)));
        }
        try
        {
            File.WriteAllText(save.FileName, csv.ToString(), new UTF8Encoding(true));
            ThemedMessageBox.Show("The learner's progress history was exported.", "Export complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (IOException ex)
        {
            ThemedMessageBox.Show($"The progress history could not be exported: {ex.Message}", "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (UnauthorizedAccessException ex)
        {
            ThemedMessageBox.Show($"LearnEase cannot write to the selected location: {ex.Message}", "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string EscapeCsv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
