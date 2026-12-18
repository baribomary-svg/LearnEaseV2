using System;
using System.Drawing;
using System.Windows.Forms;

namespace LearnEase;

internal sealed class ResourceEditorDialog : Form
{
    private readonly TextBox titleInput = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11F) };
    private readonly TextBox categoryInput = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11F) };
    private readonly TextBox contentInput = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11F), Multiline = true, ScrollBars = ScrollBars.Vertical };

    public string ResourceTitle => titleInput.Text.Trim();
    public string Category => categoryInput.Text.Trim();
    public string Content => contentInput.Text.Trim();

    public ResourceEditorDialog(string title = "", string category = "", string content = "", bool isEditing = false)
    {
        Text = isEditing ? "Edit learning resource" : "Add a learning resource";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(620, 610);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        titleInput.Text = title;
        titleInput.PlaceholderText = "e.g. A calmer morning routine";
        categoryInput.Text = category;
        categoryInput.PlaceholderText = "e.g. Home practice";
        contentInput.Text = content;
        contentInput.PlaceholderText = "Add practical, step-by-step guidance...";

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(30),
            ColumnCount = 1,
            RowCount = 7,
            BackColor = Color.White
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.Controls.Add(CreateLabel("Guide title"), 0, 0);
        layout.Controls.Add(titleInput, 0, 1);
        layout.Controls.Add(CreateLabel("Category"), 0, 2);
        layout.Controls.Add(categoryInput, 0, 3);
        layout.Controls.Add(CreateLabel("Guide content"), 0, 4);
        layout.Controls.Add(contentInput, 0, 5);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var save = new Button
        {
            Text = isEditing ? "Save changes" : "Save resource",
            DialogResult = DialogResult.None,
            BackColor = Color.FromArgb(31, 78, 121),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Size = new Size(150, 42),
            UseVisualStyleBackColor = false
        };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(ResourceTitle) || string.IsNullOrWhiteSpace(Category) || string.IsNullOrWhiteSpace(Content))
            {
                MessageBox.Show(this, "Please fill in the title, category, and guide content.", "Required information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancel = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(40, 60, 85),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10F),
            Size = new Size(105, 42)
        };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 6);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private static Label CreateLabel(string text) => new()
    {
        AutoSize = true,
        Text = text,
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.FromArgb(43, 66, 94),
        Margin = new Padding(0, 14, 0, 6)
    };
}

internal sealed class ResourcePreviewDialog : Form
{
    public ResourcePreviewDialog(string title, string category, string content, bool canTrack = false, bool isCompleted = false)
    {
        Text = "LearnEase — Learning guide";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(620, 420);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(30),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.White
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            ForeColor = Color.FromArgb(29, 61, 100),
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 0);
        layout.Controls.Add(new Label
        {
            Text = category.ToUpperInvariant(),
            AutoSize = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(80, 120, 157),
            Margin = new Padding(0, 0, 0, 18)
        }, 0, 1);
        layout.Controls.Add(new TextBox
        {
            Text = content,
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            Font = new Font("Segoe UI", 11F),
            ForeColor = Color.FromArgb(67, 87, 112)
        }, 0, 2);
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 5, 0, 0)
        };
        var close = new Button
        {
            Text = "Close",
            DialogResult = DialogResult.OK,
            Size = new Size(100, 38),
            BackColor = Color.White,
            ForeColor = Color.FromArgb(40, 60, 85),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10F)
        };
        actions.Controls.Add(close);
        if (canTrack)
        {
            var completed = new Button
            {
                Text = isCompleted ? "Completed" : "Mark completed",
                DialogResult = isCompleted ? DialogResult.None : DialogResult.Yes,
                Enabled = !isCompleted,
                Size = new Size(160, 38),
                BackColor = isCompleted ? Color.FromArgb(225, 241, 232) : Color.Navy,
                ForeColor = isCompleted ? Color.DarkGreen : Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Margin = new Padding(0, 0, 10, 0)
            };
            actions.Controls.Add(completed);
        }
        layout.Controls.Add(actions, 0, 3);
        Controls.Add(layout);
        AcceptButton = close;
    }
}
