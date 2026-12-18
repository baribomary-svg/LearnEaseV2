using System.Drawing;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Forms;

namespace LearnEase;

internal sealed class UserInterfacePreferences
{
    public float TextScale { get; set; } = 1F;
    public bool HighContrast { get; set; }
    public bool CompactTables { get; set; }
    public bool ShowNotifications { get; set; } = true;
    public bool ConfirmBeforeLogout { get; set; } = true;
    public bool ShowTableTooltips { get; set; } = true;
    public bool AutoRefreshMessages { get; set; } = true;
    public bool ShowNotificationPreviews { get; set; } = true;
    public bool ReduceMotion { get; set; }

    public static void Apply(Form form, UserInterfacePreferences preferences)
    {
        var controls = Descendants(form).Prepend(form).ToArray();
        var states = controls.Select(control => (Control: control,
            State: ControlStates.GetValue(control, static item => new ControlStyleState(item)))).ToArray();
        foreach (var (control, state) in states)
        {
            ApplyContrast(control, state, preferences.HighContrast);
            ApplyFont(control, state, preferences.TextScale);
            ApplyGridDensity(control, state, preferences.CompactTables, preferences.ShowTableTooltips);
            ApplyGridTextSize(control, state, preferences.TextScale);
        }
    }

    private static void ApplyFont(Control control, ControlStyleState state, float scale)
    {
        if (state.InheritsFont) return;
        if (Math.Abs(state.AppliedTextScale - scale) < 0.001F) return;
        var previousFont = state.GeneratedFont;
        if (Math.Abs(scale - 1F) < 0.001F)
        {
            control.Font = state.OriginalFont;
            state.GeneratedFont = null;
        }
        else
        {
            var scaledFont = new Font(state.OriginalFont.FontFamily,
                Math.Max(7F, state.OriginalFont.Size * scale), state.OriginalFont.Style);
            control.Font = scaledFont;
            state.GeneratedFont = scaledFont;
        }
        state.AppliedTextScale = scale;
        previousFont?.Dispose();
    }

    private static void ApplyGridDensity(Control control, ControlStyleState state, bool compact, bool showTooltips)
    {
        if (control is not DataGridView grid) return;
        grid.RowTemplate.Height = Math.Max(24, state.OriginalRowHeight - (compact ? 8 : 0));
        grid.DefaultCellStyle.Padding = compact ? new Padding(3, 1, 3, 1) : new Padding(6, 3, 6, 3);
        grid.ShowCellToolTips = showTooltips;
    }

    private static void ApplyGridTextSize(Control control, ControlStyleState state, float scale)
    {
        if (control is not DataGridView grid) return;
        foreach (var font in state.GeneratedGridFonts) font.Dispose();
        state.GeneratedGridFonts.Clear();

        Font? ScaledFont(Font? original)
        {
            if (original is null) return null;
            var source = original;
            if (Math.Abs(scale - 1F) < 0.001F) return source;
            var scaled = new Font(source.FontFamily, Math.Max(7F, source.Size * scale), source.Style);
            state.GeneratedGridFonts.Add(scaled);
            return scaled;
        }

        grid.DefaultCellStyle.Font = ScaledFont(state.OriginalCellStyle.Font);
        grid.AlternatingRowsDefaultCellStyle.Font = ScaledFont(state.OriginalAlternatingStyle.Font);
        grid.ColumnHeadersDefaultCellStyle.Font = ScaledFont(state.OriginalHeaderStyle.Font);
    }

    private static void ApplyContrast(Control control, ControlStyleState state, bool highContrast)
    {
        control.ForeColor = highContrast ? SystemColors.WindowText : state.OriginalForeColor;
        if (state.OriginalBackColor != Color.Transparent)
            control.BackColor = highContrast ? SystemColors.Window : state.OriginalBackColor;

        if (control is Guna.UI2.WinForms.Guna2CustomGradientPanel gradientPanel)
        {
            gradientPanel.FillColor = highContrast ? SystemColors.Window : state.GradientFill1;
            gradientPanel.FillColor2 = highContrast ? SystemColors.Window : state.GradientFill2;
            gradientPanel.FillColor3 = highContrast ? SystemColors.Window : state.GradientFill3;
            gradientPanel.FillColor4 = highContrast ? SystemColors.Window : state.GradientFill4;
        }
        else if (control is Guna.UI2.WinForms.Guna2Panel gunaPanel)
        {
            gunaPanel.FillColor = highContrast ? SystemColors.Window : state.GunaFillColor;
            gunaPanel.BorderColor = highContrast ? SystemColors.WindowText : state.GunaBorderColor;
        }
        else if (control is Guna.UI2.WinForms.Guna2Button gunaButton)
        {
            gunaButton.FillColor = highContrast ? SystemColors.Control : state.GunaFillColor;
            gunaButton.ForeColor = highContrast ? SystemColors.ControlText : state.OriginalForeColor;
            gunaButton.BorderColor = highContrast ? SystemColors.WindowText : state.GunaBorderColor;
        }
        else if (control is Guna.UI2.WinForms.Guna2TextBox gunaTextBox)
        {
            gunaTextBox.FillColor = highContrast ? SystemColors.Window : state.GunaFillColor;
            gunaTextBox.ForeColor = highContrast ? SystemColors.WindowText : state.OriginalForeColor;
            gunaTextBox.BorderColor = highContrast ? SystemColors.WindowText : state.GunaBorderColor;
        }
        else if (control is Guna.UI2.WinForms.Guna2ComboBox gunaComboBox)
        {
            gunaComboBox.FillColor = highContrast ? SystemColors.Window : state.GunaFillColor;
            gunaComboBox.ForeColor = highContrast ? SystemColors.WindowText : state.OriginalForeColor;
            gunaComboBox.BorderColor = highContrast ? SystemColors.WindowText : state.GunaBorderColor;
        }

        if (control is DataGridView grid)
        {
            if (highContrast)
            {
                grid.BackgroundColor = SystemColors.Window;
                grid.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.WindowText;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = SystemColors.Window;
                grid.DefaultCellStyle.BackColor = SystemColors.Window;
                grid.DefaultCellStyle.ForeColor = SystemColors.WindowText;
                grid.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
                grid.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
                grid.AlternatingRowsDefaultCellStyle.BackColor = SystemColors.Control;
                grid.GridColor = SystemColors.WindowText;
            }
            else
            {
                grid.BackgroundColor = state.GridBackgroundColor;
                grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(state.OriginalHeaderStyle);
                grid.DefaultCellStyle = new DataGridViewCellStyle(state.OriginalCellStyle);
                grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle(state.OriginalAlternatingStyle);
                grid.GridColor = state.GridColor;
            }
        }
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static readonly ConditionalWeakTable<Control, ControlStyleState> ControlStates = new();

    private sealed class ControlStyleState
    {
        public Font OriginalFont { get; }
        public bool InheritsFont { get; }
        public Font? GeneratedFont { get; set; }
        public float AppliedTextScale { get; set; } = 1F;
        public Color OriginalBackColor { get; }
        public Color OriginalForeColor { get; }
        public Color GunaFillColor { get; }
        public Color GunaBorderColor { get; }
        public Color GradientFill1 { get; }
        public Color GradientFill2 { get; }
        public Color GradientFill3 { get; }
        public Color GradientFill4 { get; }
        public int OriginalRowHeight { get; }
        public Color GridBackgroundColor { get; }
        public Color GridColor { get; }
        public DataGridViewCellStyle OriginalHeaderStyle { get; }
        public DataGridViewCellStyle OriginalCellStyle { get; }
        public DataGridViewCellStyle OriginalAlternatingStyle { get; }
        public List<Font> GeneratedGridFonts { get; } = new();

        public ControlStyleState(Control control)
        {
            OriginalFont = control.Font;
            InheritsFont = control.Parent != null && ReferenceEquals(control.Font, control.Parent.Font);
            OriginalBackColor = control.BackColor;
            OriginalForeColor = control.ForeColor;
            OriginalRowHeight = control is DataGridView grid ? grid.RowTemplate.Height : 36;
            GridBackgroundColor = control is DataGridView dataGrid ? dataGrid.BackgroundColor : Color.White;
            GridColor = control is DataGridView gridControl ? gridControl.GridColor : Color.White;
            OriginalHeaderStyle = control is DataGridView headerGrid
                ? new DataGridViewCellStyle(headerGrid.ColumnHeadersDefaultCellStyle)
                : new DataGridViewCellStyle();
            OriginalCellStyle = control is DataGridView cellGrid
                ? new DataGridViewCellStyle(cellGrid.DefaultCellStyle)
                : new DataGridViewCellStyle();
            OriginalAlternatingStyle = control is DataGridView alternatingGrid
                ? new DataGridViewCellStyle(alternatingGrid.AlternatingRowsDefaultCellStyle)
                : new DataGridViewCellStyle();

            GunaFillColor = control switch
            {
                Guna.UI2.WinForms.Guna2CustomGradientPanel gradient => gradient.FillColor,
                Guna.UI2.WinForms.Guna2Panel panel => panel.FillColor,
                Guna.UI2.WinForms.Guna2Button button => button.FillColor,
                Guna.UI2.WinForms.Guna2TextBox textBox => textBox.FillColor,
                Guna.UI2.WinForms.Guna2ComboBox comboBox => comboBox.FillColor,
                _ => Color.Empty
            };
            GunaBorderColor = control switch
            {
                Guna.UI2.WinForms.Guna2Panel panel => panel.BorderColor,
                Guna.UI2.WinForms.Guna2Button button => button.BorderColor,
                Guna.UI2.WinForms.Guna2TextBox textBox => textBox.BorderColor,
                Guna.UI2.WinForms.Guna2ComboBox comboBox => comboBox.BorderColor,
                _ => Color.Empty
            };
            if (control is Guna.UI2.WinForms.Guna2CustomGradientPanel customGradient)
            {
                GradientFill1 = customGradient.FillColor;
                GradientFill2 = customGradient.FillColor2;
                GradientFill3 = customGradient.FillColor3;
                GradientFill4 = customGradient.FillColor4;
            }
        }
    }
}

internal static class UserInterfacePreferencesStore
{
    private static readonly string FilePath = Path.Combine(Application.LocalUserAppDataPath, "LearnEase", "user-interface-preferences.json");
    private static Dictionary<string, UserInterfacePreferences>? cachedPreferences;
    private static bool loadWarningShown;

    public static UserInterfacePreferences LoadForCurrentUser()
    {
        EnsureLoaded();
        var key = CurrentUserKey();
        return cachedPreferences!.TryGetValue(key, out var saved)
            ? Copy(saved)
            : new UserInterfacePreferences();
    }

    public static void SaveForCurrentUser(UserInterfacePreferences preferences)
    {
        var key = CurrentUserKey();
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Sign in before saving user preferences.");
        EnsureLoaded();
        cachedPreferences![key] = Copy(preferences);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(cachedPreferences, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void EnsureLoaded()
    {
        if (cachedPreferences != null) return;
        if (!File.Exists(FilePath))
        {
            cachedPreferences = new Dictionary<string, UserInterfacePreferences>(StringComparer.OrdinalIgnoreCase);
            return;
        }

        try
        {
            cachedPreferences = JsonSerializer.Deserialize<Dictionary<string, UserInterfacePreferences>>(File.ReadAllText(FilePath))
                ?? new Dictionary<string, UserInterfacePreferences>(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException exception)
        {
            cachedPreferences = new Dictionary<string, UserInterfacePreferences>(StringComparer.OrdinalIgnoreCase);
            if (!loadWarningShown)
            {
                loadWarningShown = true;
                ThemedMessageBox.Show($"Saved display settings could not be read. Default settings are active.\n\n{exception.Message}",
                    "Settings file unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    private static string CurrentUserKey() => AppServices.CurrentEmail.Trim().ToLowerInvariant();

    private static UserInterfacePreferences Copy(UserInterfacePreferences source) => new()
    {
        TextScale = source.TextScale,
        HighContrast = source.HighContrast,
        CompactTables = source.CompactTables,
        ShowNotifications = source.ShowNotifications,
        ConfirmBeforeLogout = source.ConfirmBeforeLogout,
        ShowTableTooltips = source.ShowTableTooltips,
        AutoRefreshMessages = source.AutoRefreshMessages,
        ShowNotificationPreviews = source.ShowNotificationPreviews,
        ReduceMotion = source.ReduceMotion
    };
}

internal sealed class SettingsAccessibilityForm : Form
{
    private readonly Form owner;
    private readonly ComboBox textSize = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly CheckBox highContrast = new() { Text = "Use high-contrast colors for improved readability", AutoSize = true };
    private readonly CheckBox compactTables = new() { Text = "Use compact rows in data tables", AutoSize = true };
    private readonly CheckBox showTableTooltips = new() { Text = "Show helpful table-cell tooltips", AutoSize = true };
    private readonly CheckBox showNotifications = new() { Text = "Enable in-app notifications", AutoSize = true };
    private readonly CheckBox confirmBeforeLogout = new() { Text = "Ask before logging out", AutoSize = true };
    private readonly CheckBox autoRefreshMessages = new() { Text = "Refresh conversations automatically", AutoSize = true };
    private readonly CheckBox showNotificationPreviews = new() { Text = "Show message previews in the notification menu", AutoSize = true };
    private readonly CheckBox reduceMotion = new() { Text = "Reduce interface fade animations", AutoSize = true };
    private readonly Label saveStatus = new() { AutoSize = true, ForeColor = LearnEaseTheme.Text };

    public SettingsAccessibilityForm(Form owner)
    {
        this.owner = owner;
        Text = "Settings and Accessibility";
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.Sizable;
        Bounds = owner.Bounds;
        ClientSize = owner.ClientSize;
        MinimumSize = new Size(Math.Min(860, Math.Max(640, owner.Width)), Math.Min(620, Math.Max(480, owner.Height)));
        MaximizeBox = true;
        MinimizeBox = false;
        BackColor = LearnEaseTheme.Canvas;
        ForeColor = LearnEaseTheme.Text;
        Font = new Font("Segoe UI", 9.5F);

        var header = new Panel { Dock = DockStyle.Top, Height = 108, BackColor = LearnEaseTheme.Navy, Padding = new Padding(28, 16, 20, 12) };
        header.Controls.Add(new Label
        {
            Text = "Settings and Accessibility",
            AutoSize = true,
            Location = new Point(28, 20),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold)
        });
        header.Controls.Add(new Label
        {
            Text = "Adjust readability, table layout, and account notifications. These choices are saved for your account.",
            AutoSize = true,
            Location = new Point(30, 62),
            ForeColor = Color.FromArgb(220, 232, 255),
            Font = new Font("Segoe UI", 9.5F)
        });

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(18, 8),
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            BackColor = LearnEaseTheme.Canvas,
            DrawMode = TabDrawMode.OwnerDrawFixed,
            ItemSize = new Size(144, 38),
            SizeMode = TabSizeMode.Fixed,
            TabStop = true
        };
        tabs.DrawItem += DrawSettingsTab;
        highContrast.CheckedChanged += (_, _) => tabs.Invalidate();
        tabs.SelectedIndexChanged += (_, _) =>
        {
            if (tabs.SelectedTab?.Controls.OfType<FlowLayoutPanel>().FirstOrDefault() is FlowLayoutPanel activeLayout)
                activeLayout.AutoScrollPosition = Point.Empty;
            tabs.Focus();
        };
        var displayTab = new TabPage("Display") { BackColor = LearnEaseTheme.Canvas, Padding = new Padding(22) };
        var accessibilityTab = new TabPage("Accessibility") { BackColor = LearnEaseTheme.Canvas, Padding = new Padding(22) };
        var notificationsTab = new TabPage("Notifications") { BackColor = LearnEaseTheme.Canvas, Padding = new Padding(22) };
        tabs.TabPages.AddRange(new[] { displayTab, accessibilityTab, notificationsTab });

        var displayLayout = CreatePageLayout();
        displayLayout.Controls.Add(CreateSectionTitle("Display preferences", "Choose a comfortable text size and table density."));
        displayLayout.Controls.Add(CreateSettingCard("Text size", "Text size is applied consistently throughout the current portal screen.", textSize));
        displayLayout.Controls.Add(CreateSettingCard("Data tables", "Reduce row height when you want to see more records at once.", compactTables));
        displayTab.Controls.Add(displayLayout);

        var accessibilityLayout = CreatePageLayout();
        accessibilityLayout.Controls.Add(CreateSectionTitle("Accessibility options", "Improve readability, motion comfort, and access to table information."));
        accessibilityLayout.Controls.Add(CreateSettingCard("Color and contrast", "Switches the current portal to a high-contrast system palette.", highContrast));
        accessibilityLayout.Controls.Add(CreateSettingCard("Table descriptions", "Show the full cell text when a table value is shortened to fit.", showTableTooltips));
        accessibilityLayout.Controls.Add(CreateSettingCard("Motion", "Disable fade transitions when opening settings and returning to the portal.", reduceMotion));
        accessibilityTab.Controls.Add(accessibilityLayout);

        var notificationLayout = CreatePageLayout();
        notificationLayout.Controls.Add(CreateSectionTitle("Notifications and account", "Choose how LearnEase handles account alerts, message privacy, conversation refresh, and sign-out."));
        notificationLayout.Controls.Add(CreateSettingCard("In-app notifications", "The notification bell will show your unread messages and alerts when enabled.", showNotifications));
        notificationLayout.Controls.Add(CreateSettingCard("Notification previews", "Hide message text in the notification menu; open View details to read it.", showNotificationPreviews));
        notificationLayout.Controls.Add(CreateSettingCard("Conversation refresh", "Automatically check for incoming messages while the conversation screen is active.", autoRefreshMessages));
        notificationLayout.Controls.Add(CreateSettingCard("Sign-out confirmation", "Ask for confirmation before ending your current session.", confirmBeforeLogout));
        notificationsTab.Controls.Add(notificationLayout);
        foreach (var tab in tabs.TabPages.OfType<TabPage>())
        {
            tab.Resize += (_, _) => ResizeSettingsLayout(tab);
            ResizeSettingsLayout(tab);
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 78, BackColor = LearnEaseTheme.Surface, Padding = new Padding(18) };
        var save = CreateFooterButton("Save settings", 132, true);
        var cancel = CreateFooterButton("Back to portal", 124, false);
        cancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        cancel.DialogResult = DialogResult.Cancel;
        var restore = CreateFooterButton("Restore defaults", 138, false);
        restore.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        save.Location = new Point(footer.Width - save.Width - 18, 18);
        cancel.Location = new Point(save.Left - cancel.Width - 12, 18);
        restore.Location = new Point(18, 18);
        save.Click += SaveSettings;
        cancel.Click += (_, _) => Close();
        restore.Click += (_, _) => LoadPreferences(new UserInterfacePreferences(), "Defaults loaded. Save to apply them.");
        footer.Resize += (_, _) =>
        {
            save.Location = new Point(footer.ClientSize.Width - save.Width - 18, 18);
            cancel.Location = new Point(save.Left - cancel.Width - 12, 18);
        };
        footer.Controls.AddRange(new Control[] { restore, save, cancel, saveStatus });
        saveStatus.Location = new Point(restore.Right + 20, 28);

        Controls.Add(tabs);
        Controls.Add(footer);
        Controls.Add(header);
        AcceptButton = save;
        CancelButton = cancel;
        AccessibleName = "LearnEase settings and accessibility";
        LoadPreferences(UserInterfacePreferencesStore.LoadForCurrentUser(), "");
        UserInterfacePreferences.Apply(this, UserInterfacePreferencesStore.LoadForCurrentUser());
    }

    private void DrawSettingsTab(object? sender, DrawItemEventArgs e)
    {
        if (sender is not TabControl tabs || e.Index < 0 || e.Index >= tabs.TabPages.Count) return;

        var isSelected = e.Index == tabs.SelectedIndex;
        var highContrastEnabled = highContrast.Checked;
        var background = highContrastEnabled
            ? (isSelected ? SystemColors.Highlight : SystemColors.Window)
            : (isSelected ? LearnEaseTheme.Surface : LearnEaseTheme.Canvas);
        var foreground = highContrastEnabled
            ? (isSelected ? SystemColors.HighlightText : SystemColors.WindowText)
            : (isSelected ? LearnEaseTheme.Navy : LearnEaseTheme.MutedText);
        using var brush = new SolidBrush(background);
        e.Graphics.FillRectangle(brush, e.Bounds);
        TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, e.Bounds, foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (isSelected && !highContrastEnabled)
        {
            using var accent = new Pen(LearnEaseTheme.Blue, 3F);
            e.Graphics.DrawLine(accent, e.Bounds.Left + 18, e.Bounds.Bottom - 2, e.Bounds.Right - 18, e.Bounds.Bottom - 2);
        }
        e.DrawFocusRectangle();
    }

    private static Button CreateFooterButton(string text, int width, bool primary)
    {
        var button = new Button
        {
            BackColor = primary ? LearnEaseTheme.Blue : LearnEaseTheme.Canvas,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = primary ? Color.White : LearnEaseTheme.Navy,
            Height = 42,
            Text = text,
            UseVisualStyleBackColor = false,
            Width = width
        };
        button.FlatAppearance.BorderColor = LearnEaseTheme.Border;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.MouseOverBackColor = primary ? LearnEaseTheme.Navy : Color.FromArgb(232, 239, 249);
        button.Cursor = Cursors.Hand;
        return button;
    }

    private static FlowLayoutPanel CreatePageLayout() => new()
    {
        Dock = DockStyle.Fill,
        AutoScroll = true,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(2),
        BackColor = LearnEaseTheme.Canvas
    };

    private static Control CreateSectionTitle(string title, string description)
    {
        var panel = new Panel { Width = 900, Height = 82, BackColor = LearnEaseTheme.Canvas, Margin = new Padding(0, 0, 0, 12) };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, Location = new Point(4, 2), Font = new Font("Segoe UI", 15F, FontStyle.Bold), ForeColor = LearnEaseTheme.Navy });
        panel.Controls.Add(new Label { Text = description, AutoSize = false, Location = new Point(5, 37), Size = new Size(850, 36), Font = new Font("Segoe UI", 9.5F), ForeColor = LearnEaseTheme.Text });
        return panel;
    }

    private static Control CreateSettingCard(string title, string description, Control input)
    {
        var card = new Panel { Width = 900, Height = 142, BackColor = LearnEaseTheme.Surface, Padding = new Padding(18), Margin = new Padding(0, 0, 0, 14) };
        card.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, LearnEaseTheme.Border, ButtonBorderStyle.Solid);
        card.Controls.Add(new Label { Text = title, AutoSize = true, Location = new Point(18, 12), Font = new Font("Segoe UI", 11F, FontStyle.Bold), ForeColor = LearnEaseTheme.Navy });
        card.Controls.Add(new Label { Text = description, AutoSize = false, Location = new Point(18, 40), Size = new Size(850, 34), Font = new Font("Segoe UI", 9F), ForeColor = LearnEaseTheme.Text });
        input.Font = new Font("Segoe UI", 9.5F);
        input.ForeColor = LearnEaseTheme.Text;
        input.BackColor = LearnEaseTheme.Surface;
        if (input is CheckBox checkBox)
        {
            checkBox.FlatStyle = FlatStyle.Flat;
            checkBox.Cursor = Cursors.Hand;
        }
        else if (input is ComboBox comboBox)
        {
            comboBox.FlatStyle = FlatStyle.Flat;
        }
        input.Location = new Point(18, 84);
        input.AccessibleDescription = description;
        card.Controls.Add(input);
        return card;
    }

    private static void ResizeSettingsLayout(Control tab)
    {
        if (tab.Controls.OfType<FlowLayoutPanel>().FirstOrDefault() is not FlowLayoutPanel layout) return;
        var width = Math.Max(320, tab.ClientSize.Width - tab.Padding.Horizontal - layout.Padding.Horizontal - 8);
        layout.SuspendLayout();
        layout.Width = width;
        foreach (Control section in layout.Controls)
        {
            section.Width = width;
            foreach (Label label in section.Controls.OfType<Label>())
                if (!label.AutoSize) label.Width = Math.Max(250, width - label.Left - 18);
        }
        layout.ResumeLayout();
    }

    private void LoadPreferences(UserInterfacePreferences preferences, string status)
    {
        textSize.Items.Clear();
        textSize.Items.AddRange(new object[] { "Standard (100%)", "Large (115%)", "Extra large (130%)" });
        textSize.SelectedIndex = preferences.TextScale >= 1.25F ? 2 : preferences.TextScale >= 1.1F ? 1 : 0;
        highContrast.Checked = preferences.HighContrast;
        compactTables.Checked = preferences.CompactTables;
        showTableTooltips.Checked = preferences.ShowTableTooltips;
        showNotifications.Checked = preferences.ShowNotifications;
        confirmBeforeLogout.Checked = preferences.ConfirmBeforeLogout;
        autoRefreshMessages.Checked = preferences.AutoRefreshMessages;
        showNotificationPreviews.Checked = preferences.ShowNotificationPreviews;
        reduceMotion.Checked = preferences.ReduceMotion;
        saveStatus.Text = status;
    }

    private void SaveSettings(object? sender, EventArgs e)
    {
        var preferences = new UserInterfacePreferences
        {
            TextScale = textSize.SelectedIndex switch { 1 => 1.15F, 2 => 1.3F, _ => 1F },
            HighContrast = highContrast.Checked,
            CompactTables = compactTables.Checked,
            ShowTableTooltips = showTableTooltips.Checked,
            ShowNotifications = showNotifications.Checked,
            ConfirmBeforeLogout = confirmBeforeLogout.Checked,
            AutoRefreshMessages = autoRefreshMessages.Checked,
            ShowNotificationPreviews = showNotificationPreviews.Checked,
            ReduceMotion = reduceMotion.Checked
        };
        try
        {
            UserInterfacePreferencesStore.SaveForCurrentUser(preferences);
            if (!owner.IsDisposed) UserInterfacePreferences.Apply(owner, preferences);
            UserInterfacePreferences.Apply(this, preferences);
            saveStatus.ForeColor = Color.SeaGreen;
            saveStatus.Text = "Settings saved and applied.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            saveStatus.ForeColor = Color.Firebrick;
            saveStatus.Text = "Settings could not be saved.";
            ThemedMessageBox.Show($"LearnEase could not save these settings.\n\n{exception.Message}",
                "Settings not saved", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
