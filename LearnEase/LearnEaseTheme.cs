using System.Drawing.Drawing2D;

namespace LearnEase;

internal static class LearnEaseTheme
{
    public static readonly Color Navy = Color.FromArgb(20, 38, 76);
    public static readonly Color Blue = Color.FromArgb(48, 105, 210);
    public static readonly Color Canvas = Color.FromArgb(245, 247, 251);
    public static readonly Color Border = Color.FromArgb(222, 229, 239);
    public static readonly Color Text = Color.FromArgb(38, 50, 70);
    public static readonly Color MutedText = Color.FromArgb(102, 116, 138);
    public static readonly Color Sidebar = Color.FromArgb(18, 31, 65);
    public static readonly Color Surface = Color.White;

    public static void ApplyPortal(Form form)
    {
        form.BackColor = Canvas;
        form.ForeColor = Text;
        form.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        form.MinimumSize = new Size(Math.Max(form.MinimumSize.Width, 960), Math.Max(form.MinimumSize.Height, 640));
        StylePortalControls(form, form);
    }

    private static void StylePortalControls(Control parent, Form form)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is Guna.UI2.WinForms.Guna2Panel panel)
            {
                var isSidebar = (panel.Name.Equals("panel1", StringComparison.OrdinalIgnoreCase) ||
                    panel.Name.Equals("panel2", StringComparison.OrdinalIgnoreCase)) &&
                    panel.Controls.OfType<ButtonBase>().Count() >= 4;
                if (isSidebar)
                {
                    panel.FillColor = Sidebar;
                    panel.BackColor = Sidebar;
                }
                else
                {
                    panel.BackColor = Color.Transparent;
                    panel.BorderRadius = Math.Max(panel.BorderRadius, 10);
                }
            }

            if (control is Guna.UI2.WinForms.Guna2Button gunaButton)
            {
                gunaButton.BorderRadius = Math.Max(gunaButton.BorderRadius, 8);
                gunaButton.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                gunaButton.Cursor = Cursors.Hand;
                gunaButton.HoverState.FillColor = IsNavigationButton(gunaButton.Parent, form)
                    ? Color.FromArgb(38, 58, 103)
                    : Blue;
            }
            else if (control is Button button)
            {
                button.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                button.Cursor = Cursors.Hand;
            }

            if (control is Guna.UI2.WinForms.Guna2TextBox textBox)
            {
                textBox.BorderRadius = Math.Max(textBox.BorderRadius, 7);
                textBox.Font = new Font("Segoe UI", 9.5F);
                textBox.FocusedState.BorderColor = Blue;
            }
            else if (control is Guna.UI2.WinForms.Guna2ComboBox comboBox)
            {
                comboBox.BorderRadius = Math.Max(comboBox.BorderRadius, 7);
                comboBox.Font = new Font("Segoe UI", 9.5F);
                comboBox.FocusedState.BorderColor = Blue;
            }

            if (control is Label label && label.ForeColor == Color.DimGray)
                label.ForeColor = MutedText;

            StylePortalControls(control, form);
        }
    }

    private static bool IsNavigationButton(Control? parent, Form form)
    {
        if (parent == null) return false;
        return (parent.Name.Equals("panel1", StringComparison.OrdinalIgnoreCase) ||
            parent.Name.Equals("panel2", StringComparison.OrdinalIgnoreCase)) &&
            parent.Controls.OfType<ButtonBase>().Count() >= 4;
    }

    public static void StyleDialog(Form form)
    {
        form.BackColor = Canvas;
        form.Font = new Font("Bahnschrift", 10F, FontStyle.Regular);
        form.ForeColor = Text;
        StyleControls(form);
    }

    public static void StyleMenu(ContextMenuStrip menu)
    {
        menu.Renderer = new ToolStripProfessionalRenderer(new LearnEaseColorTable());
        menu.Font = new Font("Bahnschrift", 10F, FontStyle.Regular);
        menu.BackColor = Color.White;
        menu.ForeColor = Navy;
        menu.Padding = new Padding(6);
        menu.ShowImageMargin = false;
        foreach (ToolStripItem item in menu.Items)
        {
            item.ForeColor = Navy;
            item.Padding = new Padding(10, 7, 10, 7);
            if (item is ToolStripMenuItem menuItem && menuItem.Enabled) menuItem.AutoSize = true;
        }
    }

    private static void StyleControls(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is TableLayoutPanel or FlowLayoutPanel or Panel)
                control.BackColor = Color.White;
            if (control is Label label)
            {
                label.ForeColor = Text;
                label.Font = new Font("Bahnschrift", label.Font.Size < 10 ? 10F : label.Font.Size, label.Font.Style);
            }
            if (control is TextBox textBox)
            {
                textBox.BackColor = Color.White;
                textBox.ForeColor = Text;
                textBox.BorderStyle = BorderStyle.FixedSingle;
                textBox.Font = new Font("Bahnschrift", 10F, FontStyle.Regular);
            }
            if (control is ComboBox comboBox)
            {
                comboBox.BackColor = Color.White;
                comboBox.ForeColor = Text;
                comboBox.Font = new Font("Bahnschrift", 10F, FontStyle.Regular);
            }
            if (control is Button button)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.BackColor = button.Text.Equals("Cancel", StringComparison.OrdinalIgnoreCase) ? Canvas : Blue;
                button.ForeColor = button.Text.Equals("Cancel", StringComparison.OrdinalIgnoreCase) ? Navy : Color.White;
                button.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
                button.Height = Math.Max(button.Height, 38);
                button.Cursor = Cursors.Hand;
            }
            if (control is ListView listView)
            {
                listView.BackColor = Color.White;
                listView.ForeColor = Text;
                listView.BorderStyle = BorderStyle.None;
                listView.Font = new Font("Bahnschrift", 10F, FontStyle.Regular);
            }
            StyleControls(control);
        }
    }

    private sealed class LearnEaseColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Color.FromArgb(225, 238, 255);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(225, 238, 255);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(225, 238, 255);
        public override Color ToolStripDropDownBackground => Color.White;
        public override Color MenuBorder => Border;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Color.White;
    }
}

internal static class ThemedMessageBox
{
    public static DialogResult Show(string text) => Show(text, "LearnEase", MessageBoxButtons.OK, MessageBoxIcon.None);

    public static DialogResult Show(string text, string caption) => Show(text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);

    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        using var messageFont = new Font("Bahnschrift", 11F, FontStyle.Regular);
        var measuredMessage = TextRenderer.MeasureText(text, messageFont, new Size(390, 1000), TextFormatFlags.WordBreak);
        using var dialog = new Form
        {
            Text = caption,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            BackColor = LearnEaseTheme.Canvas,
            Font = new Font("Bahnschrift", 10F, FontStyle.Regular),
            ForeColor = LearnEaseTheme.Text,
            ClientSize = new Size(520, Math.Clamp(measuredMessage.Height + 164, 220, 500))
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = LearnEaseTheme.Navy };
        var title = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Bahnschrift", 15F, FontStyle.Bold)
        };
        header.Controls.Add(title);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(24, 20, 24, 12) };
        var iconLabel = new Label
        {
            Text = IconGlyph(icon),
            Dock = DockStyle.Left,
            Width = 48,
            TextAlign = ContentAlignment.TopCenter,
            ForeColor = IconColor(icon),
            Font = new Font("Bahnschrift", 20F, FontStyle.Bold)
        };
        var message = new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            AutoEllipsis = false,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = LearnEaseTheme.Text,
            Font = messageFont
        };
        body.Controls.Add(message);
        if (!string.IsNullOrEmpty(iconLabel.Text)) body.Controls.Add(iconLabel);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(18, 8, 18, 8),
            BackColor = LearnEaseTheme.Canvas,
            WrapContents = false
        };
        var results = GetButtons(buttons);
        foreach (var (label, result, primary) in results)
        {
            var button = new Button
            {
                Text = label,
                DialogResult = result,
                Width = label.Length > 13 ? 148 : 112,
                Height = 40,
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? LearnEaseTheme.Blue : Color.White,
                ForeColor = primary ? Color.White : LearnEaseTheme.Navy,
                Font = new Font("Bahnschrift", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 2, 0, 2)
            };
            button.FlatAppearance.BorderColor = LearnEaseTheme.Border;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            footer.Controls.Add(button);
            if (result == DialogResult.OK || result == DialogResult.Yes) dialog.AcceptButton = button;
            if (result == DialogResult.Cancel) dialog.CancelButton = button;
        }

        dialog.Controls.Add(body);
        dialog.Controls.Add(footer);
        dialog.Controls.Add(header);
        dialog.Shown += (_, _) =>
        {
            var owner = Form.ActiveForm;
            if (owner != null && !ReferenceEquals(owner, dialog))
                dialog.Location = new Point(owner.Left + (owner.Width - dialog.Width) / 2, owner.Top + (owner.Height - dialog.Height) / 2);
        };
        var activeOwner = Form.ActiveForm;
        return activeOwner != null && !activeOwner.IsDisposed ? dialog.ShowDialog(activeOwner) : dialog.ShowDialog();
    }

    private static IReadOnlyList<(string Label, DialogResult Result, bool Primary)> GetButtons(MessageBoxButtons buttons) => buttons switch
    {
        MessageBoxButtons.YesNo => new[] { ("No", DialogResult.No, false), ("Yes", DialogResult.Yes, true) },
        MessageBoxButtons.YesNoCancel => new[] { ("Cancel", DialogResult.Cancel, false), ("Request changes", DialogResult.No, false), ("Confirm", DialogResult.Yes, true) },
        MessageBoxButtons.OKCancel => new[] { ("Cancel", DialogResult.Cancel, false), ("OK", DialogResult.OK, true) },
        _ => new[] { ("OK", DialogResult.OK, true) }
    };

    private static string IconGlyph(MessageBoxIcon icon) => icon switch
    {
        MessageBoxIcon.Error or MessageBoxIcon.Hand or MessageBoxIcon.Stop => "!",
        MessageBoxIcon.Warning or MessageBoxIcon.Exclamation => "!",
        MessageBoxIcon.Information or MessageBoxIcon.Asterisk => "i",
        MessageBoxIcon.Question => "?",
        _ => ""
    };

    private static Color IconColor(MessageBoxIcon icon) => icon switch
    {
        MessageBoxIcon.Error or MessageBoxIcon.Hand or MessageBoxIcon.Stop => Color.FromArgb(196, 55, 55),
        MessageBoxIcon.Warning or MessageBoxIcon.Exclamation => Color.FromArgb(201, 130, 25),
        _ => LearnEaseTheme.Blue
    };
}
