using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LearnEase;

internal static class ProgressHistoryController
{
    private const string GridName = "dgvProgressHistory";
    private const string GoalsGridName = "dgvCurrentGoals";
    private const string TrendChartName = "progressTrendChart";
    private const string GoalChartName = "progressGoalChart";
    private const string SessionObservationsGridName = "dgvSessionObservations";

    public static void Configure(Form form)
    {
        var isParentProgress = form is LearningProgress;
        var panelName = form switch
        {
            LearningProgress => "learningprogresspanelparent2",
            TeachersLearningProgress => "LearnerProgressPanelForMoreMetrics2",
            _ => null
        };
        if (panelName == null || FindControl(form, panelName) is not Control historyPanel) return;

        if (!isParentProgress)
        {
            foreach (Control child in historyPanel.Controls)
                if (child is not DataGridView) child.Visible = false;
        }
        else
        {
            foreach (Control observationControl in historyPanel.Controls)
            {
                observationControl.Visible = observationControl.Name.Equals("label16", StringComparison.OrdinalIgnoreCase);
                if (observationControl.Name.Equals("label16", StringComparison.OrdinalIgnoreCase))
                    observationControl.Location = new Point(20, 14);
            }
        }

        var existingGridBottom = historyPanel.Controls.OfType<DataGridView>()
            .Select(grid => grid.Bottom)
            .DefaultIfEmpty(0)
            .Max();
        var chartTop = isParentProgress ? 294 : 58;
        var gridTop = isParentProgress ? 418 : Math.Max(202, existingGridBottom == 0 ? 202 : existingGridBottom + 12);
        var title = new Label
        {
            AutoSize = true,
            Font = new Font("Bahnschrift", 16F, FontStyle.Bold),
            ForeColor = Color.Navy,
            Location = isParentProgress ? new Point(20, chartTop - 34) : new Point(20, 16),
            Text = isParentProgress ? "Progress trends" : "Saved progress history"
        };
        var search = FindControl(form, "guna2TextBox1") as Guna.UI2.WinForms.Guna2TextBox;
        if (search != null)
        {
            search.PlaceholderText = "Search progress records...";
            search.AccessibleName = "Search progress history by learner, goal, attendance, or notes";
            if (!isParentProgress)
            {
                var searchWidth = Math.Min(320, Math.Max(200, historyPanel.ClientSize.Width / 3));
                search.Location = new Point(historyPanel.ClientSize.Width - searchWidth - 18, 12);
                search.Size = new Size(searchWidth, 36);
                search.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            }
            search.TextChanged += (_, _) => Refresh(form);
        }
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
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
            Location = new Point(18, gridTop),
            MultiSelect = false,
            Name = GridName,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Size = new Size(Math.Max(320, historyPanel.ClientSize.Width - 36), Math.Max(180, historyPanel.ClientSize.Height - 218))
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

        var chartWidth = Math.Max(160, (historyPanel.ClientSize.Width - 52) / 2);
        var chart = new ProgressTrendChart
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Location = new Point(18, chartTop),
            Name = TrendChartName,
            Size = new Size(chartWidth, 132)
        };
        var goalChart = new ProgressGoalChart
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Location = new Point(34 + chartWidth, chartTop),
            Name = GoalChartName,
            Size = new Size(chartWidth, 132)
        };
        historyPanel.Controls.Add(title);
        historyPanel.Controls.Add(chart);
        historyPanel.Controls.Add(goalChart);
        historyPanel.Controls.Add(grid);
        if (isParentProgress) ConfigureSessionObservations(form, historyPanel);
        LayoutHistoryPanel(historyPanel, search, chart, goalChart, grid, gridTop, chartTop, isParentProgress);
        historyPanel.Resize += (_, _) => LayoutHistoryPanel(historyPanel, search, chart, goalChart, grid, gridTop, chartTop, isParentProgress);
        grid.BringToFront();
        chart.BringToFront();
        goalChart.BringToFront();
        if (search != null && !isParentProgress)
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
        RefreshSessionObservations(form);
        if (FindControl(form, GridName) is not DataGridView grid || grid.IsDisposed) return;
        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var selectedLearner = FindLearnerDropdown(form)?.Tag as string;
        var records = AppServices.GetRecords("Progress")
            .Where(record => MatchesSelectedLearner(record, selectedLearner))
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
        RefreshTrendChart(form, records);
        RefreshGoalChart(form, records);
    }

    private static void LayoutHistoryPanel(Control panel, Control? search, Control trendChart, Control goalChart, DataGridView grid,
        int gridTop, int chartTop, bool isParentProgress)
    {
        var chartWidth = Math.Max(1, (panel.ClientSize.Width - 52) / 2);
        trendChart.Location = new Point(18, chartTop);
        trendChart.Size = new Size(chartWidth, 132);
        goalChart.Location = new Point(34 + chartWidth, chartTop);
        goalChart.Size = new Size(chartWidth, 132);
        grid.Location = new Point(18, gridTop);
        var chartHeight = isParentProgress ? 112 : 132;
        trendChart.Height = chartHeight;
        goalChart.Height = chartHeight;
        var gridHeight = isParentProgress ? Math.Max(160, panel.ClientSize.Height - gridTop - 18) : 228;
        grid.Size = new Size(Math.Max(1, panel.ClientSize.Width - 36), gridHeight);
        if (search != null && !isParentProgress)
        {
            var searchWidth = Math.Min(320, Math.Max(200, panel.ClientSize.Width / 3));
            search.Location = new Point(panel.ClientSize.Width - searchWidth - 18, 12);
            search.Size = new Size(searchWidth, 36);
        }
    }

    private static void RefreshTrendChart(Form form, IReadOnlyList<LearnEaseRecord> records)
    {
        if (FindControl(form, TrendChartName) is not ProgressTrendChart chart) return;
        var latest = records.FirstOrDefault(record => TryGetAchievement(record, out _));
        if (latest == null)
        {
            chart.SetPoints(Array.Empty<(string, decimal)>(), "Recent achievement trend");
            return;
        }

        var latestGoal = DetailValue(ParseDetails(latest.Details), "Goal");
        var points = records.Where(record => record.Name.Equals(latest.Name, StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(record.Details), "Goal").Equals(latestGoal, StringComparison.OrdinalIgnoreCase))
            .Where(record => TryGetAchievement(record, out _))
            .Reverse()
            .TakeLast(8)
            .Select(record =>
            {
                TryGetAchievement(record, out var achievement);
                return (record.CreatedAt.ToString("MMM d"), achievement);
            })
            .ToArray();
        chart.SetPoints(points, $"{latest.Name} · {latestGoal}");
    }

    private static void RefreshGoalChart(Form form, IReadOnlyList<LearnEaseRecord> records)
    {
        if (FindControl(form, GoalChartName) is not ProgressGoalChart chart) return;

        var latestGoals = records
            .Select(record => (Record: record, Details: ParseDetails(record.Details)))
            .Select(item => (item.Record, Goal: DetailValue(item.Details, "Goal"),
                AchievementText: DetailValue(item.Details, "Achievement").TrimEnd('%').Trim()))
            .Where(item => item.Goal != "—" && decimal.TryParse(item.AchievementText,
                System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
            .GroupBy(item => item.Goal, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(item => item.Record.CreatedAt).First())
            .OrderByDescending(item => item.Record.CreatedAt)
            .Take(5)
            .Select(item => (item.Goal, decimal.Parse(item.AchievementText,
                System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        chart.SetValues(latestGoals);
    }

    private static bool TryGetAchievement(LearnEaseRecord record, out decimal achievement)
    {
        var value = DetailValue(ParseDetails(record.Details), "Achievement").TrimEnd('%').Trim();
        return decimal.TryParse(value, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out achievement);
    }

    private static string GetAchievementTrend(IReadOnlyList<LearnEaseRecord> records, string goal, string latestRecordId, decimal latestAchievement)
    {
        var previous = records
            .Where(record => !record.Id.Equals(latestRecordId, StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(record.Details), "Goal").Equals(goal, StringComparison.OrdinalIgnoreCase) &&
                TryGetAchievement(record, out _))
            .OrderByDescending(record => record.CreatedAt)
            .FirstOrDefault();
        if (previous == null) return "New";

        TryGetAchievement(previous, out var previousAchievement);
        var change = latestAchievement - previousAchievement;
        return change > 0 ? $"+{change:0}%" : change < 0 ? $"{change:0}%" : "No change";
    }

    private sealed class ProgressTrendChart : Control
    {
        private IReadOnlyList<(string Label, decimal Value)> points = Array.Empty<(string, decimal)>();
        private string heading = "Recent achievement trend";

        public ProgressTrendChart()
        {
            BackColor = Color.White;
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 8.5F);
        }

        public void SetPoints(IReadOnlyList<(string Label, decimal Value)> values, string title)
        {
            points = values;
            heading = title;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var titleFont = new Font("Bahnschrift", 10F, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, heading, titleFont,
                new Rectangle(12, 6, Width - 24, 22), Color.Navy, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var plot = new Rectangle(42, 34, Math.Max(1, Width - 58), Math.Max(1, Height - 58));
            using var axisPen = new Pen(Color.FromArgb(218, 228, 239));
            using var gridPen = new Pen(Color.FromArgb(235, 240, 246));
            using var labelFont = new Font("Segoe UI", 8F);
            for (var tick = 0; tick <= 100; tick += 50)
            {
                var y = plot.Bottom - (int)Math.Round(plot.Height * tick / 100d);
                e.Graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                TextRenderer.DrawText(e.Graphics, $"{tick}%", labelFont,
                    new Rectangle(2, y - 8, 36, 16), Color.FromArgb(94, 112, 132), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            e.Graphics.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);
            e.Graphics.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            if (points.Count == 0)
            {
                TextRenderer.DrawText(e.Graphics, "No numeric achievement records yet", Font, plot,
                    Color.FromArgb(110, 125, 143), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            var slotWidth = plot.Width / (float)points.Count;
            var barWidth = Math.Max(8, Math.Min(32, (int)(slotWidth * 0.48f)));
            using var barBrush = new SolidBrush(Color.FromArgb(65, 137, 190));
            using var valueFont = new Font("Bahnschrift", 8F, FontStyle.Bold);
            for (var index = 0; index < points.Count; index++)
            {
                var point = points[index];
                var value = Math.Clamp(point.Value, 0m, 100m);
                var barHeight = (int)Math.Round(plot.Height * (double)value / 100d);
                var bar = new Rectangle(
                    plot.Left + (int)(slotWidth * index + (slotWidth - barWidth) / 2),
                    plot.Bottom - barHeight, barWidth, Math.Max(2, barHeight));
                e.Graphics.FillRectangle(barBrush, bar);
                var slot = new Rectangle(plot.Left + (int)(slotWidth * index), plot.Bottom + 3,
                    Math.Max(1, (int)slotWidth), 18);
                TextRenderer.DrawText(e.Graphics, point.Label, labelFont, slot, Color.FromArgb(74, 91, 112),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                var valueBounds = new Rectangle(bar.Left - 9, Math.Max(plot.Top, bar.Top - 18), bar.Width + 18, 16);
                TextRenderer.DrawText(e.Graphics, $"{value:0}%", valueFont, valueBounds, Color.Navy,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    private sealed class ProgressGoalChart : Control
    {
        private IReadOnlyList<(string Goal, decimal Value)> values = Array.Empty<(string, decimal)>();

        public ProgressGoalChart()
        {
            BackColor = Color.White;
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 8.5F);
        }

        public void SetValues(IReadOnlyList<(string Goal, decimal Value)> latestValues)
        {
            values = latestValues;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var titleFont = new Font("Bahnschrift", 10F, FontStyle.Bold);
            using var valueFont = new Font("Bahnschrift", 8F, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, "Latest achievement by goal", titleFont,
                new Rectangle(12, 6, Width - 24, 22), Color.Navy,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (values.Count == 0)
            {
                TextRenderer.DrawText(e.Graphics, "No numeric goal achievements yet", Font,
                    new Rectangle(12, 32, Width - 24, Height - 38), Color.FromArgb(110, 125, 143),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            var rowHeight = Math.Max(18, (Height - 38) / values.Count);
            var labelWidth = Math.Clamp(Width / 3, 74, 140);
            var valueWidth = 40;
            var trackWidth = Math.Max(20, Width - labelWidth - valueWidth - 32);
            using var trackBrush = new SolidBrush(Color.FromArgb(229, 236, 245));
            using var barBrush = new SolidBrush(Color.FromArgb(65, 137, 190));
            for (var index = 0; index < values.Count; index++)
            {
                var y = 31 + index * rowHeight;
                var value = Math.Clamp(values[index].Value, 0m, 100m);
                TextRenderer.DrawText(e.Graphics, values[index].Goal, Font,
                    new Rectangle(12, y, labelWidth - 8, rowHeight), Color.FromArgb(65, 78, 99),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                var track = new Rectangle(12 + labelWidth, y + Math.Max(3, (rowHeight - 8) / 2), trackWidth, 8);
                using (var path = RoundedRectangle(track, 4)) e.Graphics.FillPath(trackBrush, path);
                var fill = new Rectangle(track.X, track.Y, Math.Clamp((int)Math.Round(track.Width * value / 100m), 0, track.Width), track.Height);
                if (fill.Width > 0)
                {
                    using var path = RoundedRectangle(fill, 4);
                    e.Graphics.FillPath(barBrush, path);
                }
                TextRenderer.DrawText(e.Graphics, $"{value:0}%", valueFont,
                    new Rectangle(track.Right + 6, y, valueWidth, rowHeight), Color.Navy,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    private static void ConfigureSessionObservations(Form form, Control historyPanel)
    {
        if (FindControl(historyPanel, SessionObservationsGridName) is DataGridView) return;

        var grid = CreateGrid(SessionObservationsGridName,
            new Point(18, 58), new Size(Math.Max(1, historyPanel.ClientSize.Width - 36), 178));
        grid.AccessibleName = "Recent session observations";
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        grid.ColumnHeadersHeight = 32;
        grid.DefaultCellStyle.Padding = new Padding(6, 2, 4, 2);
        grid.RowTemplate.Height = 30;
        grid.ScrollBars = ScrollBars.None;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Recorded", FillWeight = 14 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Goal", FillWeight = 18 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 14 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "attendance", HeaderText = "Attendance", FillWeight = 14 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "observation", HeaderText = "Session observation", FillWeight = 40 });
        historyPanel.Controls.Add(grid);
        grid.BringToFront();
    }

    private static void RefreshSessionObservations(Form form)
    {
        if (form is not LearningProgress || FindControl(form, SessionObservationsGridName) is not DataGridView grid || grid.IsDisposed) return;

        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var selectedLearner = FindLearnerDropdown(form)?.Tag as string;
        var records = AppServices.GetRecords("Progress")
            .Where(record => MatchesSelectedLearner(record, selectedLearner))
            .Where(record => string.IsNullOrWhiteSpace(query) || record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                record.Details.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(record => (Record: record, Details: AppServices.ParseDetails(record.Details)))
            .OrderByDescending(item => item.Record.CreatedAt)
            .Take(4)
            .ToArray();

        grid.Rows.Clear();
        foreach (var item in records)
        {
            var goal = AppServices.DetailValue(item.Details, "Goal");
            var achievement = AppServices.DetailValue(item.Details, "Achievement");
            var attendance = AppServices.DetailValue(item.Details, "Attendance");
            var observation = AppServices.DetailValue(item.Details, "Observation");
            var notes = AppServices.DetailValue(item.Details, "Notes");
            var observationText = observation == "—" ? notes
                : notes == "—" || notes.Equals(observation, StringComparison.OrdinalIgnoreCase) ? observation
                : $"{observation} · {notes}";
            if (observationText == "—") observationText = item.Record.Details;

            var rowIndex = grid.Rows.Add();
            grid.Rows[rowIndex].Cells["date"].Value = item.Record.CreatedAt.ToString("d");
            grid.Rows[rowIndex].Cells["goal"].Value = goal == "—" ? "Progress update" : goal;
            grid.Rows[rowIndex].Cells["achievement"].Value = achievement;
            grid.Rows[rowIndex].Cells["attendance"].Value = attendance;
            grid.Rows[rowIndex].Cells["observation"].Value = observationText;
            grid.Rows[rowIndex].Cells["observation"].ToolTipText = observationText;
            grid.Rows[rowIndex].Tag = item.Record.Id;
        }
    }

    private static void ConfigureCurrentGoals(Form form)
    {
        var isParentProgress = form is LearningProgress;
        if (!isParentProgress && form is not TeachersLearningProgress) return;
        var goalsPanel = FindControl(form, isParentProgress ? "learningprogresspanelparent1" : "LearnerProgressPanelForMoreMetrics");
        if (goalsPanel == null) return;

        var gridName = isParentProgress ? GoalsGridName : "dgvTeacherCurrentGoals";
        var gridHeight = isParentProgress ? 178 : Math.Min(250, Math.Max(180, goalsPanel.ClientSize.Height - 102));
        if (FindControl(goalsPanel, gridName) is DataGridView existingGrid)
        {
            existingGrid.Visible = true;
            existingGrid.Location = new Point(16, 86);
            existingGrid.Size = new Size(Math.Max(1, goalsPanel.ClientSize.Width - 32), gridHeight);
            existingGrid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            if (!isParentProgress) ConfigureCurrentGoalsGrid(existingGrid);
            return;
        }

        var headerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "label34", "label33" };
        foreach (Control child in goalsPanel.Controls)
            if (!headerNames.Contains(child.Name) && child is not DataGridView) child.Visible = false;
        var grid = CreateGrid(gridName,
            new Point(16, 86), new Size(goalsPanel.ClientSize.Width - 32, gridHeight));
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Current goal", FillWeight = 32 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 22 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "trend", HeaderText = "Change", FillWeight = 18 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "updated", HeaderText = "Last updated", FillWeight = 28 });
        if (form is TeachersLearningProgress)
            ConfigureCurrentGoalsGrid(grid);
        else
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "freshness", HeaderText = "Status", FillWeight = 18 });
            if (isParentProgress)
            {
                grid.AccessibleName = "Current learning goals";
                grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
                grid.ColumnHeadersHeight = 34;
                grid.DefaultCellStyle.Padding = new Padding(8, 3, 6, 3);
                grid.RowTemplate.Height = 34;
                grid.ScrollBars = ScrollBars.None;
            }
        }
        ConfigureProgressColumn(grid, "achievement");
        goalsPanel.Controls.Add(grid);
        foreach (var header in goalsPanel.Controls.OfType<Control>().Where(control => headerNames.Contains(control.Name)))
            header.BringToFront();
    }

    private static void ConfigureCurrentGoalsGrid(DataGridView grid)
    {
        grid.ScrollBars = ScrollBars.Vertical;
        if (grid.Columns.Contains("freshness")) grid.Columns.Remove("freshness");

        var minimumWidths = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["goal"] = 90,
            ["achievement"] = 88,
            ["trend"] = 72,
            ["updated"] = 110
        };
        foreach (var column in grid.Columns.Cast<DataGridViewColumn>())
        {
            if (!minimumWidths.TryGetValue(column.Name, out var minimumWidth)) continue;
            column.MinimumWidth = minimumWidth;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }
    }

    private static void RefreshCurrentGoals(Form form)
    {
        var gridName = form is TeachersLearningProgress ? "dgvTeacherCurrentGoals" : GoalsGridName;
        if (FindControl(form, gridName) is not DataGridView grid || grid.IsDisposed) return;
        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var selectedLearner = FindLearnerDropdown(form)?.Tag as string;
        var records = AppServices.GetRecords("Progress")
            .Where(record => MatchesSelectedLearner(record, selectedLearner))
            .ToArray();
        var goals = records
            .Select(record => (Record: record, Goal: DetailValue(ParseDetails(record.Details), "Goal"),
                Achievement: DetailValue(ParseDetails(record.Details), "Achievement").TrimEnd('%').Trim()))
            .Where(item => string.IsNullOrWhiteSpace(query) || item.Record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Record.Details.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Where(item => item.Goal != "—" && decimal.TryParse(item.Achievement, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out _))
            .GroupBy(item => item.Goal, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(item => item.Record.CreatedAt).First())
            .OrderByDescending(item => item.Record.CreatedAt)
            .Take(form is LearningProgress ? 3 : int.MaxValue)
            .ToArray();

        grid.Rows.Clear();
        foreach (var item in goals)
        {
            var achievement = decimal.Parse(item.Achievement, System.Globalization.CultureInfo.InvariantCulture);
            var trend = GetAchievementTrend(records, item.Goal, item.Record.Id, achievement);
            var daysSinceUpdate = Math.Max(0, (DateTime.Today - item.Record.CreatedAt.Date).Days);
            var needsUpdate = daysSinceUpdate > 30;
            var rowIndex = form is TeachersLearningProgress
                ? grid.Rows.Add(item.Goal, $"{achievement:0}%", trend, item.Record.CreatedAt.ToString("MMM d, yyyy"))
                : grid.Rows.Add(item.Goal, $"{achievement:0}%", trend, item.Record.CreatedAt.ToString("MMM d, yyyy"), needsUpdate ? "Update due" : "Recent");
            grid.Rows[rowIndex].Tag = item.Record.Id;
            grid.Rows[rowIndex].Cells[2].ToolTipText = "Change from the previous numeric update for this goal.";
            var statusCell = grid.Rows[rowIndex].Cells[form is TeachersLearningProgress ? 3 : 4];
            statusCell.ToolTipText = needsUpdate
                ? $"Update due: no progress recorded for {daysSinceUpdate} days."
                : $"Recent: updated {daysSinceUpdate} day{(daysSinceUpdate == 1 ? "" : "s")} ago.";
            statusCell.Style.BackColor = needsUpdate ? Color.FromArgb(255, 235, 232) : Color.FromArgb(232, 247, 239);
            statusCell.Style.ForeColor = needsUpdate ? Color.FromArgb(160, 45, 35) : Color.FromArgb(36, 112, 70);
        }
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
        if (grid.Columns[columnName] is not DataGridViewColumn progressColumn) return;
        var progressColumnIndex = progressColumn.Index;
        grid.RowTemplate.Height = Math.Max(grid.RowTemplate.Height, 42);
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != progressColumnIndex || e.Value == null ||
                e.Graphics is not Graphics graphics || e.CellStyle is not DataGridViewCellStyle cellStyle) return;
            var valueText = Convert.ToString(e.Value, System.Globalization.CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(valueText) ||
                !decimal.TryParse(valueText.TrimEnd('%').Trim(), System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out var value)) return;

            value = Math.Clamp(value, 0m, 100m);
            e.PaintBackground(e.CellBounds, true);
            var textHeight = Math.Clamp(e.CellBounds.Height / 2, 12, 17);
            var textBounds = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y, e.CellBounds.Width - 8, textHeight);
            TextRenderer.DrawText(graphics, $"{value:0}%", cellStyle.Font ?? grid.Font, textBounds,
                Color.Navy, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var track = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Bottom - 11, Math.Max(0, e.CellBounds.Width - 16), 7);
            if (track.Width > 0)
            {
                using var trackPath = RoundedRectangle(track, 4);
                using var trackBrush = new SolidBrush(Color.FromArgb(226, 234, 243));
                graphics.FillPath(trackBrush, trackPath);
                var fillWidth = Math.Clamp((int)Math.Round(track.Width * value / 100m), 0, track.Width);
                if (fillWidth > 0)
                {
                    var fill = new Rectangle(track.X, track.Y, fillWidth, track.Height);
                    var startColor = value < 40m ? Color.FromArgb(218, 112, 91)
                        : value < 70m ? Color.FromArgb(224, 169, 70)
                        : Color.FromArgb(47, 133, 111);
                    using var fillPath = RoundedRectangle(fill, 4);
                    using var progressBrush = new LinearGradientBrush(fill, startColor, Color.FromArgb(88, 173, 151), LinearGradientMode.Horizontal);
                    graphics.FillPath(progressBrush, fillPath);
                }
            }
            e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
            e.Handled = true;
        };
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        radius = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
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
            if (child.Name.Contains("Learner", StringComparison.OrdinalIgnoreCase) &&
                child.Name.Contains("Dropdown", StringComparison.OrdinalIgnoreCase)) return child;
            var nested = FindLearnerDropdown(child);
            if (nested != null) return nested;
        }
        return null;
    }

    private static bool MatchesSelectedLearner(LearnEaseRecord progress, string? learnerId)
    {
        if (string.IsNullOrWhiteSpace(learnerId)) return true;
        var learner = AppServices.GetRecords("Learners")
            .FirstOrDefault(record => record.Id.Equals(learnerId, StringComparison.OrdinalIgnoreCase));
        if (learner == null) return false;
        var progressLearnerId = AppServices.DetailValue(AppServices.ParseDetails(progress.Details), "LearnerId");
        return progressLearnerId != "—"
            ? progressLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
            : progress.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase) &&
              progress.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase);
    }
}