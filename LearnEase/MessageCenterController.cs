using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace LearnEase;

internal static class MessageCenterController
{
    private static readonly Dictionary<Form, RichTextBox> ConversationViews = new();
    private static readonly Dictionary<Form, Panel> ContactPanels = new();
    private static readonly Dictionary<Form, ListBox> ContactLists = new();
    private static readonly Dictionary<Form, Guna.UI2.WinForms.Guna2TextBox> ContactSearches = new();
    private static readonly Dictionary<Form, Label> ContactEmptyLabels = new();
    private static readonly Dictionary<Form, System.Windows.Forms.Timer> LiveRefreshTimers = new();
    private static readonly HashSet<Form> UpdatingContacts = new();

    public static void Configure(Form form)
    {
        var recipientPicker = FindControl(form, "guna2ComboBox1") as ComboBox;
        var composer = FindControl(form, "guna2TextBox1");
        var sendButton = FindControl(form, "guna2Button5");
        var conversationPanel = FindControl(form, "guna2Panel2");
        if (recipientPicker == null || composer == null || sendButton == null || conversationPanel == null) return;

        foreach (var name in new[] { "guna2Panel3", "guna2Panel4", "guna2Panel5", "label6", "label7", "pictureBox7" })
        {
            var control = FindControl(form, name);
            if (control != null) control.Visible = false;
        }

        if (form is ParentMessages && FindControl(form, "guna2Panel7") is Control learnerContext)
            learnerContext.Visible = false;

        recipientPicker.Visible = false;
        ConfigureContactPanel(form, conversationPanel);
        conversationPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        ResizeConversationPanel(form, conversationPanel);
        form.Resize += (_, _) => ResizeConversationPanel(form, conversationPanel);

        composer.Text = "";
        if (composer is Guna.UI2.WinForms.Guna2TextBox messageBox)
        {
            messageBox.PlaceholderText = "Write a message... (Ctrl+Enter to send)";
            messageBox.Multiline = true;
            messageBox.ScrollBars = ScrollBars.Vertical;
        }

        recipientPicker.AccessibleName = "Selected message recipient";
        SetLabel(form, "label11", "Search contacts, follow conversations, and send messages here.");
        recipientPicker.DisplayMember = nameof(MessageRecipient.FullName);
        recipientPicker.ValueMember = nameof(MessageRecipient.Email);
        recipientPicker.Enabled = true;
        RefreshContacts(form);

        if (!ConversationViews.ContainsKey(form))
        {
            var view = new RichTextBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                DetectUrls = true,
                Font = new Font("Segoe UI", 10.5F),
                Location = new Point(24, 78),
                ReadOnly = true,
                Size = new Size(Math.Max(300, conversationPanel.ClientSize.Width - 48), Math.Max(240, conversationPanel.ClientSize.Height - 185))
            };
            conversationPanel.Controls.Add(view);
            view.BringToFront();
            ConversationViews.Add(form, view);
            LayoutConversation(form, conversationPanel, view);
            conversationPanel.Resize += (_, _) =>
            {
                if (!view.IsDisposed) LayoutConversation(form, conversationPanel, view);
            };
            form.FormClosed += (_, _) =>
            {
                ConversationViews.Remove(form);
                ContactPanels.Remove(form);
                ContactLists.Remove(form);
                ContactSearches.Remove(form);
                ContactEmptyLabels.Remove(form);
                UpdatingContacts.Remove(form);
                if (LiveRefreshTimers.Remove(form, out var timer))
                {
                    timer.Stop();
                    timer.Dispose();
                }
                view.Dispose();
            };
        }

        recipientPicker.SelectedIndexChanged -= RecipientPicker_SelectedIndexChanged;
        recipientPicker.SelectedIndexChanged += RecipientPicker_SelectedIndexChanged;
        conversationPanel.PerformLayout();
        if (form is AdminMessages) AddAnnouncementButton(form, conversationPanel);
        Refresh(form);
        StartLiveRefresh(form);
    }

    public static void Refresh(Form form)
    {
        if (!ConversationViews.TryGetValue(form, out var view) || view.IsDisposed) return;
        var recipientPicker = FindControl(form, "guna2ComboBox1") as ComboBox;
        var selectedEmail = (recipientPicker?.SelectedItem as MessageRecipient)?.Email;
        view.Clear();
        IReadOnlyList<LearnEaseRecord> messages = Array.Empty<LearnEaseRecord>();
        MessageRecipient? contact = null;
        try
        {
            AppServices.ReloadFromDatabase();
            RefreshContacts(form, selectedEmail);
            contact = (recipientPicker?.SelectedItem as MessageRecipient);
            if (contact != null)
            {
                messages = AppServices.GetMessageConversation(contact.Email);
                RefreshContacts(form, contact.Email);
                contact = (recipientPicker?.SelectedItem as MessageRecipient) ?? contact;
            }
        }
        catch (InvalidOperationException ex)
        {
            view.Text = "The conversation could not be loaded from the LearnEase database: " + ex.Message;
            return;
        }
        catch (SqlException ex)
        {
            view.Text = "The conversation could not be refreshed from SQL Server: " + ex.Message;
            return;
        }
        catch (IOException ex)
        {
            view.Text = "The conversation could not be loaded because a file operation failed: " + ex.Message;
            return;
        }
        catch (UnauthorizedAccessException ex)
        {
            view.Text = "The conversation could not be loaded because LearnEase cannot access a required file: " + ex.Message;
            return;
        }

        SetLabel(form, "label12", contact == null ? "Select a conversation" : $"To: {contact.FullName} ({contact.Role})");
        SetLabel(form, "label28", contact?.FullName ?? "No contacts available");
        SetLabel(form, "label8", contact?.Email ?? "");
        if (contact == null)
        {
            view.Text = "Choose someone from the conversations panel to get started.";
            return;
        }
        if (messages.Count == 0)
        {
            view.Text = $"No messages with {contact.FullName} yet. Write a message below to start the conversation.";
            return;
        }

        foreach (var message in messages)
        {
            var isCurrentUser = message.Owner.Equals(AppServices.CurrentEmail, StringComparison.OrdinalIgnoreCase);
            view.SelectionColor = isCurrentUser ? Color.FromArgb(32, 83, 133) : Color.FromArgb(45, 114, 91);
            view.SelectionFont = new Font(view.Font, FontStyle.Bold);
            view.AppendText($"{(isCurrentUser ? "You" : AppServices.GetMessageSenderName(message))}  ·  {message.CreatedAt:g}");
            if (isCurrentUser)
                view.AppendText(message.Status.Equals("Read", StringComparison.OrdinalIgnoreCase) ? "  ·  Read" : "  ·  Sent");
            view.AppendText(Environment.NewLine);
            view.SelectionColor = Color.FromArgb(43, 55, 70);
            view.SelectionFont = view.Font;
            view.AppendText(AppServices.GetMessageBody(message) + Environment.NewLine + Environment.NewLine);
        }
        view.SelectionStart = view.TextLength;
        view.ScrollToCaret();
        SetLabel(form, "label28", contact.FullName);
    }

    private static void LayoutConversation(Form form, Control conversationPanel, RichTextBox view)
    {
        if (ContactPanels.TryGetValue(form, out var contactsPanel))
            contactsPanel.Size = new Size(278, Math.Max(240, conversationPanel.ClientSize.Height - 24));
        view.Location = new Point(325, 78);
        view.Size = new Size(Math.Max(300, conversationPanel.ClientSize.Width - 349), Math.Max(240, conversationPanel.ClientSize.Height - 185));
        if (FindControl(form, "btnSendAnnouncement") is Control announcementButton)
            announcementButton.Location = new Point(conversationPanel.ClientSize.Width - 184, 16);
        if (FindControl(form, "guna2TextBox1") is Control composer)
        {
            var sendButtonLeft = conversationPanel.ClientSize.Width - 184;
            composer.Location = new Point(325, conversationPanel.ClientSize.Height - 75);
            composer.Size = new Size(Math.Max(160, sendButtonLeft - 341), 60);
        }
        if (FindControl(form, "guna2Button5") is Control sendButton)
            sendButton.Location = new Point(conversationPanel.ClientSize.Width - 184, conversationPanel.ClientSize.Height - 75);
    }

    private static void ResizeConversationPanel(Form form, Control conversationPanel)
    {
        if (form.IsDisposed || conversationPanel.IsDisposed) return;
        conversationPanel.Size = new Size(
            Math.Max(640, form.ClientSize.Width - conversationPanel.Left - 12),
            Math.Max(360, form.ClientSize.Height - conversationPanel.Top - 12));
    }

    private static void ConfigureContactPanel(Form form, Control conversationPanel)
    {
        if (ContactLists.ContainsKey(form)) return;

        var panel = new Panel
        {
            BackColor = Color.FromArgb(248, 250, 253),
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(10, 12),
            Name = "pnlMessageContacts",
            Size = new Size(278, Math.Max(240, conversationPanel.ClientSize.Height - 24))
        };
        var title = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = Color.Navy,
            Location = new Point(12, 12),
            Text = "Conversations"
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = Color.DimGray,
            Location = new Point(12, 38),
            Text = "Choose someone to message"
        };
        var search = new Guna.UI2.WinForms.Guna2TextBox
        {
            AccessibleName = "Search message recipients by name, role, or email",
            BorderRadius = 8,
            Font = new Font("Segoe UI", 9F),
            Location = new Point(10, 66),
            Name = "txtMessageContactSearch",
            PlaceholderText = "Search name, role, or email...",
            Size = new Size(254, 36),
            TabIndex = 0
        };
        var list = new ListBox
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            Font = new Font("Segoe UI", 9.5F),
            IntegralHeight = false,
            ItemHeight = 56,
            Location = new Point(8, 110),
            Name = "lstMessageContacts",
            Size = new Size(258, Math.Max(120, panel.ClientSize.Height - 120))
        };
        var empty = new Label
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Font = new Font("Segoe UI", 9F),
            ForeColor = Color.DimGray,
            Location = new Point(18, 126),
            Name = "lblMessageContactsEmpty",
            Size = new Size(238, 50),
            Text = "No contacts available.",
            TextAlign = ContentAlignment.MiddleCenter
        };

        list.AccessibleName = "Message recipients. Select a contact to open the conversation.";
        list.DrawItem += (_, e) => DrawContact(e, list);
        list.SelectedIndexChanged += (_, _) => SelectContactFromList(form, list);
        search.TextChanged += (_, _) =>
        {
            if (UpdatingContacts.Contains(form)) return;
            var picker = FindControl(form, "guna2ComboBox1") as ComboBox;
            var contacts = picker?.Items.Cast<object>().OfType<MessageRecipient>().ToList() ?? new List<MessageRecipient>();
            var selected = (picker?.SelectedItem as MessageRecipient)?.Email;
            RefreshContactList(form, contacts, selected);
        };

        panel.Controls.Add(title);
        panel.Controls.Add(subtitle);
        panel.Controls.Add(search);
        panel.Controls.Add(list);
        panel.Controls.Add(empty);
        conversationPanel.Controls.Add(panel);
        panel.BringToFront();
        ContactPanels.Add(form, panel);
        ContactLists.Add(form, list);
        ContactSearches.Add(form, search);
        ContactEmptyLabels.Add(form, empty);
    }

    private static void DrawContact(DrawItemEventArgs e, ListBox list)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using (var background = new SolidBrush(selected ? Color.FromArgb(224, 236, 249) : list.BackColor))
            e.Graphics.FillRectangle(background, e.Bounds);
        if (list.Items[e.Index] is MessageRecipient contact)
        {
            var foreground = selected ? Color.Navy : Color.FromArgb(43, 55, 70);
            var nameBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 7, e.Bounds.Width - 20, 20);
            var detailsBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 29, e.Bounds.Width - 20, 18);
            using var nameFont = new Font(list.Font, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, contact.FullName, nameFont, nameBounds, foreground,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, contact.Role + (contact.UnreadCount > 0 ? $" · {contact.UnreadCount} unread" : ""),
                list.Font, detailsBounds, selected ? Color.FromArgb(45, 93, 143) : Color.DimGray,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }
        e.Graphics.DrawLine(SystemPens.ControlLight, e.Bounds.Left + 8, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);
        e.DrawFocusRectangle();
    }

    private static void SelectContactFromList(Form form, ListBox list)
    {
        if (UpdatingContacts.Contains(form) || list.SelectedItem is not MessageRecipient selected) return;
        if (FindControl(form, "guna2ComboBox1") is ComboBox picker)
        {
            var index = picker.Items.Cast<object>().OfType<MessageRecipient>()
                .ToList().FindIndex(contact => contact.Email.Equals(selected.Email, StringComparison.OrdinalIgnoreCase));
            if (index >= 0 && picker.SelectedIndex != index)
            {
                picker.SelectedIndex = index;
                return;
            }
        }
        Refresh(form);
    }

    private static void RefreshContactList(Form form, IReadOnlyList<MessageRecipient> contacts, string? selectedEmail)
    {
        if (!ContactLists.TryGetValue(form, out var list) || list.IsDisposed) return;
        var query = ContactSearches.TryGetValue(form, out var search) ? search.Text.Trim() : "";
        var filtered = contacts.Where(contact => string.IsNullOrWhiteSpace(query) ||
            contact.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            contact.Role.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            contact.Email.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        var wasUpdating = UpdatingContacts.Contains(form);
        if (!wasUpdating) UpdatingContacts.Add(form);
        try
        {
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(filtered.Cast<object>().ToArray());
            var selectedIndex = filtered.FindIndex(contact => contact.Email.Equals(selectedEmail, StringComparison.OrdinalIgnoreCase));
            if (selectedIndex >= 0) list.SelectedIndex = selectedIndex;
            list.EndUpdate();
            if (ContactEmptyLabels.TryGetValue(form, out var emptyLabel))
            {
                emptyLabel.Text = contacts.Count == 0 ? "No contacts available." : "No matching contacts.";
                emptyLabel.Visible = filtered.Count == 0;
            }
        }
        finally
        {
            if (!wasUpdating) UpdatingContacts.Remove(form);
        }
    }

    private static void RecipientPicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (sender is not Control control) return;
        var form = control.FindForm();
        if (form != null && !UpdatingContacts.Contains(form)) Refresh(form);
    }

    private static void StartLiveRefresh(Form form)
    {
        if (LiveRefreshTimers.ContainsKey(form)) return;
        var timer = new System.Windows.Forms.Timer { Interval = 10000 };
        timer.Tick += (_, _) =>
        {
            if (form.IsDisposed || !form.Visible || !ReferenceEquals(Form.ActiveForm, form)) return;
            Refresh(form);
        };
        LiveRefreshTimers.Add(form, timer);
        timer.Start();
    }

    private sealed record MessageRecipient(string Email, string FullName, string Role, int UnreadCount);

    private static void RefreshContacts(Form form, string? selectedEmail = null)
    {
        if (FindControl(form, "guna2ComboBox1") is not ComboBox picker) return;
        var contacts = AppServices.GetMessageContacts()
            .Select(user => new MessageRecipient(user.Email, user.FullName, user.Role, AppServices.GetUnreadMessageCount(user.Email)))
            .ToList();
        UpdatingContacts.Add(form);
        try
        {
            picker.DataSource = null;
            picker.DisplayMember = nameof(MessageRecipient.FullName);
            picker.ValueMember = nameof(MessageRecipient.Email);
            picker.DataSource = contacts;
            if (!string.IsNullOrWhiteSpace(selectedEmail))
            {
                var index = contacts.FindIndex(user => user.Email.Equals(selectedEmail, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) picker.SelectedIndex = index;
            }
            var activeEmail = (picker.SelectedItem as MessageRecipient)?.Email ?? selectedEmail;
            RefreshContactList(form, contacts, activeEmail);
        }
        finally
        {
            UpdatingContacts.Remove(form);
        }
    }

    private static void AddAnnouncementButton(Form form, Control conversationPanel)
    {
        const string buttonName = "btnSendAnnouncement";
        if (FindControl(form, buttonName) != null) return;
        var button = new Guna.UI2.WinForms.Guna2Button
        {
            BackColor = Color.Transparent,
            BorderRadius = 10,
            FillColor = Color.Navy,
            Font = new Font("Bahnschrift", 10F, FontStyle.Bold),
            ForeColor = Color.White,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(conversationPanel.ClientSize.Width - 184, 16),
            Name = buttonName,
            Size = new Size(160, 42),
            Text = "New announcement"
        };
        button.HoverState.FillColor = Color.RoyalBlue;
        button.Cursor = Cursors.Hand;
        button.Click += (_, _) => ComposeAnnouncement(form);
        conversationPanel.Controls.Add(button);
        button.BringToFront();
    }

    private static void ComposeAnnouncement(Form owner)
    {
        using var dialog = new Form
        {
            BackColor = Color.White,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            Text = "Send announcement",
            Width = 560,
            Height = 410
        };
        var audienceLabel = new Label { AutoSize = true, Left = 24, Top = 22, Text = "Send to" };
        var audience = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Left = 24, Top = 46, Width = 490 };
        audience.Items.AddRange(new object[] { "Parents", "Teachers", "Parents and teachers" });
        audience.SelectedIndex = 0;
        var messageLabel = new Label { AutoSize = true, Left = 24, Top = 88, Text = "Announcement" };
        var message = new RichTextBox { Left = 24, Top = 112, Width = 490, Height = 190, Font = new Font("Segoe UI", 10F) };
        var cancel = new Button { DialogResult = DialogResult.Cancel, Left = 304, Top = 320, Size = new Size(100, 34), Text = "Cancel" };
        var send = new Button { Left = 414, Top = 320, Size = new Size(100, 34), Text = "Send" };
        send.Click += (_, _) =>
        {
            try
            {
                var recipientCount = AppServices.SendAnnouncement(audience.SelectedItem?.ToString() ?? "", message.Text);
                if (recipientCount == 0)
                {
                    ThemedMessageBox.Show("There are no accounts in the selected audience.", "Announcement not sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                ThemedMessageBox.Show($"Announcement sent to {recipientCount} account(s).", "Announcement sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dialog.DialogResult = DialogResult.OK;
                dialog.Close();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                ThemedMessageBox.Show(ex.Message, "Announcement not sent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        dialog.Controls.AddRange(new Control[] { audienceLabel, audience, messageLabel, message, cancel, send });
        dialog.AcceptButton = send;
        dialog.CancelButton = cancel;
        LearnEaseTheme.StyleDialog(dialog);
        dialog.ShowDialog(owner);
        Refresh(owner);
    }

    private static void SetLabel(Form form, string name, string text)
    {
        if (FindControl(form, name) is Label label) label.Text = text;
    }

    private static Control? FindControl(Control parent, string name)
    {
        foreach (Control control in parent.Controls)
        {
            if (control.Name.Equals(name, StringComparison.Ordinal)) return control;
            var child = FindControl(control, name);
            if (child != null) return child;
        }
        return null;
    }
}
