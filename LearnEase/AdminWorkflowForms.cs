using System.Drawing;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace LearnEase;

internal sealed class AdminEnrollment : Form
{
    private readonly DataGridView applicationsGrid;
    private readonly Label summary;
    private readonly Label metrics;

    public AdminEnrollment()
    {
        Text = "LearnEase | Enrollment pipeline";
        MinimumSize = new Size(960, 640);
        ClientSize = new Size(1902, 1033);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(245, 248, 252);

        var shell = AdminWorkflowShell.Build(this, "Enrollment pipeline",
            "Review applications and documents, approve the quoted fee, then enroll learners after payment verification.");
        summary = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = LearnEaseTheme.MutedText,
            Location = new Point(28, 136),
            Name = "lblEnrollmentSummary",
            Text = "Applications are loaded from the enrollment records."
        };
        metrics = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = LearnEaseTheme.Navy,
            Location = new Point(28, 158),
            Name = "lblEnrollmentMetrics",
            Text = "Awaiting review: 0  ·  Approved / payment due: 0  ·  Enrolled: 0  ·  Outstanding: ₱0.00"
        };
        applicationsGrid = AdminWorkflowShell.CreateGrid("dgvAdminEnrollment");
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "learner", HeaderText = "Learner", FillWeight = 15, MinimumWidth = 120 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "age", HeaderText = "Age", FillWeight = 6, MinimumWidth = 56 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "program", HeaderText = "Program", FillWeight = 13, MinimumWidth = 120 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "fee", HeaderText = "Quoted total", FillWeight = 10, MinimumWidth = 105 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "guardian", HeaderText = "Parent / guardian", FillWeight = 13, MinimumWidth = 120 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "contact", HeaderText = "Contact", FillWeight = 11, MinimumWidth = 112 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "support", HeaderText = "Support needs", FillWeight = 20, MinimumWidth = 150 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Enrollment", FillWeight = 10, MinimumWidth = 105 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "billing", HeaderText = "Billing", FillWeight = 8, MinimumWidth = 85 });
        applicationsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "documents", HeaderText = "Documents", FillWeight = 8, MinimumWidth = 90 });
        applicationsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "reviewDocs", HeaderText = "Attachments", Text = "Review docs", UseColumnTextForButtonValue = true, FillWeight = 10, MinimumWidth = 105 });
        applicationsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "enroll", HeaderText = "Decision", Text = "Approve & invoice", UseColumnTextForButtonValue = true, FillWeight = 12, MinimumWidth = 130 });
        applicationsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "changes", HeaderText = "Follow-up", Text = "Request changes", UseColumnTextForButtonValue = true, FillWeight = 10, MinimumWidth = 115 });
        applicationsGrid.CellContentClick += (_, e) => HandleDecision(e.RowIndex, e.ColumnIndex);
        shell.Content.Controls.Add(summary);
        shell.Content.Controls.Add(metrics);
        shell.Content.Controls.Add(applicationsGrid);
        applicationsGrid.Location = new Point(24, 190);
        applicationsGrid.Size = new Size(1120, 548);
        applicationsGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        shell.Content.Resize += (_, _) =>
        {
            applicationsGrid.Size = new Size(Math.Max(400, shell.Content.ClientSize.Width - applicationsGrid.Left - 24),
                Math.Max(240, shell.Content.ClientSize.Height - applicationsGrid.Top - 24));
        };
        shell.Action.Text = "Refresh queue";
        shell.Action.Click += (_, _) => RefreshApplications();
        PortalRuntime.Attach(this);
    }

    internal void RefreshApplications()
    {
        AppServices.ReloadFromDatabase();
        var enrollments = AppServices.GetRecords("Enrollment").OrderByDescending(record => record.CreatedAt).ToArray();
        var payments = AppServices.GetRecords("Payments");
        var learners = AppServices.GetRecords("Learners");
        applicationsGrid.Rows.Clear();
        foreach (var enrollment in enrollments)
        {
            var details = AppServices.ParseDetails(enrollment.Details);
            var requiredDocumentTypes = new[] { "Birth certificate / age proof", "Medical or assessment report" };
            var invoiceStatuses = payments.Where(payment =>
                    AppServices.DetailValue(AppServices.ParseDetails(payment.Details), "EnrollmentId")
                        .Equals(enrollment.Id, StringComparison.OrdinalIgnoreCase))
                .Select(payment => payment.Status)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var billingStatus = invoiceStatuses.Length == 0 ? "Not invoiced" : string.Join(", ", invoiceStatuses);
            var documents = AppServices.GetEnrollmentDocuments(enrollment.Id);
            var validDocuments = documents.Where(document => requiredDocumentTypes.Any(type =>
                AppServices.IsValidEnrollmentAttachment(document, enrollment.Owner, type, requireAccepted: false))).ToArray();
            var validDocumentTypes = requiredDocumentTypes.Count(type => validDocuments.Any(document =>
                AppServices.IsValidEnrollmentAttachment(document, enrollment.Owner, type, requireAccepted: false)));
            var acceptedDocumentTypes = requiredDocumentTypes.Count(type => documents.Count(document =>
                AppServices.IsValidEnrollmentAttachment(document, enrollment.Owner, type, requireAccepted: true)) == 1);
            var hasExactlyOneAcceptedFilePerType = requiredDocumentTypes.All(type => documents.Count(document =>
                AppServices.IsValidEnrollmentAttachment(document, enrollment.Owner, type, requireAccepted: true)) == 1);
            var placeholderCount = documents.Count - validDocuments.Length;
            var documentStatus = placeholderCount > 0
                ? $"{validDocumentTypes}/2 required files · {placeholderCount} files need replacement"
                : $"{validDocumentTypes}/2 required files · {acceptedDocumentTypes}/2 accepted exactly once";
            var quotedFeeText = AppServices.DetailValue(details, "Quoted fee");
            var quotedTotal = decimal.TryParse(quotedFeeText, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var quotedFee) ? $"₱{quotedFee:N2}" : "—";
            var support = AppServices.DetailValue(details, "Support needs", "Support");
            var row = applicationsGrid.Rows.Add(enrollment.Name, AppServices.DetailValue(details, "Age"),
                AppServices.DetailValue(details, "Program", "Program name"), quotedTotal, AppServices.DetailValue(details, "Guardian", "Parent"),
                AppServices.DetailValue(details, "Contact", "Phone"), support, enrollment.Status, billingStatus, documentStatus, "Review docs",
                enrollment.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) ? "Enrolled" :
                enrollment.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase) ? "Awaiting payment" :
                !hasExactlyOneAcceptedFilePerType ? "Review required files" : "Approve & invoice", "Request changes");
            applicationsGrid.Rows[row].Tag = enrollment.Id;
            applicationsGrid.Rows[row].Cells["support"].ToolTipText = support;
            var awaitingReview = enrollment.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase) || enrollment.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase);
            var canReviewDocuments = awaitingReview || enrollment.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase) ||
                enrollment.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase);
            var canApprove = awaitingReview && hasExactlyOneAcceptedFilePerType;
            applicationsGrid.Rows[row].Cells["reviewDocs"].ReadOnly = validDocuments.Length == 0 || !canReviewDocuments;
            applicationsGrid.Rows[row].Cells["enroll"].ReadOnly = !canApprove;
            applicationsGrid.Rows[row].Cells["changes"].ReadOnly = !awaitingReview;
        }
        var pending = enrollments.Count(record => record.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase));
        var awaitingParentUpdate = enrollments.Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase));
        var approvedAwaitingPayment = enrollments.Count(record => record.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase));
        var enrolled = enrollments.Count(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase));
        var outstanding = payments.Where(PortalRuntime.IsOutstandingPayment)
            .Where(payment =>
            {
                var details = AppServices.ParseDetails(payment.Details);
                var enrollmentId = AppServices.DetailValue(details, "EnrollmentId");
                if (enrollmentId != "—")
                    return enrollments.Any(enrollment => enrollment.Id.Equals(enrollmentId, StringComparison.OrdinalIgnoreCase));
                var learnerId = AppServices.DetailValue(details, "LearnerId");
                var learnerName = AppServices.DetailValue(details, "Learner", "Student");
                return enrollments.Any(enrollment => enrollment.Owner.Equals(payment.Owner, StringComparison.OrdinalIgnoreCase) &&
                    (learnerId != "—"
                        ? learners.Any(learner => learner.Id.Equals(learnerId, StringComparison.OrdinalIgnoreCase) &&
                            learner.Owner.Equals(enrollment.Owner, StringComparison.OrdinalIgnoreCase) && learner.Name.Equals(enrollment.Name, StringComparison.OrdinalIgnoreCase))
                        : learnerName.Equals(enrollment.Name, StringComparison.OrdinalIgnoreCase)));
            }).Sum(PortalRuntime.GetPaymentAmount);
        summary.Text = $"{enrollments.Length} total applications  ·  verify documents before approving; enrollment completes only after payment is verified.";
        metrics.Text = $"Awaiting review: {pending}  ·  Awaiting parent update: {awaitingParentUpdate}  ·  Approved / payment due: {approvedAwaitingPayment}  ·  Enrolled: {enrolled}  ·  Outstanding enrollment invoices: ₱{outstanding:N2}";
    }

    private void HandleDecision(int rowIndex, int columnIndex)
    {
        if (rowIndex < 0 || columnIndex < 0 || applicationsGrid.Rows[rowIndex].Tag is not string id) return;
        var column = applicationsGrid.Columns[columnIndex].Name;
        if (column == "reviewDocs")
        {
            using var documentsDialog = new EnrollmentDocumentsDialog(id);
            documentsDialog.ShowDialog(this);
            RefreshApplications();
            return;
        }
        if (column is not ("enroll" or "changes")) return;
        var enrollment = AppServices.GetRecords("Enrollment").FirstOrDefault(record => record.Id == id);
        if (enrollment == null) return;
        if (enrollment.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) ||
            enrollment.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase)) return;

        if (column == "enroll")
        {
            using var dialog = new EnrollmentApprovalDialog(enrollment);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                AppServices.ApproveEnrollmentAndCreateInvoice(id, dialog.Amount, dialog.Description);
                RefreshApplications();
                MessageBox.Show($"{enrollment.Name}'s application is approved. The parent can pay the ₱{dialog.Amount:N2} invoice in Billing. Enrollment will be finalized after payment verification.",
                    "Application approved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Check invoice details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Enrollment not approved", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        var prompt = $"Choose how to return {enrollment.Name}'s application to the parent:\n\nYes: Request changes to the submitted information.\nNo: Mark incomplete because required information or documents are missing.\nCancel: Leave the application unchanged.";
        var decision = MessageBox.Show(prompt, "Enrollment follow-up", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (decision == DialogResult.Cancel) return;
        var nextStatus = decision == DialogResult.No ? "Incomplete" : "Changes Requested";
        try
        {
            AppServices.UpdateStatus(id, nextStatus);
            RefreshApplications();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Enrollment update failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

internal sealed class PaymentSubmissionDialog : Form
{
    private readonly TextBox reference = new() { MaxLength = 120, PlaceholderText = "Transaction reference (optional if proof attached)" };
    private readonly TextBox notes = new() { Multiline = true, MaxLength = 500, ScrollBars = ScrollBars.Vertical };
    private readonly Label proofLabel = new() { AutoEllipsis = true, Text = "No proof selected" };
    private string proofFileName = "";
    private byte[]? proofContent;

    internal string Reference => reference.Text.Trim();
    internal string Notes => notes.Text.Trim();
    internal string ProofFileName => proofFileName;
    internal byte[]? ProofContent => proofContent;

    internal PaymentSubmissionDialog(LearnEaseRecord invoice)
    {
        Text = "Submit payment information";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 390);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        layout.Controls.Add(new Label
        {
            Text = $"Invoice: {invoice.Name}",
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 0)!, 2);
        AddField("Transaction reference", reference, 1);
        AddField("Notes", notes, 2);
        var proofActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var chooseProof = new Button { Text = "Attach proof...", Width = 120 };
        chooseProof.Click += (_, _) => ChooseProof();
        proofActions.Controls.Add(chooseProof);
        proofActions.Controls.Add(proofLabel);
        layout.Controls.Add(new Label { Text = "Proof (PDF/JPG/PNG)", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        layout.Controls.Add(proofActions, 1, 3);
        layout.Controls.Add(new Label
        {
            Text = "Submission will remain pending until an administrator verifies it.",
            Dock = DockStyle.Fill,
            ForeColor = LearnEaseTheme.MutedText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 4);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 4)!, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var submit = new Button { Text = "Submit for verification", Width = 170 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        submit.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Reference) && proofContent == null)
            {
                MessageBox.Show(this, "Enter a transaction reference or attach proof of payment.", "Payment information required",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        buttons.Controls.Add(submit);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 1, 5);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = submit;
        CancelButton = cancel;

        void AddField(string title, Control control, int row)
        {
            control.Dock = DockStyle.Fill;
            layout.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }

    private void ChooseProof()
    {
        using var picker = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "Payment proof (*.pdf;*.jpg;*.jpeg;*.png)|*.pdf;*.jpg;*.jpeg;*.png",
            Title = "Select payment proof"
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var info = new FileInfo(picker.FileName);
            if (info.Length == 0 || info.Length > 5 * 1024 * 1024)
            {
                MessageBox.Show(this, "Choose a non-empty proof file no larger than 5 MB.", "Invalid proof size",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            proofContent = File.ReadAllBytes(picker.FileName);
            proofFileName = Path.GetFileName(picker.FileName);
            proofLabel.Text = proofFileName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The proof file could not be read: {ex.Message}", "Proof not attached",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal sealed class AdminUserEditDialog : Form
{
    private readonly TextBox fullName = new() { MaxLength = 160 };
    private readonly TextBox email = new() { MaxLength = 254 };
    private readonly TextBox phone = new() { MaxLength = 11, PlaceholderText = "09XXXXXXXXX (optional)" };

    internal string FullName => fullName.Text.Trim();
    internal string Email => email.Text.Trim();
    internal string Phone => phone.Text.Trim();

    internal AdminUserEditDialog(LearnEaseUser user)
    {
        Text = "Edit user account";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(540, 310);
        fullName.Text = user.FullName;
        email.Text = user.Email;
        phone.Text = user.Phone;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        AddField("Full name", fullName, 0);
        AddField("Email", email, 1);
        AddField("Mobile number", phone, 2);
        AddField("Role", new Label { Text = user.Role, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 3);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Save changes", Width = 120 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Email))
            {
                MessageBox.Show(this, "Full name and email are required.", "Check account details",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 1, 4);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = save;
        CancelButton = cancel;

        void AddField(string label, Control control, int row)
        {
            control.Dock = DockStyle.Fill;
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }
}

internal sealed class EnrollmentDocumentsDialog : Form
{
    private readonly DataGridView documentsGrid;

    internal EnrollmentDocumentsDialog(string enrollmentId)
    {
        Text = "Enrollment documents";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(650, 360);
        Size = new Size(760, 420);
        var documents = AppServices.GetEnrollmentDocuments(enrollmentId);
        documentsGrid = AdminWorkflowShell.CreateGrid("dgvEnrollmentDocuments");
        documentsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "type", HeaderText = "Document type", FillWeight = 32, MinimumWidth = 190 });
        documentsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "file", HeaderText = "Uploaded file", FillWeight = 48, MinimumWidth = 220 });
        documentsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Review status", FillWeight = 18, MinimumWidth = 115 });
        documentsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "open", HeaderText = "", Text = "Open", UseColumnTextForButtonValue = true, FillWeight = 12, MinimumWidth = 80 });
        documentsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "accept", HeaderText = "Decision", Text = "Accept", UseColumnTextForButtonValue = true, FillWeight = 14, MinimumWidth = 90 });
        documentsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "replace", HeaderText = "", Text = "Request replacement", UseColumnTextForButtonValue = true, FillWeight = 20, MinimumWidth = 145 });
        documentsGrid.Dock = DockStyle.Fill;
        foreach (var document in documents)
        {
            var details = AppServices.ParseDetails(document.Details);
            var hasAttachment = details.TryGetValue("ContentBase64", out var encodedContent) && !string.IsNullOrWhiteSpace(encodedContent) &&
                new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(System.IO.Path.GetExtension(document.Name), StringComparer.OrdinalIgnoreCase);
            var reviewStatus = hasAttachment ? document.Status : "No file attached — demo placeholder";
            var row = documentsGrid.Rows.Add(AppServices.DetailValue(details, "Type"), hasAttachment ? document.Name : "No uploaded file",
                reviewStatus, hasAttachment ? "Open" : "No file", "Accept", "Request replacement");
            documentsGrid.Rows[row].Tag = document.Id;
            var actionable = document.Status.Equals("Uploaded", StringComparison.OrdinalIgnoreCase) ||
                document.Status.Equals("Accepted", StringComparison.OrdinalIgnoreCase) ||
                document.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase);
            documentsGrid.Rows[row].Cells["open"].ReadOnly = !hasAttachment;
            documentsGrid.Rows[row].Cells["accept"].ReadOnly = !actionable || !hasAttachment;
            documentsGrid.Rows[row].Cells["replace"].ReadOnly = !actionable;
        }
        documentsGrid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || documentsGrid.Rows[e.RowIndex].Tag is not string documentId) return;
            var action = documentsGrid.Columns[e.ColumnIndex].Name;
            if (action == "open")
            {
                if (documentsGrid.Rows[e.RowIndex].Cells["open"].ReadOnly) return;
                try { AppServices.OpenEnrollmentDocument(documentId); }
                catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException)
                { MessageBox.Show(ex.Message, "Could not open document", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                return;
            }
            if (action is not ("accept" or "replace")) return;
            var accepted = action == "accept";
            var confirmation = accepted
                ? "Mark this document as accepted?"
                : "Request a replacement? The parent will need to resubmit the application with both required documents.";
            if (MessageBox.Show(confirmation, "Review enrollment document", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                AppServices.ReviewEnrollmentDocument(documentId, accepted);
                if (!accepted)
                {
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }
                documentsGrid.Rows[e.RowIndex].Cells["status"].Value = "Accepted";
                documentsGrid.Rows[e.RowIndex].Cells["accept"].ReadOnly = true;
                documentsGrid.Rows[e.RowIndex].Cells["replace"].ReadOnly = true;
            }
            catch (InvalidOperationException ex)
            { MessageBox.Show(ex.Message, "Document review failed", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        Controls.Add(documentsGrid);
        LearnEaseTheme.ApplyPortal(this);
    }
}

internal sealed class EnrollmentApprovalDialog : Form
{
    private readonly NumericUpDown amount = new()
    {
        Dock = DockStyle.Fill,
        DecimalPlaces = 2,
        Minimum = 0m,
        Maximum = 999999999.99m,
                    Value = 0m,
                    ReadOnly = true,
                    ThousandsSeparator = true
                };
    private readonly TextBox description = new() { Dock = DockStyle.Fill, MaxLength = 200 };

    internal decimal Amount => amount.Value;
    internal string Description => description.Text.Trim();

    internal EnrollmentApprovalDialog(LearnEaseRecord enrollment)
    {
        Text = "Approve enrollment and create invoice";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 360);
        var enrollmentDetails = AppServices.ParseDetails(enrollment.Details);
        var program = AppServices.DetailValue(enrollmentDetails, "Program", "Program name");
        var quotedFeeText = AppServices.DetailValue(enrollmentDetails, "Estimated total", "Quoted fee", "Fee");
        var catalogProgram = ProgramCatalogController.GetCatalog().FirstOrDefault(entry => entry.Name.Equals(program, StringComparison.OrdinalIgnoreCase));
        var catalogTotal = catalogProgram?.TotalFee ?? 0m;
        if (decimal.TryParse(quotedFeeText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var quotedFee) && quotedFee > 0m)
            amount.Value = Math.Clamp(quotedFee, amount.Minimum, amount.Maximum);
        else if (catalogTotal > 0m)
            amount.Value = Math.Clamp(catalogTotal, amount.Minimum, amount.Maximum);
        description.Text = $"{program} enrollment fee";
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        AddField("Learner / program", new Label { Text = $"{enrollment.Name} — {program}", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft }, 0);
        AddField("Fee breakdown", new Label { Text = AppServices.DetailValue(enrollmentDetails, "Fee breakdown", "Quoted fee").Replace(" · ", "\r\n"), AutoEllipsis = false, TextAlign = ContentAlignment.MiddleLeft }, 1);
        AddField("Quoted total (PHP)", amount, 2);
        AddField("Invoice description", description, 3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var approve = new Button { Text = "Approve & invoice", Width = 145 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        approve.Click += (_, _) =>
        {
            if (Amount <= 0m)
            {
                ThemedMessageBox.Show("Enter the amount the parent needs to pay.", "Invoice amount required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                amount.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(Description))
            {
                ThemedMessageBox.Show("Enter a description for the fee being invoiced.", "Invoice details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                description.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(approve);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 1, 4);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = approve;
        CancelButton = cancel;

        void AddField(string title, Control control, int row)
        {
            control.Dock = DockStyle.Fill;
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }
}

internal sealed class AdminPrograms : Form
{
    private readonly DataGridView programsGrid;
    private readonly TextBox search;

    public AdminPrograms()
    {
        Text = "LearnEase | Program catalog";
        MinimumSize = new Size(960, 640);
        ClientSize = new Size(1902, 1033);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(245, 248, 252);

        var shell = AdminWorkflowShell.Build(this, "Subject / program catalog",
            "Add learning subjects here as programs, then set the age range, learning focus, and demo pricing shown to parents.");
        search = new TextBox
        {
            Font = new Font("Segoe UI", 10F),
            Location = new Point(28, 136),
            Name = "txtProgramSearch",
            PlaceholderText = "Search programs...",
            Size = new Size(330, 36)
        };
        var addSubject = new Guna2Button
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            BorderRadius = 8,
            FillColor = LearnEaseTheme.Blue,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(Math.Max(24, ClientSize.Width - 341 - 194 - 24), 134),
            Name = "btnAddSubject",
            Size = new Size(194, 40),
            Text = "Add subject"
        };
        addSubject.Click += (_, _) => AddProgram();
        programsGrid = AdminWorkflowShell.CreateGrid("dgvAdminPrograms");
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "program", HeaderText = "Program", FillWeight = 22, MinimumWidth = 150 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "age", HeaderText = "Age range", FillWeight = 12, MinimumWidth = 100 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "fee", HeaderText = "Program fee (PHP)", FillWeight = 14, MinimumWidth = 125 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "charges", HeaderText = "Extra charges (PHP)", FillWeight = 18, MinimumWidth = 170 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "total", HeaderText = "Estimated total (PHP)", FillWeight = 15, MinimumWidth = 145 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "description", HeaderText = "Program description / focus", FillWeight = 32, MinimumWidth = 200 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "enrolled", HeaderText = "Enrolled learners", FillWeight = 12, MinimumWidth = 110 });
        programsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Status", FillWeight = 9, MinimumWidth = 80 });
        programsGrid.Columns.Add(new DataGridViewButtonColumn { Name = "feeAction", HeaderText = "Fee setup", Text = "Set fees", UseColumnTextForButtonValue = true, FillWeight = 12, MinimumWidth = 100 });
        programsGrid.CellContentClick += (_, e) => ConfigureFee(e.RowIndex, e.ColumnIndex);
        programsGrid.Location = new Point(24, 184);
        programsGrid.Size = new Size(1120, 532);
        programsGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        search.TextChanged += (_, _) => RefreshPrograms();
        shell.Content.Controls.Add(search);
        shell.Content.Controls.Add(addSubject);
        shell.Content.Controls.Add(programsGrid);
        shell.Content.Resize += (_, _) =>
        {
            addSubject.Left = Math.Max(search.Left + 220, shell.Content.ClientSize.Width - addSubject.Width - 24);
            search.Width = Math.Max(200, addSubject.Left - search.Left - 16);
            programsGrid.Size = new Size(Math.Max(400, shell.Content.ClientSize.Width - programsGrid.Left - 24),
                Math.Max(240, shell.Content.ClientSize.Height - programsGrid.Top - 24));
        };
        shell.Action.Text = "Refresh catalog";
        shell.Action.Click += (_, _) => RefreshPrograms();
        PortalRuntime.Attach(this);
    }

    internal void RefreshPrograms()
    {
        AppServices.ReloadFromDatabase();
        var query = search.Text.Trim();
        var entries = ProgramCatalogController.GetCatalog()
            .Where(program => string.IsNullOrWhiteSpace(query) || program.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                program.Description.Contains(query, StringComparison.OrdinalIgnoreCase) || program.AgeRange.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        programsGrid.Rows.Clear();
        var learners = AppServices.GetRecords("Learners").Where(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var program in entries)
        {
            var enrolledCount = learners.Count(record => AppServices.DetailValue(AppServices.ParseDetails(record.Details), "Program", "Program name")
                .Equals(program.Name, StringComparison.OrdinalIgnoreCase));
            var row = programsGrid.Rows.Add(program.Name, program.AgeRange, $"₱{program.Fee:N2}",
                $"Registration ₱{program.RegistrationFee:N2}; Assessment ₱{program.AssessmentFee:N2}; Materials ₱{program.MaterialsFee:N2}",
                program.FeeDisplay, program.Description, enrolledCount, "Active", "Set fees");
            programsGrid.Rows[row].Tag = program.Name;
        }
    }

    private void ConfigureFee(int rowIndex, int columnIndex)
    {
        if (rowIndex < 0 || columnIndex < 0 || programsGrid.Columns[columnIndex].Name != "feeAction" ||
            programsGrid.Rows[rowIndex].Tag is not string programName) return;
        var program = ProgramCatalogController.GetCatalog().FirstOrDefault(entry => entry.Name.Equals(programName, StringComparison.OrdinalIgnoreCase));
        if (program == null) return;
        using var dialog = new ProgramFeeDialog(program);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            AppServices.ConfigureProgramPricing(program.Name, dialog.Fee, dialog.RegistrationFee,
                dialog.AssessmentFee, dialog.MaterialsFee);
            RefreshPrograms();
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Check program fee", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Program pricing not saved", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AddProgram()
    {
        using var dialog = new ProgramEditorDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            AppServices.AddProgram(dialog.ProgramName, dialog.MinimumAge, dialog.MaximumAge, dialog.Fee, dialog.Description);
            RefreshPrograms();
            MessageBox.Show("The program was added to the catalog and parents have been notified.", "Program added", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Check program details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Program not added", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

internal sealed class ProgramFeeDialog : Form
{
    private readonly NumericUpDown fee = new() { Minimum = 0m, Maximum = 999999999.99m, DecimalPlaces = 2, ThousandsSeparator = true };
    private readonly NumericUpDown registrationFee = new() { Minimum = 0m, Maximum = 999999999.99m, DecimalPlaces = 2, ThousandsSeparator = true };
    private readonly NumericUpDown assessmentFee = new() { Minimum = 0m, Maximum = 999999999.99m, DecimalPlaces = 2, ThousandsSeparator = true };
    private readonly NumericUpDown materialsFee = new() { Minimum = 0m, Maximum = 999999999.99m, DecimalPlaces = 2, ThousandsSeparator = true };
    internal decimal Fee => fee.Value;
    internal decimal RegistrationFee => registrationFee.Value;
    internal decimal AssessmentFee => assessmentFee.Value;
    internal decimal MaterialsFee => materialsFee.Value;

    internal ProgramFeeDialog(ProgramCatalogEntry program)
    {
        Text = $"Set fees | {program.Name}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(540, 340);
        SetAmount(fee, program.Fee);
        SetAmount(registrationFee, program.RegistrationFee);
        SetAmount(assessmentFee, program.AssessmentFee);
        SetAmount(materialsFee, program.MaterialsFee);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        for (var index = 0; index < 4; index++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label { Text = $"{program.Name} — demo pricing", AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 0)!, 2);
        AddPricingField("Program fee (PHP)", fee, 1);
        AddPricingField("Registration charge (PHP)", registrationFee, 2);
        AddPricingField("Assessment charge (PHP)", assessmentFee, 3);
        AddPricingField("Materials charge (PHP)", materialsFee, 4);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Save pricing", Width = 110 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) =>
        {
            if (Fee <= 0m)
            {
                ThemedMessageBox.Show("Enter a program fee greater than zero.", "Program fee required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                fee.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 1, 5);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = save;
        CancelButton = cancel;

        void AddPricingField(string label, NumericUpDown input, int row)
        {
            input.Dock = DockStyle.Fill;
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            layout.Controls.Add(input, 1, row);
        }

        static void SetAmount(NumericUpDown input, decimal value) => input.Value = Math.Clamp(value, input.Minimum, input.Maximum);
    }
}

internal sealed class ProgramEditorDialog : Form
{
    private readonly TextBox name = new();
    private readonly NumericUpDown minimumAge = new() { Minimum = 0, Maximum = 25, Value = 3 };
    private readonly NumericUpDown maximumAge = new() { Minimum = 0, Maximum = 25, Value = 12 };
    private readonly NumericUpDown fee = new() { Minimum = 0m, Maximum = 999999999.99m, DecimalPlaces = 2, ThousandsSeparator = true, Value = 0m };
    private readonly TextBox description = new() { Multiline = true, ScrollBars = ScrollBars.Vertical };

    internal string ProgramName => name.Text.Trim();
    internal int MinimumAge => (int)minimumAge.Value;
    internal int MaximumAge => (int)maximumAge.Value;
    internal decimal Fee => fee.Value;
    internal string Description => description.Text.Trim();

    internal ProgramEditorDialog()
    {
        Text = "Add a learning program";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        MinimumSize = new Size(520, 470);
        Size = new Size(560, 510);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        AddField("Program name", name, 0);
        AddField("Minimum age", minimumAge, 1);
        AddField("Maximum age", maximumAge, 2);
        AddField("Standard fee (PHP)", fee, 3);
        AddField("Description / focus", description, 4);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Add program", DialogResult = DialogResult.OK, Width = 110 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 1, 5);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = save;
        CancelButton = cancel;

        void AddField(string label, Control control, int row)
        {
            control.Dock = DockStyle.Fill;
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }
}

internal sealed class SessionReviewDialog : Form
{
    private readonly ComboBox status = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker date = new() { Format = DateTimePickerFormat.Long, MinDate = DateTime.Today };
    private readonly ComboBox time = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox attendance = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox cancellationReason = new() { Multiline = true, MaxLength = 500, ScrollBars = ScrollBars.Vertical };

    internal string SelectedStatus => status.SelectedItem?.ToString() ?? "";
    internal DateTime SessionDate => date.Value.Date;
    internal string SessionTime => time.SelectedItem?.ToString() ?? "";
    internal string Attendance => attendance.SelectedItem?.ToString() ?? "";
    internal string CancellationReason => cancellationReason.Text.Trim();

    internal SessionReviewDialog(LearnEaseRecord session)
    {
        Text = "Review session request";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        MinimumSize = new Size(560, 390);
        Size = new Size(600, 430);

        var details = AppServices.ParseDetails(session.Details);
        var dateText = AppServices.DetailValue(details, "Date", "StartsAt");
        if (DateTime.TryParse(dateText, out var initialDate) && initialDate.Date >= DateTime.Today)
            date.Value = initialDate.Date;
        var timeText = AppServices.DetailValue(details, "Time");
        time.Items.AddRange(AppServices.AllowedSessionTimes.Cast<object>().ToArray());
        var matchingTime = AppServices.AllowedSessionTimes.FirstOrDefault(value => value.Equals(timeText, StringComparison.OrdinalIgnoreCase));
        time.SelectedItem = matchingTime ?? AppServices.AllowedSessionTimes[0];
        attendance.Items.AddRange(new object[] { "Present", "Absent", "Late", "Excused" });
        attendance.SelectedIndex = 0;

        var choices = session.Status.ToLowerInvariant() switch
        {
            "requested" => new[] { "Confirmed", "Rescheduled", "Cancelled", "Changes Requested" },
            "confirmed" => new[] { "Rescheduled", "Cancelled", "Completed" },
            "rescheduled" => new[] { "Confirmed", "Cancelled", "Changes Requested" },
            _ => Array.Empty<string>()
        };
        if (AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            choices = choices.Where(choice => !choice.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)).ToArray();
        status.Items.AddRange(choices.Cast<object>().ToArray());
        if (status.Items.Count > 0) status.SelectedIndex = 0;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 8 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        AddField("Learner", new Label { Text = session.Name, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft }, 0);
        AddField("Current status", new Label { Text = session.Status, TextAlign = ContentAlignment.MiddleLeft }, 1);
        AddField("Decision", status, 2);
        AddField("Session date", date, 3);
        AddField("Session time", time, 4);
        AddField("Attendance (if completed)", attendance, 5);
        AddField("Cancellation reason", cancellationReason, 6);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Save decision", Width = 120, Enabled = choices.Length > 0 };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) =>
        {
            if (SelectedStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) && CancellationReason.Length < 10)
            {
                MessageBox.Show(this, "Enter a valid reason of at least 10 characters before cancelling.", "Cancellation reason required",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (SelectedStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(Attendance))
            {
                MessageBox.Show(this, "Choose the learner's attendance status before completing the session.", "Attendance required",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 1, 7);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = save;
        CancelButton = cancel;

        void AddField(string label, Control control, int row)
        {
            control.Dock = DockStyle.Fill;
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
            layout.Controls.Add(control, 1, row);
        }
    }
}

internal sealed class SessionCancellationDialog : Form
{
    private readonly TextBox reason = new() { Dock = DockStyle.Fill, Multiline = true, MaxLength = 500, ScrollBars = ScrollBars.Vertical };

    internal string CancellationReason => reason.Text.Trim();

    internal SessionCancellationDialog(LearnEaseRecord session)
    {
        Text = "Cancel session";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(520, 300);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Cancel session for {session.Name}",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Enter a valid reason (10–500 characters):", TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        layout.Controls.Add(reason, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var submit = new Button { Text = "Cancel session", Width = 120 };
        var dismiss = new Button { Text = "Keep session", Width = 100, DialogResult = DialogResult.Cancel };
        submit.Click += (_, _) =>
        {
            if (CancellationReason.Length < 10)
            {
                MessageBox.Show(this, "Enter a valid reason of at least 10 characters.", "Cancellation reason required",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        buttons.Controls.Add(submit);
        buttons.Controls.Add(dismiss);
        layout.Controls.Add(buttons, 0, 3);
        Controls.Add(layout);
        LearnEaseTheme.StyleDialog(this);
        AcceptButton = submit;
        CancelButton = dismiss;
    }
}

internal static class AdminWorkflowShell
{
    internal sealed record ShellParts(Panel Content, Guna2Button Action);

    internal static ShellParts Build(Form form, string heading, string subtitle)
    {
        var sidebar = new Panel { BackColor = Color.Navy, Dock = DockStyle.Left, Name = "panel2", Width = 341, AutoScroll = true };
        var logo = new PictureBox
        {
            Image = Properties.Resources._835238e0_734b_43b3_80a8_5eb478f069bd,
            Location = new Point(37, 45),
            Size = new Size(53, 45),
            SizeMode = PictureBoxSizeMode.StretchImage,
            TabStop = false
        };
        var brandLearn = new Label { AutoSize = true, Font = new Font("Britannic Bold", 16.2F), ForeColor = Color.AliceBlue, Location = new Point(93, 52), Text = "Learn" };
        var brandEase = new Label { AutoSize = true, Font = new Font("Britannic Bold", 16.2F), ForeColor = Color.RoyalBlue, Location = new Point(170, 52), Text = "Ease" };
        sidebar.Controls.Add(logo);
        sidebar.Controls.Add(brandLearn);
        sidebar.Controls.Add(brandEase);
        var routes = new[] { "Overview", "Learners", "Enrollment", "Sessions", "Team", "Payments", "Programs", "Reports", "Operations", "Resources", "Messages" };
        var top = 221;
        foreach (var route in routes)
        {
            var button = new Guna2Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BorderRadius = 8,
                FillColor = Color.Transparent,
                Font = new Font("Bahnschrift", 12F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(12, top),
                Name = $"nav{route.Replace(" ", "")}",
                Size = new Size(312, 46),
                Text = route,
                TextAlign = HorizontalAlignment.Center
            };
            button.HoverState.FillColor = Color.FromArgb(40, 61, 102);
            sidebar.Controls.Add(button);
            top += 52;
        }
        var settings = new Guna2Button
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BorderRadius = 8,
            FillColor = Color.Transparent,
            Font = new Font("Bahnschrift", 12F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(12, top + 12),
            Name = "guna2Button1",
            Size = new Size(312, 56),
            Text = "Settings and Accessibility",
            TextAlign = HorizontalAlignment.Center
        };
        settings.HoverState.FillColor = Color.FromArgb(40, 61, 102);
        sidebar.Controls.Add(settings);
        sidebar.AutoScrollMinSize = new Size(0, settings.Bottom + 16);

        var content = new Panel { BackColor = Color.FromArgb(245, 248, 252), Dock = DockStyle.Fill, Name = "workflowContent" };
        var title = new Label
        {
            AutoSize = true,
            Font = new Font("Bahnschrift", 21F, FontStyle.Bold),
            ForeColor = LearnEaseTheme.Navy,
            Location = new Point(26, 49),
            Text = heading
        };
        var description = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = LearnEaseTheme.MutedText,
            Location = new Point(28, 96),
            Text = subtitle
        };
        var action = new Guna2Button
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            BorderRadius = 8,
            FillColor = LearnEaseTheme.Blue,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(Math.Max(24, form.ClientSize.Width - sidebar.Width - 174), 49),
            Name = "btnWorkflowAction",
            Size = new Size(150, 40),
            Text = "Refresh"
        };
        content.Controls.Add(title);
        content.Controls.Add(description);
        content.Controls.Add(action);
        form.Controls.Add(content);
        form.Controls.Add(sidebar);
        LearnEaseTheme.ApplyPortal(form);
        return new ShellParts(content, action);
    }

    internal static DataGridView CreateGrid(string name) => new()
    {
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None,
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = LearnEaseTheme.Navy, ForeColor = Color.White, Font = new Font("Bahnschrift", 9.5F, FontStyle.Bold), Padding = new Padding(8, 0, 6, 0) },
        ColumnHeadersHeight = 42,
        DefaultCellStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9F), Padding = new Padding(8, 6, 6, 6), SelectionBackColor = Color.FromArgb(225, 237, 249), SelectionForeColor = LearnEaseTheme.Navy, WrapMode = DataGridViewTriState.True },
        EnableHeadersVisualStyles = false,
        GridColor = LearnEaseTheme.Border,
        Name = name,
        ReadOnly = true,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };
}

internal sealed class AuditHistoryDialog : Form
{
    internal AuditHistoryDialog()
    {
        Text = "LearnEase | Audit history";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 520);
        ClientSize = new Size(1180, 680);
        BackColor = Color.FromArgb(245, 248, 252);

        var heading = new Label
        {
            Dock = DockStyle.Top,
            Height = 62,
            Padding = new Padding(20, 0, 0, 0),
            Text = "Recent system activity (up to 1,000 entries)",
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = LearnEaseTheme.Navy,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var grid = AdminWorkflowShell.CreateGrid("dgvAuditHistory");
        grid.Dock = DockStyle.Fill;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "time", HeaderText = "Time (local)", FillWeight = 16, MinimumWidth = 140 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "actor", HeaderText = "Actor", FillWeight = 18, MinimumWidth = 150 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "action", HeaderText = "Action", FillWeight = 20, MinimumWidth = 150 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "entity", HeaderText = "Entity", FillWeight = 13, MinimumWidth = 100 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "entityId", HeaderText = "Entity ID", FillWeight = 15, MinimumWidth = 120 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "details", HeaderText = "Details", FillWeight = 30, MinimumWidth = 220 });

        foreach (var entry in AppServices.GetAuditLogs())
            grid.Rows.Add(entry.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), entry.ActorEmail ?? "System",
                entry.Action, entry.EntityName, entry.EntityId ?? "—", entry.Details);

        Controls.Add(grid);
        Controls.Add(heading);
        LearnEaseTheme.StyleDialog(this);
    }
}
