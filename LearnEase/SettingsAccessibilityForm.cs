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
        ShowTableTooltips = source.ShowTableTooltips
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
    private readonly Label saveStatus = new() { AutoSize = true, ForeColor = LearnEaseTheme.Text };

    public SettingsAccessibilityForm(Form owner)
    {
        this.owner = owner;
        Text = "Settings and Accessibility";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1000, 720);
        MinimumSize = new Size(860, 620);
        MaximizeBox = true;
        MinimizeBox = false;
        BackColor = LearnEaseTheme.Canvas;
        Font = new Font("Bahnschrift", 10F);

        var header = new Panel { Dock = DockStyle.Top, Height = 108, BackColor = LearnEaseTheme.Navy, Padding = new Padding(28, 16, 20, 12) };
        header.Controls.Add(new Label
        {
            Text = "Settings and Accessibility",
            AutoSize = true,
            Location = new Point(28, 20),
            ForeColor = Color.White,
            Font = new Font("Bahnschrift", 20F, FontStyle.Bold)
        });
        header.Controls.Add(new Label
        {
            Text = "Adjust readability, table layout, and account notifications. These choices are saved for your account.",
            AutoSize = true,
            Location = new Point(30, 62),
            ForeColor = Color.FromArgb(220, 232, 255),
            Font = new Font("Bahnschrift", 10F)
        });

        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(18, 8), Font = new Font("Bahnschrift", 10F) };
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
        accessibilityLayout.Controls.Add(CreateSectionTitle("Accessibility options", "Improve contrast and make table data easier to inspect."));
        accessibilityLayout.Controls.Add(CreateSettingCard("Color and contrast", "Switches the current portal to a high-contrast system palette.", highContrast));
        accessibilityLayout.Controls.Add(CreateSettingCard("Table descriptions", "Show the full cell text when a table value is shortened to fit.", showTableTooltips));
        accessibilityTab.Controls.Add(accessibilityLayout);

        var notificationLayout = CreatePageLayout();
        notificationLayout.Controls.Add(CreateSectionTitle("Notifications and account", "Choose how LearnEase handles account alerts and sign-out."));
        notificationLayout.Controls.Add(CreateSettingCard("In-app notifications", "The notification bell will show your unread messages and alerts when enabled.", showNotifications));
        notificationLayout.Controls.Add(CreateSettingCard("Sign-out confirmation", "Ask for confirmation before ending your current session.", confirmBeforeLogout));
        notificationsTab.Controls.Add(notificationLayout);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 78, BackColor = Color.White, Padding = new Padding(18) };
        var save = new Button { Text = "Save settings", Width = 132, Height = 42, Anchor = AnchorStyles.Right | AnchorStyles.Top };
        var cancel = new Button { Text = "Close", Width = 100, Height = 42, Anchor = AnchorStyles.Right | AnchorStyles.Top, DialogResult = DialogResult.Cancel };
        var restore = new Button { Text = "Restore defaults", Width = 138, Height = 42, Anchor = AnchorStyles.Left | AnchorStyles.Top };
        save.Location = new Point(footer.Width - save.Width - 18, 18);
        cancel.Location = new Point(save.Left - cancel.Width - 12, 18);
        restore.Location = new Point(18, 18);
        save.Click += SaveSettings;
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
        var panel = new Panel { Width = 900, Height = 74, BackColor = LearnEaseTheme.Canvas, Margin = new Padding(0, 0, 0, 12) };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, Location = new Point(4, 2), Font = new Font("Bahnschrift", 15F, FontStyle.Bold), ForeColor = LearnEaseTheme.Navy });
        panel.Controls.Add(new Label { Text = description, AutoSize = true, Location = new Point(5, 37), Font = new Font("Bahnschrift", 10F), ForeColor = LearnEaseTheme.Text });
        return panel;
    }

    private static Control CreateSettingCard(string title, string description, Control input)
    {
        var card = new Panel { Width = 900, Height = input is CheckBox ? 112 : 132, BackColor = Color.White, Padding = new Padding(18), Margin = new Padding(0, 0, 0, 14), BorderStyle = BorderStyle.FixedSingle };
        card.Controls.Add(new Label { Text = title, AutoSize = true, Location = new Point(18, 14), Font = new Font("Bahnschrift", 12F, FontStyle.Bold), ForeColor = LearnEaseTheme.Navy });
        card.Controls.Add(new Label { Text = description, AutoSize = true, Location = new Point(18, 43), Font = new Font("Bahnschrift", 9.5F), ForeColor = LearnEaseTheme.Text });
        input.Location = input is CheckBox ? new Point(18, 75) : new Point(18, 76);
        input.AccessibleDescription = description;
        card.Controls.Add(input);
        return card;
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
            ConfirmBeforeLogout = confirmBeforeLogout.Checked
        };
        try
        {
            UserInterfacePreferencesStore.SaveForCurrentUser(preferences);
            UserInterfacePreferences.Apply(owner, preferences);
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
