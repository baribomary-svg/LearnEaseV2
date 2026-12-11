using System.Text.Json;
using System.Text;
using System.Diagnostics;
using MessageBox = LearnEase.ThemedMessageBox;

namespace LearnEase;

internal sealed class LearnEaseRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
    public string Module { get; set; } = "";
    public string Name { get; set; } = "";
    public string Details { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string Owner { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

internal sealed class LearnEaseUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
}

internal sealed class LearnEaseNotification
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserEmail { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool IsRead { get; set; }
}

internal sealed class LearnEaseDatabase
{
    public List<LearnEaseUser> Users { get; set; } = new();
    public List<LearnEaseRecord> Records { get; set; } = new();
    public List<LearnEaseNotification> Notifications { get; set; } = new();
}

internal static class AppServices
{
    private static readonly SqlLearnEaseStore Store;
    private static LearnEaseDatabase _db;

    static AppServices()
    {
        (Store, _db) = SqlLearnEaseStore.Connect();
    }

    public static string CurrentRole { get; private set; } = "";
    public static string CurrentEmail { get; private set; } = "";
    public static string CurrentName { get; private set; } = "";
    public static int UnreadNotificationCount => _db.Notifications.Count(n => n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) && !n.IsRead);

    public static IReadOnlyList<LearnEaseNotification> GetNotifications() => _db.Notifications
        .Where(n => n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(n => n.CreatedAt).ToList();

    public static void AddNotification(string title, string message, string? email = null)
    {
        var target = string.IsNullOrWhiteSpace(email) ? CurrentEmail : email;
        if (string.IsNullOrWhiteSpace(target)) return;
        var notification = new LearnEaseNotification { UserEmail = target, Title = title, Message = message };
        _db.Notifications.Add(notification);
        try
        {
            Save();
        }
        catch
        {
            _db.Notifications.Remove(notification);
            throw;
        }
    }

    private static void AddNotificationWithoutSaving(string title, string message, string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return;
        _db.Notifications.Add(new LearnEaseNotification { UserEmail = email, Title = title, Message = message });
    }

    private static string? AdminEmail => _db.Users.FirstOrDefault(user =>
        user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase))?.Email;

    public static void MarkNotificationRead(string id)
    {
        var item = _db.Notifications.FirstOrDefault(n => n.Id == id && n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (item == null || item.IsRead) return;
        item.IsRead = true;
        try
        {
            Save();
        }
        catch
        {
            item.IsRead = false;
            throw;
        }
    }

    public static void MarkAllNotificationsRead()
    {
        var unread = _db.Notifications.Where(n => n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) && !n.IsRead).ToList();
        if (unread.Count == 0) return;
        foreach (var item in unread) item.IsRead = true;
        try
        {
            Save();
        }
        catch
        {
            foreach (var item in unread) item.IsRead = false;
            throw;
        }
    }

    public static bool UpdateCurrentUser(string name, string email, string currentPassword, string newPassword, out string error)
    {
        var user = _db.Users.FirstOrDefault(u => u.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (user == null) { error = "The signed-in account could not be found."; return false; }
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email)) { error = "Name and email are required."; return false; }
        if (_db.Users.Any(u => !ReferenceEquals(u, user) && u.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase))) { error = "That email is already used by another account."; return false; }
        if (!string.IsNullOrEmpty(newPassword) && !VerifyPassword(currentPassword, user.Password)) { error = "Your current password is incorrect."; return false; }
        var oldEmail = user.Email;
        var oldName = user.FullName;
        var oldPassword = user.Password;
        var oldNotifications = _db.Notifications.Where(n => n.UserEmail.Equals(oldEmail, StringComparison.OrdinalIgnoreCase)).ToList();
        var oldRecords = _db.Records.Where(r => r.Owner.Equals(oldEmail, StringComparison.OrdinalIgnoreCase)).ToList();
        user.FullName = name.Trim(); user.Email = email.Trim();
        if (!string.IsNullOrEmpty(newPassword)) user.Password = HashPassword(newPassword);
        foreach (var notification in oldNotifications) notification.UserEmail = user.Email;
        foreach (var record in oldRecords) record.Owner = user.Email;
        CurrentName = user.FullName; CurrentEmail = user.Email;
        try
        {
            Save();
            error = "";
            return true;
        }
        catch
        {
            user.FullName = oldName;
            user.Email = oldEmail;
            user.Password = oldPassword;
            foreach (var notification in oldNotifications) notification.UserEmail = oldEmail;
            foreach (var record in oldRecords) record.Owner = oldEmail;
            CurrentName = oldName;
            CurrentEmail = oldEmail;
            throw;
        }
    }

    public static void Logout() { CurrentRole = ""; CurrentEmail = ""; CurrentName = ""; }

    private static LearnEaseRecord New(string module, string name, string details, string status, string owner) =>
        new() { Module = module, Name = name, Details = details, Status = status, Owner = owner };

    private static void Save() => Store.Save(_db);

    internal static string HashPassword(string password)
    {
        const int iterations = 210_000;
        var salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var hash = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations,
            System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        return $"PBKDF2-SHA256${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool ResetPasswordWithPhone(string email, string phone, string newPassword, out string error)
    {
        email = email.Trim();
        var normalizedPhone = new string(phone.Where(char.IsDigit).ToArray());
        if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
        {
            error = "Enter the email address registered to the account.";
            return false;
        }
        if (normalizedPhone.Length < 10 || normalizedPhone.Length > 15)
        {
            error = "Enter the phone number registered to the account.";
            return false;
        }
        if (!IsStrongResetPassword(newPassword, out error)) return false;

        ReloadFromDatabase();
        var user = _db.Users.FirstOrDefault(account => account.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
        var storedPhone = user == null ? "" : new string(user.Phone.Where(char.IsDigit).ToArray());
        if (user == null || string.IsNullOrWhiteSpace(storedPhone) || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(storedPhone.PadRight(15)),
                System.Text.Encoding.UTF8.GetBytes(normalizedPhone.PadRight(15))))
        {
            error = "We couldn't verify that account with those details. Accounts without a registered phone number must be reset by an administrator.";
            return false;
        }

        var previousPassword = user.Password;
        user.Password = HashPassword(newPassword);
        try { Save(); }
        catch { user.Password = previousPassword; throw; }
        error = "";
        return true;
    }

    public static bool AdminResetAccountPassword(string administratorPassword, string targetEmail, string newPassword, out string error)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            error = "Only a signed-in administrator can reset another account's password.";
            return false;
        }
        ReloadFromDatabase();
        var administrator = _db.Users.FirstOrDefault(account => account.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (administrator == null || !VerifyPassword(administratorPassword, administrator.Password))
        {
            error = "The administrator password is incorrect.";
            return false;
        }
        if (!IsStrongResetPassword(newPassword, out error)) return false;

        var target = _db.Users.FirstOrDefault(account => account.Email.Equals(targetEmail.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target == null)
        {
            error = "The selected account could not be found.";
            return false;
        }
        var previousPassword = target.Password;
        target.Password = HashPassword(newPassword);
        try { Save(); }
        catch { target.Password = previousPassword; throw; }
        error = "";
        return true;
    }

    private static bool IsStrongResetPassword(string password, out string error)
    {
        if (password.Length < 10 || !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
        {
            error = "Use at least 10 characters, including an uppercase letter, a lowercase letter, and a number.";
            return false;
        }
        error = "";
        return true;
    }

    private static bool VerifyPassword(string password, string storedPassword)
    {
        var parts = storedPassword.Split('$');
        if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256") return password == storedPassword;
        if (!int.TryParse(parts[1], out var iterations) || iterations < 100_000 || iterations > 1_000_000) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations,
                System.Security.Cryptography.HashAlgorithmName.SHA256, expected.Length);
            return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static void InitializeDatabase() => ReloadFromDatabase();

    public static void ReloadFromDatabase() => _db = Store.Reload();

    public static bool SignIn(string email, string password, string role, out string message)
    {
        ReloadFromDatabase();
        var user = _db.Users.FirstOrDefault(u => u.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)
            && u.Role.Equals(role, StringComparison.OrdinalIgnoreCase) && VerifyPassword(password, u.Password));
        if (user == null) { message = "The email, password, or selected workspace is incorrect."; return false; }
        if (!user.Password.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
        {
            var previousPassword = user.Password;
            user.Password = HashPassword(password);
            try { Save(); }
            catch { user.Password = previousPassword; throw; }
        }
        CurrentRole = user.Role; CurrentEmail = user.Email; CurrentName = user.FullName;
        message = "Welcome, " + user.FullName + "!"; return true;
    }

    public static IReadOnlyList<LearnEaseRecord> GetRecords(string module)
    {
        IEnumerable<LearnEaseRecord> rows = _db.Records.Where(r => r.Module.Equals(module, StringComparison.OrdinalIgnoreCase));
        if (CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase) && module != "Resources")
            rows = rows.Where(record => !string.IsNullOrWhiteSpace(record.Owner) && record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        return rows.OrderByDescending(r => r.CreatedAt).ToList();
    }

    public static IReadOnlyList<LearnEaseRecord> GetEnrolledLearners()
    {
        IEnumerable<LearnEaseRecord> learners = GetRecords("Learners")
            .Where(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase));
        if (CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        {
            var approvedEnrollmentNames = GetRecords("Enrollment")
                .Where(record => record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase))
                .Select(record => record.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            learners = learners.Where(record => approvedEnrollmentNames.Contains(record.Name));
        }

        return learners.OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static LearnEaseRecord AddRecord(string module, string name, string details, string status = "Pending")
    {
        var owner = CurrentEmail;
        if (module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase) && CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        {
            name = name.Trim();
            details = details.Trim();
            var existingApplication = _db.Records.FirstOrDefault(record =>
                record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase) &&
                record.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) &&
                record.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existingApplication != null)
            {
                if (!existingApplication.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"An enrollment application for {existingApplication.Name} already exists with status '{existingApplication.Status}'. Open Enrollment to check its status.");

                var previousDetails = existingApplication.Details;
                var previousStatus = existingApplication.Status;
                var resubmissionNotificationCount = _db.Notifications.Count;
                existingApplication.Details = details;
                existingApplication.Status = "In Review";
                AddNotificationWithoutSaving("Enrollment resubmitted", $"{existingApplication.Name}'s updated enrollment is ready for review.", owner);
                if (AdminEmail is { Length: > 0 } notificationAdminEmail && !notificationAdminEmail.Equals(owner, StringComparison.OrdinalIgnoreCase))
                    AddNotificationWithoutSaving("Enrollment resubmitted", $"{existingApplication.Name}'s updated enrollment is ready for review.", notificationAdminEmail);
                try
                {
                    Save();
                    return existingApplication;
                }
                catch
                {
                    existingApplication.Details = previousDetails;
                    existingApplication.Status = previousStatus;
                    _db.Notifications.RemoveRange(resubmissionNotificationCount, _db.Notifications.Count - resubmissionNotificationCount);
                    throw;
                }
            }
        }
        if ((module == "Sessions" || module == "Progress") && (CurrentRole == "Teacher" || CurrentRole == "Admin"))
            owner = FindLearnerOwner(name) ?? CurrentEmail;
        else if (CurrentRole == "Teacher" && module == "Messages")
            owner = _db.Records.FirstOrDefault(record => record.Module == "Learners")?.Owner ?? CurrentEmail;
        var record = New(module, name, details, status, owner);
        var previousNotificationCount = _db.Notifications.Count;
        _db.Records.Add(record);
        var notificationMessage = $"{record.Name} — {record.Status}";
        if (!string.IsNullOrWhiteSpace(owner)) AddNotificationWithoutSaving($"{module} updated", notificationMessage, owner);
        if (CurrentRole == "Parent" && AdminEmail is { Length: > 0 } adminEmail &&
            !adminEmail.Equals(owner, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving($"New {module.ToLowerInvariant()} request", notificationMessage, adminEmail);
        try
        {
            Save();
            return record;
        }
        catch
        {
            _db.Records.Remove(record);
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            throw;
        }
    }

    private static string? FindLearnerOwner(string learnerName) => _db.Records.FirstOrDefault(record =>
        record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
        record.Name.Equals(learnerName.Trim(), StringComparison.OrdinalIgnoreCase))?.Owner;

    public static void UpdateStatus(string id, string status)
    {
        var record = _db.Records.FirstOrDefault(r => r.Id == id);
        if (record == null) return;
        if ((record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase) || record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase)) &&
            !CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can review enrollment or learner records.");

        var previousStatus = record.Status;
        var previousNotificationCount = _db.Notifications.Count;
        LearnEaseRecord? promotedLearner = null;
        LearnEaseRecord? updatedLearner = null;
        string? existingLearnerPreviousStatus = null;
        string? existingLearnerPreviousDetails = null;
        record.Status = status;
        if (record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase) && status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase))
        {
            var existingLearner = _db.Records.FirstOrDefault(existing => existing.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
                existing.Name.Equals(record.Name, StringComparison.OrdinalIgnoreCase) &&
                existing.Owner.Equals(record.Owner, StringComparison.OrdinalIgnoreCase));
            if (existingLearner == null)
            {
                promotedLearner = New("Learners", record.Name, record.Details, "Enrolled", record.Owner);
                _db.Records.Add(promotedLearner);
            }
            else
            {
                updatedLearner = existingLearner;
                existingLearnerPreviousStatus = existingLearner.Status;
                existingLearnerPreviousDetails = existingLearner.Details;
                existingLearner.Status = "Enrolled";
                existingLearner.Details = record.Details;
            }
        }
        AddNotificationWithoutSaving($"{record.Module} status changed", $"{record.Name} is now {status}.", record.Owner);
        try
        {
            Save();
        }
        catch
        {
            record.Status = previousStatus;
            if (promotedLearner != null) _db.Records.Remove(promotedLearner);
            else if (updatedLearner != null && existingLearnerPreviousStatus != null)
            {
                updatedLearner.Status = existingLearnerPreviousStatus;
                updatedLearner.Details = existingLearnerPreviousDetails ?? updatedLearner.Details;
            }
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            throw;
        }
    }

    public static bool SubmitPaymentReference(string id, string reference, out string error, string notes = "")
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == id && item.Module.Equals("Payments", StringComparison.OrdinalIgnoreCase));
        if (record == null) { error = "The selected invoice could not be found."; return false; }
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        { error = "Only a parent account can submit a payment reference."; return false; }
        if (!record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
        { error = "You can only submit a reference for your own invoice."; return false; }
        if (string.IsNullOrWhiteSpace(reference)) { error = "Enter a payment reference number."; return false; }
        if (reference.Trim().Length > 120 || notes.Trim().Length > 500)
        { error = "The reference number must be 120 characters or fewer and notes must be 500 characters or fewer."; return false; }
        if (!record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) && !record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase))
        { error = "This invoice is not awaiting a payment reference."; return false; }

        var previousDetails = record.Details;
        var previousStatus = record.Status;
        var previousNotificationCount = _db.Notifications.Count;
        var detailsWithoutOldReference = string.Join("; ", record.Details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(part => !part.StartsWith("Reference:", StringComparison.OrdinalIgnoreCase) && !part.StartsWith("Payment notes:", StringComparison.OrdinalIgnoreCase)));
        var submittedReference = reference.Trim().Replace(';', ',');
        var submittedNotes = notes.Trim().Replace(';', ',');
        var referenceDetails = string.IsNullOrWhiteSpace(submittedNotes)
            ? $"Reference: {submittedReference}"
            : $"Reference: {submittedReference}; Payment notes: {submittedNotes}";
        record.Details = string.IsNullOrWhiteSpace(detailsWithoutOldReference)
            ? referenceDetails
            : $"{detailsWithoutOldReference}; {referenceDetails}";
        record.Status = "Submitted";
        AddNotificationWithoutSaving("Payment reference submitted", $"{record.Name} is awaiting verification.", record.Owner);
        if (AdminEmail is { Length: > 0 } adminEmail && !adminEmail.Equals(record.Owner, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving("Payment reference needs review", $"{record.Name} has a new payment reference.", adminEmail);
        try
        {
            Save();
            error = "";
            return true;
        }
        catch
        {
            record.Details = previousDetails;
            record.Status = previousStatus;
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            throw;
        }
    }

    public static IReadOnlyList<PaymentInvoiceCandidate> GetPaymentInvoiceCandidates()
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can create invoices.");

        return _db.Records
            .Where(record => record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
                (record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)))
            .Select(record => new
            {
                Learner = record,
                Parent = _db.Users.FirstOrDefault(user => user.Email.Equals(record.Owner, StringComparison.OrdinalIgnoreCase) &&
                    user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase))
            })
            .Where(item => item.Parent != null)
            .OrderBy(item => item.Learner.Name)
            .Select(item => new PaymentInvoiceCandidate(item.Learner.Id, item.Learner.Name, item.Learner.Owner,
                item.Parent!.FullName, PortalRuntime.DetailValue(PortalRuntime.ParseDetails(item.Learner.Details), "Program", "Program name")))
            .ToList();
    }

    public static void CreatePaymentInvoice(string learnerRecordId, decimal amount, string description)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can create invoices.");
        if (amount <= 0m) throw new ArgumentOutOfRangeException(nameof(amount), "Enter an invoice amount greater than zero.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 200)
            throw new ArgumentException("Enter an invoice description of 200 characters or fewer.", nameof(description));

        var learner = _db.Records.FirstOrDefault(record => record.Id == learnerRecordId &&
            record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
            (record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)));
        var parent = learner == null ? null : _db.Users.FirstOrDefault(user => user.Email.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase) &&
            user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase));
        if (learner == null || parent == null)
            throw new InvalidOperationException("Choose an enrolled learner linked to a parent account.");

        description = description.Trim().Replace(';', ',');
        var program = PortalRuntime.DetailValue(PortalRuntime.ParseDetails(learner.Details), "Program", "Program name");
        var invoiceName = $"INV-{DateTime.Today:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        var invoice = New("Payments", invoiceName,
            $"Learner: {learner.Name}; Program: {program}; Amount: {amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Description: {description}",
            "Due", learner.Owner);
        var previousNotificationCount = _db.Notifications.Count;
        _db.Records.Add(invoice);
        AddNotificationWithoutSaving("New invoice", $"{invoice.Name} for {learner.Name} is ready for payment.", learner.Owner);
        try
        {
            Save();
        }
        catch
        {
            _db.Records.Remove(invoice);
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            throw;
        }
    }

    public static bool UpdatePaymentStatus(string id, string status, out string error)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        { error = "Only an administrator can verify or update an invoice."; return false; }
        if (!status.Equals("Paid", StringComparison.OrdinalIgnoreCase) && !status.Equals("Due", StringComparison.OrdinalIgnoreCase))
        { error = "Choose a valid payment decision."; return false; }

        var invoice = _db.Records.FirstOrDefault(record => record.Id == id && record.Module.Equals("Payments", StringComparison.OrdinalIgnoreCase));
        if (invoice == null) { error = "The selected invoice could not be found."; return false; }
        var currentStatus = invoice.Status;
        var canMarkPaid = currentStatus.Equals("Due", StringComparison.OrdinalIgnoreCase) ||
            currentStatus.Equals("Overdue", StringComparison.OrdinalIgnoreCase) || currentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase);
        if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase) && !canMarkPaid ||
            status.Equals("Due", StringComparison.OrdinalIgnoreCase) && !currentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase))
        { error = "The invoice status changed. Refresh the billing list and try again."; return false; }

        var previousNotificationCount = _db.Notifications.Count;
        invoice.Status = status;
        AddNotificationWithoutSaving(status.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Payment verified" : "Payment reference needs correction",
            status.Equals("Paid", StringComparison.OrdinalIgnoreCase)
                ? $"Your payment for {invoice.Name} has been verified."
                : $"The reference for {invoice.Name} was not verified. You can submit a corrected reference.", invoice.Owner);
        try
        {
            Save();
            error = "";
            return true;
        }
        catch
        {
            invoice.Status = currentStatus;
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            throw;
        }
    }

    public static void UpdateResource(string id, string title, string category, string content)
    {
        title = title.Trim();
        category = category.Trim();
        content = content.Trim();
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Resource title, category, and guide content are required.");

        var record = _db.Records.FirstOrDefault(item => item.Id == id && item.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase));
        if (record == null) throw new InvalidOperationException("The selected resource could not be found.");
        var previousName = record.Name;
        var previousDetails = record.Details;
        record.Name = title;
        record.Details = $"Category: {category.Replace(";", ",")}; Content: {content.Replace(";", ",")}";
        try
        {
            Save();
        }
        catch
        {
            record.Name = previousName;
            record.Details = previousDetails;
            throw;
        }
    }

    public static void DeleteRecord(string id)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == id);
        if (record == null) return;
        _db.Records.Remove(record);
        try
        {
            Save();
        }
        catch
        {
            _db.Records.Add(record);
            throw;
        }
    }

    public static void AddUser(string name, string email, string password, string role)
    {
        if (_db.Users.Any(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("An account with this email already exists.");
        _db.Users.Add(new LearnEaseUser { FullName = name, Email = email, Password = HashPassword(password), Role = role }); Save();
    }

    public static void AddStaffAccount(string name, string email, string password, string role)
    {
        name = name.Trim();
        email = email.Trim();
        role = role.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Enter the staff member's full name.", nameof(name));
        if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            throw new ArgumentException("Enter a valid staff email address.", nameof(email));
        if (password.Length < 8) throw new ArgumentException("The staff password must be at least 8 characters long.", nameof(password));
        if (!role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) && !role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a supported account role: Teacher or Admin.", nameof(role));
        if (_db.Users.Any(user => user.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("An account with this email already exists.");

        var user = new LearnEaseUser { FullName = name, Email = email, Password = HashPassword(password), Role = role };
        var teamRecord = New("Team", name, $"Email: {email}; Role: {role}", "Active", CurrentEmail);
        var welcome = new LearnEaseNotification
        {
            UserEmail = email,
            Title = "Your LearnEase account is ready",
            Message = $"Your {role} account has been created. You can now sign in using this email address."
        };

        _db.Users.Add(user);
        _db.Records.Add(teamRecord);
        _db.Notifications.Add(welcome);
        try
        {
            Save();
        }
        catch
        {
            _db.Users.Remove(user);
            _db.Records.Remove(teamRecord);
            _db.Notifications.Remove(welcome);
            throw;
        }
    }

    public static bool RegisterParent(string name, string email, string phone, string password, string confirmPassword, out string error)
    {
        name = name.Trim();
        email = email.Trim();
        phone = phone.Trim();
        if (string.IsNullOrWhiteSpace(name)) { error = "Enter your full name."; return false; }
        if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$")) { error = "Enter a valid email address."; return false; }
        if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^09\d{9}$")) { error = "Enter an 11-digit mobile number starting with 09."; return false; }
        if (password.Length < 8) { error = "Password must be at least 8 characters long."; return false; }
        if (password != confirmPassword) { error = "The passwords do not match."; return false; }
        if (_db.Users.Any(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase))) { error = "An account with this email already exists."; return false; }

        var user = new LearnEaseUser { FullName = name, Email = email, Phone = phone, Password = HashPassword(password), Role = "Parent" };
        _db.Users.Add(user);
        try
        {
            Save();
            error = "";
            return true;
        }
        catch
        {
            _db.Users.Remove(user);
            throw;
        }
    }

    public static IReadOnlyList<LearnEaseUser> GetUsers() => _db.Users.ToList();

    public static bool IsAgeEligibleForProgram(int age, string program, out string ageRange)
    {
        var normalizedProgram = program.Trim();
        var minimumAge = 3;
        var maximumAge = 12;
        if (normalizedProgram.Equals("Learning Readiness", StringComparison.OrdinalIgnoreCase) ||
            normalizedProgram.Equals("Social Skills", StringComparison.OrdinalIgnoreCase) ||
            normalizedProgram.Equals("Adaptive Skills", StringComparison.OrdinalIgnoreCase))
        {
            minimumAge = 4;
            maximumAge = 10;
        }
        else if (!normalizedProgram.Equals("ABA Communication", StringComparison.OrdinalIgnoreCase) &&
                 !normalizedProgram.Equals("ABA Communications", StringComparison.OrdinalIgnoreCase))
        {
            ageRange = "3-12";
            return false;
        }

        ageRange = $"{minimumAge}-{maximumAge}";
        return age >= minimumAge && age <= maximumAge;
    }

    public static IReadOnlyList<LearnEaseUser> GetMessageContacts() => _db.Users
        .Where(user => !user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
            (CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
             user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
             (CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase) && user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase)) ||
             (CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) && user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase))))
        .OrderBy(user => user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
        .ThenBy(user => user.FullName)
        .ToList();

    public static IReadOnlyList<LearnEaseRecord> GetMessageConversation(string contactEmail)
    {
        if (!GetMessageContacts().Any(user => user.Email.Equals(contactEmail, StringComparison.OrdinalIgnoreCase)))
            return Array.Empty<LearnEaseRecord>();

        var messages = _db.Records.Where(record => record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
            ((record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
              MessageRecipient(record.Details).Equals(contactEmail, StringComparison.OrdinalIgnoreCase)) ||
             (record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
              (string.IsNullOrEmpty(MessageRecipient(record.Details)) ||
               MessageRecipient(record.Details).Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase)))))
            .OrderBy(record => record.CreatedAt)
            .ToList();

        var unread = messages.Where(record => record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
            record.Status.Equals("Sent", StringComparison.OrdinalIgnoreCase)).ToList();
        var senderMarker = $"\n[SenderEmail: {contactEmail}]";
        var relatedNotifications = _db.Notifications.Where(notification =>
            notification.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) && !notification.IsRead &&
            notification.Message.EndsWith(senderMarker, StringComparison.OrdinalIgnoreCase) &&
            (notification.Title.Equals("New message", StringComparison.OrdinalIgnoreCase) ||
             notification.Title.Equals("New announcement", StringComparison.OrdinalIgnoreCase))).ToList();
        if (unread.Count > 0 || relatedNotifications.Count > 0)
        {
            foreach (var record in unread) record.Status = "Read";
            foreach (var notification in relatedNotifications) notification.IsRead = true;
            try
            {
                Save();
            }
            catch
            {
                foreach (var record in unread) record.Status = "Sent";
                foreach (var notification in relatedNotifications) notification.IsRead = false;
                throw;
            }
        }
        return messages;
    }

    public static int GetUnreadMessageCount(string contactEmail) => _db.Records.Count(record =>
        record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
        record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
        (string.IsNullOrEmpty(MessageRecipient(record.Details)) || MessageRecipient(record.Details).Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase)) &&
        record.Status.Equals("Sent", StringComparison.OrdinalIgnoreCase));

    public static string GetMessageBody(LearnEaseRecord record)
    {
        const string prefix = "Body: ";
        var bodyStart = record.Details.IndexOf(prefix, StringComparison.Ordinal);
        return bodyStart < 0 ? record.Details : record.Details[(bodyStart + prefix.Length)..].Trim();
    }

    public static string GetMessageSenderName(LearnEaseRecord record) =>
        _db.Users.FirstOrDefault(user => user.Email.Equals(record.Owner, StringComparison.OrdinalIgnoreCase))?.FullName ?? record.Owner;

    private static string MessageRecipient(string details)
    {
        const string prefix = "ToEmail: ";
        var recipientLine = details.Split('\n').FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
        return recipientLine == null ? "" : recipientLine[prefix.Length..].Trim();
    }

    public static int SendAnnouncement(string audience, string message)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can send announcements.");
        message = message.Trim();
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Write an announcement before sending.");

        var allowedRoles = audience switch
        {
            "Parents" => new[] { "Parent" },
            "Teachers" => new[] { "Teacher" },
            "Parents and teachers" => new[] { "Parent", "Teacher" },
            _ => throw new ArgumentException("Choose a valid announcement audience.")
        };
        var recipients = _db.Users.Where(user => allowedRoles.Contains(user.Role, StringComparer.OrdinalIgnoreCase)).ToList();
        if (recipients.Count == 0) return 0;

        var createdRecords = recipients.Select(user => New("Messages", CurrentName,
            $"ToEmail: {user.Email}\nAnnouncement: true\nBody: {message}", "Sent", CurrentEmail)).ToList();
        var createdNotifications = recipients.Select(user => new LearnEaseNotification
        {
            UserEmail = user.Email,
            Title = "New announcement",
            Message = $"{CurrentName} shared an announcement.\n[SenderEmail: {CurrentEmail}]"
        }).ToList();
        _db.Records.AddRange(createdRecords);
        _db.Notifications.AddRange(createdNotifications);
        try
        {
            Save();
            return recipients.Count;
        }
        catch
        {
            _db.Records.RemoveAll(createdRecords.Contains);
            _db.Notifications.RemoveAll(createdNotifications.Contains);
            throw;
        }
    }

    public static bool SendMessageTo(string recipientEmail, string message, out string error)
    {
        recipientEmail = recipientEmail.Trim();
        message = message.Trim();
        if (!GetMessageContacts().Any(user => user.Email.Equals(recipientEmail, StringComparison.OrdinalIgnoreCase)))
        { error = "Choose a valid recipient for your account."; return false; }
        if (string.IsNullOrWhiteSpace(message))
        { error = "Write a message before sending."; return false; }

        var record = New("Messages", CurrentName, $"ToEmail: {recipientEmail}\nBody: {message}", "Sent", CurrentEmail);
        var notification = new LearnEaseNotification
        {
            UserEmail = recipientEmail,
            Title = "New message",
            Message = $"{CurrentName} sent you a message.\n[SenderEmail: {CurrentEmail}]"
        };
        _db.Records.Add(record);
        _db.Notifications.Add(notification);
        try
        {
            Save();
            error = "";
            return true;
        }
        catch
        {
            _db.Records.Remove(record);
            _db.Notifications.Remove(notification);
            throw;
        }
    }

    public static string ModuleFor(Form form)
    {
        var n = form.GetType().Name;
        if (n.Contains("Learner")) return "Learners";
        if (n.Contains("Session")) return "Sessions";
        if (n.Contains("Payment") || n.Contains("Billing")) return "Payments";
        if (n.Contains("Resource")) return "Resources";
        if (n.Contains("Document")) return "Documents";
        if (n.Contains("Message")) return "Messages";
        if (n.Contains("Progress")) return "Progress";
        if (n.Contains("Enrollment") || n.Contains("Prrogram")) return "Enrollment";
        if (n.Contains("Team")) return "Team";
        if (n.Contains("Operations")) return "Operations";
        return "Overview";
    }

    public static void Export(string module)
    {
        using var dialog = new SaveFileDialog { Filter = "CSV file (*.csv)|*.csv", FileName = $"LearnEase_{module}_{DateTime.Now:yyyyMMdd}.csv" };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        var rows = GetRecords(module);
        var csv = new StringBuilder("ID,Name,Details,Status,Created\r\n");
        foreach (var r in rows)
            csv.AppendLine(string.Join(",", new[] { r.Id, r.Name, r.Details, r.Status, r.CreatedAt.ToString("yyyy-MM-dd HH:mm") }.Select(Csv)));
        File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));
        MessageBox.Show("Export completed.", "LearnEase", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
    private static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
}

internal static class PortalRuntime
{
    private static Form? _loginForm;
    private static bool _isNavigating;

    public static void SetLoginForm(Form form) => _loginForm = form;

    private static readonly Dictionary<string, Type> ParentRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Overview"] = typeof(ParentOverview), ["Programs"] = typeof(Prrograms), ["Enrollment"] = typeof(ParentEnrollment),
        ["Sessions"] = typeof(ParentSession), ["Learning Progress"] = typeof(LearningProgress), ["Documents"] = typeof(ParentDocument),
        ["Messages"] = typeof(ParentMessages), ["Billing"] = typeof(ParentBilling), ["Resources"] = typeof(ParentResources)
    };
    private static readonly Dictionary<string, Type> AdminRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Overview"] = typeof(AdminOverview), ["Learners"] = typeof(AdminLearners), ["Sessions"] = typeof(AdminSessions),
        ["Team"] = typeof(AdminTeam), ["Payments"] = typeof(AdminPayments), ["Reports"] = typeof(AdminReports),
        ["Operations"] = typeof(AdminOperations), ["Resources"] = typeof(AdminResources), ["Messages"] = typeof(AdminMessages)
    };
    private static readonly Dictionary<string, Type> TeacherRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Overview"] = typeof(TeacherOverview), ["Learners"] = typeof(Teacher_sLearners), ["Learner's"] = typeof(Teacher_sLearners), ["Sessions"] = typeof(TeachersSession),
        ["Learning Progress"] = typeof(TeachersLearningProgress), ["Messages"] = typeof(TeachersMessages), ["Resources"] = typeof(TeachersResources)
    };

    public static void Attach(Form form)
    {
        form.Shown += (_, _) => Refresh(form);
        if (!IsDedicatedForm(form))
            form.FormClosed += (_, _) =>
            {
                if (_isNavigating) return;
                AppServices.Logout();
                if (_loginForm is { IsDisposed: false }) _loginForm.Show();
            };
        AttachAccountControls(form);
        ConfigureDedicatedForm(form);
        ConfigureScrollablePortal(form);
        if (!IsDedicatedForm(form) && AppServices.ModuleFor(form) != "Messages") ConfigureSchoolYearSelector(form);
        ConfigureSessionFilters(form);
        ConfigureDataGridViews(form);
        if (form is TeachersLearningProgress) ConfigureTeacherProgress(form);
        foreach (Control c in Descendants(form))
        {
            if (c is LinkLabel link)
            {
                if (link.Text.Contains("forgot", StringComparison.OrdinalIgnoreCase))
                    link.LinkClicked += (_, _) =>
                    {
                        using var dialog = new ForgotPasswordDialog();
                        dialog.ShowDialog(form);
                    };
                else
                    link.LinkClicked += (_, _) => ExecuteSafely(() => HandleButton(form, link));
            }
            if (IsButton(c) && c.Name != "btnLearnEaseNotifications")
            {
                var button = c;
                button.Click += (_, _) => ExecuteSafely(() => HandleButton(form, button));
            }
            else if (c is Label label && (IsNavigableText(label.Text) || IsActionText(label.Text)))
            {
                label.Cursor = Cursors.Hand;
                label.Click += (_, _) => ExecuteSafely(() => HandleButton(form, label));
            }
        }
        UserInterfacePreferences.Apply(form, UserInterfacePreferencesStore.LoadForCurrentUser());
        if (!IsDedicatedForm(form))
            foreach (var c in Descendants(form).Where(x => x.GetType().Name.Contains("TextBox", StringComparison.OrdinalIgnoreCase)))
                c.KeyDown += (_, e) =>
                {
                    if (e.KeyCode != Keys.Enter) return;
                    if (AppServices.ModuleFor(form) == "Messages")
                    {
                        if (!e.Control) return;
                        e.SuppressKeyPress = true;
                        SendMessage(form);
                        return;
                    }
                    e.SuppressKeyPress = true;
                    ShowRecords(AppServices.ModuleFor(form), c.Text);
                };
    }

    public static void Activate(Form form, Control control) => ExecuteSafely(() => HandleButton(form, control));

    public static void StartParentEnrollment(Form owner, string program) => ExecuteSafely(() =>
    {
        if (!AppServices.CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only parent accounts can start an enrollment application.");
        if (Activator.CreateInstance(typeof(ParentStartEnrollment)) is not Form dialog) return;

        using (dialog)
        {
            if (FindControl(dialog, "guna2ComboBox4") is ComboBox programPicker)
            {
                var matchingProgram = programPicker.Items.Cast<object>()
                    .FirstOrDefault(item => item.ToString()?.Equals(program, StringComparison.OrdinalIgnoreCase) == true);
                if (matchingProgram != null) programPicker.SelectedItem = matchingProgram;
            }
            dialog.StartPosition = FormStartPosition.CenterParent;
            dialog.ShowDialog(owner);
        }
    });

    public static void CreatePaymentInvoice(Form owner) => ExecuteSafely(() =>
    {
        var candidates = AppServices.GetPaymentInvoiceCandidates();
        if (candidates.Count == 0)
        {
            ThemedMessageBox.Show("There are no confirmed/enrolled learners linked to a parent account yet. Confirm an enrollment before creating an invoice.",
                "No eligible learners", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new PaymentInvoiceDialog(candidates);
        if (dialog.ShowDialog(owner) != DialogResult.OK || dialog.SelectedLearner == null) return;
        AppServices.CreatePaymentInvoice(dialog.SelectedLearner.RecordId, dialog.Amount, dialog.Description);
        Refresh(owner);
        ThemedMessageBox.Show("The invoice was created and the parent was notified.", "Invoice created", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    public static void ReviewPaymentAction(Form form, DataGridView grid, int rowIndex) => ExecuteSafely(() =>
    {
        if (rowIndex < 0 || rowIndex >= grid.Rows.Count || grid.Rows[rowIndex].Tag is not string recordId) return;
        var invoice = AppServices.GetRecords("Payments").FirstOrDefault(record => record.Id == recordId);
        if (invoice == null)
        {
            ThemedMessageBox.Show("This invoice is no longer available. Refresh the billing list.", "Invoice unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string? status = null;
        if (invoice.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase))
        {
            var decision = ThemedMessageBox.Show(
                $"Invoice {invoice.Name} has a submitted reference. Choose Yes to verify and mark it paid, No to return it to the parent for a corrected reference, or Cancel to leave it unchanged.",
                "Review payment reference", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            status = decision == DialogResult.Yes ? "Paid" : decision == DialogResult.No ? "Due" : null;
        }
        else if (invoice.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) || invoice.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase))
        {
            if (ThemedMessageBox.Show($"Mark invoice {invoice.Name} as paid? Use this only after confirming a cash or offline payment.",
                "Record offline payment", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                status = "Paid";
        }

        if (status == null) return;
        if (!AppServices.UpdatePaymentStatus(recordId, status, out var error))
        {
            ThemedMessageBox.Show(error, "Payment not updated", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Refresh(form);
        ThemedMessageBox.Show(status == "Paid" ? "The payment was verified and marked paid." : "The invoice was returned for a corrected reference.",
            "Payment updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private static void ExecuteSafely(Action action)
    {
        try
        {
            action();
        }
        catch (TypeInitializationException ex)
        {
            var cause = ex.InnerException ?? ex;
            ThemedMessageBox.Show($"LearnEase could not initialize its SQL database. No database data was deleted.\n\n{cause.Message}",
                "LearnEase database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (InvalidOperationException ex)
        {
            ThemedMessageBox.Show(ex.Message, "LearnEase database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (IOException ex)
        {
            ThemedMessageBox.Show($"The requested action could not be saved because a file operation failed: {ex.Message}",
                "LearnEase save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (UnauthorizedAccessException ex)
        {
            ThemedMessageBox.Show($"LearnEase does not have permission to complete this action: {ex.Message}",
                "LearnEase save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static bool IsDedicatedForm(Form form) => form is AdminAddEmployee or AdminAddLearner or AdminBookSession
        or ParentAddDocument or ParentBookSession or ParentStartEnrollment or TeacherAddLearner or TeacherBookSession or TeachersLogProgress;

    private static bool IsNavigableText(string text)
    {
        var routes = AppServices.CurrentRole == "Admin" ? AdminRoutes : AppServices.CurrentRole == "Teacher" ? TeacherRoutes : ParentRoutes;
        return routes.ContainsKey(text.Replace("'", "").Trim());
    }

    private static bool IsActionText(string text)
    {
        if (new[] { "Add", "Book", "Enroll", "Start", "Upload", "Export", "Review", "Confirm", "Approve", "Reject", "Request", "Send", "Progress", "Present", "Details", "Guide", "Settings", "Payment", "Reschedule" }
            .Any(action => text.Contains(action, StringComparison.OrdinalIgnoreCase))) return true;

        var startsWithNavigationAction = new[] { "View", "Open", "See", "Manage", "Upcoming", "My" }
            .Any(action => text.StartsWith(action, StringComparison.OrdinalIgnoreCase));
        return startsWithNavigationAction && new[] { "Session", "Message", "Learner", "Program", "Billing", "Payment", "Progress" }
            .Any(section => text.Contains(section, StringComparison.OrdinalIgnoreCase));
    }

    private static void ConfigureSchoolYearSelector(Form form)
    {
        if (FindControl(form, "guna2ComboBox1") is not ComboBox combo) return;
        var currentSchoolYear = DateTime.Today.Month >= 8 ? DateTime.Today.Year : DateTime.Today.Year - 1;
        combo.Items.Clear();
        combo.Items.AddRange(Enumerable.Range(currentSchoolYear - 4, 5).Reverse()
            .Select(year => (object)$"School year {year}-{year + 1}").ToArray());
        combo.SelectedIndex = 0;
        combo.AccessibleName = "Filter records by school year; press Enter to view";
        combo.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            var label = combo.SelectedItem?.ToString() ?? "";
            var yearText = label.Replace("School year ", "", StringComparison.OrdinalIgnoreCase).Split('-')[0];
            if (int.TryParse(yearText, out var startYear)) ShowRecordsForSchoolYear(AppServices.ModuleFor(form), startYear);
        };
    }

    private static void ConfigureSessionFilters(Form form)
    {
        if (form is not (AdminSessions or ParentSession or TeachersSession)) return;

        if (FindControl(form, "guna2ComboBox2") is ComboBox statusFilter)
        {
            FillCombo(form, "guna2ComboBox2", "All statuses", "Requested", "Confirmed", "Rescheduled", "Completed", "Cancelled", "Changes Requested");
            statusFilter.AccessibleName = "Filter sessions by status";
            statusFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
        }

        var search = Descendants(form).FirstOrDefault(control => control.Name.StartsWith("Search", StringComparison.OrdinalIgnoreCase));
        if (search != null)
        {
            search.AccessibleName = "Search sessions by learner, program, date, therapist, or status";
            search.TextChanged += (_, _) => RefreshRecordGrids(form);
        }
    }

    private static void ConfigureScrollablePortal(Form form)
    {
        const string contentPanelName = "learnEaseScrollableContent";
        if (IsDedicatedForm(form) || form.Controls.Find(contentPanelName, false).Length > 0) return;

        var sidebar = form.Controls.Cast<Control>().FirstOrDefault(control =>
            (control.Name.Equals("panel1", StringComparison.OrdinalIgnoreCase) ||
             control.Name.Equals("panel2", StringComparison.OrdinalIgnoreCase)) &&
            control.Controls.OfType<ButtonBase>().Any());
        if (sidebar == null || sidebar.Width < 240 || form.ClientSize.Width <= sidebar.Width) return;

        var contentLeft = sidebar.Width;
        var contentControls = form.Controls.Cast<Control>().Where(control => control != sidebar).ToArray();
        if (contentControls.Length == 0) return;

        var contentPanel = new Panel
        {
            AutoScroll = true,
            AutoScrollMargin = new Size(16, 16),
            BackColor = form.BackColor,
            Location = new Point(contentLeft, 0),
            Name = contentPanelName,
            Size = new Size(form.ClientSize.Width - contentLeft, form.ClientSize.Height),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        form.Controls.Add(contentPanel);

        foreach (var control in contentControls)
        {
            var originalLocation = control.Location;
            form.Controls.Remove(control);
            control.Location = new Point(originalLocation.X - contentLeft, originalLocation.Y);
            contentPanel.Controls.Add(control);
        }
        for (var index = 0; index < contentControls.Length; index++)
            contentPanel.Controls.SetChildIndex(contentControls[index], index);

        sidebar.Location = Point.Empty;
        sidebar.Size = new Size(sidebar.Width, form.ClientSize.Height);
        sidebar.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        if (sidebar is ScrollableControl scrollableSidebar)
        {
            scrollableSidebar.AutoScroll = true;
            var navigationContentHeight = sidebar.Controls.Cast<Control>()
                .Select(control => control.Bottom)
                .DefaultIfEmpty(sidebar.Height)
                .Max();
            scrollableSidebar.AutoScrollMinSize = new Size(0, Math.Max(sidebar.Height, navigationContentHeight + 16));
        }
        sidebar.BringToFront();
    }

    private static void ConfigureDataGridViews(Form form)
    {
        var grids = Descendants(form).OfType<DataGridView>().ToArray();
        foreach (var grid in grids)
        {
            grid.Enabled = true;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grid.MinimumSize = new Size(320, 140);
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.Navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.Navy;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            grid.ColumnHeadersHeight = Math.Max(grid.ColumnHeadersHeight, 38);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            grid.DefaultCellStyle.Padding = new Padding(6, 3, 6, 3);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 237, 249);
            grid.DefaultCellStyle.SelectionForeColor = Color.Navy;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(244, 248, 252);
            grid.GridColor = Color.FromArgb(226, 233, 241);
            grid.RowTemplate.Height = Math.Max(grid.RowTemplate.Height, 36);
            ResizeDataGridToContent(grid);
            if (grid.Parent is Control host)
                host.Resize += (_, _) => ResizeDataGridToContent(grid);
        }

        if (form is ParentDocument)
        {
            var documentTypeFilter = FindControl(form, "guna2ComboBox2") as ComboBox;
            if (documentTypeFilter != null)
            {
                FillCombo(form, "guna2ComboBox2", "All document types", "Enrollment form", "Medical record", "Assessment", "Other");
                documentTypeFilter.AccessibleName = "Filter uploaded documents by type";
                documentTypeFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            if (FindControl(form, "guna2ComboBox1") is ComboBox schoolYearFilter)
                schoolYearFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);

            var search = FindControl(form, "guna2TextBox1");
            if (search != null)
            {
                search.AccessibleName = "Search uploaded documents by learner, type, or file name";
                if (search is Guna.UI2.WinForms.Guna2TextBox textBox)
                    textBox.PlaceholderText = "Search documents or learner...";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }
        }
        else if (form is ParentBilling or AdminPayments)
        {
            var gridName = form is ParentBilling ? "dgvParentBilling" : "dgvAdminPayments";
            if (FindControl(form, gridName) is DataGridView grid)
            {
                if (grid.Columns["Action"] is DataGridViewColumn actionColumn)
                {
                    var actionIndex = actionColumn.Index;
                    grid.Columns.Remove(actionColumn);
                    grid.Columns.Insert(actionIndex, new DataGridViewButtonColumn
                    {
                        Name = "Action",
                        HeaderText = "Action",
                        UseColumnTextForButtonValue = false,
                        FillWeight = 18
                    });
                }
                if (form is AdminPayments)
                    grid.CellContentClick += (_, e) =>
                    {
                        if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "Action")
                            ReviewPaymentAction(form, grid, e.RowIndex);
                    };
                grid.AccessibleName = form is AdminPayments ? "Invoices and payment references" : "Your invoices and payment references";
            }

            if (FindControl(form, "guna2ComboBox2") is ComboBox statusFilter)
            {
                FillCombo(form, "guna2ComboBox2", "All statuses", "Due", "Overdue", "Submitted", "Paid");
                statusFilter.AccessibleName = "Filter invoices by payment status";
                statusFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            if (FindControl(form, "guna2ComboBox1") is ComboBox schoolYearFilter)
            {
                schoolYearFilter.AccessibleName = "Filter invoices by invoice date and school year";
                schoolYearFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            if (FindControl(form, "guna2TextBox1") is Guna.UI2.WinForms.Guna2TextBox search)
            {
                search.PlaceholderText = "Search invoices or learners...";
                search.AccessibleName = "Search invoices by invoice number, learner, program, reference, or status";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }

            SetControlText(form, "label11", form is AdminPayments
                ? "Create invoices and verify parent payment references."
                : "View invoices, submit payment references, and track verification.");

            if (form is AdminPayments && FindControl(form, "btnCreateInvoice") is Control createInvoice)
                createInvoice.Click += (_, _) => CreatePaymentInvoice(form);
        }
        else if (form is AdminLearners)
        {
            var grid = FindControl(form, "dgvLearners") as DataGridView;
            if (grid != null)
            {
                grid.Enabled = true;
                grid.ReadOnly = true;
                grid.AllowUserToAddRows = false;
                grid.AllowUserToDeleteRows = false;
                grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                grid.MultiSelect = false;
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                if (!grid.Columns.Contains("contact"))
                    grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "contact", HeaderText = "Contact", MinimumWidth = 100 });
                if (!grid.Columns.Contains("supportNeeds"))
                    grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "supportNeeds", HeaderText = "Support needs", MinimumWidth = 120 });
                grid.AccessibleName = "Learners list";
            }

            if (FindControl(form, "guna2ComboBox2") is ComboBox statusFilter)
            {
                var statuses = new[] { "Incomplete", "In Review", "Changes Requested", "Confirmed", "Enrolled", "Confirmed / Enrolled" }
                    .Concat(AppServices.GetRecords("Learners").Select(record => record.Status)
                        .Where(status => !string.IsNullOrWhiteSpace(status)))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(status => status, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                FillCombo(form, "guna2ComboBox2", new[] { "All statuses" }.Concat(statuses).ToArray());
                statusFilter.AccessibleName = "Filter learners by status";
                statusFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            if (FindControl(form, "guna2TextBox1") is Control search)
            {
                search.AccessibleName = "Search learners by name, program, guardian, or status";
                if (search is Guna.UI2.WinForms.Guna2TextBox textBox)
                    textBox.PlaceholderText = "Search learners...";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }
        }
        else if (form is Teacher_sLearners)
        {
            if (FindControl(form, "dgvTeacherLearners") is DataGridView grid)
            {
                grid.Enabled = true;
                grid.ReadOnly = true;
                grid.AllowUserToAddRows = false;
                grid.AllowUserToDeleteRows = false;
                grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                grid.MultiSelect = false;
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                if (grid.Columns["action"] is DataGridViewColumn actionColumn)
                {
                    var actionIndex = actionColumn.Index;
                    grid.Columns.Remove(actionColumn);
                    grid.Columns.Insert(actionIndex, new DataGridViewButtonColumn
                    {
                        Name = "action",
                        HeaderText = "Action",
                        Text = "View progress",
                        UseColumnTextForButtonValue = true,
                        FillWeight = 15
                    });
                }
                grid.CellContentClick += (_, e) =>
                {
                    if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "action")
                        ViewLearnerProgress(grid, e.RowIndex);
                };
                grid.AccessibleName = "Learners and progress list";
            }

            if (FindControl(form, "guna2ComboBox2") is ComboBox statusFilter)
            {
                var statuses = AppServices.GetRecords("Learners").Select(record => record.Status)
                    .Where(status => !string.IsNullOrWhiteSpace(status))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(status => status, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                FillCombo(form, "guna2ComboBox2", new[] { "All statuses" }.Concat(statuses).ToArray());
                statusFilter.AccessibleName = "Filter learners by enrollment status";
                statusFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            if (FindControl(form, "guna2TextBox1") is Guna.UI2.WinForms.Guna2TextBox search)
            {
                search.PlaceholderText = "Search learners...";
                search.AccessibleName = "Search learners by name, program, teacher, or status";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }
        }
        else if (form is ParentEnrollment)
        {
            if (FindControl(form, "dgvParentSession") is DataGridView grid)
            {
                grid.Enabled = true;
                grid.ReadOnly = true;
                grid.AllowUserToAddRows = false;
                grid.AllowUserToDeleteRows = false;
                grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                grid.MultiSelect = false;
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                if (grid.Columns["ReviewRecordActionButton"] is DataGridViewColumn actionColumn)
                {
                    var actionIndex = actionColumn.Index;
                    grid.Columns.Remove(actionColumn);
                    grid.Columns.Insert(actionIndex, new DataGridViewButtonColumn
                    {
                        Name = "ReviewRecordActionButton",
                        HeaderText = "Details",
                        Text = "View record",
                        UseColumnTextForButtonValue = true,
                        FillWeight = 18
                    });
                }
                grid.CellContentClick += (_, e) =>
                {
                    if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "ReviewRecordActionButton")
                        ViewEnrollmentDetails(grid, e.RowIndex);
                };
                grid.AccessibleName = "Your enrollment applications";
            }

            if (FindControl(form, "guna2ComboBox2") is ComboBox statusFilter)
            {
                FillCombo(form, "guna2ComboBox2", "All statuses", "Incomplete", "In Review", "Changes Requested", "Confirmed", "Enrolled", "Confirmed / Enrolled");
                statusFilter.AccessibleName = "Filter enrollment applications by status";
                statusFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            if (FindControl(form, "guna2TextBox1") is Guna.UI2.WinForms.Guna2TextBox search)
            {
                search.PlaceholderText = "Search enrollment applications...";
                search.AccessibleName = "Search enrollment applications by learner, age, program, or status";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }

            WireEnrollmentStatusCard(form, "guna2Panel3", "label8", "Incomplete");
            WireEnrollmentStatusCard(form, "guna2Panel4", "label14", "Changes Requested");
            WireEnrollmentStatusCard(form, "guna2Panel5", "label16", "In Review");
            WireEnrollmentStatusCard(form, "guna2Panel6", "label18", "Confirmed / Enrolled");
        }
        else if (form is AdminTeam)
        {
            if (FindControl(form, "guna2ComboBox2") is ComboBox roleFilter)
            {
                FillCombo(form, "guna2ComboBox2", "All roles", "Admin", "Teacher");
                roleFilter.AccessibleName = "Filter team members by role";
                roleFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            var search = FindControl(form, "guna2TextBox1");
            if (search != null)
            {
                search.AccessibleName = "Search team members by name, email, or role";
                if (search is Guna.UI2.WinForms.Guna2TextBox textBox)
                    textBox.PlaceholderText = "Search team...";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }
        }
    }

    private static void ResizeDataGridToContent(DataGridView grid)
    {
        var host = grid.Parent;
        if (host == null || grid.Dock != DockStyle.None) return;
        const int rightMargin = 32;
        const int bottomMargin = 32;
        var width = Math.Max(grid.MinimumSize.Width, host.ClientSize.Width - grid.Left - rightMargin);
        var height = Math.Max(grid.MinimumSize.Height, host.ClientSize.Height - grid.Top - bottomMargin);
        grid.Size = new Size(width, height);
    }

    private static void ConfigureTeacherProgress(Form form)
    {
        if (FindControl(form, "TeachersProgLearnersDropdown") is Control dropdown)
        {
            dropdown.AccessibleName = "Select learner to view their learning progress";
            dropdown.Cursor = Cursors.Hand;
        }
        if (FindControl(form, "label21") is Label learnerName)
        {
            var firstLearner = AppServices.GetRecords("Learners").FirstOrDefault()?.Name;
            learnerName.Text = firstLearner ?? "No learners yet";
        }
        RefreshTeacherProgress(form);
    }

    private static void RefreshTeacherProgress(Form form)
    {
        if (FindControl(form, "label21") is not Label learnerName) return;
        var selectedLearner = FindControl(form, "TeachersProgLearnersDropdown")?.Tag as string;
        if (string.IsNullOrWhiteSpace(selectedLearner) && learnerName.Text != "No learners yet") selectedLearner = learnerName.Text;
        if (string.IsNullOrWhiteSpace(selectedLearner))
        {
            learnerName.Text = "No learners yet";
            SetProgress(1, 0, "label37");
            SetProgress(2, 0, "label36");
            SetProgress(3, 0, "label35");
            SetControlText(form, "label33", "No learners available");
            SetControlText(form, "label42", "No progress recorded");
            SetControlText(form, "label6", "Select a learner to view their observations.");
            SetControlText(form, "label12", "");
            SetControlText(form, "label7", "");
            SetControlText(form, "label45", "—");
            SetControlText(form, "label8", "—");
            SetControlText(form, "label14", "—");
            return;
        }

        learnerName.Text = selectedLearner;
        var progress = AppServices.GetRecords("Progress")
            .Where(record => record.Name.Equals(selectedLearner, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.CreatedAt)
            .ToList();
        SetProgress(1, 0, "label37");
        SetProgress(2, 0, "label36");
        SetProgress(3, 0, "label35");
        SetControlText(form, "label33", $"Latest outcomes for {selectedLearner}");
        var updatedGoalCategories = new HashSet<int>();
        foreach (var record in progress)
        {
            var details = ParseDetails(record.Details);
            var goal = DetailValue(details, "Goal");
            var achievement = DetailValue(details, "Achievement").TrimEnd('%');
            if (!int.TryParse(achievement, out var value)) continue;
            var normalizedGoal = goal.ToLowerInvariant();
            var index = normalizedGoal.Contains("social") ? 2 :
                normalizedGoal.Contains("adaptive") || normalizedGoal.Contains("living") ? 3 : 1;
            if (!updatedGoalCategories.Add(index)) continue;
            SetProgress(index, value, index switch { 1 => "label37", 2 => "label36", _ => "label35" });
        }

        var observations = progress.Take(3).ToArray();
        SetControlText(form, "label42", observations.Length == 0 ? "No progress recorded" : $"{observations[0].CreatedAt:d} · {DetailValue(ParseDetails(observations[0].Details), "Goal")}");
        SetControlText(form, "label6", observations.Length > 0 ? DetailValue(ParseDetails(observations[0].Details), "Observation") : "No observations have been recorded for this learner.");
        SetControlText(form, "label12", observations.Length > 1 ? DetailValue(ParseDetails(observations[1].Details), "Observation") : "");
        SetControlText(form, "label7", observations.Length > 2 ? DetailValue(ParseDetails(observations[2].Details), "Observation") : "");
        SetControlText(form, "label45", observations.Length > 0 ? DetailValue(ParseDetails(observations[0].Details), "Attendance") : "—");
        SetControlText(form, "label8", observations.Length > 1 ? DetailValue(ParseDetails(observations[1].Details), "Attendance") : "—");
        SetControlText(form, "label14", observations.Length > 2 ? DetailValue(ParseDetails(observations[2].Details), "Attendance") : "—");
    }

    private static void SetProgress(int index, int value, string labelName)
    {
        var form = Application.OpenForms.OfType<TeachersLearningProgress>().FirstOrDefault();
        if (form == null) return;
        var progressBar = FindControl(form, $"guna2ProgressBar{index}") as Guna.UI2.WinForms.Guna2ProgressBar;
        if (progressBar != null) progressBar.Value = Math.Clamp(value, 0, 100);
        SetControlText(form, labelName, $"{Math.Clamp(value, 0, 100)}%");
    }

    private static void SetControlText(Form form, string name, string text)
    {
        if (FindControl(form, name) is Control control) control.Text = text;
    }

    private static void ConfigureDedicatedForm(Form form)
    {
        if (form is AdminAddEmployee)
            FillCombo(form, "guna2ComboBox1", "Teacher", "Admin");

        if (form is AdminAddLearner or TeacherAddLearner or ParentStartEnrollment)
            FillCombo(form, "guna2ComboBox4", "ABA Communication", "Learning Readiness", "Social Skills", "Adaptive Skills");

        if (form is AdminBookSession or ParentBookSession or TeacherBookSession)
        {
            FillCombo(form, "guna2ComboBox1", AppServices.GetEnrolledLearners().Select(r => r.Name).Distinct().ToArray());
            FillCombo(form, "guna2ComboBox2", "ABA Communication", "Speech Therapy", "Occupational Therapy", "Adaptive Skills");
            FillCombo(form, "guna2ComboBox3", "9:00 AM", "10:00 AM", "11:00 AM", "1:00 PM", "2:00 PM", "3:00 PM", "4:00 PM");
            FillCombo(form, "guna2ComboBox4", AppServices.GetUsers().Where(u => u.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase)).Select(u => u.FullName).Distinct().ToArray());
            var picker = FindControl(form, "guna2DateTimePicker1");
            var valueProperty = picker?.GetType().GetProperty("Value");
            if (valueProperty?.CanWrite == true) valueProperty.SetValue(picker, DateTime.Today);
        }

        if (form is TeachersLogProgress)
        {
            FillCombo(form, "guna2ComboBox4", AppServices.GetEnrolledLearners().Select(r => r.Name).Distinct().ToArray());
            FillCombo(form, "guna2ComboBox1", "Communication", "Reading", "Numeracy", "Daily living skills", "Social interaction");
            FillCombo(form, "guna2ComboBox2", "Present", "Absent", "Late", "Excused");
        }

        if (form is ParentAddDocument)
        {
            FillCombo(form, "guna2ComboBox1", AppServices.GetEnrolledLearners().Select(r => r.Name).Distinct().ToArray());
            FillCombo(form, "guna2ComboBox2", "Enrollment form", "Medical record", "Assessment", "Other");
        }
    }

    private static void FillCombo(Form form, string name, params string[] values)
    {
        if (FindControl(form, name) is not ComboBox combo) return;
        combo.Items.Clear();
        combo.Items.AddRange(values.Cast<object>().ToArray());
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private static Control? FindControl(Control parent, string name) =>
        Descendants(parent).FirstOrDefault(c => c.Name.Equals(name, StringComparison.Ordinal));

    private static string FieldText(Form form, string name) => FindControl(form, name)?.Text.Trim() ?? "";

    private static string SelectedValue(Form form, string name) =>
        FindControl(form, name) is ComboBox combo ? combo.SelectedItem?.ToString() ?? "" : "";

    private static void AttachAccountControls(Form form)
    {
        var bell = Descendants(form).FirstOrDefault(control =>
            control.Name.Contains("Notif", StringComparison.OrdinalIgnoreCase)) as PictureBox
            ?? FindControl(form, "pictureBox2") as PictureBox;
        if (bell != null)
        {
            bell.Cursor = Cursors.Hand;
            bell.TabStop = true;
            bell.AccessibleName = $"Notifications, {AppServices.UnreadNotificationCount} unread";
            bell.Click += (_, _) => ExecuteSafely(() =>
            {
                AppServices.ReloadFromDatabase();
                ShowNotifications(form, bell);
            });
        }

        var learnerDropdown = Descendants(form).FirstOrDefault(IsLearnerDropdown);
        if (learnerDropdown != null)
        {
            learnerDropdown.Cursor = Cursors.Hand;
            learnerDropdown.TabStop = true;
            learnerDropdown.AccessibleName = "Select learner";
            learnerDropdown.Click += (_, _) => ShowLearnerMenu(learnerDropdown);
            if (learnerDropdown.Parent is Control learnerCard)
            {
                learnerCard.Cursor = Cursors.Hand;
                learnerCard.Click += (_, _) => ShowLearnerMenu(learnerDropdown);
                foreach (var child in Descendants(learnerCard))
                {
                    child.Cursor = Cursors.Hand;
                    if (!ReferenceEquals(child, learnerDropdown))
                        child.Click += (_, _) => ShowLearnerMenu(learnerDropdown);
                }
            }
        }

        var profileDropdown = Descendants(form).FirstOrDefault(IsProfileDropdown)
            ?? Descendants(form).FirstOrDefault(control =>
                control.Name.Contains("ProfDropdown", StringComparison.OrdinalIgnoreCase) ||
                control.Name.Contains("ProfileDropdown", StringComparison.OrdinalIgnoreCase) ||
                control.Name.Equals("profiledropdown", StringComparison.OrdinalIgnoreCase));
        if (profileDropdown != null)
        {
            profileDropdown.Cursor = Cursors.Hand;
            profileDropdown.TabStop = true;
            profileDropdown.AccessibleName = "Profile menu";
            profileDropdown.Click += (_, _) => ShowProfileMenu(form, profileDropdown);
            if (profileDropdown.Parent is Control dropdownCard)
            {
                dropdownCard.Cursor = Cursors.Hand;
                dropdownCard.Click += (_, _) => ShowProfileMenu(form, profileDropdown);
                foreach (var child in Descendants(dropdownCard))
                {
                    child.Cursor = Cursors.Hand;
                    if (!ReferenceEquals(child, profileDropdown))
                        child.Click += (_, _) => ShowProfileMenu(form, profileDropdown);
                }
            }
            return;
        }

        var nameLabel = Descendants(form).OfType<Label>().FirstOrDefault(label =>
            label.Text.Equals("Syra Jane", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals(AppServices.CurrentName, StringComparison.OrdinalIgnoreCase));
        var roleLabel = Descendants(form).OfType<Label>().FirstOrDefault(label =>
            label.Text.Equals("Parent / Guardian", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals("Administrator", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals("Teacher", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals(AppServices.CurrentRole, StringComparison.OrdinalIgnoreCase));
        var profileCard = FindCommonAncestor(nameLabel, roleLabel);
        if (profileCard == null) return;

        profileCard.Cursor = Cursors.Hand;
        profileCard.Click += (_, _) => ShowProfileMenu(form, profileCard);
        foreach (var control in Descendants(profileCard))
        {
            control.Cursor = Cursors.Hand;
            control.Click += (_, _) => ShowProfileMenu(form, profileCard);
        }
    }

    private static bool IsLearnerDropdown(Control control)
    {
        if (!control.Name.Contains("LearnerDropdown", StringComparison.OrdinalIgnoreCase)) return false;
        return control.Parent?.Controls.OfType<Label>().Any(label =>
            label.Text.Trim().TrimEnd(':').Equals("Learner", StringComparison.OrdinalIgnoreCase)) == true;
    }

    private static bool IsProfileDropdown(Control control)
    {
        if (!control.Name.Contains("Dropdown", StringComparison.OrdinalIgnoreCase) || IsLearnerDropdown(control)) return false;
        var labels = control.Parent?.Controls.OfType<Label>().Select(label => label.Text.Trim()).ToArray();
        if (labels == null) return false;

        var hasAccountName = labels.Any(label =>
            label.Equals(AppServices.CurrentName, StringComparison.OrdinalIgnoreCase) ||
            label.Equals("Syra Jane", StringComparison.OrdinalIgnoreCase) ||
            label.Equals("Lianne Jade", StringComparison.OrdinalIgnoreCase));
        var expectedRole = AppServices.CurrentRole switch
        {
            "Admin" => "Administrator",
            "Parent" => "Parent / Guardian",
            _ => AppServices.CurrentRole
        };
        return hasAccountName && labels.Any(label => label.Equals(expectedRole, StringComparison.OrdinalIgnoreCase));
    }

    private static void RefreshAccountAndLearnerControls(Form form)
    {
        var profileDropdown = Descendants(form).FirstOrDefault(control =>
            control.Name.Contains("ProfDropdown", StringComparison.OrdinalIgnoreCase) ||
            control.Name.Contains("ProfileDropdown", StringComparison.OrdinalIgnoreCase));
        if (profileDropdown?.Parent is Control profileCard)
        {
            var labels = profileCard.Controls.OfType<Label>().ToArray();
            var expectedRole = AppServices.CurrentRole switch
            {
                "Admin" => "Administrator",
                "Parent" => "Parent / Guardian",
                _ => AppServices.CurrentRole
            };
            var roleLabel = labels.FirstOrDefault(label =>
                label.Text.Equals("Administrator", StringComparison.OrdinalIgnoreCase) ||
                label.Text.Equals("Parent / Guardian", StringComparison.OrdinalIgnoreCase) ||
                label.Text.Equals("Teacher", StringComparison.OrdinalIgnoreCase) ||
                label.Text.Equals(AppServices.CurrentRole, StringComparison.OrdinalIgnoreCase));
            var nameLabel = labels.FirstOrDefault(label => !ReferenceEquals(label, roleLabel));
            if (nameLabel != null) nameLabel.Text = AppServices.CurrentName;
            if (roleLabel != null) roleLabel.Text = expectedRole;
        }

        if (!AppServices.CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase)) return;
        var learnerDropdown = Descendants(form).FirstOrDefault(IsLearnerDropdown);
        if (learnerDropdown == null) return;

        var learnerNames = AppServices.GetEnrolledLearners()
            .Select(record => record.Name.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (learnerNames.Length == 0)
        {
            learnerDropdown.Tag = null;
            learnerDropdown.AccessibleDescription = "No enrolled learners are linked to this account.";
            if (learnerDropdown.Parent != null) learnerDropdown.Parent.Visible = false;
            return;
        }

        var selectedName = learnerNames.FirstOrDefault(name =>
            name.Equals(learnerDropdown.Tag as string, StringComparison.OrdinalIgnoreCase)) ?? learnerNames[0];
        learnerDropdown.Tag = selectedName;
        learnerDropdown.AccessibleDescription = $"Selected learner: {selectedName}";
        if (learnerDropdown.Parent is Control learnerCard)
        {
            learnerCard.Visible = true;
            var learnerNameLabel = learnerCard.Controls.OfType<Label>().FirstOrDefault(label =>
                !label.Text.Trim().TrimEnd(':').Equals("Learner", StringComparison.OrdinalIgnoreCase));
            if (learnerNameLabel != null) learnerNameLabel.Text = selectedName;
        }
    }

    private static Control? FindCommonAncestor(Control? first, Control? second)
    {
        if (first == null || second == null) return null;
        for (var candidate = first.Parent; candidate != null; candidate = candidate.Parent)
        {
            for (var other = second; other != null; other = other.Parent)
                if (ReferenceEquals(candidate, other)) return candidate;
        }
        return null;
    }

    private static void ShowProfileMenu(Form owner, Control anchor)
    {
        var menu = new ContextMenuStrip { ShowCheckMargin = false, ShowImageMargin = false };
        menu.Items.Add(new ToolStripMenuItem(AppServices.CurrentName)
        {
            Enabled = false,
            Font = new Font("Bahnschrift", 10F, FontStyle.Bold)
        });
        menu.Items.Add(new ToolStripMenuItem($"{AppServices.CurrentRole}  ·  {AppServices.CurrentEmail}") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("View profile and account details", null, (_, _) => ViewProfile(owner));
        menu.Items.Add("Edit profile", null, (_, _) => ExecuteSafely(() => EditProfile(owner)));
        menu.Items.Add("Settings and accessibility", null, (_, _) => ShowAccessibilitySettings(owner));
        if (AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            menu.Items.Add("Reset another account's password", null, (_, _) => ExecuteSafely(() => ResetAccountPassword(owner)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sign out", null, (_, _) =>
        {
            if (UserInterfacePreferencesStore.LoadForCurrentUser().ConfirmBeforeLogout &&
                MessageBox.Show("Are you sure you want to log out?", "LearnEase", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            AppServices.Logout(); Application.Restart();
        });
        LearnEaseTheme.StyleMenu(menu);
        var menuWidth = menu.GetPreferredSize(Size.Empty).Width;
        menu.Show(anchor, new Point(Math.Max(0, anchor.ClientSize.Width - menuWidth), anchor.ClientSize.Height));
    }

    private static void ViewProfile(Form owner)
    {
        while (true)
        {
            using var dialog = new ProfileDetailsForm();
            var result = dialog.ShowDialog(owner);
            if (result == DialogResult.Retry)
            {
                EditProfile(owner);
                continue;
            }
            if (result == DialogResult.Ignore)
            {
                ShowAccessibilitySettings(owner);
                continue;
            }
            return;
        }
    }

    private static void EditProfile(Form owner)
    {
        using var dialog = new ProfileDialog();
        if (dialog.ShowDialog(owner) != DialogResult.OK) return;
        if (AppServices.UpdateCurrentUser(dialog.FullName, dialog.Email, dialog.CurrentPassword, dialog.NewPassword, out var error))
        {
            Refresh(owner);
            MessageBox.Show("Your profile has been updated.", "LearnEase", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else MessageBox.Show(error, "Unable to update profile", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private static void ResetAccountPassword(Form owner)
    {
        AppServices.ReloadFromDatabase();
        using var dialog = new AdminResetPasswordDialog(AppServices.GetUsers()
            .Where(user => !user.Email.Equals(AppServices.CurrentEmail, StringComparison.OrdinalIgnoreCase))
            .OrderBy(user => user.FullName)
            .ToList());
        dialog.ShowDialog(owner);
    }

    private static void ShowNotifications(Form owner, Control bell)
    {
        if (!UserInterfacePreferencesStore.LoadForCurrentUser().ShowNotifications)
        {
            ThemedMessageBox.Show("In-app notifications are disabled. You can turn them on in Settings and Accessibility.",
                "Notifications are off", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var unreadCount = AppServices.UnreadNotificationCount;
        bell.AccessibleName = $"Notifications, {unreadCount} unread";
        bell.AccessibleDescription = unreadCount == 0 ? "All notifications have been read." : $"You have {unreadCount} unread notifications.";

        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add($"Notifications · {unreadCount} unread").Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        var notifications = AppServices.GetNotifications();
        if (notifications.Count == 0)
        {
            menu.Items.Add("No notifications yet").Enabled = false;
        }
        else
        {
            foreach (var notification in notifications.Take(10))
            {
                var prefix = notification.IsRead ? "" : "● ";
                var displayMessage = NotificationDisplayMessage(notification.Message);
                var text = $"{prefix}{notification.Title}: {displayMessage}";
                var item = new ToolStripMenuItem(text) { ToolTipText = notification.CreatedAt.ToString("g") };
                item.Click += (_, _) => ExecuteSafely(() =>
                {
                    AppServices.MarkNotificationRead(notification.Id);
                    var remainingUnread = AppServices.UnreadNotificationCount;
                    bell.AccessibleName = $"Notifications, {remainingUnread} unread";
                    bell.AccessibleDescription = remainingUnread == 0 ? "All notifications have been read." : $"You have {remainingUnread} unread notifications.";
                    ThemedMessageBox.Show($"{displayMessage}\n\nReceived {notification.CreatedAt:g}", notification.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
                menu.Items.Add(item);
            }
        }
        if (AppServices.UnreadNotificationCount > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Mark all as read", null, (_, _) => ExecuteSafely(() =>
            {
                AppServices.MarkAllNotificationsRead();
                bell.AccessibleName = "Notifications, 0 unread";
                bell.AccessibleDescription = "All notifications have been read.";
            }));
        }
        LearnEaseTheme.StyleMenu(menu);
        menu.Show(bell, new Point(0, bell.Height));
    }

    private static string NotificationDisplayMessage(string message)
    {
        var metadataStart = message.IndexOf("\n[SenderEmail:", StringComparison.Ordinal);
        return metadataStart < 0 ? message : message[..metadataStart];
    }

    private static void ShowLearnerMenu(Control anchor)
    {
        var learnerLabel = anchor.Parent?.Controls.OfType<Label>().FirstOrDefault(label =>
            !label.Text.Trim().StartsWith("Learner", StringComparison.OrdinalIgnoreCase));
        var learnerNames = AppServices.GetEnrolledLearners()
            .Select(record => record.Name.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        if (learnerNames.Length == 0)
        {
            menu.Items.Add("No learners linked to this account").Enabled = false;
        }
        else
        {
            foreach (var learnerName in learnerNames)
            {
                var item = new ToolStripMenuItem(learnerName)
                {
                    Checked = string.Equals(learnerLabel?.Text, learnerName, StringComparison.OrdinalIgnoreCase)
                };
                item.Click += (_, _) =>
                {
                    anchor.Tag = learnerName;
                    anchor.AccessibleDescription = $"Selected learner: {learnerName}";
                    if (learnerLabel != null) learnerLabel.Text = learnerName;
                    if (anchor.FindForm() is Form form) Refresh(form);
                };
                menu.Items.Add(item);
            }
        }

        LearnEaseTheme.StyleMenu(menu);
        menu.Show(anchor, new Point(Math.Min(0, anchor.Width - menu.Width), anchor.Height));
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static bool IsButton(Control c) => c is not CheckBox && c is not RadioButton &&
        (c is ButtonBase || c.GetType().Name.Contains("Button", StringComparison.OrdinalIgnoreCase));

    private static void HandleButton(Form form, Control button)
    {
        var text = button.Text.Trim();
        if (TryNavigate(form, text)) return;
        if (HandleDedicatedFormAction(form, button)) return;
        if (text.Equals("Settings and Accessibility", StringComparison.OrdinalIgnoreCase)) { ShowAccessibilitySettings(form); return; }
        if (form is AdminReports && text.Contains("Export Summary", StringComparison.OrdinalIgnoreCase)) { ExportReportSummary(); return; }
        if (text.Contains("Export", StringComparison.OrdinalIgnoreCase)) { AppServices.Export(AppServices.ModuleFor(form)); return; }
        var module = AppServices.ModuleFor(form);
        if (text.StartsWith("View", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Open", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("See", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Manage", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("Upcoming", StringComparison.OrdinalIgnoreCase) || text.StartsWith("My", StringComparison.OrdinalIgnoreCase))
        {
            var destination = text.Contains("Session", StringComparison.OrdinalIgnoreCase) ? "Sessions"
                : text.Contains("Message", StringComparison.OrdinalIgnoreCase) || text.Contains("Inbox", StringComparison.OrdinalIgnoreCase) ? "Messages"
                : text.Contains("Learner", StringComparison.OrdinalIgnoreCase) ? AppServices.CurrentRole == "Teacher" ? "Learner's" : "Learners"
                : text.Contains("Program", StringComparison.OrdinalIgnoreCase) ? "Programs"
                : text.Contains("Billing", StringComparison.OrdinalIgnoreCase) || text.Contains("Payment", StringComparison.OrdinalIgnoreCase) ? "Billing"
                : text.Contains("Progress", StringComparison.OrdinalIgnoreCase) ? "Learning Progress"
                : "";
            if (!string.IsNullOrEmpty(destination) && TryNavigate(form, destination)) return;
        }
        if (text.Contains("Add Learner", StringComparison.OrdinalIgnoreCase))
        {
            if (module == "Team") { Open(typeof(AdminAddEmployee)); return; }
            if (module == "Sessions") { OpenSessionForm(); return; }
            Open(AppServices.CurrentRole == "Teacher" ? typeof(TeacherAddLearner) : typeof(AdminAddLearner)); return;
        }
        if (text.Contains("Enroll Learner", StringComparison.OrdinalIgnoreCase) || text.Contains("Start Enrollment", StringComparison.OrdinalIgnoreCase))
        { Open(typeof(ParentStartEnrollment)); return; }
        if (text.Contains("Add Resources", StringComparison.OrdinalIgnoreCase))
        {
            if (form is AdminResources adminResources) adminResources.CreateResource();
            else CreateRecord("Resources", "Resource title", "Description / category", "Published");
            return;
        }
        if (text.Contains("Book Session", StringComparison.OrdinalIgnoreCase)) { OpenSessionForm(); return; }
        if (text.Contains("Review Record", StringComparison.OrdinalIgnoreCase) || text.Contains("Review Application", StringComparison.OrdinalIgnoreCase))
        {
            var reviewModule = text.Contains("Application", StringComparison.OrdinalIgnoreCase) ? "Enrollment" : module;
            ReviewRecord(reviewModule);
            return;
        }
        if (text.Contains("Reschedule", StringComparison.OrdinalIgnoreCase)) { UpdateFirst("Sessions", "Rescheduled"); return; }
        if (text.Contains("Schedule Session", StringComparison.OrdinalIgnoreCase) || text.Contains("Book Session", StringComparison.OrdinalIgnoreCase))
        { OpenSessionForm(); return; }
        if (text.Contains("Enrollment", StringComparison.OrdinalIgnoreCase) || text.Contains("Enroll", StringComparison.OrdinalIgnoreCase))
        {
            if (AppServices.CurrentRole == "Parent") Open(typeof(ParentStartEnrollment));
            else ShowRecords("Enrollment", "");
            return;
        }
        if (text.Contains("Progress", StringComparison.OrdinalIgnoreCase))
        {
            if (AppServices.CurrentRole == "Teacher") Open(typeof(TeachersLogProgress));
            else if (AppServices.CurrentRole == "Parent") TryNavigate(form, "Learning Progress");
            else ShowRecords("Progress", "");
            return;
        }
        if (text.Contains("View Invoice", StringComparison.OrdinalIgnoreCase) || text.Contains("Payment", StringComparison.OrdinalIgnoreCase))
        {
            if (AppServices.CurrentRole == "Parent") TryNavigate(form, "Billing");
            else ShowRecords("Payments", "");
            return;
        }
        if (text.Contains("Submit reference", StringComparison.OrdinalIgnoreCase))
        {
            if (AppServices.CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase)) TryNavigate(form, "Billing");
            else ShowRecords("Payments", "");
            return;
        }
        if (text.Contains("Read Guide", StringComparison.OrdinalIgnoreCase)) { OpenGuide(form, button); return; }
        if (form is ParentDocument && text.Contains("View Details", StringComparison.OrdinalIgnoreCase))
        {
            if (FindControl(form, "dgvParentDocu") is DataGridView documentGrid) ViewDocumentDetails(form, documentGrid);
            return;
        }
        if (text.Contains("Log Progress", StringComparison.OrdinalIgnoreCase) || text.Equals("Present", StringComparison.OrdinalIgnoreCase))
        { Open(typeof(TeachersLogProgress)); return; }
        if (text.Equals("Send", StringComparison.OrdinalIgnoreCase)) { SendMessage(form); return; }
        if (text.Contains("Add Document", StringComparison.OrdinalIgnoreCase) || text.Contains("Upload", StringComparison.OrdinalIgnoreCase))
        { if (AppServices.CurrentRole == "Parent") Open(typeof(ParentAddDocument)); else AddDocument(); return; }
        if (text.Contains("Add", StringComparison.OrdinalIgnoreCase) && module == "Team") { Open(typeof(AdminAddEmployee)); return; }
        if (text.Contains("Confirm", StringComparison.OrdinalIgnoreCase) || text.Contains("Approve", StringComparison.OrdinalIgnoreCase))
        {
            var targetModule = text.Contains("Application", StringComparison.OrdinalIgnoreCase) || text.Contains("Enrollment", StringComparison.OrdinalIgnoreCase) ? "Enrollment"
                : text.Contains("Payment", StringComparison.OrdinalIgnoreCase) ? "Payments"
                : text.Contains("Session", StringComparison.OrdinalIgnoreCase) ? "Sessions"
                : module;
            UpdateFirst(targetModule, "Confirmed");
            return;
        }
        if (text.Contains("Reject", StringComparison.OrdinalIgnoreCase) || text.Contains("Request", StringComparison.OrdinalIgnoreCase))
        {
            var targetModule = text.Contains("Application", StringComparison.OrdinalIgnoreCase) || text.Contains("Enrollment", StringComparison.OrdinalIgnoreCase) ? "Enrollment"
                : text.Contains("Payment", StringComparison.OrdinalIgnoreCase) ? "Payments"
                : text.Contains("Session", StringComparison.OrdinalIgnoreCase) ? "Sessions"
                : module;
            UpdateFirst(targetModule, "Changes Requested");
            return;
        }
        if (text.Contains("View Details", StringComparison.OrdinalIgnoreCase)) { ReviewRecord(module); return; }
    }

    private static bool HandleDedicatedFormAction(Form form, Control control)
    {
        if (!IsDedicatedForm(form)) return false;
        var text = control.Text.Trim();
        if (text.Equals("Cancel", StringComparison.OrdinalIgnoreCase)) { form.Close(); return true; }

        if (form is ParentAddDocument && control.Name == "guna2Button1")
        {
            using var picker = new OpenFileDialog { Title = "Select a document", CheckFileExists = true };
            if (picker.ShowDialog(form) == DialogResult.OK)
            {
                form.Tag = picker.FileName;
                if (FindControl(form, "label5") is Label fileLabel) fileLabel.Text = Path.GetFileName(picker.FileName);
            }
            return true;
        }

        if (form is AdminAddEmployee or AdminAddLearner or TeacherAddLearner or ParentStartEnrollment or AdminBookSession or ParentBookSession or TeacherBookSession or ParentAddDocument or TeachersLogProgress)
        {
            if (text.Contains("Save", StringComparison.OrdinalIgnoreCase) || text.Contains("Submit", StringComparison.OrdinalIgnoreCase) || text.Contains("Request", StringComparison.OrdinalIgnoreCase))
            {
                SaveDedicatedForm(form);
                return true;
            }
        }
        return false;
    }

    private static void SaveDedicatedForm(Form form)
    {
        try
        {
            if (form is AdminAddEmployee)
            {
                var name = FieldText(form, "guna2TextBox1");
                var email = FieldText(form, "guna2TextBox2");
                var password = FieldText(form, "txtEmployeePassword");
                var role = SelectedValue(form, "guna2ComboBox1");
                if (string.IsNullOrWhiteSpace(name) || !IsValidEmail(email) || password.Length < 8 || string.IsNullOrWhiteSpace(role))
                { MessageBox.Show("Enter a full name, valid email, a password with at least 8 characters, and a supported role.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                AppServices.AddStaffAccount(name, email, password, role);
            }
            else if (form is AdminAddLearner or TeacherAddLearner or ParentStartEnrollment)
            {
                var name = FieldText(form, "guna2TextBox1");
                var ageText = FieldText(form, "guna2TextBox2");
                var program = SelectedValue(form, "guna2ComboBox4");
                var support = FieldText(form, "guna2TextBox3");
                var guardian = FieldText(form, "guna2TextBox4");
                var phone = FieldText(form, "guna2TextBox5");
                var consent = FindControl(form, "checkBox1") as CheckBox;
                if (string.IsNullOrWhiteSpace(name) || !int.TryParse(ageText, out var age) || age < 1 || age > 120 || string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(guardian) || consent?.Checked != true)
                { MessageBox.Show("Enter the learner name, a valid age, program, guardian, and confirm consent.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (form is ParentStartEnrollment && !AppServices.IsAgeEligibleForProgram(age, program, out var ageRequirement))
                { MessageBox.Show($"The selected program is for ages {ageRequirement}. Enter an age within that range or choose another program.", "Age requirement", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var module = form is ParentStartEnrollment ? "Enrollment" : "Learners";
                var details = $"Age: {age}; Program: {program}; Guardian: {guardian}; Contact: {phone}; Support needs: {support}";
                AppServices.AddRecord(module, name, details, "In Review");
            }
            else if (form is AdminBookSession or ParentBookSession or TeacherBookSession)
            {
                var learner = SelectedValue(form, "guna2ComboBox1");
                var program = SelectedValue(form, "guna2ComboBox2");
                var time = SelectedValue(form, "guna2ComboBox3");
                var teacher = SelectedValue(form, "guna2ComboBox4");
                if (string.IsNullOrWhiteSpace(learner) || string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(time) || string.IsNullOrWhiteSpace(teacher))
                { MessageBox.Show("Choose a learner, program, time, and therapist.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var dateValue = FindControl(form, "guna2DateTimePicker1")?.GetType().GetProperty("Value")?.GetValue(FindControl(form, "guna2DateTimePicker1"));
                if (dateValue is not DateTime date || date.Date < DateTime.Today)
                { MessageBox.Show("Choose a session date that is today or later.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                AppServices.AddRecord("Sessions", learner, $"Program: {program}; Date: {date:yyyy-MM-dd}; Time: {time}; Therapist: {teacher}", "Requested");
            }
            else if (form is ParentAddDocument)
            {
                var learner = SelectedValue(form, "guna2ComboBox1");
                var documentType = SelectedValue(form, "guna2ComboBox2");
                if (form.Tag is not string source || !File.Exists(source) || string.IsNullOrWhiteSpace(learner) || string.IsNullOrWhiteSpace(documentType))
                { MessageBox.Show("Choose a learner, document type, and file before saving.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LearnEase", "Documents");
                Directory.CreateDirectory(folder);
                var destination = Path.Combine(folder, Path.GetFileName(source));
                File.Copy(source, destination, true);
                AppServices.AddRecord("Documents", Path.GetFileName(source), $"Learner: {learner}; Type: {documentType}; File: {destination}", "Uploaded");
            }
            else if (form is TeachersLogProgress)
            {
                var learner = SelectedValue(form, "guna2ComboBox4");
                var goal = SelectedValue(form, "guna2ComboBox1");
                var achievementText = FieldText(form, "guna2TextBox1");
                var attendance = SelectedValue(form, "guna2ComboBox2");
                var observation = FieldText(form, "guna2TextBox2");
                var notes = FieldText(form, "guna2TextBox3");
                if (string.IsNullOrWhiteSpace(learner) || string.IsNullOrWhiteSpace(goal) || !int.TryParse(achievementText, out var achievement) || achievement < 0 || achievement > 100 || string.IsNullOrWhiteSpace(attendance) || string.IsNullOrWhiteSpace(observation))
                { MessageBox.Show("Choose a learner, goal, and attendance; enter achievement from 0 to 100 and an observation.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                AppServices.AddRecord("Progress", learner, $"Goal: {goal}; Achievement: {achievement}%; Attendance: {attendance}; Observation: {observation}; Notes: {notes}", "Recorded");
            }

            foreach (var openForm in Application.OpenForms.Cast<Form>().Where(openForm => !ReferenceEquals(openForm, form)).ToArray())
                Refresh(openForm);
            MessageBox.Show("Saved successfully.", "LearnEase", MessageBoxButtons.OK, MessageBoxIcon.Information);
            form.Close();
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Unable to save account", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (IOException ex)
        {
            MessageBox.Show($"The record could not be saved because a file operation failed: {ex.Message}", "Save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show($"The record could not be saved because access was denied: {ex.Message}", "Save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static bool IsValidEmail(string email) =>
        System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$");

    private static void SendMessage(Form form)
    {
        var composer = FindControl(form, "guna2TextBox1");
        var message = composer?.Text.Trim() ?? "";
        if (message.Equals("Share a learning update...", StringComparison.OrdinalIgnoreCase)) message = "";
        if (string.IsNullOrWhiteSpace(message))
        {
            ThemedMessageBox.Show("Write a message before sending.", "Message not sent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            composer?.Focus();
            return;
        }

        var recipientPicker = FindControl(form, "guna2ComboBox1") as ComboBox;
        var recipientEmail = recipientPicker?.SelectedValue?.ToString() ?? "";

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            ThemedMessageBox.Show("Choose someone from the conversations panel before sending.", "Message not sent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!AppServices.SendMessageTo(recipientEmail, message, out var error))
        {
            ThemedMessageBox.Show(error, "Message not sent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (composer != null) composer.Text = "";
        MessageCenterController.Refresh(form);
        ThemedMessageBox.Show($"Your message was sent to {recipientPicker?.Text ?? "your contact"}.", "Message sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void OpenSessionForm()
    {
        var type = AppServices.CurrentRole switch
        {
            "Admin" => typeof(AdminBookSession),
            "Teacher" => typeof(TeacherBookSession),
            _ => typeof(ParentBookSession)
        };
        Open(type);
    }

    private static void ShowAccessibilitySettings(Form owner)
    {
        using var settings = new SettingsAccessibilityForm(owner);
        settings.ShowDialog(owner);
    }

    private static bool TryNavigate(Form current, string text)
    {
        var role = AppServices.CurrentRole;
        var routes = role == "Admin" ? AdminRoutes : role == "Teacher" ? TeacherRoutes : ParentRoutes;
        var routeText = text.Replace("'", "").Trim();
        if (!routes.TryGetValue(routeText, out var type)) return false;
        if (current.GetType() == type) return true;
        Navigate(current, type);
        return true;
    }

    private static void Navigate(Form current, Type destinationType)
    {
        if (_isNavigating || current.IsDisposed || !current.Visible) return;
        _isNavigating = true;
        Form? next = null;
        try
        {
            if (Activator.CreateInstance(destinationType) is not Form destination)
            {
                _isNavigating = false;
                return;
            }

            next = destination;
            next.StartPosition = FormStartPosition.CenterScreen;
            next.Shown += (_, _) =>
            {
                try
                {
                    if (!current.IsDisposed) current.Close();
                }
                finally
                {
                    _isNavigating = false;
                }
            };
            next.FormClosed += (_, _) => _isNavigating = false;
            next.Show();
        }
        catch
        {
            _isNavigating = false;
            next?.Dispose();
            throw;
        }
    }

    private static void Open(Type type)
    {
        if (Activator.CreateInstance(type) is not Form next) return;
        using (next)
        {
            next.StartPosition = FormStartPosition.CenterScreen;
            var owner = Form.ActiveForm;
            if (owner is { IsDisposed: false } && !ReferenceEquals(owner, next))
                next.ShowDialog(owner);
            else
                next.ShowDialog();
        }
    }

    private static void ShowRecords(string module, string query)
    {
        var rows = AppServices.GetRecords(module).Where(r => string.IsNullOrWhiteSpace(query) ||
            r.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || r.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || r.Status.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        ShowRecordList($"LearnEase — {module}", rows);
    }

    private static void ShowRecordsForSchoolYear(string module, int startYear)
    {
        var start = new DateTime(startYear, 8, 1);
        var end = start.AddYears(1);
        var rows = AppServices.GetRecords(module).Where(record => record.CreatedAt >= start && record.CreatedAt < end).ToList();
        ShowRecordList($"{module} — School year {startYear}-{startYear + 1}", rows);
    }

    private static void ShowRecordList(string title, IReadOnlyCollection<LearnEaseRecord> rows)
    {
        if (rows.Count == 0)
        {
            MessageBox.Show("No matching records were found.", "LearnEase");
            return;
        }
        using var dialog = new Form { Text = title, Width = 720, Height = 420, StartPosition = FormStartPosition.CenterScreen };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None, BackColor = Color.White };
        list.Columns.Add("ID", 90); list.Columns.Add("Name", 180); list.Columns.Add("Details", 260); list.Columns.Add("Status", 120);
        foreach (var r in rows) list.Items.Add(new ListViewItem(new[] { r.Id, r.Name, r.Details, r.Status }));
        dialog.Controls.Add(list);
        LearnEaseTheme.StyleDialog(dialog);
        dialog.ShowDialog();
    }

    private static void CreateRecord(string module, string nameHint, string detailsHint, string status)
    {
        using var dialog = new RecordDialog(nameHint, detailsHint);
        if (dialog.ShowDialog() != DialogResult.OK) return;
        if (string.IsNullOrWhiteSpace(dialog.RecordName)) { MessageBox.Show("Please enter a name or title."); return; }
        AppServices.AddRecord(module, dialog.RecordName, dialog.RecordDetails, status);
        MessageBox.Show("Saved successfully to the LearnEase database.", "LearnEase", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
    private static void ReviewRecord(string module)
    {
        var rows = AppServices.GetRecords(module);
        if (rows.Count == 0) { MessageBox.Show("There are no records to review."); return; }
        var row = rows.FirstOrDefault(record => record.Status.Equals("Requested", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase)) ?? rows[0];
        var choice = MessageBox.Show($"{row.Name}\n{row.Details}\nCurrent status: {row.Status}\n\nYes = Confirm\nNo = Request changes\nCancel = Keep current status", "Review record", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (choice == DialogResult.Yes) AppServices.UpdateStatus(row.Id, "Confirmed");
        else if (choice == DialogResult.No) AppServices.UpdateStatus(row.Id, "Changes Requested");
    }
    private static void UpdateFirst(string module, string status)
    {
        var row = AppServices.GetRecords(module).FirstOrDefault();
        if (row == null) { MessageBox.Show("No record is available for this action."); return; }
        AppServices.UpdateStatus(row.Id, status);
        MessageBox.Show($"{row.Name} status updated to {status}.", "LearnEase");
    }
    private static void AddStaff()
    {
        using var dialog = new StaffDialog();
        if (dialog.ShowDialog() != DialogResult.OK) return;
        try { AppServices.AddUser(dialog.FullName, dialog.Email, dialog.Password, dialog.Role); MessageBox.Show("Staff account created successfully."); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Unable to create account"); }
    }
    private static void AddDocument()
    {
        using var open = new OpenFileDialog { Title = "Select a document" };
        if (open.ShowDialog() != DialogResult.OK) return;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LearnEase", "Documents");
        Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, Path.GetFileName(open.FileName));
        File.Copy(open.FileName, destination, true);
        AppServices.AddRecord("Documents", Path.GetFileName(open.FileName), destination, "Uploaded");
        MessageBox.Show("Document details were saved to the LearnEase database. The selected file is stored in this computer's LearnEase documents folder.");
    }
    private static void OpenGuide(Form form, Control button)
    {
        var card = button.Parent;
        var labels = card == null ? Array.Empty<Label>() : card.Controls.OfType<Label>().ToArray();
        var title = labels.LastOrDefault()?.Text ?? "Learning guide";
        var description = string.Join("\n", labels.Where(l => !string.IsNullOrWhiteSpace(l.Text) && l.Text != title).Select(l => l.Text.Trim()));
        MessageBox.Show(title + "\n\n" + description, "LearnEase resource");
    }
    public static void Refresh(Form form)
    {
        AppServices.ReloadFromDatabase();
        foreach (var c in Descendants(form))
        {
            if (c is not Label label) continue;
            if (label.Text.Contains("Welcome Back", StringComparison.OrdinalIgnoreCase))
                label.Text = $"WELCOME BACK, {AppServices.CurrentName.ToUpperInvariant()}.";
            else if (label.Text.Equals("Syra Jane", StringComparison.OrdinalIgnoreCase) || label.Text.Equals("Lianne Jade", StringComparison.OrdinalIgnoreCase))
                label.Text = AppServices.CurrentName;
            else if (label.Text.Equals("Administrator", StringComparison.OrdinalIgnoreCase))
                label.Text = AppServices.CurrentRole switch { "Admin" => "Administrator", "Parent" => "Parent / Guardian", _ => AppServices.CurrentRole };
        }
        RefreshAccountAndLearnerControls(form);

        if (form is ParentOverview parentOverview)
        {
            var hasLearner = AppServices.GetEnrolledLearners().Any();
            var applications = AppServices.GetRecords("Enrollment");
            var hasPendingApplication = applications.Any(record => IsPendingStatus(record.Status));
            var hasChangesRequested = applications.Any(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase));
            parentOverview.UpdateDashboardEmptyState(hasLearner, hasPendingApplication, hasChangesRequested);
        }
        if (form is AdminOverview or AdminReports or AdminOperations or TeacherOverview or ParentOverview) RefreshDashboardMetrics(form);
        if (form is TeachersLearningProgress) RefreshTeacherProgress(form);
        ProgressHistoryController.Refresh(form);
        ProgramCatalogController.Refresh(form);
        if (form is AdminMessages or ParentMessages or TeachersMessages) MessageCenterController.Refresh(form);
        if (form is AdminResources adminResources) adminResources.RefreshResourceCards();
        ResourceCatalogController.Refresh(form);
        RefreshRecordGrids(form);
    }

    private static void RefreshDashboardMetrics(Form form)
    {
        var learners = AppServices.GetRecords("Learners");
        var enrollments = AppServices.GetRecords("Enrollment");
        var sessions = AppServices.GetRecords("Sessions");
        var payments = AppServices.GetRecords("Payments");
        var progress = AppServices.GetRecords("Progress");
        var documents = AppServices.GetRecords("Documents");
        var enrolledLearners = AppServices.GetEnrolledLearners().ToList();
        var upcomingSessions = GetUpcomingSessions(sessions);
        var pendingEnrollments = enrollments.Count(record => IsPendingStatus(record.Status));
        var pendingSessions = sessions.Count(record => IsPendingStatus(record.Status));
        var completedSessions = sessions.Count(record => record.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
        var submittedPayments = payments.Count(record => record.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase));
        var duePayments = payments.Where(record => record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)).ToList();
        var paidCollections = payments.Where(record => record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)).Sum(ParsePaymentAmount);
        var goalsWithProgress = GetLatestGoalAchievements(progress);
        var teacherCount = AppServices.GetUsers().Count(user => user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase));

        SetControlText(form, "label3", DateTime.Today.ToString("dddd, MMMM d, yyyy"));
        if (form is AdminOverview)
        {
            SetControlText(form, "label25", AppServices.CurrentName);
            SetControlText(form, "lblNumOfEnrolledLearners", enrolledLearners.Count.ToString());
            SetControlText(form, "lblNumSessionRequest", $"{pendingSessions} Session Request{(pendingSessions == 1 ? "" : "s")}");
            SetControlText(form, "lblNumUpcomingSeassions", upcomingSessions.Count.ToString());
            SetControlText(form, "lblNumOfCompletedSessions", $"{completedSessions} Completed Session{(completedSessions == 1 ? "" : "s")}");
            SetControlText(form, "lblCareTeamNum", teacherCount.ToString());
            SetControlText(form, "lblAcrossNumActiveGoals", $"{goalsWithProgress.Count} goal{(goalsWithProgress.Count == 1 ? "" : "s")} with progress records");
            SetControlText(form, "lblTotalLocallyVerifiedPayments", $"₱{paidCollections:N0}");
            SetControlText(form, "label28", pendingEnrollments.ToString());
            SetControlText(form, "label29", submittedPayments.ToString());
            SetControlText(form, "label49", documents.Count.ToString());
            SetControlText(form, "label46", upcomingSessions.Count == 0 ? "No upcoming sessions are scheduled" : "The next scheduled sessions");
            if (FindControl(form, "dgvComingUpNext") is DataGridView upcomingGrid)
            {
                upcomingGrid.Rows.Clear();
                foreach (var session in upcomingSessions.Take(8))
                    upcomingGrid.Rows.Add(session.StartsAt.ToString("ddd, MMM d"), SessionTherapist(session.Record), SessionTime(session.Record, session.StartsAt), session.Record.Status);
            }
            if (FindControl(form, "dgvEnrollesByLearningProgram") is DataGridView programGrid)
            {
                programGrid.Rows.Clear();
                var programCounts = enrolledLearners
                    .Select(record => LearnerProgram(record))
                    .Where(program => !string.IsNullOrWhiteSpace(program) && program != "—")
                    .GroupBy(program => program, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(group => group.Key);
                foreach (var group in programCounts)
                    programGrid.Rows.Add(group.Key, group.Count());
            }
        }
        else if (form is AdminOperations)
        {
            if (FindControl(form, "dgvProgramCapacity") is DataGridView capacityGrid)
            {
                capacityGrid.Rows.Clear();
                if (capacityGrid.Columns.Count >= 2)
                {
                    capacityGrid.Columns[0].FillWeight = 65;
                    capacityGrid.Columns[1].FillWeight = 35;
                }

                var activeLearners = learners.Where(record =>
                    record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) ||
                    record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase));
                foreach (var program in new[] { "ABA Communication", "Learning Readiness", "Social Skills", "Adaptive Skills" })
                {
                    var count = activeLearners.Count(record => LearnerProgram(record).Equals(program, StringComparison.OrdinalIgnoreCase));
                    var rowIndex = capacityGrid.Rows.Add(program, $"{count} / 8");
                    capacityGrid.Rows[rowIndex].Cells[1].ToolTipText = $"{count} active learner{(count == 1 ? "" : "s")} out of 8 capacity.";
                }
            }
        }
        else if (form is AdminReports)
        {
            SetControlText(form, "AdminEnrolledlearners", enrolledLearners.Count.ToString());
            SetControlText(form, "lblNumOfRecords", $"{learners.Count} total learner records");
            SetControlText(form, "AdminCompletedSessions", completedSessions.ToString());
            SetControlText(form, "lblTotalNumOfSessionRecord", $"{sessions.Count} total session records");
            SetControlText(form, "AdminCollections", $"₱{paidCollections:N2}");
            SetControlText(form, "label6", $"{payments.Count(payment => payment.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase))} verified payments");
            ((AdminReports)form).UpdatePaymentStatusChart(payments);
        }
        else if (form is TeacherOverview)
        {
            var assignedSessions = sessions.Where(record => SessionTherapist(record).Equals(AppServices.CurrentName, StringComparison.OrdinalIgnoreCase)).ToList();
            var assignedLearnerNames = assignedSessions.Select(SessionLearnerName)
                .Where(name => !string.IsNullOrWhiteSpace(name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var assignedLearners = enrolledLearners.Where(record => assignedLearnerNames.Contains(record.Name)).ToList();
            var enrolledAssignedNames = assignedLearners.Select(record => record.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var assignedProgress = progress.Where(record => enrolledAssignedNames.Contains(record.Name)).ToList();
            var assignedUpcoming = GetUpcomingSessions(assignedSessions);
            var assignedPending = assignedSessions.Count(record => IsPendingStatus(record.Status));
            var assignedCompleted = assignedSessions.Count(record => record.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
            SetControlText(form, "label38", AppServices.CurrentName);
            SetControlText(form, "label14", assignedLearners.Count.ToString());
            SetControlText(form, "label13", $"{assignedLearners.Count(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase))} actively enrolled");
            SetControlText(form, "label8", $"{assignedPending} session request{(assignedPending == 1 ? "" : "s")}");
            SetControlText(form, "label17", assignedUpcoming.Count.ToString());
            SetControlText(form, "label16", $"{assignedCompleted} completed session{(assignedCompleted == 1 ? "" : "s")}");
            SetControlText(form, "label20", assignedProgress.Count.ToString());
            SetControlText(form, "label23", assignedPending.ToString());
            SetControlText(form, "label25", "Counts reflect sessions and learner records assigned to your account.");
            SetControlText(form, "label26", "Sessions awaiting confirmation");
            SetControlText(form, "label27", "Assigned Caseload");
            SetControlText(form, "label28", assignedPending.ToString());
            SetControlText(form, "label29", assignedCompleted.ToString());
            SetControlText(form, "label61", "Completed assigned sessions");
            SetControlText(form, "label62", assignedProgress.Count.ToString());
            SetControlText(form, "label63", "Progress records for your caseload");
            RefreshTeacherUpcomingSessions(form, assignedUpcoming);
            RefreshProgressAreas(form, assignedProgress);
        }
        else if (form is ParentOverview)
        {
            var latestAchievements = GetLatestGoalAchievements(progress);
            var averageAchievement = latestAchievements.Count == 0
                ? (int?)null
                : (int)Math.Round(latestAchievements.Average(item => item.Achievement));
            var outstanding = duePayments.Sum(ParsePaymentAmount);
            SetControlText(form, "label1", AppServices.CurrentName);
            SetControlText(form, "label15", "Enrolled learners");
            SetControlText(form, "label14", enrolledLearners.Count.ToString());
            var parentProgram = enrolledLearners.FirstOrDefault() is { } learner ? LearnerProgram(learner) : "";
            SetControlText(form, "label13", string.IsNullOrWhiteSpace(parentProgram) || parentProgram == "—" ? "No program assigned" : parentProgram);
            SetControlText(form, "label17", upcomingSessions.Count.ToString());
            SetControlText(form, "label16", $"{completedSessions} completed session{(completedSessions == 1 ? "" : "s")}");
            SetControlText(form, "label20", averageAchievement.HasValue ? $"{averageAchievement.Value}%" : "—");
            SetControlText(form, "label19", $"Across {latestAchievements.Count} goal{(latestAchievements.Count == 1 ? "" : "s")} with progress records");
            SetControlText(form, "label23", $"₱{outstanding:N0}");
            SetControlText(form, "label22", $"{duePayments.Count} outstanding payment{(duePayments.Count == 1 ? "" : "s")}");
            var latestObservation = progress.OrderByDescending(record => record.CreatedAt)
                .Select(record => DetailValue(ParseDetails(record.Details), "Observation", "Notes"))
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value) && value != "—");
            SetControlText(form, "label26", latestObservation ?? "No progress observation has been recorded yet.");
            SetControlText(form, "label28", "Your care team");
            if (FindControl(form, "dgvParentGoals") is DataGridView parentGoalsGrid)
            {
                parentGoalsGrid.Rows.Clear();
                foreach (var goal in latestAchievements)
                    parentGoalsGrid.Rows.Add(goal.Goal, $"{Math.Round(goal.Achievement):0}%", goal.CreatedAt.ToString("MMM d, yyyy"));
                if (parentGoalsGrid.Rows.Count == 0)
                    parentGoalsGrid.Rows.Add("No goals recorded yet", "—", "—");
            }
            if (FindControl(form, "dgvParentUpcomingSessions") is DataGridView parentSessionsGrid)
            {
                parentSessionsGrid.Rows.Clear();
                foreach (var session in upcomingSessions.Take(6))
                {
                    var rowIndex = parentSessionsGrid.Rows.Add(session.StartsAt.ToString("MMM d"), SessionTime(session.Record, session.StartsAt),
                        DetailValue(ParseDetails(session.Record.Details), "Program"), SessionTherapist(session.Record), session.Record.Status);
                    parentSessionsGrid.Rows[rowIndex].Tag = session.Record.Id;
                }
                if (parentSessionsGrid.Rows.Count == 0)
                    parentSessionsGrid.Rows.Add("No upcoming sessions", "—", "—", "—", "—");
            }
            if (FindControl(form, "dgvParentProgressNotes") is DataGridView parentNotesGrid)
            {
                parentNotesGrid.Rows.Clear();
                var latestNotes = progress.OrderByDescending(record => record.CreatedAt)
                    .Select(record => (Record: record, Note: DetailValue(ParseDetails(record.Details), "Observation", "Notes")))
                    .Where(item => !string.IsNullOrWhiteSpace(item.Note) && item.Note != "—")
                    .Take(6);
                foreach (var item in latestNotes)
                {
                    var notePreview = item.Note.Length > 90 ? item.Note[..87] + "..." : item.Note;
                    var rowIndex = parentNotesGrid.Rows.Add(item.Record.Name, item.Record.CreatedAt.ToString("MMM d"), notePreview);
                    parentNotesGrid.Rows[rowIndex].Tag = item.Record.Id;
                    parentNotesGrid.Rows[rowIndex].Cells[2].ToolTipText = item.Note;
                }
                if (parentNotesGrid.Rows.Count == 0)
                    parentNotesGrid.Rows.Add("—", "—", "No progress notes yet");
            }
        }
    }

    private static bool IsPendingStatus(string status) =>
        status.Equals("Pending", StringComparison.OrdinalIgnoreCase) ||
        status.Equals("In Review", StringComparison.OrdinalIgnoreCase) ||
        status.Equals("Requested", StringComparison.OrdinalIgnoreCase) ||
        status.Equals("Submitted", StringComparison.OrdinalIgnoreCase);

    private static List<(LearnEaseRecord Record, DateTime StartsAt)> GetUpcomingSessions(IEnumerable<LearnEaseRecord> sessions) => sessions
        .Select(record => (Record: record, HasDate: TryGetSessionDateTime(record, out var date), StartsAt: date))
        .Where(item => item.HasDate &&
            (item.StartsAt >= DateTime.Now || item.StartsAt.Date == DateTime.Today && item.StartsAt.TimeOfDay == TimeSpan.Zero) &&
            !item.Record.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) &&
            !item.Record.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) &&
            !item.Record.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
        .OrderBy(item => item.StartsAt)
        .Select(item => (item.Record, item.StartsAt))
        .ToList();

    private static bool TryGetSessionDateTime(LearnEaseRecord record, out DateTime startsAt)
    {
        var details = ParseDetails(record.Details);
        var dateText = DetailValue(details, "StartsAt", "Date");
        if (dateText == "—")
            dateText = record.Details.Split('•', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        if (!DateTime.TryParse(dateText, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.AllowWhiteSpaces, out startsAt) &&
            !DateTime.TryParse(dateText, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AllowWhiteSpaces, out startsAt))
            return false;

        var timeText = DetailValue(details, "Time");
        if (timeText != "—" && DateTime.TryParse(timeText, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.AllowWhiteSpaces, out var time))
            startsAt = startsAt.Date.Add(time.TimeOfDay);
        return true;
    }

    private static string SessionTherapist(LearnEaseRecord record) =>
        DetailValue(ParseDetails(record.Details), "Therapist", "Teacher");

    private static string SessionTime(LearnEaseRecord record, DateTime startsAt)
    {
        var time = DetailValue(ParseDetails(record.Details), "Time");
        return time == "—" ? (startsAt.TimeOfDay == TimeSpan.Zero ? "Time not set" : startsAt.ToString("h:mm tt")) : time;
    }

    private static List<(string Goal, decimal Achievement, DateTime CreatedAt)> GetLatestGoalAchievements(IEnumerable<LearnEaseRecord> records) => records
        .Select(record => (Record: record, Goal: DetailValue(ParseDetails(record.Details), "Goal"), Achievement: ParseAchievement(record)))
        .Where(item => item.Goal != "—" && item.Achievement.HasValue)
        .GroupBy(item => item.Goal, StringComparer.OrdinalIgnoreCase)
        .Select(group => group.OrderByDescending(item => item.Record.CreatedAt).First())
        .Select(item => (item.Goal, item.Achievement!.Value, item.Record.CreatedAt))
        .OrderByDescending(item => item.CreatedAt)
        .ToList();

    private static decimal? ParseAchievement(LearnEaseRecord record)
    {
        var value = DetailValue(ParseDetails(record.Details), "Achievement").TrimEnd('%').Trim();
        return decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var achievement)
            ? Math.Clamp(achievement, 0m, 100m)
            : null;
    }

    private static void RefreshProgressAreas(Form form, IEnumerable<LearnEaseRecord> records)
    {
        var latestGoals = GetLatestGoalAchievements(records).Take(3).ToList();
        var goalLabels = new[] { "label30", "label32", "label31" };
        var achievementLabels = new[] { "label37", "label36", "label35" };
        for (var index = 0; index < goalLabels.Length; index++)
        {
            if (index >= latestGoals.Count)
            {
                SetControlText(form, goalLabels[index], "• No goal recorded");
                SetControlText(form, achievementLabels[index], "—");
                if (FindControl(form, $"guna2ProgressBar{index + 1}") is Guna.UI2.WinForms.Guna2ProgressBar emptyBar)
                    emptyBar.Value = 0;
                continue;
            }

            var goal = latestGoals[index];
            var value = (int)Math.Round(goal.Achievement);
            SetControlText(form, goalLabels[index], $"• {goal.Goal}");
            SetControlText(form, achievementLabels[index], $"{value}%");
            if (FindControl(form, $"guna2ProgressBar{index + 1}") is Guna.UI2.WinForms.Guna2ProgressBar bar)
                bar.Value = value;
        }
    }

    private static void RefreshTeacherUpcomingSessions(Form form, IReadOnlyList<(LearnEaseRecord Record, DateTime StartsAt)> sessions)
    {
        var cards = new (string Day, string Month, string Status, string Time, string Learner, string Program)[]
        {
            ("label53", "label54", "label55", "label56", "label57", "label58"),
            ("label40", "label41", "label49", "label50", "label51", "label52"),
            ("label64", "label65", "label45", "label44", "label43", "label42")
        };
        for (var index = 0; index < cards.Length; index++)
        {
            var card = cards[index];
            if (index >= sessions.Count)
            {
                SetControlText(form, card.Day, "—");
                SetControlText(form, card.Month, "");
                SetControlText(form, card.Status, "");
                SetControlText(form, card.Time, "");
                SetControlText(form, card.Learner, "No upcoming session");
                SetControlText(form, card.Program, "");
                continue;
            }

            var session = sessions[index];
            SetControlText(form, card.Day, session.StartsAt.Day.ToString());
            SetControlText(form, card.Month, session.StartsAt.ToString("MMM"));
            SetControlText(form, card.Status, session.Record.Status);
            SetControlText(form, card.Time, SessionTime(session.Record, session.StartsAt));
            SetControlText(form, card.Learner, SessionLearnerName(session.Record));
            SetControlText(form, card.Program, DetailValue(ParseDetails(session.Record.Details), "Program"));
        }
    }

    private static void RefreshParentUpcomingSession(Form form, (LearnEaseRecord Record, DateTime StartsAt) session)
    {
        if (session.Record == null)
        {
            SetControlText(form, "label8", "—");
            SetControlText(form, "label12", "No upcoming session");
            SetControlText(form, "label64", "—");
            SetControlText(form, "label65", "");
            SetControlText(form, "label45", "");
            SetControlText(form, "label44", "");
            SetControlText(form, "label43", "No upcoming session");
            SetControlText(form, "label42", "");
            return;
        }

        var sessionDate = session.StartsAt;
        var record = session.Record;
        var therapist = SessionTherapist(record);
        var program = DetailValue(ParseDetails(record.Details), "Program");
        var time = SessionTime(record, sessionDate);
        SetControlText(form, "label8", sessionDate.ToString("MMM d"));
        SetControlText(form, "label12", $"{time} - {therapist}");
        SetControlText(form, "label64", sessionDate.Day.ToString());
        SetControlText(form, "label65", sessionDate.ToString("MMM"));
        SetControlText(form, "label45", record.Status);
        SetControlText(form, "label44", time);
        SetControlText(form, "label43", therapist == "—" ? "Therapist not assigned" : therapist);
        SetControlText(form, "label42", program == "—" ? "" : program);
    }

    private static decimal ParsePaymentAmount(LearnEaseRecord record)
    {
        var details = ParseDetails(record.Details);
        var amountText = DetailValue(details, "Amount");
        if (amountText != "—" && decimal.TryParse(amountText.Replace("₱", "").Replace("PHP", "", StringComparison.OrdinalIgnoreCase).Replace(",", "").Trim(),
            System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsedAmount)) return parsedAmount;
        var match = System.Text.RegularExpressions.Regex.Match(record.Details, @"(?:₱|PHP\s*)\s*[\d,]+(?:\.\d{1,2})?");
        var numericText = match.Value.Replace("₱", "", StringComparison.Ordinal).Replace("PHP", "", StringComparison.OrdinalIgnoreCase).Replace(",", "").Trim();
        return decimal.TryParse(numericText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out parsedAmount) ? parsedAmount : 0m;
    }

    private static void RefreshPaymentGrid(Form form, DataGridView grid, string query)
    {
        var invoices = AppServices.GetRecords("Payments");
        var unpaid = invoices.Where(record => record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) ||
            record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)).ToList();
        var submitted = invoices.Where(record => record.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase)).ToList();
        var paid = invoices.Where(record => record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)).ToList();

        if (form is ParentBilling)
        {
            SetControlText(form, "label14", $"₱{unpaid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label13", $"{unpaid.Count} unpaid invoice{(unpaid.Count == 1 ? "" : "s")}");
            SetControlText(form, "label7", submitted.Count.ToString());
            SetControlText(form, "label6", "Awaiting admin verification");
            SetControlText(form, "label16", $"₱{paid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label12", $"{paid.Count} paid invoice{(paid.Count == 1 ? "" : "s")}");
        }
        else
        {
            SetControlText(form, "lblInvoicesAwaitingPayment", $"₱{unpaid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label13", $"{unpaid.Count} unpaid invoice{(unpaid.Count == 1 ? "" : "s")}");
            SetControlText(form, "lblAwaitingLocalVerification", submitted.Count.ToString());
            SetControlText(form, "label6", "References awaiting verification");
            SetControlText(form, "lblVerifiedPaymentRecords", $"₱{paid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label12", $"{paid.Count} paid invoice{(paid.Count == 1 ? "" : "s")}");
        }

        var selectedStatus = FindControl(form, "guna2ComboBox2") is ComboBox statusFilter
            ? statusFilter.SelectedItem?.ToString() ?? "All statuses"
            : "All statuses";
        IEnumerable<LearnEaseRecord> visibleInvoices = invoices;
        if (FindControl(form, "guna2ComboBox1") is ComboBox schoolYearFilter &&
            schoolYearFilter.SelectedItem?.ToString() is string schoolYear)
        {
            var yearText = schoolYear.Replace("School year ", "", StringComparison.OrdinalIgnoreCase).Split('-')[0];
            if (int.TryParse(yearText, out var startYear))
            {
                var start = new DateTime(startYear, 8, 1);
                var end = start.AddYears(1);
                visibleInvoices = visibleInvoices.Where(record => record.CreatedAt >= start && record.CreatedAt < end);
            }
        }
        if (!selectedStatus.Equals("All statuses", StringComparison.OrdinalIgnoreCase))
            visibleInvoices = visibleInvoices.Where(record => record.Status.Equals(selectedStatus, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(query))
            visibleInvoices = visibleInvoices.Where(record => record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase));

        grid.Rows.Clear();
        foreach (var invoice in visibleInvoices.OrderByDescending(record => record.CreatedAt))
        {
            var details = ParseDetails(invoice.Details);
            var descriptionParts = new[]
            {
                DetailValue(details, "Learner", "Student"),
                DetailValue(details, "Program", "Program name"),
                DetailValue(details, "Description"),
                DetailValue(details, "Reference") == "—" ? "" : $"Reference: {DetailValue(details, "Reference")}" 
            }.Where(value => !string.IsNullOrWhiteSpace(value) && value != "—");
            var action = form is ParentBilling
                ? invoice.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) || invoice.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)
                    ? "Submit reference" : "—"
                : invoice.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                    ? "Review"
                    : invoice.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) || invoice.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)
                        ? "Mark paid" : "—";
            var values = grid.Columns.Cast<DataGridViewColumn>().Select(column => column.Name.ToLowerInvariant() switch
            {
                "invoice" => invoice.Name,
                "description" => string.Join(" · ", descriptionParts),
                "amount" => ParsePaymentAmount(invoice) > 0m ? $"₱{ParsePaymentAmount(invoice):N2}" : "—",
                "status" => invoice.Status,
                "action" => action,
                _ => ""
            }).ToArray();
            var rowIndex = grid.Rows.Add(values);
            grid.Rows[rowIndex].Tag = invoice.Id;
        }
    }

    private static string LearnerProgram(LearnEaseRecord record)
    {
        var details = ParseDetails(record.Details);
        var program = DetailValue(details, "Program", "Program name");
        if (program != "—") return program;
        var parts = record.Details.Split('•', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 ? parts[^1] : "";
    }

    private static void RefreshRecordGrids(Form form)
    {
        foreach (var grid in Descendants(form).OfType<DataGridView>())
        {
            var module = form is AdminLearners or Teacher_sLearners ? "Learners"
                : form is ParentEnrollment ? "Enrollment"
                : form is AdminReports ? "Reports"
                : form is AdminTeam ? "Team"
                : form is ParentDocument ? "Documents"
                : grid.Name.Contains("Payment", StringComparison.OrdinalIgnoreCase) || grid.Name.Contains("Billing", StringComparison.OrdinalIgnoreCase) ? "Payments"
                : grid.Name.Contains("Session", StringComparison.OrdinalIgnoreCase) ? "Sessions"
                : null;
            if (module == null) continue;

            grid.Rows.Clear();
            var query = FindControl(form, "guna2TextBox1")?.Text.Trim() ??
                Descendants(form).FirstOrDefault(control => control.Name.StartsWith("Search", StringComparison.OrdinalIgnoreCase))?.Text.Trim() ?? "";
            if (module == "Payments")
            {
                RefreshPaymentGrid(form, grid, query);
                continue;
            }
            if (module == "Learners")
            {
                IEnumerable<LearnEaseRecord> learnerRecords = AppServices.GetRecords("Learners");
                var selectedLearnerStatus = FindControl(form, "guna2ComboBox2") is ComboBox learnerStatusFilter
                    ? learnerStatusFilter.SelectedItem?.ToString() ?? "All statuses"
                    : "All statuses";
                if (!selectedLearnerStatus.Equals("All statuses", StringComparison.OrdinalIgnoreCase))
                    learnerRecords = selectedLearnerStatus.Equals("Confirmed / Enrolled", StringComparison.OrdinalIgnoreCase)
                        ? learnerRecords.Where(record => record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                            record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToList()
                        : learnerRecords.Where(record => record.Status.Equals(selectedLearnerStatus, StringComparison.OrdinalIgnoreCase)).ToList();
                if (!string.IsNullOrWhiteSpace(query))
                    learnerRecords = learnerRecords.Where(record => record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

                var allLearners = AppServices.GetRecords("Learners");
                if (form is AdminLearners)
                {
                    SetControlText(form, "label34", "Enrollment pipeline");
                    SetControlText(form, "lblNumIncomplete", allLearners.Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "lblNumInReview", allLearners.Count(record => record.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "lblNumOfChangesRequested", allLearners.Count(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "lblNumOfConfirmed", allLearners.Count(record => record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                        record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToString());
                }
                else
                {
                    SetControlText(form, "label17", allLearners.Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label16", allLearners.Count(record => record.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label20", allLearners.Count(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label22", allLearners.Count(record => record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                        record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToString());
                }

                foreach (var record in learnerRecords.OrderByDescending(record => record.CreatedAt))
                {
                    var details = ParseDetails(record.Details);
                    var values = grid.Columns.Cast<DataGridViewColumn>().Select(column => column.Name.ToLowerInvariant() switch
                    {
                        "learnid" => record.Id,
                        "stufname" => record.Name,
                        "stu" => record.Name,
                        "age" => DetailValue(details, "Age"),
                        "gender" or "program" or "prgrm" => DetailValue(details, "Program", "Program name"),
                        "timee" or "guardian" => DetailValue(details, "Guardian", "Parent", "Guardian name"),
                        "tcher" => DetailValue(details, "Teacher", "Therapist"),
                        "regdate" => record.CreatedAt.ToString("d"),
                        "datagridviewtextboxcolumn2" or "status" => record.Status,
                        "percentage" => LatestLearnerProgress(record.Name),
                        "action" => "View progress",
                        "contact" => DetailValue(details, "Contact", "Phone"),
                        "supportneeds" => DetailValue(details, "Support needs", "Support"),
                        _ => ""
                    }).ToArray();
                    var rowIndex = grid.Rows.Add(values);
                    grid.Rows[rowIndex].Tag = record.Id;
                }
                continue;
            }

            if (module == "Enrollment")
            {
                var enrollmentRecords = AppServices.GetRecords("Enrollment");
                var selectedEnrollmentStatus = FindControl(form, "guna2ComboBox2") is ComboBox enrollmentStatusFilter
                    ? enrollmentStatusFilter.SelectedItem?.ToString() ?? "All statuses"
                    : "All statuses";
                if (!selectedEnrollmentStatus.Equals("All statuses", StringComparison.OrdinalIgnoreCase))
                    enrollmentRecords = selectedEnrollmentStatus.Equals("Confirmed / Enrolled", StringComparison.OrdinalIgnoreCase)
                        ? enrollmentRecords.Where(record => record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                            record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToList()
                        : enrollmentRecords.Where(record => record.Status.Equals(selectedEnrollmentStatus, StringComparison.OrdinalIgnoreCase)).ToList();
                if (!string.IsNullOrWhiteSpace(query))
                    enrollmentRecords = enrollmentRecords.Where(record => record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

                SetControlText(form, "label8", "INCOMPLETE");
                SetControlText(form, "label14", "CHANGES REQUESTED");
                SetControlText(form, "label16", "IN REVIEW");
                SetControlText(form, "label18", "CONFIRMED / ENROLLED");
                SetControlText(form, "label12", AppServices.GetRecords("Enrollment").Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)).ToString());
                SetControlText(form, "label13", AppServices.GetRecords("Enrollment").Count(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase)).ToString());
                SetControlText(form, "label15", AppServices.GetRecords("Enrollment").Count(record => IsPendingStatus(record.Status)).ToString());
                SetControlText(form, "label17", AppServices.GetRecords("Enrollment").Count(record => record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToString());

                foreach (var record in enrollmentRecords.OrderByDescending(record => record.CreatedAt))
                {
                    var details = ParseDetails(record.Details);
                    var values = grid.Columns.Cast<DataGridViewColumn>().Select(column => column.Name.ToLowerInvariant() switch
                    {
                        "studentname" => record.Name,
                        "age" => DetailValue(details, "Age"),
                        "subject" => DetailValue(details, "Program", "Program name"),
                        "progresspercentage" => record.CreatedAt.ToString("d"),
                        "enrollmentstatus" => record.Status,
                        "reviewrecordactionbutton" => "View record",
                        _ => ""
                    }).ToArray();
                    var rowIndex = grid.Rows.Add(values);
                    grid.Rows[rowIndex].Tag = record.Id;
                }
                continue;
            }

            if (module == "Reports")
            {
                foreach (var summary in BuildPaymentSummary())
                    grid.Rows.Add(summary.Learner, $"₱{summary.Paid:N2}", $"₱{summary.Balance:N2}");
                continue;
            }

            if (module == "Team")
            {
                var teamRecords = AppServices.GetRecords("Team");
                var selectedRole = FindControl(form, "guna2ComboBox2") is ComboBox roleFilter
                    ? roleFilter.SelectedItem?.ToString() ?? "All roles"
                    : "All roles";
                var users = AppServices.GetUsers().Where(user =>
                    (selectedRole.Equals("All roles", StringComparison.OrdinalIgnoreCase) || user.Role.Equals(selectedRole, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrWhiteSpace(query) || user.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                     user.Email.Contains(query, StringComparison.OrdinalIgnoreCase) || user.Role.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
                for (var index = 0; index < users.Length; index++)
                {
                    var user = users[index];
                    var teamRecord = teamRecords.FirstOrDefault(record => record.Details.Contains(user.Email, StringComparison.OrdinalIgnoreCase));
                    var values = grid.Columns.Cast<DataGridViewColumn>().Select(column => column.Name.ToLowerInvariant() switch
                    {
                        "userid" => (index + 1).ToString(),
                        "fname" => user.FullName,
                        "emailadd" => user.Email,
                        "program" => "—",
                        "role" => user.Role,
                        "status" => teamRecord?.Status ?? "Active",
                        _ => ""
                    }).ToArray();
                    var rowIndex = grid.Rows.Add(values);
                    grid.Rows[rowIndex].Tag = user.Email;
                }
                continue;
            }

            IEnumerable<LearnEaseRecord> records = AppServices.GetRecords(module);
            var selectedLearner = Descendants(form).FirstOrDefault(IsLearnerDropdown)?.Tag as string;
            if (module == "Sessions" && !string.IsNullOrWhiteSpace(selectedLearner))
                records = records.Where(record => SessionLearnerName(record).Equals(selectedLearner, StringComparison.OrdinalIgnoreCase));
            if (module == "Documents" && !string.IsNullOrWhiteSpace(selectedLearner))
                records = records.Where(record => DetailValue(ParseDetails(record.Details), "Learner").Equals(selectedLearner, StringComparison.OrdinalIgnoreCase));
            if (module == "Sessions" && FindControl(form, "guna2ComboBox2") is ComboBox statusFilter &&
                statusFilter.SelectedItem?.ToString() is string selectedStatus &&
                !selectedStatus.Equals("All statuses", StringComparison.OrdinalIgnoreCase))
                records = records.Where(record => record.Status.Equals(selectedStatus, StringComparison.OrdinalIgnoreCase));
            if (module == "Documents")
            {
                if (FindControl(form, "guna2ComboBox2") is ComboBox documentTypeFilter &&
                    documentTypeFilter.SelectedItem?.ToString() is string selectedType &&
                    !selectedType.Equals("All document types", StringComparison.OrdinalIgnoreCase))
                    records = records.Where(record => DetailValue(ParseDetails(record.Details), "Type", "Document Type").Equals(selectedType, StringComparison.OrdinalIgnoreCase));

                if (FindControl(form, "guna2ComboBox1") is ComboBox schoolYearFilter && schoolYearFilter.SelectedItem?.ToString() is string schoolYear)
                {
                    var yearText = schoolYear.Replace("School year ", "", StringComparison.OrdinalIgnoreCase).Split('-')[0];
                    if (int.TryParse(yearText, out var startYear))
                    {
                        var start = new DateTime(startYear, 8, 1);
                        var end = start.AddYears(1);
                        records = records.Where(record => record.CreatedAt >= start && record.CreatedAt < end);
                    }
                }
            }
            if ((module is "Sessions" or "Documents") && !string.IsNullOrWhiteSpace(query))
                records = records.Where(record => record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase));

            foreach (var record in records)
            {
                var detailValues = ParseDetails(record.Details);
                var legacySessionParts = record.Details.Split('•', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var amount = System.Text.RegularExpressions.Regex.Match(record.Details, @"(?:₱|PHP\s*)\s*[\d,]+(?:\.\d{1,2})?").Value;
                var sessionStartsAt = DateTime.MinValue;
                var hasSessionDate = module == "Sessions" && TryGetSessionDateTime(record, out sessionStartsAt);
                var values = grid.Columns.Cast<DataGridViewColumn>().Select(column => column.Name.ToLowerInvariant() switch
                {
                    "invoice" => record.Name,
                    "description" => record.Details,
                    "amount" => string.IsNullOrWhiteSpace(amount) ? "—" : amount,
                    "action" => grid.Name.Equals("dgvParentBilling", StringComparison.OrdinalIgnoreCase) && record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) ? "Submit reference" : "—",
                    "program" => DetailValue(detailValues, "Program", "Program name"),
                    "teacher" => DetailValue(detailValues, "Therapist", "Teacher"),
                    "student" => SessionLearnerName(record),
                    "date" => hasSessionDate ? sessionStartsAt.ToString("d") : DetailValueOrFallback(detailValues, legacySessionParts.Length > 0 ? legacySessionParts[0] : "—", "Date"),
                    "time" => hasSessionDate ? SessionTime(record, sessionStartsAt) : DetailValueOrFallback(detailValues, legacySessionParts.Length > 1 ? legacySessionParts[1] : "—", "Time"),
                    "prgrm" => module == "Documents"
                        ? DetailValueOrFallback(detailValues, record.Name, "Type", "Document Type")
                        : DetailValue(detailValues, "Program", "Program name"),
                    "tcher" => DetailValue(detailValues, "Therapist", "Teacher"),
                    "stu" => SessionLearnerName(record),
                    "datee" => module == "Documents" ? record.CreatedAt.ToString("d") : hasSessionDate ? sessionStartsAt.ToString("d") : "—",
                    "timee" => module == "Documents" ? record.CreatedAt.ToString("t") : hasSessionDate ? SessionTime(record, sessionStartsAt) : "—",
                    "status" or "datagridviewtextboxcolumn2" => record.Status,
                    _ => ""
                }).ToArray();
                var rowIndex = grid.Rows.Add(values);
                grid.Rows[rowIndex].Tag = record.Id;
            }
        }
    }

    private static void WireEnrollmentStatusCard(Form form, string panelName, string labelName, string status)
    {
        if (FindControl(form, panelName) is not Control card) return;
        SetControlText(form, labelName, status.ToUpperInvariant());
        foreach (var control in Descendants(card).Prepend(card))
        {
            control.Cursor = Cursors.Hand;
            control.Click += (_, _) =>
            {
                if (FindControl(form, "guna2ComboBox2") is ComboBox filter && filter.Items.Contains(status))
                    filter.SelectedItem = status;
            };
        }
    }

    private static string LatestLearnerProgress(string learnerName)
    {
        var goals = GetLatestGoalAchievements(AppServices.GetRecords("Progress")
            .Where(record => record.Name.Equals(learnerName, StringComparison.OrdinalIgnoreCase)));
        return goals.Count == 0 ? "—" : $"{Math.Round(goals.Average(goal => goal.Achievement), MidpointRounding.AwayFromZero):0}%";
    }

    private static void ViewLearnerProgress(DataGridView grid, int rowIndex)
    {
        if (grid.Rows[rowIndex].Tag is not string recordId) return;
        var learner = AppServices.GetRecords("Learners").FirstOrDefault(record => record.Id == recordId);
        if (learner == null) return;

        var details = ParseDetails(learner.Details);
        var entries = AppServices.GetRecords("Progress")
            .Where(record => record.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.CreatedAt)
            .Take(8)
            .Select(record =>
            {
                var progressDetails = ParseDetails(record.Details);
                return $"{record.CreatedAt:g} — {DetailValue(progressDetails, "Goal")}: {DetailValue(progressDetails, "Achievement")}\n{DetailValue(progressDetails, "Observation")}";
            })
            .ToArray();
        var recentProgress = entries.Length == 0 ? "No progress entries have been recorded." : string.Join(Environment.NewLine + Environment.NewLine, entries);
        MessageBox.Show(
            $"Learner: {learner.Name}\nAge: {DetailValue(details, "Age")}\nProgram: {DetailValue(details, "Program", "Program name")}\nStatus: {learner.Status}\n\nRecent progress\n{recentProgress}",
            "Learner progress", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void ViewEnrollmentDetails(DataGridView grid, int rowIndex)
    {
        if (grid.Rows[rowIndex].Tag is not string recordId) return;
        var enrollment = AppServices.GetRecords("Enrollment").FirstOrDefault(record => record.Id == recordId);
        if (enrollment == null) return;

        var details = ParseDetails(enrollment.Details);
        MessageBox.Show(
            $"Learner: {enrollment.Name}\nAge: {DetailValue(details, "Age")}\nProgram: {DetailValue(details, "Program", "Program name")}\nGuardian: {DetailValue(details, "Guardian", "Parent")}\nContact: {DetailValue(details, "Contact", "Phone")}\nStatus: {enrollment.Status}\nSubmitted: {enrollment.CreatedAt:g}\n\nSupport needs: {DetailValue(details, "Support needs", "Support")}",
            "Enrollment application", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static IReadOnlyList<(string Learner, decimal Paid, decimal Balance)> BuildPaymentSummary()
    {
        var payments = AppServices.GetRecords("Payments");
        var groups = payments.GroupBy(record =>
        {
            var learner = DetailValue(ParseDetails(record.Details), "Learner", "Student");
            return learner == "—" ? "Unassigned" : learner;
        }, StringComparer.OrdinalIgnoreCase);

        return groups.OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => (
                Learner: group.Key,
                Paid: group.Where(record => record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)).Sum(ParsePaymentAmount),
                Balance: group.Where(record => record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) ||
                    record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)).Sum(ParsePaymentAmount)))
            .ToList();
    }

    private static void ExportReportSummary()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "CSV file (*.csv)|*.csv",
            FileName = $"LearnEase_Report_Summary_{DateTime.Now:yyyyMMdd}.csv"
        };
        if (dialog.ShowDialog() != DialogResult.OK) return;

        var csv = new StringBuilder("Learner,Paid Amount,Balance\r\n");
        foreach (var row in BuildPaymentSummary())
            csv.AppendLine(string.Join(",", new[] { row.Learner, row.Paid.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
                row.Balance.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) }.Select(value => "\"" + value.Replace("\"", "\"\"") + "\"")));
        File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));
        MessageBox.Show("The report summary was exported.", "LearnEase", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public static void ViewDocumentDetails(Form form, DataGridView grid, int rowIndex = -1)
    {
        if (rowIndex < 0)
            rowIndex = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Index : grid.CurrentCell?.RowIndex ?? -1;
        if (rowIndex < 0 || rowIndex >= grid.Rows.Count || grid.Rows[rowIndex].Tag is not string recordId)
        {
            MessageBox.Show("Select a saved document first.", "Document details", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var record = AppServices.GetRecords("Documents").FirstOrDefault(item => item.Id == recordId);
        if (record == null)
        {
            MessageBox.Show("The selected document is no longer available.", "Document details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var details = ParseDetails(record.Details);
        var filePath = DetailValue(details, "File");
        var message = $"Document: {record.Name}\nType: {DetailValue(details, "Type", "Document Type")}\nLearner: {DetailValue(details, "Learner")}\nUploaded: {record.CreatedAt:g}\nStatus: {record.Status}\nFile: {filePath}";
        if (!File.Exists(filePath) || MessageBox.Show(message + "\n\nOpen this file?", "Document details", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
        {
            if (!File.Exists(filePath)) MessageBox.Show(message, "Document details", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show($"The document could not be opened: {ex.Message}", "Unable to open document", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    internal static Dictionary<string, string> ParseDetails(string details) => details
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(part => part.Split(':', 2))
        .Where(pair => pair.Length == 2)
        .GroupBy(pair => pair[0].Trim(), StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.Last()[1].Trim(), StringComparer.OrdinalIgnoreCase);

    internal static string DetailValue(IReadOnlyDictionary<string, string> details, params string[] keys)
    {
        foreach (var key in keys)
            if (details.TryGetValue(key, out var value)) return value;
        return "—";
    }

    private static string DetailValueOrFallback(IReadOnlyDictionary<string, string> details, string fallback, params string[] keys)
    {
        var value = DetailValue(details, keys);
        return value == "—" ? fallback : value;
    }

    private static string SessionLearnerName(LearnEaseRecord record)
    {
        var legacyParts = record.Details.Split('•', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var fallback = legacyParts.Length > 2 ? legacyParts[2] : record.Name;
        return DetailValueOrFallback(ParseDetails(record.Details), fallback, "Learner", "Student");
    }
}

internal sealed class RecordDialog : Form
{
    private readonly TextBox name = new() { Dock = DockStyle.Fill };
    private readonly TextBox details = new() { Dock = DockStyle.Fill, Multiline = true, Height = 80 };
    public string RecordName => name.Text.Trim();
    public string RecordDetails => details.Text.Trim();
    public RecordDialog(string nameHint, string detailsHint)
    {
        Text = "LearnEase — New record"; Width = 440; Height = 250; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.Controls.Add(new Label { Text = nameHint, AutoSize = true }, 0, 0); layout.Controls.Add(name, 0, 1); layout.Controls.Add(new Label { Text = detailsHint, AutoSize = true }, 0, 2); layout.Controls.Add(details, 0, 3);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, Width = 90 }; var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
        buttons.Controls.Add(save); buttons.Controls.Add(cancel); layout.Controls.Add(buttons, 0, 4); Controls.Add(layout); LearnEaseTheme.StyleDialog(this); AcceptButton = save; CancelButton = cancel;
    }
}

internal sealed class ProfileDialog : Form
{
    private readonly TextBox name = new() { Dock = DockStyle.Fill };
    private readonly TextBox email = new() { Dock = DockStyle.Fill };
    private readonly TextBox currentPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly TextBox newPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    public string FullName => name.Text.Trim(); public string Email => email.Text.Trim();
    public string CurrentPassword => currentPassword.Text; public string NewPassword => newPassword.Text;
    public ProfileDialog()
    {
        Text = "Edit Profile"; Width = 440; Height = 330; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        name.Text = AppServices.CurrentName; email.Text = AppServices.CurrentEmail;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        Add("Full name", name); Add("Email", email); Add("Current password", currentPassword); Add("New password (optional)", newPassword);
        var save = new Button { Text = "Save changes", Width = 110, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(save); buttons.Controls.Add(cancel); layout.Controls.Add(buttons, 1, 5); Controls.Add(layout); LearnEaseTheme.StyleDialog(this); AcceptButton = save; CancelButton = cancel;
        void Add(string label, Control control) { int row = layout.Controls.OfType<Control>().Count(c => c is Label); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); layout.Controls.Add(control, 1, row); }
    }
}

internal sealed class StaffDialog : Form
{
    private readonly TextBox fullName = new() { Dock = DockStyle.Fill };
    private readonly TextBox email = new() { Dock = DockStyle.Fill };
    private readonly TextBox password = new() { Dock = DockStyle.Fill };
    private readonly ComboBox role = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    public string FullName => fullName.Text.Trim(); public string Email => email.Text.Trim(); public string Password => password.Text; public string Role => role.Text;
    public StaffDialog()
    {
        Text = "Create staff account"; Width = 420; Height = 300; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
        role.Items.AddRange(new object[] { "Teacher", "Enrollment Officer", "Coordinator", "Admin" }); role.SelectedIndex = 0;
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 5 };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35)); p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        int nextRow = 0;
        Add("Full name", fullName); Add("Email", email); Add("Password", password); Add("Role", role);
        var save = new Button { Text = "Create", DialogResult = DialogResult.OK, Width = 90 }; var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill }; flow.Controls.Add(save); flow.Controls.Add(cancel); p.Controls.Add(flow, 1, 4); Controls.Add(p); LearnEaseTheme.StyleDialog(this); AcceptButton = save; CancelButton = cancel;
        void Add(string title, Control control) { int row = nextRow++; p.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); p.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); p.Controls.Add(control, 1, row); }
    }
}
