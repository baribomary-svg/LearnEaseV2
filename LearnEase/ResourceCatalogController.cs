using System.Drawing;
using System.Windows.Forms;

namespace LearnEase;

internal static class ResourceCatalogController
{
    private const string CardsPanelName = "resourceCardsPanel";

    public static void Configure(Form form)
    {
        if (form is not (ParentResources or TeachersResources)) return;

        foreach (var name in new[] { "guna2GradientPanel1", "guna2GradientPanel2", "guna2GradientPanel3" })
            if (FindControl(form, name) is Control card) card.Visible = false;

        if (FindControl(form, "guna2Button4") is Control addButton) addButton.Visible = false;
        if (FindControl(form, "guna2ComboBox1") is Control schoolYearSelector) schoolYearSelector.Visible = false;

        var cards = new[] { "guna2GradientPanel1", "guna2GradientPanel2", "guna2GradientPanel3" }
            .Select(name => FindControl(form, name))
            .OfType<Control>()
            .ToArray();
        if (cards.Length == 0) return;

        var left = cards.Min(card => card.Left);
        var top = cards.Min(card => card.Top);
        var right = cards.Max(card => card.Right);
        var bottom = cards.Max(card => card.Bottom);
        var cardPanel = new FlowLayoutPanel
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AutoScroll = true,
            BackColor = Color.FromArgb(239, 244, 249),
            FlowDirection = FlowDirection.LeftToRight,
            Location = new Point(left, top),
            Name = CardsPanelName,
            Padding = new Padding(10),
            Size = new Size(right - left, bottom - top)
        };
        cardPanel.Resize += (_, _) => Refresh(form);
        form.Controls.Add(cardPanel);
        cardPanel.BringToFront();

        if (FindControl(form, "guna2TextBox1") is Guna.UI2.WinForms.Guna2TextBox search)
        {
            search.PlaceholderText = "Search learning resources...";
            search.AccessibleName = "Search published learning resources";
            search.TextChanged += (_, _) => Refresh(form);
        }
    }

    public static void Refresh(Form form)
    {
        if (FindControl(form, CardsPanelName) is not FlowLayoutPanel cardPanel || cardPanel.IsDisposed) return;

        var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ?? "";
        var resources = AppServices.GetRecords("Resources")
            .Where(record => record.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) ||
                record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
            .Where(record => string.IsNullOrWhiteSpace(query) || record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.CreatedAt)
            .ToArray();

        cardPanel.SuspendLayout();
        foreach (Control oldCard in cardPanel.Controls.Cast<Control>().ToArray())
            oldCard.Dispose();
        cardPanel.Controls.Clear();
        foreach (var resource in resources)
            cardPanel.Controls.Add(CreateResourceCard(form, cardPanel, resource));

        if (resources.Length == 0)
            cardPanel.Controls.Add(CreateEmptyCard(cardPanel));
        cardPanel.ResumeLayout();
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
        var content = new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 10F),
            ForeColor = Color.FromArgb(52, 75, 103),
            Location = new Point(18, 216),
            Size = new Size(width - 36, 78),
            Text = details.Content
        };
        var readButton = new Button
        {
            BackColor = Color.Navy,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(18, 316),
            Size = new Size(160, 42),
            Text = "Read guide  →"
        };
        readButton.FlatAppearance.BorderSize = 0;
        readButton.Click += (_, _) => OpenResource(owner, resource);
        card.Controls.AddRange(new Control[] { header, category, title, content, readButton });
        return card;
    }

    private static Control CreateEmptyCard(FlowLayoutPanel container)
    {
        return new Label
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 12F),
            ForeColor = Color.FromArgb(65, 75, 92),
            Height = 120,
            Margin = new Padding(8),
            Text = "No published learning resources found.",
            TextAlign = ContentAlignment.MiddleCenter,
            Width = Math.Min(460, Math.Max(280, container.ClientSize.Width - 56))
        };
    }

    private static void OpenResource(Form owner, LearnEaseRecord resource)
    {
        var details = AdminResources.ParseResourceDetails(resource.Details);
        using var preview = new ResourcePreviewDialog(resource.Name, details.Category, details.Content);
        preview.ShowDialog(owner);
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