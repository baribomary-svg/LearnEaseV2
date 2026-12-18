using System.Drawing;
using System.Windows.Forms;

namespace LearnEase;

internal static class ResourceCatalogController
{
    private const string CardsPanelName = "resourceCardsPanel";
    private const string SummaryPanelName = "resourceSummaryPanel";

    public static void Configure(Form form)
    {
        if (form is not (ParentResources or TeachersResources or AdminResources)) return;

        var oldCards = new[] { "guna2GradientPanel1", "guna2GradientPanel2", "guna2GradientPanel3" }
            .Select(name => FindControl(form, name)).OfType<Control>().ToArray();
        foreach (var card in oldCards) card.Visible = false;
        if (FindControl(form, "guna2ComboBox1") is Control schoolYearSelector) schoolYearSelector.Visible = false;

        var addButton = FindControl(form, "guna2Button4");
        if (addButton != null)
        {
            addButton.Visible = true;
            addButton.Text = form is AdminResources ? "Add a guide" : "Suggest a guide";
        }

        var grid = FindControl(form, "dgvResources") as DataGridView;
        var area = oldCards.Length > 0
            ? Rectangle.FromLTRB(oldCards.Min(card => card.Left), oldCards.Min(card => card.Top), oldCards.Max(card => card.Right), oldCards.Max(card => card.Bottom))
            : grid?.Bounds ?? Rectangle.Empty;
        if (area.Width <= 0 || area.Height <= 0) return;
        if (grid != null) grid.Visible = false;

        var summary = FindControl(form, SummaryPanelName) as Panel;
        if (summary == null)
        {
            summary = CreateSummaryPanel(area.Left, area.Top, area.Width);
            form.Controls.Add(summary);
        }
        summary.Bounds = new Rectangle(area.Left, area.Top, area.Width, 70);

        var cardPanel = FindControl(form, CardsPanelName) as FlowLayoutPanel;
        if (cardPanel == null)
        {
            cardPanel = new FlowLayoutPanel
            {
                AutoScroll = true,
                BackColor = Color.FromArgb(239, 244, 249),
                FlowDirection = FlowDirection.LeftToRight,
                Name = CardsPanelName,
                Padding = new Padding(10)
            };
            cardPanel.Resize += (_, _) => Refresh(form);
            form.Controls.Add(cardPanel);
        }
        cardPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        cardPanel.Bounds = new Rectangle(area.Left, area.Top + 82, area.Width, Math.Max(1, area.Height - 82));
        cardPanel.BringToFront();
        summary.BringToFront();
        addButton?.BringToFront();

        if (FindControl(form, "guna2TextBox1") is Guna.UI2.WinForms.Guna2TextBox search)
        {
            search.PlaceholderText = "Search guides, topics, or practical advice...";
            search.AccessibleName = "Search learning resources by title, category, or content";
            search.TextChanged -= ResourceSearch_TextChanged;
            search.TextChanged += ResourceSearch_TextChanged;
        }
        ConfigureFilters(form);
        if (FindControl(form, "label11") is Label description)
            description.Text = form is AdminResources
                ? "One shared learning library: publish trusted guides, review suggestions, and follow reader activity."
                : "Explore practical learning guides, save helpful ideas, and track what you have tried.";
        Refresh(form);
    }

    public static void ConfigureAdmin(Form form) => Configure(form);

    private static void ResourceSearch_TextChanged(object? sender, EventArgs e)
    {
        if (sender is Control control && control.FindForm() is Form form) Refresh(form);
    }

    public static IReadOnlyList<LearnEaseRecord> FilterResources(Form form, IEnumerable<LearnEaseRecord> records)
    {
        var resources = records.ToList();
        UpdateCategoryOptions(form, resources);
        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var category = FindControl(form, "resourceCategoryFilter")?.Text ?? "All categories";
        var sort = FindControl(form, "resourceSortFilter")?.Text ?? "Newest first";
        var progressFilter = FindControl(form, "resourceProgressFilter")?.Text ?? (form is AdminResources ? "All statuses" : "All guides");
        var isAdmin = form is AdminResources;
        var userStates = isAdmin
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : AppServices.GetUserResourceStates();
        var filtered = resources.Where(record =>
        {
            var details = AdminResources.ParseResourceDetails(record.Details);
            var hasState = userStates.TryGetValue(record.Id, out var state);
            var matchesStatus = isAdmin
                ? progressFilter switch
                {
                    "Pending review" => record.Status.Equals("Pending Review", StringComparison.OrdinalIgnoreCase),
                    "Published" => record.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase),
                    "Rejected" => record.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase),
                    _ => true
                }
                : progressFilter switch
                {
                    "Not started" => !hasState,
                    "In progress" => hasState && state!.Equals("In Progress", StringComparison.OrdinalIgnoreCase),
                    "Saved for later" => hasState && state!.Equals("Saved", StringComparison.OrdinalIgnoreCase),
                    "Completed" => hasState && state!.Equals("Completed", StringComparison.OrdinalIgnoreCase),
                    _ => true
                };
            return (string.IsNullOrWhiteSpace(query) || record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    details.Category.Contains(query, StringComparison.OrdinalIgnoreCase) || details.Content.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    record.Status.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
                (category.Equals("All categories", StringComparison.OrdinalIgnoreCase) || details.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) &&
                matchesStatus;
        });

        return sort switch
        {
            "Title A-Z" => filtered.OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToArray(),
            "Category A-Z" => filtered.OrderBy(record => AdminResources.ParseResourceDetails(record.Details).Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToArray(),
            _ => filtered.OrderByDescending(record => record.CreatedAt).ToArray()
        };
    }

    public static void Refresh(Form form)
    {
        RefreshSummary(form);
        if (FindControl(form, CardsPanelName) is not FlowLayoutPanel cardPanel || cardPanel.IsDisposed) return;

        var availableResources = AppServices.GetRecords("Resources");
        if (form is not AdminResources)
            availableResources = availableResources.Where(record => record.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) ||
                record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)).ToArray();
        var resources = FilterResources(form, availableResources);
        if (FindControl(form, "resourceResultCount") is Label resultCount)
            resultCount.Text = $"{resources.Count} guide{(resources.Count == 1 ? "" : "s")}";

        cardPanel.SuspendLayout();
        foreach (Control oldCard in cardPanel.Controls.Cast<Control>().ToArray())
            oldCard.Dispose();
        cardPanel.Controls.Clear();
        foreach (var resource in resources)
            cardPanel.Controls.Add(CreateResourceCard(form, cardPanel, resource));

        if (resources.Count == 0)
            cardPanel.Controls.Add(CreateEmptyCard(form, cardPanel));
        cardPanel.ResumeLayout();
    }

    private static Panel CreateSummaryPanel(int left, int top, int width)
    {
        var summary = new Panel
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(left, top),
            Name = SummaryPanelName,
            Padding = new Padding(12, 6, 12, 6),
            Size = new Size(width, 70)
        };
        var layout = new TableLayoutPanel
        {
            ColumnCount = 3,
            Dock = DockStyle.Fill,
            Name = "resourceSummaryLayout",
            RowCount = 1
        };
        for (var index = 0; index < 3; index++)
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3));
        summary.Controls.Add(layout);
        for (var index = 0; index < 3; index++)
        {
            var metric = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 0, 0) };
            var value = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                ForeColor = LearnEaseTheme.Navy,
                Location = new Point(0, 0),
                Name = $"resourceSummaryValue{index}",
                Text = "0"
            };
            var label = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = LearnEaseTheme.MutedText,
                Location = new Point(62, 9),
                Name = $"resourceSummaryLabel{index}",
                Text = ""
            };
            metric.Controls.Add(value);
            metric.Controls.Add(label);
            layout.Controls.Add(metric, index, 0);
        }
        return summary;
    }

    private static void RefreshSummary(Form form)
    {
        if (FindControl(form, SummaryPanelName) is not Panel summary) return;
        var publishedResources = AppServices.GetRecords("Resources").Where(record =>
            record.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)).ToArray();
        var publishedIds = publishedResources.Select(record => record.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var publishedCount = publishedResources.Length;
        var states = form is AdminResources
            ? AppServices.GetRecords("UserResources").Where(record => publishedIds.Contains(record.Name)).Select(record => record.Status).ToArray()
            : AppServices.GetUserResourceStates().Where(pair => publishedIds.Contains(pair.Key)).Select(pair => pair.Value).ToArray();
        var metrics = form is AdminResources
            ? new[]
            {
                ($"{publishedCount}", "Published guides"),
                ($"{AppServices.GetRecords("Resources").Count(record => record.Status.Equals("Pending Review", StringComparison.OrdinalIgnoreCase))}", "Suggestions to review"),
                ($"{states.Count(state => state.Equals("Completed", StringComparison.OrdinalIgnoreCase))}", "Completed reads")
            }
            : new[]
            {
                ($"{states.Count(state => state.Equals("Saved", StringComparison.OrdinalIgnoreCase))}", "Saved for later"),
                ($"{states.Count(state => state.Equals("In Progress", StringComparison.OrdinalIgnoreCase))}", "In progress"),
                ($"{states.Count(state => state.Equals("Completed", StringComparison.OrdinalIgnoreCase))}", "Completed")
            };
        for (var index = 0; index < metrics.Length; index++)
        {
            if (FindControl(summary, $"resourceSummaryValue{index}") is Label value) value.Text = metrics[index].Item1;
            if (FindControl(summary, $"resourceSummaryLabel{index}") is Label label) label.Text = metrics[index].Item2;
        }
    }

    private static void ConfigureFilters(Form form)
    {
        if (FindControl(form, "resourceCategoryFilter") != null) return;
        var search = FindControl(form, "guna2TextBox1");
        if (search == null) return;
        var top = search.Top;
        var left = search.Right + 14;
        var category = new ComboBox
        {
            AccessibleName = "Filter learning resources by category",
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(left, top),
            Name = "resourceCategoryFilter",
            Size = new Size(165, search.Height),
            TabIndex = search.TabIndex + 1
        };
        var sort = new ComboBox
        {
            AccessibleName = "Sort learning resources",
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(category.Right + 10, top),
            Name = "resourceSortFilter",
            Size = new Size(145, search.Height),
            TabIndex = search.TabIndex + 2
        };
        category.Items.Add("All categories");
        category.SelectedIndex = 0;
        sort.Items.AddRange(new object[] { "Newest first", "Title A-Z", "Category A-Z" });
        sort.SelectedIndex = 0;
        category.SelectedIndexChanged += (_, _) => Refresh(form);
        sort.SelectedIndexChanged += (_, _) => Refresh(form);
        var progressFilter = new ComboBox
        {
            AccessibleName = "Filter learning resources by your progress",
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(sort.Right + 10, top),
            Name = "resourceProgressFilter",
            Size = new Size(150, search.Height),
            TabIndex = search.TabIndex + 3,
            Visible = true
        };
        progressFilter.Items.AddRange(form is AdminResources
            ? new object[] { "All statuses", "Pending review", "Published", "Rejected" }
            : new object[] { "All guides", "Not started", "In progress", "Saved for later", "Completed" });
        progressFilter.SelectedIndex = 0;
        progressFilter.SelectedIndexChanged += (_, _) => Refresh(form);
        var count = new Label
        {
            AccessibleName = "Number of matching learning resources",
            AutoSize = false,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(76, 97, 122),
            Location = new Point(progressFilter.Right + 8, top),
            Name = "resourceResultCount",
            Size = new Size(82, search.Height),
            TextAlign = ContentAlignment.MiddleLeft
        };
        form.Controls.Add(category);
        form.Controls.Add(sort);
        form.Controls.Add(progressFilter);
        form.Controls.Add(count);
        category.BringToFront();
        sort.BringToFront();
        progressFilter.BringToFront();
        count.BringToFront();
    }

    private static void UpdateCategoryOptions(Form form, IReadOnlyCollection<LearnEaseRecord> resources)
    {
        if (FindControl(form, "resourceCategoryFilter") is not ComboBox category) return;
        var selected = category.SelectedItem?.ToString() ?? "All categories";
        var categories = resources.Select(record => AdminResources.ParseResourceDetails(record.Details).Category)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var options = new[] { "All categories" }.Concat(categories).ToArray();
        if (category.Items.Cast<string>().SequenceEqual(options, StringComparer.OrdinalIgnoreCase)) return;
        category.BeginUpdate();
        category.Items.Clear();
        category.Items.AddRange(options);
        category.SelectedItem = options.FirstOrDefault(value => value.Equals(selected, StringComparison.OrdinalIgnoreCase)) ?? options[0];
        category.EndUpdate();
    }

    private static Control CreateResourceCard(Form owner, FlowLayoutPanel container, LearnEaseRecord resource)
    {
        var details = AdminResources.ParseResourceDetails(resource.Details);
        var width = Math.Clamp((container.ClientSize.Width - 56) / 3, 280, 460);
        var card = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Height = 380,
            Margin = new Padding(8),
            Width = width
        };
        var header = new Panel
        {
            BackColor = Color.FromArgb(233, 242, 248),
            Dock = DockStyle.Top,
            Height = 112
        };
        var headerText = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Bahnschrift", 15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(76, 120, 157),
            Text = "LEARNING RESOURCE",
            TextAlign = ContentAlignment.MiddleCenter
        };
        header.Controls.Add(headerText);
        var category = new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(83, 120, 153),
            Location = new Point(18, 126),
            Size = new Size(width - 36, 22),
            Text = details.Category.ToUpperInvariant()
        };
        var title = new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 60, 97),
            Location = new Point(18, 153),
            Size = new Size(width - 36, 54),
            Text = resource.Name
        };
        var updated = new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = Color.FromArgb(112, 126, 145),
            Location = new Point(18, 207),
            Size = new Size(width - 36, 18),
            Text = resource.Status.Equals("Pending Review", StringComparison.OrdinalIgnoreCase)
                ? $"Suggested by {GetResourceContributor(resource)}"
                : $"Added {resource.CreatedAt:MMM d, yyyy}"
        };
        var content = new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 10F),
            ForeColor = Color.FromArgb(52, 75, 103),
            Location = new Point(18, 229),
            Size = new Size(width - 36, 62),
            Text = details.Content
        };
        var states = owner is ParentResources or TeachersResources
            ? AppServices.GetUserResourceStates()
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hasState = states.TryGetValue(resource.Id, out var currentState);
        var statusText = owner is AdminResources
            ? GetResourceActivity(resource.Id)
            : !hasState ? "Not started" : currentState switch
            {
                "In Progress" => "In progress",
                "Saved" => "Saved for later",
                "Completed" => "Completed",
                _ => currentState
            };
        var isAdmin = owner is AdminResources;
        var isPending = resource.Status.Equals("Pending Review", StringComparison.OrdinalIgnoreCase);
        var status = new Label
        {
            AutoEllipsis = true,
            BackColor = statusText == "Completed" ? Color.FromArgb(226, 243, 232) :
                isPending ? Color.FromArgb(255, 243, 219) : Color.FromArgb(237, 244, 251),
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = statusText == "Completed" ? Color.FromArgb(36, 112, 70) :
                isPending ? Color.FromArgb(140, 91, 20) : Color.FromArgb(60, 94, 132),
            Location = new Point(18, 294),
            Size = new Size(width - 36, 20),
            Text = isAdmin ? $"{resource.Status.ToUpperInvariant()}  ·  {statusText}" : $"YOUR STATUS  ·  {statusText}",
            TextAlign = ContentAlignment.MiddleLeft
        };
        var readButton = CreateActionButton(isPending && isAdmin ? "Review guide" : "Read guide  →", Color.Navy, Color.White,
            new Point(18, 326), new Size(isAdmin ? 104 : 112, 38));
        readButton.Click += (_, _) => OpenResource(owner, resource);
        card.Controls.AddRange(new Control[] { header, category, title, content, status, readButton });

        if (isAdmin && isPending)
        {
            var approve = CreateActionButton("Publish", Color.FromArgb(34, 123, 81), Color.White,
                new Point(128, 326), new Size(86, 38));
            approve.Click += (_, _) => ReviewSuggestion(owner, resource, "Published");
            var reject = CreateActionButton("Reject", Color.FromArgb(246, 238, 238), Color.FromArgb(139, 55, 55),
                new Point(220, 326), new Size(82, 38));
            reject.Click += (_, _) => ReviewSuggestion(owner, resource, "Rejected");
            card.Controls.AddRange(new Control[] { approve, reject });
        }
        else if (isAdmin)
        {
            var edit = CreateActionButton("Edit", Color.FromArgb(239, 244, 249), Color.Navy,
                new Point(138, 326), new Size(72, 38));
            edit.Click += (_, _) => EditResource(owner, resource);
            var archive = CreateActionButton("Archive", Color.FromArgb(246, 238, 238), Color.FromArgb(139, 55, 55),
                new Point(216, 326), new Size(86, 38));
            archive.Click += (_, _) => ArchiveResource(owner, resource);
            card.Controls.AddRange(new Control[] { edit, archive });
        }
        else
        {
            var isSaved = hasState && currentState!.Equals("Saved", StringComparison.OrdinalIgnoreCase);
            var isCompleted = hasState && currentState!.Equals("Completed", StringComparison.OrdinalIgnoreCase);
            var saveButton = CreateActionButton(isCompleted ? "Completed ✓" : isSaved ? "Remove saved" : "Save for later",
                isCompleted ? Color.FromArgb(226, 243, 232) : Color.FromArgb(239, 244, 249),
                isCompleted ? Color.FromArgb(36, 112, 70) : Color.Navy,
                new Point(width - 138, 326), new Size(120, 38));
            saveButton.Enabled = !isCompleted;
            saveButton.Click += (_, _) =>
            {
                try
                {
                    AppServices.SetUserResourceState(resource.Id, isSaved ? "" : "Saved");
                    Refresh(owner);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
                {
                    MessageBox.Show(owner, $"The resource library could not be updated: {ex.Message}", "Library update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            card.Controls.Add(saveButton);
        }
        return card;
    }

    private static Button CreateActionButton(string text, Color backColor, Color foreColor, Point location, Size size)
    {
        var button = new Button
        {
            BackColor = backColor,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = foreColor,
            Location = location,
            Size = size,
            Text = text
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(220, 229, 239);
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private static void ReviewSuggestion(Form owner, LearnEaseRecord resource, string decision)
    {
        var verb = decision == "Published" ? "publish" : "reject";
        if (MessageBox.Show(owner, $"Are you sure you want to {verb} ‘{resource.Name}’?", "Review suggestion",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            AppServices.ReviewResource(resource.Id, decision);
            Refresh(owner);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(owner, $"The guide could not be reviewed: {ex.Message}", "Review failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void ArchiveResource(Form owner, LearnEaseRecord resource)
    {
        if (MessageBox.Show(owner, $"Archive ‘{resource.Name}’? Readers will no longer see it in the library.",
            "Archive guide", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            AppServices.ArchiveRecord(resource.Id);
            Refresh(owner);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(owner, $"The guide could not be archived: {ex.Message}", "Archive failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void EditResource(Form owner, LearnEaseRecord resource)
    {
        var details = AdminResources.ParseResourceDetails(resource.Details);
        using var dialog = new ResourceEditorDialog(resource.Name, details.Category, details.Content, true);
        if (dialog.ShowDialog(owner) != DialogResult.OK) return;
        try
        {
            AppServices.UpdateResource(resource.Id, dialog.ResourceTitle, dialog.Category, dialog.Content);
            Refresh(owner);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(owner, $"The guide could not be updated: {ex.Message}", "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string GetResourceContributor(LearnEaseRecord resource)
    {
        var value = resource.Details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split(':', 2, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2 && parts[0].Equals("Contributor", StringComparison.OrdinalIgnoreCase))
            .Select(parts => parts[1])
            .FirstOrDefault();
        return string.IsNullOrWhiteSpace(value) ? resource.Owner : value;
    }

    private static string GetResourceActivity(string resourceId)
    {
        var activity = AppServices.GetRecords("UserResources")
            .Where(record => record.Name.Equals(resourceId, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var completed = activity.Count(record => record.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
        var inProgress = activity.Count(record => record.Status.Equals("In Progress", StringComparison.OrdinalIgnoreCase));
        var saved = activity.Count(record => record.Status.Equals("Saved", StringComparison.OrdinalIgnoreCase));
        return completed + inProgress + saved == 0
            ? "No reader activity yet"
            : $"{completed} completed · {inProgress} in progress · {saved} saved";
    }

    public static void CreateResource(Form owner)
    {
        if (owner is not (AdminResources or ParentResources or TeachersResources)) return;
        using var dialog = new ResourceEditorDialog();
        if (dialog.ShowDialog(owner) != DialogResult.OK) return;
        try
        {
            var resource = AppServices.SubmitResource(dialog.ResourceTitle, dialog.Category, dialog.Content);
            if (owner is not AdminResources)
                MessageBox.Show(owner, $"‘{resource.Name}’ has been sent to the admin for review. It will appear in the shared library after approval.",
                    "Suggestion submitted", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Refresh(owner);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(owner, $"The guide could not be submitted: {ex.Message}", "Submission failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static Control CreateEmptyCard(Form form, FlowLayoutPanel container)
    {
        var hasFilter = !string.IsNullOrWhiteSpace(FindControl(form, "guna2TextBox1")?.Text) ||
            FindControl(form, "resourceCategoryFilter") is ComboBox category && category.SelectedIndex > 0 ||
            FindControl(form, "resourceProgressFilter") is ComboBox progress && progress.SelectedIndex > 0;
        return new Label
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 12F),
            ForeColor = Color.FromArgb(65, 75, 92),
            Height = 120,
            Margin = new Padding(8),
            Text = hasFilter
                ? "No guides match your current search or filters. Clear a filter to browse the full library."
                : form is AdminResources
                    ? "No guides are in this view yet. Add a guide or change the status filter to review other submissions."
                    : "No published learning resources are available yet. Check back after your care team adds a guide.",
            TextAlign = ContentAlignment.MiddleCenter,
            Width = Math.Min(460, Math.Max(280, container.ClientSize.Width - 56))
        };
    }

    private static void OpenResource(Form owner, LearnEaseRecord resource)
    {
        var details = AdminResources.ParseResourceDetails(resource.Details);
        var canTrack = owner is ParentResources or TeachersResources;
        var states = canTrack ? AppServices.GetUserResourceStates() : new Dictionary<string, string>();
        var hasState = states.TryGetValue(resource.Id, out var state);
        var isCompleted = hasState && state!.Equals("Completed", StringComparison.OrdinalIgnoreCase);
        if (canTrack && !isCompleted && (!hasState || !state!.Equals("In Progress", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                AppServices.SetUserResourceState(resource.Id, "In Progress");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                MessageBox.Show(owner, $"Your reading progress could not be started: {ex.Message}", "Progress not saved", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }
        using var preview = new ResourcePreviewDialog(resource.Name, details.Category, details.Content, canTrack, isCompleted);
        if (preview.ShowDialog(owner) != DialogResult.Yes)
        {
            if (canTrack) Refresh(owner);
            return;
        }
        try
        {
            AppServices.SetUserResourceState(resource.Id, "Completed");
            Refresh(owner);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(owner, $"The completion status could not be saved: {ex.Message}", "Progress not saved", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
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