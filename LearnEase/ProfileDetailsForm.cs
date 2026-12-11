using System.Drawing.Drawing2D;

namespace LearnEase;

internal sealed class ProfileDetailsForm : Form
{
    public ProfileDetailsForm()
    {
        Text = "My profile";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(760, 560);
        MinimumSize = new Size(640, 500);
        MaximizeBox = false;
        MinimizeBox = false;
        AccessibleName = "LearnEase account profile";
        LearnEaseTheme.StyleDialog(this);

        var header = new Panel { Dock = DockStyle.Top, Height = 156, BackColor = LearnEaseTheme.Navy };
        var avatar = new Panel { Location = new Point(32, 38), Size = new Size(78, 78), BackColor = Color.Transparent };
        avatar.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(LearnEaseTheme.Blue);
            using var font = new Font("Bahnschrift", 23F, FontStyle.Bold);
            e.Graphics.FillEllipse(brush, 0, 0, avatar.Width - 1, avatar.Height - 1);
            TextRenderer.DrawText(e.Graphics, GetInitials(AppServices.CurrentName), font, avatar.ClientRectangle,
                Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        var name = new Label
        {
            AutoSize = true,
            Location = new Point(132, 42),
            Text = AppServices.CurrentName,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Bahnschrift", 21F, FontStyle.Bold)
        };
        var role = new Label
        {
            AutoSize = true,
            Location = new Point(134, 87),
            Text = FriendlyRole(AppServices.CurrentRole),
            ForeColor = Color.FromArgb(220, 232, 255),
            BackColor = Color.Transparent,
            Font = new Font("Bahnschrift", 11F)
        };
        var signedIn = new Label
        {
            AutoSize = true,
            Location = new Point(134, 115),
            Text = "ACTIVE SESSION",
            ForeColor = Color.FromArgb(180, 240, 210),
            BackColor = Color.Transparent,
            Font = new Font("Bahnschrift", 9F, FontStyle.Bold)
        };
        header.Controls.AddRange(new Control[] { avatar, name, role, signedIn });

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(30), BackColor = LearnEaseTheme.Canvas };
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(24), BorderStyle = BorderStyle.FixedSingle };
        var cardTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 38,
            Text = "Account details",
            ForeColor = LearnEaseTheme.Navy,
            Font = new Font("Bahnschrift", 15F, FontStyle.Bold)
        };
        var cardDescription = new Label
        {
            Dock = DockStyle.Top,
            Height = 36,
            Text = "These details identify your LearnEase account and active workspace.",
            ForeColor = LearnEaseTheme.Text,
            Font = new Font("Bahnschrift", 10F)
        };
        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(0, 10, 0, 0),
            BackColor = Color.White
        };
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var row = 0; row < 3; row++) details.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        AddDetailRow(details, 0, "Full name", AppServices.CurrentName);
        AddDetailRow(details, 1, "Email address", AppServices.CurrentEmail);
        AddDetailRow(details, 2, "Workspace role", FriendlyRole(AppServices.CurrentRole));
        card.Controls.Add(details);
        card.Controls.Add(cardDescription);
        card.Controls.Add(cardTitle);
        body.Controls.Add(card);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 76,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(20, 14, 24, 12),
            WrapContents = false,
            BackColor = Color.White
        };
        var close = CreateButton("Close", DialogResult.OK, false);
        var edit = CreateButton("Edit profile", DialogResult.Retry, true);
        var settings = CreateButton("Settings and accessibility", DialogResult.Ignore, false);
        footer.Controls.AddRange(new Control[] { close, edit, settings });

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);
        AcceptButton = close;
        CancelButton = close;
    }

    private static void AddDetailRow(TableLayoutPanel layout, int row, string labelText, string value)
    {
        layout.Controls.Add(new Label
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = LearnEaseTheme.Text,
            Font = new Font("Bahnschrift", 10F, FontStyle.Bold)
        }, 0, row);
        layout.Controls.Add(new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            ForeColor = LearnEaseTheme.Navy,
            Font = new Font("Bahnschrift", 11F)
        }, 1, row);
    }

    private static Button CreateButton(string text, DialogResult result, bool primary)
    {
        var button = new Button
        {
            Text = text,
            DialogResult = result,
            Width = text.Length > 17 ? 190 : 128,
            Height = 42,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? LearnEaseTheme.Blue : LearnEaseTheme.Canvas,
            ForeColor = primary ? Color.White : LearnEaseTheme.Navy,
            Font = new Font("Bahnschrift", 10F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 0, 0, 0)
        };
        button.FlatAppearance.BorderColor = LearnEaseTheme.Border;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        return button;
    }

    private static string FriendlyRole(string role) => role.Equals("Parent", StringComparison.OrdinalIgnoreCase)
        ? "Parent / Guardian"
        : role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? "Administrator" : role;

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "LE";
        return string.Concat(parts.Take(2).Select(part => char.ToUpperInvariant(part[0])));
    }
}