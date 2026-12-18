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
    private static readonly Dictionary<Form, List<(int Start, int End, LearnEaseRecord Message)>> DisplayedMessages = new();
    private static readonly Dictionary<Form, ContextMenuStrip> MessageActionMenus = new();
    private static readonly HashSet<Form> UpdatingContacts = new();

    public static void Configure(Form form)
    {
        var recipientPicker = FindControl(form, "guna2ComboBox1") as ComboBox;
        var composer = FindControl(form, "guna2TextBox1");
        var sendButton = FindControl(form, "guna2Button5");
        var conversationPanel = FindControl(form, "guna2Panel2");
        if (recipientPicker == null || composer == null || sendButton == null || conversationPanel == null) return;

        if (form is TeachersMessages)
        {
            conversationPanel.Enabled = true;
            foreach (var control in Descendants(form)) control.Enabled = true;
        }
        composer.Enabled = true;
        sendButton.Enabled = true;

        foreach (var name in new[] { "guna2Panel3", "guna2Panel4", "guna2Panel5", "label6", "label7", "pictureBox7", "guna2Separator2", "guna2Separator3", "guna2vSeparator1" })
        {
            var control = FindControl(form, name);
            if (control != null) control.Visible = false;
        }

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
            messageBox.ScrollBars = ScrollBars.None;
        }

        recipientPicker.AccessibleName = "Selected message recipient";
        SetLabel(form, "label11", AppServices.CurrentRole switch
        {
            "Admin" => "Manage direct conversations and send announcements to parents, teachers, or both. Right-click your sent messages to edit or unsend.",
            "Teacher" => "Coordinate learner updates with parents and contact the LearnEase admin team. Right-click your sent messages to edit or unsend.",
            _ => "Contact your learner's teacher or the LearnEase admin team about support and scheduling. Right-click your sent messages to edit or unsend."
        });
        recipientPicker.DisplayMember = nameof(MessageRecipient.FullName);
        recipientPicker.ValueMember = nameof(MessageRecipient.Email);
        recipientPicker.Enabled = true;
        RefreshContacts(form, relatedLearner: GetSelectedLearner(form));

        if (!ConversationViews.ContainsKey(form))
        {
            var view = new RichTextBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                DetectUrls = true,
                Font = new Font("Segoe UI", 10.5F),
                Location = new Point(24, 96),
                ReadOnly = true,
                Size = new Size(Math.Max(260, conversationPanel.ClientSize.Width - 360), Math.Max(120, conversationPanel.ClientSize.Height - 190))
            };
            conversationPanel.Controls.Add(view);
            view.MouseUp += (_, e) =>
            {
                if (e.Button != MouseButtons.Right || !DisplayedMessages.TryGetValue(form, out var displayed)) return;
                var index = view.GetCharIndexFromPosition(e.Location);
                var entry = displayed.FirstOrDefault(item => index >= item.Start && index < item.End);
                if (entry.Message != null && entry.Message.Owner.Equals(AppServices.CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
                    !AppServices.IsMessageAnnouncement(entry.Message) &&
                    (entry.Message.Status.Equals("Sent", StringComparison.OrdinalIgnoreCase) || entry.Message.Status.Equals("Read", StringComparison.OrdinalIgnoreCase)))
                    ShowMessageActions(form, entry.Message, e.Location);
            };
            DisplayedMessages[form] = new List<(int Start, int End, LearnEaseRecord Message)>();
            var conversationSearch = new Guna.UI2.WinForms.Guna2TextBox
            {
                AccessibleName = "Search messages in this conversation",
                BorderRadius = 8,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(325, 52),
                Name = "txtConversationSearch",
                PlaceholderText = "Search messages in this conversation...",
                Size = new Size(280, 32),
                TabIndex = 2
            };
            conversationSearch.TextChanged += (_, _) => Refresh(form);
            conversationPanel.Controls.Add(conversationSearch);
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
                DisplayedMessages.Remove(form);
                if (MessageActionMenus.Remove(form, out var actionMenu)) actionMenu.Dispose();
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
        if (form is AdminMessages or TeachersMessages) AddAnnouncementButton(form, conversationPanel);
        form.Shown += (_, _) =>
        {
            if (!form.IsDisposed && form.Visible) StartLiveRefresh(form);
        };
    }

    public static void Refresh(Form form, bool reloadDatabase = true)
    {
        if (!ConversationViews.TryGetValue(form, out var view) || view.IsDisposed) return;
        var recipientPicker = FindControl(form, "guna2ComboBox1") as ComboBox;
        var selectedEmail = (recipientPicker?.SelectedItem as MessageRecipient)?.Email;
        view.Clear();
        if (DisplayedMessages.ContainsKey(form)) DisplayedMessages[form].Clear();
        var relatedLearner = GetSelectedLearner(form);
        IReadOnlyList<LearnEaseRecord> messages = Array.Empty<LearnEaseRecord>();
        MessageRecipient? contact = null;
        try
        {
            if (reloadDatabase) AppServices.ReloadFromDatabase();
            RefreshContacts(form, selectedEmail, relatedLearner);
            contact = (recipientPicker?.SelectedItem as MessageRecipient);
            if (contact != null)
            {
                messages = AppServices.GetMessageConversation(contact.Email,
                    form is ParentMessages ? relatedLearner : "");
                RefreshContacts(form, contact.Email, relatedLearner);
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

        var context = string.IsNullOrWhiteSpace(relatedLearner) ? "" : $" · about {relatedLearner}";
        SetLabel(form, "label12", contact == null ? "Select a conversation" : $"To: {contact.FullName} ({contact.Role}){context}");
        SetLabel(form, "label28", contact?.FullName ?? "No contacts available");
        SetLabel(form, "label8", contact?.Email ?? "");
        if (contact == null)
        {
            view.Text = "Choose someone from the conversations panel to get started.";
            return;
        }
        if (form is ParentMessages && !string.IsNullOrWhiteSpace(relatedLearner))
            messages = messages.Where(message =>
            {
                var messageLearner = GetMessageLearner(message);
                return string.IsNullOrWhiteSpace(messageLearner) || messageLearner.Equals(relatedLearner, StringComparison.OrdinalIgnoreCase);
            }).ToArray();

        var searchQuery = FindControl(form, "txtConversationSearch")?.Text.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(searchQuery))
            messages = messages.Where(message =>
                (message.Status.Equals("Unsent", StringComparison.OrdinalIgnoreCase)
                    ? "Message unsent".Contains(searchQuery, StringComparison.OrdinalIgnoreCase)
                    : AppServices.GetMessageBody(message).Contains(searchQuery, StringComparison.OrdinalIgnoreCase)) ||
                AppServices.GetMessageSenderName(message).Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                GetMessageLearner(message).Contains(searchQuery, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (messages.Count == 0)
        {
            view.Text = string.IsNullOrWhiteSpace(searchQuery)
                ? string.IsNullOrWhiteSpace(relatedLearner)
                    ? $"No messages with {contact.FullName} yet. Write a message below to start the conversation."
                    : $"No messages about {relatedLearner} with {contact.FullName} yet. Write a message below to start the conversation."
                : $"No messages with {searchQuery} were found in this conversation.";
            SetLabel(form, "label12", string.IsNullOrWhiteSpace(searchQuery)
                ? $"To: {contact.FullName} ({contact.Role}){context}"
                : $"To: {contact.FullName} ({contact.Role}){context} · 0 matches");
            return;
        }
        if (!string.IsNullOrWhiteSpace(searchQuery))
            SetLabel(form, "label12", $"To: {contact.FullName} ({contact.Role}){context} · {messages.Count} match{(messages.Count == 1 ? "" : "es")}");

        var displayRanges = new List<(int Start, int End, LearnEaseRecord Message)>();
        foreach (var message in messages)
        {
            var rangeStart = view.TextLength;
            var isCurrentUser = message.Owner.Equals(AppServices.CurrentEmail, StringComparison.OrdinalIgnoreCase);
            var messageLearner = GetMessageLearner(message);
            var legacyContext = form is ParentMessages && !string.IsNullOrWhiteSpace(relatedLearner) && string.IsNullOrWhiteSpace(messageLearner)
                ? " · general/older message (no learner tag)"
                : "";
            var messageContext = string.IsNullOrWhiteSpace(messageLearner) ? legacyContext : $" · about {messageLearner}";
            view.SelectionColor = isCurrentUser ? Color.FromArgb(32, 83, 133) : Color.FromArgb(45, 114, 91);
            view.SelectionFont = new Font(view.Font, FontStyle.Bold);
            view.AppendText($"{(isCurrentUser ? "You" : AppServices.GetMessageSenderName(message))}  ·  {message.CreatedAt:g}{messageContext}");
            if (isCurrentUser && !message.Status.Equals("Unsent", StringComparison.OrdinalIgnoreCase))
                view.AppendText(message.Status.Equals("Read", StringComparison.OrdinalIgnoreCase) ? "  ·  Read" : "  ·  Sent");
            if (AppServices.IsMessageEdited(message)) view.AppendText("  ·  Edited");
            view.AppendText(Environment.NewLine);
            view.SelectionColor = Color.FromArgb(43, 55, 70);
            view.SelectionFont = view.Font;
            view.AppendText(message.Status.Equals("Unsent", StringComparison.OrdinalIgnoreCase)
                ? "Message unsent."
                : AppServices.GetMessageBody(message));
            view.AppendText(Environment.NewLine + Environment.NewLine);
            displayRanges.Add((rangeStart, view.TextLength, message));
        }
        DisplayedMessages[form] = displayRanges;
        view.SelectionStart = view.TextLength;
        view.ScrollToCaret();
        SetLabel(form, "label28", contact.FullName);
    }

    private static void ShowMessageActions(Form form, LearnEaseRecord message, Point location)
    {
        if (!ConversationViews.TryGetValue(form, out var view) || view.IsDisposed) return;
        if (!MessageActionMenus.TryGetValue(form, out var menu) || menu.IsDisposed)
        {
            menu = new ContextMenuStrip();
            MessageActionMenus[form] = menu;
        }
        menu.Items.Clear();
        var edit = new ToolStripMenuItem("Edit message");
        edit.Click += (_, _) => EditMessage(form, message);
        var unsend = new ToolStripMenuItem("Unsend message");
        unsend.Click += (_, _) => UnsendMessage(form, message);
        menu.Items.Add(edit);
        menu.Items.Add(unsend);
        menu.Show(view, location);
    }

    private static void EditMessage(Form owner, LearnEaseRecord message)
    {
        using var dialog = new Form
        {
            BackColor = Color.White,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            Text = "Edit message",
            Width = 560,
            Height = 350
        };
        var editor = new RichTextBox
        {
            Font = new Font("Segoe UI", 10F),
            Left = 20,
            Top = 20,
            Width = 500,
            Height = 220,
            Text = AppServices.GetMessageBody(message)
        };
        var cancel = new Button { DialogResult = DialogResult.Cancel, Left = 310, Top = 260, Size = new Size(100, 34), Text = "Cancel" };
        var save = new Button { Left = 420, Top = 260, Size = new Size(100, 34), Text = "Save edit" };
        save.Click += (_, _) =>
        {
            try
            {
                AppServices.EditSentMessage(message.Id, editor.Text);
                dialog.DialogResult = DialogResult.OK;
                dialog.Close();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or SqlException)
            {
                ThemedMessageBox.Show(ex.Message, "Message not updated", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        dialog.Controls.AddRange(new Control[] { editor, cancel, save });
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        LearnEaseTheme.StyleDialog(dialog);
        if (dialog.ShowDialog(owner) == DialogResult.OK) Refresh(owner, false);
    }

    private static void UnsendMessage(Form owner, LearnEaseRecord message)
    {
        if (ThemedMessageBox.Show("Unsend this message? It will be replaced with an unsent notice, and the message record will be kept.",
                "Unsend message", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            AppServices.UnsendMessage(message.Id);
            Refresh(owner, false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or SqlException)
        {
            ThemedMessageBox.Show(ex.Message, "Message could not be unsent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void LayoutConversation(Form form, Control conversationPanel, RichTextBox view)
    {
        var panelWidth = conversationPanel.ClientSize.Width;
        var panelHeight = conversationPanel.ClientSize.Height;
        var contactsWidth = Math.Clamp((int)(panelWidth * 0.25), 140, 290);
        var contentLeft = contactsWidth + 32;
        var contentWidth = Math.Max(1, panelWidth - contentLeft - 20);
        var announcementButton = FindControl(form, "btnSendAnnouncement");
        var announcementWidth = announcementButton == null ? 0 : Math.Min(180, Math.Max(132, contentWidth / 3));
        var composerHeight = 60;
        var composerTop = Math.Max(120, panelHeight - composerHeight - 16);
            var viewTop = form is ParentMessages ? 130 : 96;

        if (ContactPanels.TryGetValue(form, out var contactsPanel))
        {
            contactsPanel.Location = new Point(12, 12);
            contactsPanel.Size = new Size(contactsWidth, Math.Max(180, panelHeight - 24));
            if (ContactSearches.TryGetValue(form, out var contactSearch))
                contactSearch.Size = new Size(Math.Max(1, contactsWidth - 24), 36);
            if (ContactLists.TryGetValue(form, out var contactList))
            {
                contactList.Size = new Size(Math.Max(1, contactsWidth - 20), Math.Max(60, contactsPanel.ClientSize.Height - 124));
                contactList.ItemHeight = 68;
            }
            if (ContactEmptyLabels.TryGetValue(form, out var emptyLabel))
                emptyLabel.Size = new Size(Math.Max(1, contactsWidth - 36), 50);
        }

        view.Location = new Point(contentLeft, viewTop);
        view.Size = new Size(contentWidth, Math.Max(80, composerTop - viewTop - 14));
        if (FindControl(form, "label12") is Label conversationTitle)
        {
            conversationTitle.AutoSize = false;
            conversationTitle.Location = new Point(contentLeft, 18);
            conversationTitle.Size = new Size(Math.Max(1, contentWidth - (announcementWidth > 0 ? announcementWidth + 16 : 0)), 28);
            conversationTitle.AutoEllipsis = true;
        }
        if (FindControl(form, "txtConversationSearch") is Control conversationSearch)
        {
            conversationSearch.Location = new Point(contentLeft, 52);
            conversationSearch.Size = new Size(contentWidth, 32);
        }
        if (announcementButton != null)
        {
            announcementButton.Width = announcementWidth;
            announcementButton.Location = new Point(panelWidth - announcementWidth - 16, 14);
        }
        var composerGap = Math.Min(12, contentWidth / 20);
        var sendButtonWidth = Math.Min(160, Math.Max(1, (contentWidth - composerGap) / 3));
        if (FindControl(form, "guna2Button5") is Control sendButton)
        {
            sendButton.Width = sendButtonWidth;
            sendButton.Location = new Point(contentLeft + contentWidth - sendButtonWidth, composerTop);
            sendButton.TabIndex = 4;
        }
        if (FindControl(form, "guna2TextBox1") is Control composer)
        {
            var composerWidth = Math.Max(1, contentWidth - sendButtonWidth - composerGap);
            composer.Location = new Point(contentLeft, composerTop);
            composer.Size = new Size(composerWidth, composerHeight);
            composer.TabIndex = 3;
        }

        view.SendToBack();
        if (ContactPanels.TryGetValue(form, out contactsPanel)) contactsPanel.BringToFront();
        if (FindControl(form, "label12") is Control title) title.BringToFront();
        if (FindControl(form, "txtConversationSearch") is Control search) search.BringToFront();
        if (FindControl(form, "guna2TextBox1") is Control messageComposer) messageComposer.BringToFront();
        if (FindControl(form, "guna2Button5") is Control send) send.BringToFront();
        if (FindControl(form, "btnSendAnnouncement") is Control announcement) announcement.BringToFront();
    }

    private static void ResizeConversationPanel(Form form, Control conversationPanel)
    {
        if (form.IsDisposed || conversationPanel.IsDisposed) return;
        conversationPanel.Size = new Size(
            Math.Max(1, form.ClientSize.Width - conversationPanel.Left - 12),
            Math.Max(360, form.ClientSize.Height - conversationPanel.Top - 12));
    }

    internal static string GetSelectedLearner(Form form)
    {
        if (form is not ParentMessages) return "";
        return FindControl(form, "ParentMessLearnerDropdown")?.Tag as string ?? "";
    }

    private static string GetMessageLearner(LearnEaseRecord message)
    {
        foreach (var line in message.Details.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (line.StartsWith("Learner:", StringComparison.OrdinalIgnoreCase))
                return line["Learner:".Length..].Trim();
        return "";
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
            Text = AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                ? "Direct messages and announcements"
                : AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase)
                    ? "Parent and admin conversations"
                    : "Teacher and admin conversations"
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
            ItemHeight = 68,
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

        list.AccessibleName = "Message inbox. Conversations with unread messages appear first; select one to reply.";
        list.TabIndex = 1;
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
            var nameBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 5, e.Bounds.Width - 20, 20);
            var detailsBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 25, e.Bounds.Width - 20, 17);
            var previewBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 43, e.Bounds.Width - 20, 18);
            using var nameFont = new Font(list.Font, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, contact.FullName, nameFont, nameBounds, foreground,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            var metadata = contact.Role + (contact.UnreadCount > 0 ? $" · {contact.UnreadCount} unread" : "") +
                (contact.LastMessageAt is DateTime lastMessage ? $" · {lastMessage:g}" : "");
            TextRenderer.DrawText(e.Graphics, metadata, list.Font, detailsBounds,
                contact.UnreadCount > 0 ? Color.FromArgb(37, 104, 170) : selected ? Color.FromArgb(45, 93, 143) : Color.DimGray,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, contact.Preview, list.Font, previewBounds, Color.DimGray,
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
            if (form.IsDisposed || !form.Visible || !ReferenceEquals(Form.ActiveForm, form) ||
                !UserInterfacePreferencesStore.LoadForCurrentUser().AutoRefreshMessages) return;
            Refresh(form);
        };
        LiveRefreshTimers.Add(form, timer);
        timer.Start();
    }

    private sealed record MessageRecipient(string Email, string FullName, string Role, int UnreadCount, string Preview, DateTime? LastMessageAt);

    private static void RefreshContacts(Form form, string? selectedEmail = null, string relatedLearner = "")
    {
        if (FindControl(form, "guna2ComboBox1") is not ComboBox picker) return;
        var contacts = AppServices.GetMessageContacts(form is ParentMessages ? relatedLearner : "")
            .Select(user =>
            {
                var contactLearner = form is ParentMessages ? relatedLearner : "";
                var preview = AppServices.GetMessagePreview(user.Email, contactLearner);
                return new MessageRecipient(user.Email, user.FullName, user.Role,
                    AppServices.GetUnreadMessageCount(user.Email, contactLearner), preview.Text, preview.CreatedAt);
            })
            .OrderByDescending(contact => contact.UnreadCount > 0)
            .ThenByDescending(contact => contact.LastMessageAt)
            .ThenBy(contact => contact.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(contact => contact.FullName, StringComparer.OrdinalIgnoreCase)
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
                else picker.SelectedIndex = -1;
            }
            else
            {
                picker.SelectedIndex = -1;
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
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.White,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(conversationPanel.ClientSize.Width - 204, 14),
            Name = buttonName,
            Size = new Size(180, 42),
            Text = form is TeachersMessages ? "Announce to parents" : "New announcement"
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
        if (owner is TeachersMessages)
        {
            audience.Items.Add("Parents");
            audience.Enabled = false;
        }
        else
        {
            audience.Items.AddRange(new object[] { "Parents", "Teachers", "Parents and teachers" });
        }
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

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            yield return control;
            foreach (var descendant in Descendants(control)) yield return descendant;
        }
    }
}
