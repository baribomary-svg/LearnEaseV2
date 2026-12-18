using System.Text.Json;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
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
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutUntilUtc { get; set; }
}

internal sealed class LearnEaseNotification
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserEmail { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

internal sealed class LearnEaseAuditLog
{
    public long AuditLogId { get; set; }
    public string? ActorEmail { get; set; }
    public string Action { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string? EntityId { get; set; }
    public string Details { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

internal sealed record EnrollmentDocumentUpload(string Type, string FileName, byte[] Content);

internal sealed class LearnEaseDatabase
{
    public List<LearnEaseUser> Users { get; set; } = new();
    public List<LearnEaseRecord> Records { get; set; } = new();
    public List<LearnEaseNotification> Notifications { get; set; } = new();
    public List<LearnEaseAuditLog> AuditLogs { get; set; } = new();
}

internal static class AppServices
{
    private static readonly SqlLearnEaseStore Store;
    internal static IReadOnlyList<string> AllowedSessionTimes { get; } = Array.AsReadOnly(
        new[] { "9:00 AM", "10:00 AM", "11:00 AM", "1:00 PM", "2:00 PM", "3:00 PM", "4:00 PM" });
    private static LearnEaseDatabase _db;
    private static readonly string RememberedSessionPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LearnEase", "remembered-session.dat");

    static AppServices()
    {
        (Store, _db) = SqlLearnEaseStore.Connect();
    }

    private static class WindowsSessionProtection
    {
        private const uint UiForbidden = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int Length;
            public IntPtr Data;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        public static byte[] Protect(byte[] input) => Transform(input, true);
        public static byte[] Unprotect(byte[] input) => Transform(input, false);

        private static byte[] Transform(byte[] input, bool protect)
        {
            var inputMemory = Marshal.AllocHGlobal(input.Length);
            try
            {
                Marshal.Copy(input, 0, inputMemory, input.Length);
                var inputBlob = new DataBlob { Length = input.Length, Data = inputMemory };
                DataBlob outputBlob;
                var succeeded = protect
                    ? CryptProtectData(ref inputBlob, "LearnEase remembered session", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, out outputBlob)
                    : CryptUnprotectData(ref inputBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, out outputBlob);
                if (!succeeded) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());

                try
                {
                    var output = new byte[outputBlob.Length];
                    Marshal.Copy(outputBlob.Data, output, 0, output.Length);
                    return output;
                }
                finally
                {
                    if (outputBlob.Data != IntPtr.Zero) LocalFree(outputBlob.Data);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(inputMemory);
            }
        }
    }

    public static string CurrentRole { get; private set; } = "";
    public static string CurrentEmail { get; private set; } = "";
    public static string CurrentName { get; private set; } = "";
    public static string CurrentPhone => _db.Users.FirstOrDefault(user => user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))?.Phone ?? "";
    public static int UnreadNotificationCount => _db.Notifications.Count(n => n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) && !n.IsRead);

    internal static Dictionary<string, string> ParseDetails(string details) => PortalRuntime.ParseDetails(details);

    internal static string DetailValue(IReadOnlyDictionary<string, string> details, params string[] keys) =>
        PortalRuntime.DetailValue(details, keys);

    public static IReadOnlyList<LearnEaseNotification> GetNotifications() => _db.Notifications
        .Where(n => n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(n => n.CreatedAt).ToList();

    public static void AddNotification(string title, string message, string? email = null, string? module = null)
    {
        var target = string.IsNullOrWhiteSpace(email) ? CurrentEmail : email;
        if (string.IsNullOrWhiteSpace(target)) return;
        var notification = new LearnEaseNotification
        {
            UserEmail = target,
            Title = title,
            Message = AddNotificationModuleMarker(message, module ?? GuessNotificationModule(title, message))
        };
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

    private static void AddNotificationWithoutSaving(string title, string message, string email, string? module = null)
    {
        if (string.IsNullOrWhiteSpace(email)) return;
        _db.Notifications.Add(new LearnEaseNotification
        {
            UserEmail = email,
            Title = title,
            Message = AddNotificationModuleMarker(message, module ?? GuessNotificationModule(title, message))
        });
    }

    private static string AddNotificationModuleMarker(string message, string module)
    {
        if (string.IsNullOrWhiteSpace(module) || message.Contains("\n[Module:", StringComparison.OrdinalIgnoreCase)) return message;
        return $"{message}\n[Module: {module}]";
    }

    internal static string GuessNotificationModule(string title, string message)
    {
        var value = $"{title} {message}";
        if (value.Contains("enroll", StringComparison.OrdinalIgnoreCase)) return "Enrollment";
        if (value.Contains("program", StringComparison.OrdinalIgnoreCase)) return "Programs";
        if (value.Contains("session", StringComparison.OrdinalIgnoreCase) || value.Contains("schedule", StringComparison.OrdinalIgnoreCase)) return "Sessions";
        if (value.Contains("invoice", StringComparison.OrdinalIgnoreCase) || value.Contains("payment", StringComparison.OrdinalIgnoreCase)) return "Payments";
        if (value.Contains("progress", StringComparison.OrdinalIgnoreCase) || value.Contains("goal", StringComparison.OrdinalIgnoreCase)) return "Learning Progress";
        if (value.Contains("resource", StringComparison.OrdinalIgnoreCase) || value.Contains("guide", StringComparison.OrdinalIgnoreCase)) return "Resources";
        if (value.Contains("document", StringComparison.OrdinalIgnoreCase)) return "Documents";
        if (value.Contains("learner", StringComparison.OrdinalIgnoreCase)) return "Learners";
        if (value.Contains("team", StringComparison.OrdinalIgnoreCase) || value.Contains("staff", StringComparison.OrdinalIgnoreCase)) return "Team";
        if (value.Contains("message", StringComparison.OrdinalIgnoreCase) || value.Contains("announcement", StringComparison.OrdinalIgnoreCase)) return "Messages";
        return "";
    }

    private static string? AdminEmail => _db.Users.FirstOrDefault(user =>
        user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase))?.Email;

    public static void MarkNotificationRead(string id)
    {
        var item = _db.Notifications.FirstOrDefault(n => n.Id == id && n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (item == null || item.IsRead) return;
        item.IsRead = true;
        item.ReadAtUtc = DateTime.UtcNow;
        try
        {
            Save();
        }
        catch
        {
            item.IsRead = false;
            item.ReadAtUtc = null;
            throw;
        }
    }

    public static void MarkAllNotificationsRead()
    {
        var unread = _db.Notifications.Where(n => n.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) && !n.IsRead).ToList();
        if (unread.Count == 0) return;
        var readAt = DateTime.UtcNow;
        foreach (var item in unread)
        {
            item.IsRead = true;
            item.ReadAtUtc = readAt;
        }
        try
        {
            Save();
        }
        catch
        {
            foreach (var item in unread)
            {
                item.IsRead = false;
                item.ReadAtUtc = null;
            }
            throw;
        }
    }

    public static bool UpdateCurrentUser(string name, string email, string currentPassword, string newPassword, out string error)
    {
        var user = _db.Users.FirstOrDefault(u => u.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (user == null) { error = "The signed-in account could not be found."; return false; }
        name = name.Trim();
        email = email.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160 ||
            !System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") || email.Length > 254)
        { error = "Enter a full name (up to 160 characters) and a valid email address (up to 254 characters)."; return false; }
        if (_db.Users.Any(u => !ReferenceEquals(u, user) && u.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase))) { error = "That email is already used by another account."; return false; }
        if (!string.IsNullOrEmpty(newPassword) && !IsStrongResetPassword(newPassword, out error)) return false;
        if (!string.IsNullOrEmpty(newPassword) && !VerifyPassword(currentPassword, user.Password)) { error = "Your current password is incorrect."; return false; }
        var oldEmail = user.Email;
        var oldName = user.FullName;
        var oldPassword = user.Password;
        var oldPhone = user.Phone;
        var oldNotifications = _db.Notifications.Where(n => n.UserEmail.Equals(oldEmail, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
            (!email.Equals(oldEmail, StringComparison.OrdinalIgnoreCase) || !name.Equals(oldName, StringComparison.OrdinalIgnoreCase)) &&
            _db.Users.Any(account => account.Id != user.Id && account.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                account.FullName.Equals(oldName, StringComparison.OrdinalIgnoreCase)) &&
            _db.Records.Any(record => record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(record.Details), "TherapistEmail") == "—" &&
                DetailValue(ParseDetails(record.Details), "Therapist", "Teacher").Equals(oldName, StringComparison.OrdinalIgnoreCase)))
        { error = "This teacher shares a name with another account and has legacy sessions without a teacher ID. Ask an administrator to resolve those assignments before changing the name or email."; return false; }
        var oldRecords = _db.Records.Where(record =>
        {
            if (record.Owner.Equals(oldEmail, StringComparison.OrdinalIgnoreCase)) return true;
            var details = ParseDetails(record.Details);
            if (record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(details, "ToEmail").Equals(oldEmail, StringComparison.OrdinalIgnoreCase)) return true;
            if (record.Module.Equals("Team", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(details, "Email").Equals(oldEmail, StringComparison.OrdinalIgnoreCase)) return true;
            return user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                (DetailValue(details, "TherapistEmail").Equals(oldEmail, StringComparison.OrdinalIgnoreCase) ||
                 DetailValue(details, "TherapistEmail") == "—" &&
                 DetailValue(details, "Therapist", "Teacher").Equals(oldName, StringComparison.OrdinalIgnoreCase));
        }).ToArray();
        var oldRecordStates = oldRecords.ToDictionary(record => record, record => (record.Owner, record.Details, record.Name));
        var oldCurrentName = CurrentName;
        var oldCurrentEmail = CurrentEmail;
        user.FullName = name; user.Email = email;
        if (!string.IsNullOrEmpty(newPassword)) user.Password = HashPassword(newPassword);
        foreach (var notification in oldNotifications) notification.UserEmail = user.Email;
        foreach (var record in oldRecords)
        {
            if (record.Owner.Equals(oldEmail, StringComparison.OrdinalIgnoreCase)) record.Owner = user.Email;
            if (record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase))
                record.Details = record.Details.Replace($"ToEmail: {oldEmail}", $"ToEmail: {user.Email}", StringComparison.OrdinalIgnoreCase);
            else if (record.Module.Equals("Team", StringComparison.OrdinalIgnoreCase))
                record.Details = SetSessionDetail(record.Details, "Email", user.Email);
            else if (user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase))
            {
                record.Details = SetSessionDetail(record.Details, "Therapist", user.FullName);
                record.Details = SetSessionDetail(record.Details, "TherapistEmail", user.Email);
            }
        }
        CurrentName = user.FullName; CurrentEmail = user.Email;
        var auditLog = AddAuditLog("Profile updated", "User", user.Id.ToString("D"),
            $"Name: {oldName} -> {user.FullName}; Email: {oldEmail} -> {user.Email}; Password changed: {!string.IsNullOrEmpty(newPassword)}");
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
            user.Phone = oldPhone;
            foreach (var notification in oldNotifications) notification.UserEmail = oldEmail;
            foreach (var (record, state) in oldRecordStates)
            {
                record.Owner = state.Owner;
                record.Details = state.Details;
                record.Name = state.Name;
            }
            _db.AuditLogs.Remove(auditLog);
            CurrentName = oldCurrentName;
            CurrentEmail = oldCurrentEmail;
            throw;
        }
    }

    public static void UpdateUserAccount(Guid userId, string name, string email, string phone)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can edit user accounts.");

        name = name.Trim();
        email = email.Trim();
        phone = phone.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160)
            throw new ArgumentException("Enter the user's full name (up to 160 characters).", nameof(name));
        if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") || email.Length > 254)
            throw new ArgumentException("Enter a valid email address (up to 254 characters).", nameof(email));
        if (!string.IsNullOrWhiteSpace(phone) && !System.Text.RegularExpressions.Regex.IsMatch(phone, @"^09\d{9}$"))
            throw new ArgumentException("Enter an 11-digit mobile number starting with 09, or leave it blank.", nameof(phone));

        var user = _db.Users.FirstOrDefault(account => account.Id == userId);
        if (user == null) throw new InvalidOperationException("The selected account is no longer available.");
        if (_db.Users.Any(account => account.Id != userId && account.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("That email address is already used by another account.", nameof(email));
        if (user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
            !name.Equals(user.FullName, StringComparison.OrdinalIgnoreCase) &&
            _db.Users.Any(account => account.Id != userId && account.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                account.FullName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Teacher names must be unique so existing sessions remain assigned to the correct account.", nameof(name));
        if (user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
            (!name.Equals(user.FullName, StringComparison.OrdinalIgnoreCase) || !email.Equals(user.Email, StringComparison.OrdinalIgnoreCase)) &&
            _db.Users.Any(account => account.Id != userId && account.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                account.FullName.Equals(user.FullName, StringComparison.OrdinalIgnoreCase)) &&
            _db.Records.Any(record => record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(record.Details), "TherapistEmail") == "—" &&
                DetailValue(ParseDetails(record.Details), "Therapist", "Teacher").Equals(user.FullName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("This teacher shares a name with another account and has legacy sessions without a teacher ID. Update those session assignments before changing the name.");

        var previousEmail = user.Email;
        var previousName = user.FullName;
        var previousPhone = user.Phone;
        var isCurrentUser = previousEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase);
        var affectedNotifications = _db.Notifications.Where(notification =>
            notification.UserEmail.Equals(previousEmail, StringComparison.OrdinalIgnoreCase)).ToArray();
        var affectedRecords = _db.Records.Where(record =>
        {
            if (record.Owner.Equals(previousEmail, StringComparison.OrdinalIgnoreCase)) return true;
            var details = ParseDetails(record.Details);
            if (record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(details, "ToEmail").Equals(previousEmail, StringComparison.OrdinalIgnoreCase)) return true;
            if (record.Module.Equals("Team", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(details, "Email").Equals(previousEmail, StringComparison.OrdinalIgnoreCase)) return true;
            return user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                (DetailValue(details, "TherapistEmail").Equals(previousEmail, StringComparison.OrdinalIgnoreCase) ||
                 DetailValue(details, "TherapistEmail") == "—" &&
                 DetailValue(details, "Therapist", "Teacher").Equals(previousName, StringComparison.OrdinalIgnoreCase));
        }).ToArray();
        var previousRecordStates = affectedRecords.ToDictionary(record => record,
            record => (record.Owner, record.Details, record.Name));
        var previousCurrentName = CurrentName;
        var previousCurrentEmail = CurrentEmail;

        user.FullName = name;
        user.Email = email;
        user.Phone = phone;
        foreach (var notification in affectedNotifications) notification.UserEmail = email;
        foreach (var record in affectedRecords)
        {
            if (record.Owner.Equals(previousEmail, StringComparison.OrdinalIgnoreCase)) record.Owner = email;
            if (record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase))
                record.Details = record.Details.Replace($"ToEmail: {previousEmail}", $"ToEmail: {email}", StringComparison.OrdinalIgnoreCase);
            else if (record.Module.Equals("Team", StringComparison.OrdinalIgnoreCase))
                record.Details = SetSessionDetail(record.Details, "Email", email);
            else if (user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase))
            {
                record.Details = SetSessionDetail(record.Details, "Therapist", name);
                record.Details = SetSessionDetail(record.Details, "TherapistEmail", email);
            }
        }
        if (isCurrentUser)
        {
            CurrentName = name;
            CurrentEmail = email;
        }

        var auditLog = AddAuditLog("User account edited", "User", user.Id.ToString("D"),
            $"Name: {previousName} -> {name}; Email: {previousEmail} -> {email}; Mobile number updated.");

        try
        {
            Save();
        }
        catch
        {
            user.FullName = previousName;
            user.Email = previousEmail;
            user.Phone = previousPhone;
            foreach (var notification in affectedNotifications) notification.UserEmail = previousEmail;
            foreach (var (record, state) in previousRecordStates)
            {
                record.Owner = state.Owner;
                record.Details = state.Details;
                record.Name = state.Name;
            }
            _db.AuditLogs.Remove(auditLog);
            CurrentName = previousCurrentName;
            CurrentEmail = previousCurrentEmail;
            throw;
        }
    }

    public static void Logout()
    {
        if (File.Exists(RememberedSessionPath)) File.Delete(RememberedSessionPath);
        EndPortalSession();
    }

    public static void EndPortalSession() { CurrentRole = ""; CurrentEmail = ""; CurrentName = ""; }

    public static void SaveRememberedSession()
    {
        if (string.IsNullOrWhiteSpace(CurrentEmail) || string.IsNullOrWhiteSpace(CurrentRole))
            throw new InvalidOperationException("Sign in before saving a remembered session.");
        var data = JsonSerializer.SerializeToUtf8Bytes(new RememberedSession(CurrentEmail, CurrentRole));
        var protectedData = WindowsSessionProtection.Protect(data);
        var directory = Path.GetDirectoryName(RememberedSessionPath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(RememberedSessionPath, protectedData);
    }

    public static bool TryRestoreRememberedSession(out string role)
    {
        role = "";
        if (!File.Exists(RememberedSessionPath)) return false;
        try
        {
            var serialized = WindowsSessionProtection.Unprotect(File.ReadAllBytes(RememberedSessionPath));
            var remembered = JsonSerializer.Deserialize<RememberedSession>(serialized);
            if (remembered == null || string.IsNullOrWhiteSpace(remembered.Email) || string.IsNullOrWhiteSpace(remembered.Role))
            {
                File.Delete(RememberedSessionPath);
                return false;
            }

            ReloadFromDatabase();
            var user = _db.Users.FirstOrDefault(account =>
                account.Email.Equals(remembered.Email, StringComparison.OrdinalIgnoreCase) &&
                account.Role.Equals(remembered.Role, StringComparison.OrdinalIgnoreCase));
            if (user == null)
            {
                File.Delete(RememberedSessionPath);
                return false;
            }

            CurrentRole = user.Role;
            CurrentEmail = user.Email;
            CurrentName = user.FullName;
            role = user.Role;
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            File.Delete(RememberedSessionPath);
            return false;
        }
        catch (JsonException)
        {
            File.Delete(RememberedSessionPath);
            return false;
        }
    }

    private sealed record RememberedSession(string Email, string Role);

    private static LearnEaseRecord New(string module, string name, string details, string status, string owner) =>
        new() { Module = module, Name = name, Details = details, Status = status, Owner = owner };

    private static void Save() => Store.Save(_db);

    private static LearnEaseAuditLog AddAuditLog(string action, string entityName, string? entityId, string details)
    {
        var auditLog = new LearnEaseAuditLog
        {
            ActorEmail = string.IsNullOrWhiteSpace(CurrentEmail) ? null : CurrentEmail,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details.Length > 2000 ? details[..2000] : details
        };
        _db.AuditLogs.Add(auditLog);
        return auditLog;
    }

    public static IReadOnlyList<LearnEaseAuditLog> GetAuditLogs()
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can view audit history.");
        return _db.AuditLogs.OrderByDescending(log => log.CreatedAtUtc).Take(1000).ToArray();
    }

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
        if (!System.Text.RegularExpressions.Regex.IsMatch(normalizedPhone, @"^09\d{9}$"))
        {
            error = "Enter the registered 11-digit mobile number starting with 09.";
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
        if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256") return false;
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

    public static void InitializeDatabase()
    {
        ReloadFromDatabase();
        SeedBuiltInProgramFees();
    }

    private static string BuildProgramPricingDetails(ProgramCatalogEntry program) =>
        $"Minimum age: {program.MinimumAge}; Maximum age: {program.MaximumAge}; Fee: {program.Fee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Registration fee: {program.RegistrationFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Assessment fee: {program.AssessmentFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Materials fee: {program.MaterialsFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Description: {program.Description.Replace(";", ",")}; Fee basis: Demo estimate";

    internal static string BuildFeeBreakdown(ProgramCatalogEntry program) =>
        $"Program fee ₱{program.Fee:N2} · Registration ₱{program.RegistrationFee:N2} · Assessment ₱{program.AssessmentFee:N2} · Materials ₱{program.MaterialsFee:N2}";

    private static void SeedBuiltInProgramFees()
    {
        var addedRecords = new List<LearnEaseRecord>();
        var updatedRecords = new List<(LearnEaseRecord Record, string PreviousDetails)>();
        foreach (var program in ProgramCatalogController.BuiltInPrograms)
        {
            var record = _db.Records.FirstOrDefault(item => item.Module.Equals("Programs", StringComparison.OrdinalIgnoreCase) &&
                item.Name.Equals(program.Name, StringComparison.OrdinalIgnoreCase));
            if (record == null)
            {
                record = New("Programs", program.Name, BuildProgramPricingDetails(program), "Active", "");
                _db.Records.Add(record);
                addedRecords.Add(record);
                continue;
            }

            if (record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
                continue;
            var details = ParseDetails(record.Details);
            var changed = false;
            if (!decimal.TryParse(DetailValue(details, "Fee", "Program fee", "Fee amount"),
                    System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var currentFee) || currentFee <= 0m)
            {
                details["Fee"] = program.Fee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                changed = true;
            }
            foreach (var (key, value) in new[]
            {
                ("Registration fee", program.RegistrationFee),
                ("Assessment fee", program.AssessmentFee),
                ("Materials fee", program.MaterialsFee)
            })
            {
                if (!decimal.TryParse(DetailValue(details, key), System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture, out var currentCharge))
                {
                    details[key] = value.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                    changed = true;
                }
            }
            if (!details.ContainsKey("Minimum age")) { details["Minimum age"] = program.MinimumAge.ToString(System.Globalization.CultureInfo.InvariantCulture); changed = true; }
            if (!details.ContainsKey("Maximum age")) { details["Maximum age"] = program.MaximumAge.ToString(System.Globalization.CultureInfo.InvariantCulture); changed = true; }
            if (!details.ContainsKey("Description")) { details["Description"] = program.Description.Replace(";", ","); changed = true; }
            if (!details.ContainsKey("Fee basis")) { details["Fee basis"] = "Demo estimate"; changed = true; }
            if (!changed) continue;
            updatedRecords.Add((record, record.Details));
            record.Details = string.Join("; ", details.Select(pair => $"{pair.Key}: {pair.Value}"));
        }

        if (addedRecords.Count == 0 && updatedRecords.Count == 0) return;
        try { Save(); }
        catch
        {
            foreach (var record in addedRecords) _db.Records.Remove(record);
            foreach (var (record, previousDetails) in updatedRecords) record.Details = previousDetails;
            throw;
        }
    }

    public static void ReloadFromDatabase() => _db = Store.Reload();

    public static bool SignIn(string email, string password, string role, out string message)
    {
        const int maxFailedAttempts = 5;
        var lockoutMinutes = 15;
        ReloadFromDatabase();
        var user = _db.Users.FirstOrDefault(u => u.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)
            && u.Role.Equals(role, StringComparison.OrdinalIgnoreCase));
        if (user == null) { message = "The email, password, or selected workspace is incorrect."; return false; }

        var now = DateTime.UtcNow;
        if (user.LockoutUntilUtc.HasValue && user.LockoutUntilUtc.Value > now)
        {
            message = $"Too many failed sign-in attempts. Try again after {user.LockoutUntilUtc.Value.ToLocalTime():t}.";
            return false;
        }
        if (user.LockoutUntilUtc.HasValue && user.LockoutUntilUtc.Value <= now)
        {
            user.FailedLoginAttempts = 0;
            user.LockoutUntilUtc = null;
        }

        if (!VerifyPassword(password, user.Password))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= maxFailedAttempts)
                user.LockoutUntilUtc = now.AddMinutes(lockoutMinutes);
            Save();
            message = user.LockoutUntilUtc.HasValue
                ? $"Too many failed sign-in attempts. Try again after {user.LockoutUntilUtc.Value.ToLocalTime():t}."
                : "The email, password, or selected workspace is incorrect.";
            return false;
        }

        user.FailedLoginAttempts = 0;
        user.LockoutUntilUtc = null;
        Save();
        CurrentRole = user.Role; CurrentEmail = user.Email; CurrentName = user.FullName;
        message = "Welcome, " + user.FullName + "!"; return true;
    }

    public static IReadOnlyList<LearnEaseRecord> GetRecords(string module)
    {
        IEnumerable<LearnEaseRecord> rows = _db.Records.Where(record =>
            record.Module.Equals(module, StringComparison.OrdinalIgnoreCase) &&
            !record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase));
        if (CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            return rows.OrderByDescending(record => record.CreatedAt).ToList();

        if (module.Equals("Resources", StringComparison.OrdinalIgnoreCase))
            rows = rows.Where(record => record.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) ||
                record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
        else if (module.Equals("Programs", StringComparison.OrdinalIgnoreCase))
            rows = rows.Where(record => record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
        else if (CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
            rows = rows.Where(record => !string.IsNullOrWhiteSpace(record.Owner) &&
                record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        else if (CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
        {
            if (module.Equals("Sessions", StringComparison.OrdinalIgnoreCase))
            {
                var currentTeacher = _db.Users.FirstOrDefault(user => user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
                    user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase));
                rows = currentTeacher == null ? Array.Empty<LearnEaseRecord>() : rows.Where(record => IsSessionAssignedToTeacher(record, currentTeacher));
            }
            else if (module.Equals("Learners", StringComparison.OrdinalIgnoreCase))
            {
                var assignedLearnerIds = GetTeacherAssignedLearners().Select(record => record.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                rows = rows.Where(record => assignedLearnerIds.Contains(record.Id));
            }
            else if (module.Equals("Progress", StringComparison.OrdinalIgnoreCase))
            {
                var assignedLearners = GetTeacherAssignedLearners();
                var assignedLearnerIds = assignedLearners.Select(record => record.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var assignedLearnerKeys = assignedLearners.Select(record => $"{record.Owner}\u001f{record.Name}")
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                rows = rows.Where(record =>
                {
                    var learnerId = DetailValue(ParseDetails(record.Details), "LearnerId");
                    return learnerId != "—"
                        ? assignedLearnerIds.Contains(learnerId)
                        : assignedLearnerKeys.Contains($"{record.Owner}\u001f{record.Name}");
                });
            }
            else if (module.Equals("Messages", StringComparison.OrdinalIgnoreCase))
                rows = rows.Where(record => record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) ||
                    MessageRecipient(record.Details).Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
            else
                return Array.Empty<LearnEaseRecord>();
        }
        else
            return Array.Empty<LearnEaseRecord>();

        return rows.OrderByDescending(record => record.CreatedAt).ToList();
    }

    public static IReadOnlyList<LearnEaseRecord> GetParentBillingLearners()
    {
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase)) return Array.Empty<LearnEaseRecord>();
        return GetRecords("Learners").Where(record =>
                record.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase) ||
                record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase))
            .OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static IReadOnlyList<LearnEaseRecord> GetTeacherAssignedLearners()
    {
        if (!CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase)) return Array.Empty<LearnEaseRecord>();
        var currentTeacher = _db.Users.FirstOrDefault(user => user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
            user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase));
        if (currentTeacher == null) return Array.Empty<LearnEaseRecord>();
        var activeSessions = _db.Records.Where(record => record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
            new[] { "Confirmed", "Rescheduled", "Completed" }.Contains(record.Status, StringComparer.OrdinalIgnoreCase) &&
            IsSessionAssignedToTeacher(record, currentTeacher)).ToArray();
        var enrolledLearners = _db.Records.Where(record => record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
            record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToArray();
        return enrolledLearners.Where(learner => activeSessions.Any(session =>
        {
            var sessionDetails = ParseDetails(session.Details);
            var sessionLearnerId = DetailValue(sessionDetails, "LearnerId");
            return sessionLearnerId != "—"
                ? sessionLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
                : session.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase) &&
                  session.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase);
        })).OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool IsSessionAssignedToTeacher(LearnEaseRecord session, LearnEaseUser teacher)
    {
        var details = ParseDetails(session.Details);
        var therapistEmail = DetailValue(details, "TherapistEmail");
        if (therapistEmail != "—") return therapistEmail.Equals(teacher.Email, StringComparison.OrdinalIgnoreCase);
        return _db.Users.Count(user => user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
            user.FullName.Equals(teacher.FullName, StringComparison.OrdinalIgnoreCase)) == 1 &&
            DetailValue(details, "Therapist", "Teacher").Equals(teacher.FullName, StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<LearnEaseRecord> GetEnrolledLearners()
    {
        IEnumerable<LearnEaseRecord> learners = GetRecords("Learners")
            .Where(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase));
        if (CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            return GetTeacherAssignedLearners();
        if (CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        {
            var enrolledLearnerKeys = GetRecords("Enrollment")
                .Where(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase))
                .Select(record => $"{record.Owner}\u001f{record.Name}")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            learners = learners.Where(record => enrolledLearnerKeys.Contains($"{record.Owner}\u001f{record.Name}"));
        }

        return learners.OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static LearnEaseRecord AddRecord(string module, string name, string details, string status = "Pending")
    {
        LearnEaseRecord? progressLearner = null;
        if (module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Enrollment applications must be submitted with the parent's required details and documents through Start Enrollment.");
        if (module.Equals("Learners", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Learner records are created only after the parent enrollment is approved and payment is verified. Use the Enrollment workflow.");
        if (module.Equals("Sessions", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Create a session through the parent request workflow. Staff must review and confirm the request.");
        if (module.Equals("Payments", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invoices and payment references must use the Billing workflow.");
        if (module.Equals("Messages", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Messages must be sent to a validated contact through the Messages workflow.");
        if (module.Equals("Progress", StringComparison.OrdinalIgnoreCase))
        {
            if (!CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Only a teacher can record learner progress.");
            var requestedLearnerId = DetailValue(ParseDetails(details), "LearnerId");
            var matchingLearners = GetTeacherAssignedLearners()
                .Where(record => requestedLearnerId != "—"
                    ? record.Id.Equals(requestedLearnerId, StringComparison.OrdinalIgnoreCase)
                    : record.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matchingLearners.Length != 1)
                throw new InvalidOperationException(matchingLearners.Length == 0
                    ? "You can record progress only for enrolled learners assigned to your caseload."
                    : "More than one assigned learner has this name. Ask an administrator to distinguish the learner records before logging progress.");
            progressLearner = matchingLearners[0];
            name = progressLearner.Name;
            details = SetSessionDetail(details, "LearnerId", progressLearner.Id);
        }
        if (module.Equals("Documents", StringComparison.OrdinalIgnoreCase) &&
            !CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only parent accounts and administrators can upload documents.");
        if (!module.Equals("Documents", StringComparison.OrdinalIgnoreCase) &&
            !module.Equals("Progress", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use the module's dedicated workflow to create this record.");
        if (module.Equals("Progress", StringComparison.OrdinalIgnoreCase)) status = "Recorded";
        if (module.Equals("Documents", StringComparison.OrdinalIgnoreCase)) status = "Uploaded";
        var owner = progressLearner?.Owner ?? CurrentEmail;
        if (module.Equals("Documents", StringComparison.OrdinalIgnoreCase) && CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        {
            var documentDetails = ParseDetails(details);
            var learnerId = DetailValue(documentDetails, "LearnerId");
            var ownedLearners = GetRecords("Learners").Concat(GetRecords("Enrollment")).ToArray();
            var linkedLearner = learnerId == "—"
                ? ownedLearners.FirstOrDefault(learner => learner.Name.Equals(DetailValue(documentDetails, "Learner"), StringComparison.OrdinalIgnoreCase))
                : ownedLearners.FirstOrDefault(learner => learner.Id.Equals(learnerId, StringComparison.OrdinalIgnoreCase));
            if (linkedLearner == null || !linkedLearner.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose one of your own learners when uploading a document.");
        }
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

    public static LearnEaseRecord SubmitEnrollmentApplication(string learnerName, int age, string programName, string supportNeeds,
        string contactNumber, IReadOnlyCollection<EnrollmentDocumentUpload> documents)
    {
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only a parent account can submit an enrollment application.");
        learnerName = learnerName.Trim();
        programName = programName.Trim();
        supportNeeds = supportNeeds.Trim().Replace(';', ',');
        contactNumber = contactNumber.Trim();
        if (string.IsNullOrWhiteSpace(learnerName) || learnerName.Length > 160)
            throw new ArgumentException("Enter the learner's full name (up to 160 characters).", nameof(learnerName));
        if (age < 1 || age > 25) throw new ArgumentOutOfRangeException(nameof(age), "Enter an age from 1 to 25.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(contactNumber, @"^09\d{9}$"))
            throw new ArgumentException("Enter an 11-digit mobile number starting with 09.", nameof(contactNumber));
        if (!IsAgeEligibleForProgram(age, programName, out var ageRange))
            throw new ArgumentException($"The selected program is for ages {ageRange}. Choose a program that matches the learner's age.", nameof(programName));
        var selectedProgram = ProgramCatalogController.GetCatalog().First(program => program.Name.Equals(programName, StringComparison.OrdinalIgnoreCase));
        if (selectedProgram.Fee <= 0m || selectedProgram.TotalFee <= 0m)
            throw new InvalidOperationException("The program fee is not configured. Please contact the center before submitting.");

        var requiredTypes = new[] { "Birth certificate / age proof", "Medical or assessment report" };
        if (documents == null || requiredTypes.Any(required => documents.Count(document => document.Type.Equals(required, StringComparison.OrdinalIgnoreCase)) != 1))
            throw new ArgumentException("Attach both a birth certificate or age proof and a medical or assessment report.", nameof(documents));
        foreach (var document in documents)
        {
            if (document.Content == null || document.Content.Length == 0 || document.Content.Length > 5 * 1024 * 1024)
                throw new ArgumentException($"{document.Type} must be a non-empty file no larger than 5 MB.", nameof(documents));
            if (string.IsNullOrWhiteSpace(document.FileName) || document.FileName.Length > 240 ||
                !new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(document.FileName), StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Choose a PDF, JPG, or PNG file for {document.Type}.", nameof(documents));
        }

        var owner = CurrentEmail;
        var feeBreakdown = BuildFeeBreakdown(selectedProgram);
        var totalFee = selectedProgram.TotalFee;
        var details = $"Age: {age}; Program: {selectedProgram.Name}; Guardian: {CurrentName.Replace(";", ",")}; Contact: {contactNumber}; Support needs: {supportNeeds}; Program fee: {selectedProgram.Fee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Registration fee: {selectedProgram.RegistrationFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Assessment fee: {selectedProgram.AssessmentFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Materials fee: {selectedProgram.MaterialsFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Quoted fee: {totalFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Fee breakdown: {feeBreakdown}; Estimated total: {totalFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Fee basis: Demo estimate; Required documents: {requiredTypes.Length}/{requiredTypes.Length}";
        var application = _db.Records.FirstOrDefault(record => record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase) &&
            record.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) && record.Name.Equals(learnerName, StringComparison.OrdinalIgnoreCase));
        if (application != null && !new[] { "Changes Requested", "Incomplete" }.Contains(application.Status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException($"An enrollment application for {learnerName} already exists with status '{application.Status}'. Open Enrollment to check its status.");

        var existingDocuments = application == null ? new List<LearnEaseRecord>() : _db.Records.Where(record =>
            record.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase) &&
            DetailValue(ParseDetails(record.Details), "EnrollmentId").Equals(application.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var previousDetails = application?.Details;
        var previousStatus = application?.Status;
        var createdApplication = application == null;
        application ??= New("Enrollment", learnerName, details, "In Review", owner);
        if (createdApplication) _db.Records.Add(application);
        else
        {
            application.Details = details;
            application.Status = "In Review";
            foreach (var oldDocument in existingDocuments) _db.Records.Remove(oldDocument);
        }

        var createdDocuments = documents.Select(document => New("Documents", Path.GetFileName(document.FileName).Replace(";", "_").Replace(":", "_"),
            $"Learner: {learnerName}; Type: {document.Type}; EnrollmentId: {application.Id}; ContentBase64: {Convert.ToBase64String(document.Content)}",
            "Uploaded", owner)).ToList();
        _db.Records.AddRange(createdDocuments);
        var notificationCount = _db.Notifications.Count;
        AddNotificationWithoutSaving("Enrollment application submitted", $"{learnerName}'s application and required documents are ready for review.", owner, "Enrollment");
        if (AdminEmail is { Length: > 0 } adminEmail && !adminEmail.Equals(owner, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving("New enrollment application", $"{learnerName}'s application includes {documents.Count} required documents.", adminEmail, "Enrollment");
        var auditLog = AddAuditLog(createdApplication ? "Enrollment application submitted" : "Enrollment application resubmitted",
            "Enrollment", application.Id, $"Learner: {learnerName}; Program: {selectedProgram.Name}; Required documents: {documents.Count}");
        try
        {
            Save();
            return application;
        }
        catch
        {
            foreach (var createdDocument in createdDocuments) _db.Records.Remove(createdDocument);
            if (createdApplication) _db.Records.Remove(application);
            else
            {
                application.Details = previousDetails ?? "";
                application.Status = previousStatus ?? "Changes Requested";
                _db.Records.AddRange(existingDocuments);
            }
            _db.Notifications.RemoveRange(notificationCount, _db.Notifications.Count - notificationCount);
            _db.AuditLogs.Remove(auditLog);
            throw;
        }
    }

    public static IReadOnlyList<LearnEaseRecord> GetEnrollmentDocuments(string enrollmentId)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can review enrollment documents.");
        return _db.Records.Where(record => record.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase) &&
            DetailValue(ParseDetails(record.Details), "EnrollmentId").Equals(enrollmentId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(record => DetailValue(ParseDetails(record.Details), "Type"), StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static bool IsValidEnrollmentAttachment(LearnEaseRecord document, string owner, string documentType,
        bool requireAccepted)
    {
        if (!document.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase) ||
            !document.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) ||
            !DetailValue(ParseDetails(document.Details), "Type").Equals(documentType, StringComparison.OrdinalIgnoreCase) ||
            requireAccepted && !document.Status.Equals("Accepted", StringComparison.OrdinalIgnoreCase) ||
            !new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(document.Name), StringComparer.OrdinalIgnoreCase))
            return false;

        var details = ParseDetails(document.Details);
        if (!details.TryGetValue("ContentBase64", out var encoded)) return false;
        try
        {
            var content = Convert.FromBase64String(encoded);
            return content.Length is > 0 and <= 5 * 1024 * 1024;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static void ReviewEnrollmentDocument(string documentId, bool accepted)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can review enrollment documents.");
        var document = _db.Records.FirstOrDefault(record => record.Id == documentId && record.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase));
        if (document == null) throw new InvalidOperationException("The enrollment document is no longer available.");
        var enrollmentId = DetailValue(ParseDetails(document.Details), "EnrollmentId");
        var enrollment = _db.Records.FirstOrDefault(record => record.Id == enrollmentId && record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase));
        if (enrollment == null) throw new InvalidOperationException("The linked enrollment application is no longer available.");
        if (!new[] { "In Review", "Pending", "Changes Requested", "Incomplete" }.Contains(enrollment.Status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Documents can only be reviewed while an application is awaiting review or updated documents.");

        var documentDetails = ParseDetails(document.Details);
        var documentType = DetailValue(documentDetails, "Type");
        if (!document.Owner.Equals(enrollment.Owner, StringComparison.OrdinalIgnoreCase) ||
            !new[] { "Birth certificate / age proof", "Medical or assessment report" }.Contains(documentType, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only a valid required attachment submitted by this learner's parent can be reviewed.");
        if (accepted && !IsValidEnrollmentAttachment(document, enrollment.Owner, documentType, requireAccepted: false))
            throw new InvalidOperationException("This document has no valid uploaded attachment and cannot be accepted. Attach a non-empty PDF, JPG, or PNG no larger than 5 MB.");

        var previousDocumentStatus = document.Status;
        var previousEnrollmentStatus = enrollment.Status;
        var notificationCount = _db.Notifications.Count;
        document.Status = accepted ? "Accepted" : "Changes Requested";
        if (!accepted) enrollment.Status = "Changes Requested";
        var decision = accepted ? "was accepted" : "needs replacement";
        AddNotificationWithoutSaving("Enrollment document reviewed", $"The {DetailValue(ParseDetails(document.Details), "Type")} for {enrollment.Name} {decision}.", enrollment.Owner, "Enrollment");
        var auditLog = AddAuditLog(accepted ? "Enrollment document accepted" : "Enrollment document replacement requested",
            "Document", document.Id, $"Enrollment: {enrollment.Id}; Learner: {enrollment.Name}; Type: {documentType}");
        try { Save(); }
        catch
        {
            document.Status = previousDocumentStatus;
            enrollment.Status = previousEnrollmentStatus;
            _db.Notifications.RemoveRange(notificationCount, _db.Notifications.Count - notificationCount);
            _db.AuditLogs.Remove(auditLog);
            throw;
        }
    }

    public static void OpenEnrollmentDocument(string documentId)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == documentId && item.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase));
        if (record == null) throw new InvalidOperationException("The document is no longer available.");
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("You do not have permission to open this document.");
        var details = ParseDetails(record.Details);
        if (!details.TryGetValue("ContentBase64", out var encoded))
            throw new InvalidOperationException("This document does not have a database-stored attachment.");
        byte[] content;
        try { content = Convert.FromBase64String(encoded); }
        catch (FormatException ex) { throw new InvalidDataException("The stored document attachment is invalid.", ex); }
        var extension = Path.GetExtension(record.Name);
        if (!new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("The uploaded file type is not supported.");
        var folder = Path.Combine(Path.GetTempPath(), "LearnEase", "EnrollmentDocuments");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{record.Id}{extension}");
        File.WriteAllBytes(path, content);
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { throw new InvalidOperationException($"The document could not be opened: {ex.Message}", ex); }
    }

    public static void OpenPaymentProof(string invoiceId)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can review submitted payment proofs.");
        var invoice = _db.Records.FirstOrDefault(item => item.Id == invoiceId && item.Module.Equals("Payments", StringComparison.OrdinalIgnoreCase));
        if (invoice == null) throw new InvalidOperationException("The invoice is no longer available.");
        if (!invoice.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A proof can only be opened while the invoice is awaiting verification.");

        var details = ParseDetails(invoice.Details);
        var fileName = DetailValue(details, "Payment proof file");
        var encoded = DetailValue(details, "Payment proof base64");
        if (fileName == "—" || encoded == "—") throw new InvalidOperationException("No payment proof file was attached to this submission.");
        var extension = Path.GetExtension(fileName);
        if (!new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("The submitted proof file type is not supported.");

        byte[] content;
        try { content = Convert.FromBase64String(encoded); }
        catch (FormatException ex) { throw new InvalidDataException("The stored payment proof is invalid.", ex); }
        if (content.Length == 0 || content.Length > 5 * 1024 * 1024)
            throw new InvalidDataException("The stored payment proof has an invalid size.");

        var folder = Path.Combine(Path.GetTempPath(), "LearnEase", "PaymentProofs");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{invoice.Id}{extension}");
        File.WriteAllBytes(path, content);
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { throw new InvalidOperationException($"The payment proof could not be opened: {ex.Message}", ex); }
    }

    public static void ApproveEnrollmentAndCreateInvoice(string enrollmentId, decimal amount, string description)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can approve enrollment applications.");
        if (amount <= 0m) throw new ArgumentOutOfRangeException(nameof(amount), "Enter an invoice amount greater than zero.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 200)
            throw new ArgumentException("Enter a fee description of 200 characters or fewer.", nameof(description));

        var enrollment = _db.Records.FirstOrDefault(record => record.Id == enrollmentId &&
            record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase));
        if (enrollment == null) throw new InvalidOperationException("The enrollment application is no longer available.");
        if (enrollment.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This learner has already been enrolled.");
        if (!enrollment.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase) && !enrollment.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only applications awaiting document review can be approved.");
        var enrollmentDetails = ParseDetails(enrollment.Details);
        var quotedFeeText = DetailValue(enrollmentDetails, "Estimated total", "Quoted fee");
        if (!decimal.TryParse(quotedFeeText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var quotedFee) || amount != quotedFee)
            throw new InvalidOperationException("The invoice amount must match the full itemized total shown when the parent applied. Update the program pricing and ask the parent to resubmit if it needs to change.");
        var requiredDocumentTypes = new[] { "Birth certificate / age proof", "Medical or assessment report" };
        var submittedDocuments = _db.Records.Where(record => record.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase) &&
            DetailValue(ParseDetails(record.Details), "EnrollmentId").Equals(enrollment.Id, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (requiredDocumentTypes.Any(required => submittedDocuments.Count(document =>
                IsValidEnrollmentAttachment(document, enrollment.Owner, required, requireAccepted: true)) != 1))
            throw new InvalidOperationException("Both required documents must be opened and marked Accepted before approval.");
        if (_db.Records.Any(record => record.Module.Equals("Payments", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(record.Details), "EnrollmentId").Equals(enrollment.Id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("An invoice already exists for this enrollment. Refresh the queue before continuing.");
        if (!_db.Users.Any(user => user.Email.Equals(enrollment.Owner, StringComparison.OrdinalIgnoreCase) &&
                user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("The parent account linked to this application could not be found.");

        var learner = _db.Records.FirstOrDefault(record => record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
            record.Name.Equals(enrollment.Name, StringComparison.OrdinalIgnoreCase) &&
            record.Owner.Equals(enrollment.Owner, StringComparison.OrdinalIgnoreCase));
        var previousEnrollmentStatus = enrollment.Status;
        var previousLearnerStatus = learner?.Status;
        var previousLearnerDetails = learner?.Details;
        var previousNotificationsCount = _db.Notifications.Count;
        var createdLearner = learner == null;
        if (learner == null)
        {
            learner = New("Learners", enrollment.Name, enrollment.Details, "Approved - Payment Due", enrollment.Owner);
            _db.Records.Add(learner);
        }
        else
        {
            learner.Status = "Approved - Payment Due";
            learner.Details = enrollment.Details;
        }

        enrollment.Status = "Approved - Payment Due";
        description = description.Trim().Replace(';', ',');
        var program = DetailValue(ParseDetails(enrollment.Details), "Program", "Program name");
        var invoiceName = $"INV-{DateTime.Today:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        var invoiceDetails = DetailValue(ParseDetails(enrollment.Details), "Fee breakdown");
        var invoice = New("Payments", invoiceName,
            $"Learner: {enrollment.Name}; LearnerId: {learner.Id}; Program: {program}; Amount: {amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Fee breakdown: {invoiceDetails}; Description: {description}; EnrollmentId: {enrollment.Id}",
            "Due", enrollment.Owner);
        _db.Records.Add(invoice);
        AddNotificationWithoutSaving("Enrollment approved — payment due",
            $"{enrollment.Name}'s application is approved. Pay invoice {invoice.Name} for ₱{amount:N2}; enrollment is finalized after payment verification.", enrollment.Owner, "Billing");
        var auditLog = AddAuditLog("Enrollment approved and invoiced", "Enrollment", enrollment.Id,
            $"Learner: {enrollment.Name}; Invoice: {invoice.Name}; Amount: {amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}");
        try
        {
            Save();
        }
        catch
        {
            enrollment.Status = previousEnrollmentStatus;
            _db.Records.Remove(invoice);
            if (createdLearner) _db.Records.Remove(learner);
            else if (learner != null)
            {
                learner.Status = previousLearnerStatus ?? learner.Status;
                learner.Details = previousLearnerDetails ?? learner.Details;
            }
            _db.Notifications.RemoveRange(previousNotificationsCount, _db.Notifications.Count - previousNotificationsCount);
            _db.AuditLogs.Remove(auditLog);
            throw;
        }
    }

    public static void UpdateStatus(string id, string status)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == id);
        if (record == null) throw new InvalidOperationException("The selected record is no longer available. Refresh the list and try again.");
        if (!record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use the module's dedicated workflow to change this record's status.");
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can review enrollment applications.");
        if (!new[] { "In Review", "Pending" }.Contains(record.Status, StringComparer.OrdinalIgnoreCase) ||
            !new[] { "Changes Requested", "Incomplete" }.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only applications awaiting review can be marked incomplete or returned for changes.");

        var previousStatus = record.Status;
        var previousNotificationCount = _db.Notifications.Count;
        record.Status = status;
        var auditLog = AddAuditLog("Enrollment status changed", "Enrollment", record.Id,
            $"Learner: {record.Name}; Status: {previousStatus} -> {status}");
        var notificationMessage = status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)
            ? $"{record.Name}'s enrollment application is incomplete. Please update the application and resubmit it with both required documents."
            : $"Please update {record.Name}'s enrollment application and resubmit it with any requested changes.";
        AddNotificationWithoutSaving("Enrollment update required", notificationMessage, record.Owner, "Enrollment");
        try
        {
            Save();
        }
        catch
        {
            record.Status = previousStatus;
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            _db.AuditLogs.Remove(auditLog);
            throw;
        }
    }

    public static LearnEaseRecord RequestSession(string learnerName, string programName, DateTime startsAt, string time,
        string therapistName, string learnerRecordId = "", string therapistUserId = "")
    {
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only a parent can request a session. Teachers and administrators review and schedule requests.");

        learnerName = learnerName.Trim();
        programName = programName.Trim();
        therapistName = therapistName.Trim();
        time = time.Trim();
        var enrolledLearners = GetEnrolledLearners();
        var learner = string.IsNullOrWhiteSpace(learnerRecordId)
            ? enrolledLearners.FirstOrDefault(record => record.Name.Equals(learnerName, StringComparison.OrdinalIgnoreCase))
            : enrolledLearners.FirstOrDefault(record => record.Id.Equals(learnerRecordId, StringComparison.OrdinalIgnoreCase));
        if (learner == null || !learner.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose one of your enrolled learners. Pending or unpaid applications cannot request sessions.");
        var learnerProgram = DetailValue(ParseDetails(learner.Details), "Program", "Program name");
        if (!learnerProgram.Equals(programName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The session program must match the learner's enrolled program.");
        var matchingTeachers = _db.Users.Where(user => user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
            user.FullName.Equals(therapistName, StringComparison.OrdinalIgnoreCase)).ToArray();
        var hasTeacherId = Guid.TryParse(therapistUserId, out var teacherId);
        var therapist = hasTeacherId
            ? _db.Users.FirstOrDefault(user => user.Id == teacherId && user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            : matchingTeachers.Length == 1 ? matchingTeachers[0] : null;
        if (matchingTeachers.Length > 1 && !Guid.TryParse(therapistUserId, out _))
            throw new InvalidOperationException("More than one teacher has this name. Select the teacher using their unique account entry.");
        if (therapist == null) throw new InvalidOperationException("Choose an active teacher from the staff list.");
        if (!AllowedSessionTimes.Contains(time, StringComparer.OrdinalIgnoreCase) ||
            !DateTime.TryParseExact(time, "h:mm tt", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var requestedTime) ||
            startsAt.Date < DateTime.Today ||
            startsAt.Date == DateTime.Today && requestedTime.TimeOfDay <= DateTime.Now.TimeOfDay)
            throw new ArgumentException("Choose an available session time today or later.", nameof(time));

        var proposedTime = requestedTime.TimeOfDay;
        var conflict = _db.Records.Where(record => record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                !record.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) &&
                !record.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            .Any(record =>
            {
                var details = ParseDetails(record.Details);
                var existingTeacherEmail = DetailValue(details, "TherapistEmail");
                var sameTeacher = existingTeacherEmail != "—"
                    ? existingTeacherEmail.Equals(therapist.Email, StringComparison.OrdinalIgnoreCase)
                    : DetailValue(details, "Therapist", "Teacher").Equals(therapist.FullName, StringComparison.OrdinalIgnoreCase);
                return DateTime.TryParse(DetailValue(details, "Date", "StartsAt"), System.Globalization.CultureInfo.InvariantCulture, out var existingDate) &&
                    existingDate.Date == startsAt.Date && DateTime.TryParse(DetailValue(details, "Time"), out var existingTime) &&
                    existingTime.TimeOfDay == proposedTime &&
                    (sameTeacher ||
                     DetailValue(details, "LearnerId").Equals(learner.Id, StringComparison.OrdinalIgnoreCase));
            });
        if (conflict) throw new InvalidOperationException("That learner or teacher already has a session at the selected date and time.");

        var record = New("Sessions", learner.Name,
            $"LearnerId: {learner.Id}; Program: {programName.Replace(";", ",")}; Date: {startsAt:yyyy-MM-dd}; Time: {time}; Therapist: {therapist.FullName.Replace(";", ",")}; TherapistEmail: {therapist.Email}; Requested by: {CurrentName.Replace(";", ",")}",
            "Requested", CurrentEmail);
        var notificationCount = _db.Notifications.Count;
        _db.Records.Add(record);
        AddNotificationWithoutSaving("Session request submitted", $"Your session request for {learner.Name} is awaiting staff confirmation.", CurrentEmail, "Sessions");
        if (AdminEmail is { Length: > 0 } adminEmail && !adminEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving("Session request needs review", $"{learner.Name} requested a session with {therapist.FullName}.", adminEmail, "Sessions");
        if (!therapist.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
            !therapist.Email.Equals(AdminEmail, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving("New session request", $"{learner.Name} requested a session on {startsAt:MMM d} at {time}.", therapist.Email, "Sessions");
        var auditLog = AddAuditLog("Session requested", "Session", record.Id,
            $"Learner: {learner.Name}; Teacher: {therapist.FullName}; Date: {startsAt:yyyy-MM-dd}; Time: {time}");
        try
        {
            Save();
            return record;
        }
        catch
        {
            _db.Records.Remove(record);
            _db.Notifications.RemoveRange(notificationCount, _db.Notifications.Count - notificationCount);
            _db.AuditLogs.Remove(auditLog);
            throw;
        }
    }

    public static void UpdateSession(string id, string status, DateTime startsAt, string time, string cancellationReason = "", string attendance = "")
    {
        var isParent = CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase);
        var isTeacher = CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase);
        var isAdmin = CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase);
        if (!isParent && !isTeacher && !isAdmin)
            throw new InvalidOperationException("This account cannot manage sessions.");
        var record = _db.Records.FirstOrDefault(item => item.Id == id && item.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase));
        if (record == null) throw new InvalidOperationException("The selected session is no longer available.");
        var details = ParseDetails(record.Details);
        var therapist = DetailValue(details, "Therapist", "Teacher");
        var currentTeacher = isTeacher ? _db.Users.FirstOrDefault(user => user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
            user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase)) : null;
        if (isTeacher && (currentTeacher == null || !IsSessionAssignedToTeacher(record, currentTeacher)))
            throw new InvalidOperationException("Teachers can manage only sessions assigned to their account.");
        if (isParent && (!status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) ||
            !record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Parents can only cancel sessions belonging to their own account.");
        if (isAdmin && status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Administrators cannot cancel sessions. The parent or assigned teacher must submit a cancellation with a reason.");
        var isCancellation = status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase);
        cancellationReason = cancellationReason.Trim().Replace(';', ',');
        if (isCancellation && (cancellationReason.Length < 10 || cancellationReason.Length > 500))
            throw new ArgumentException("Enter a valid cancellation reason of 10 to 500 characters.", nameof(cancellationReason));
        var sessionLearnerId = DetailValue(details, "LearnerId");
        var enrolledLearner = _db.Records.FirstOrDefault(learner => learner.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
            learner.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) &&
            (sessionLearnerId != "—"
                ? learner.Id.Equals(sessionLearnerId, StringComparison.OrdinalIgnoreCase)
                : learner.Name.Equals(record.Name, StringComparison.OrdinalIgnoreCase) && learner.Owner.Equals(record.Owner, StringComparison.OrdinalIgnoreCase)));
        if (enrolledLearner == null || !enrolledLearner.Owner.Equals(record.Owner, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This session is not linked to an enrolled learner. Complete the enrollment and payment workflow before scheduling sessions.");

        var currentStatus = record.Status;
        var allowedStatuses = currentStatus.ToLowerInvariant() switch
        {
            "requested" => new[] { "Confirmed", "Rescheduled", "Cancelled", "Changes Requested" },
            "confirmed" => new[] { "Rescheduled", "Cancelled", "Completed" },
            "rescheduled" => new[] { "Confirmed", "Cancelled", "Changes Requested" },
            _ => Array.Empty<string>()
        };
        if (!allowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException($"A session in '{currentStatus}' status cannot be changed to '{status}'.");

        var existingDateText = DetailValue(details, "Date", "StartsAt");
        DateTime.TryParse(existingDateText, System.Globalization.CultureInfo.InvariantCulture, out var existingDate);
        var isSchedulingDecision = status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
            status.Equals("Rescheduled", StringComparison.OrdinalIgnoreCase);
        if (status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
        {
            if (existingDate == DateTime.MinValue || existingDate.Date > DateTime.Today ||
                existingDate.Date == DateTime.Today && DateTime.TryParse(DetailValue(details, "Time"), out var existingTime) && existingTime.TimeOfDay > DateTime.Now.TimeOfDay)
                throw new InvalidOperationException("A future session cannot be marked complete.");
            startsAt = existingDate;
            time = DetailValue(details, "Time");
            if (!new[] { "Present", "Absent", "Late", "Excused" }.Contains(attendance, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a valid attendance status before completing the session.", nameof(attendance));
        }
        else if (isSchedulingDecision && (startsAt.Date < DateTime.Today ||
            !AllowedSessionTimes.Contains(time.Trim(), StringComparer.OrdinalIgnoreCase) ||
            !DateTime.TryParseExact(time.Trim(), "h:mm tt", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var requestedTime) ||
            startsAt.Date == DateTime.Today && requestedTime.TimeOfDay <= DateTime.Now.TimeOfDay))
        {
            throw new ArgumentException("Choose an available session time today or later.");
        }

        var normalizedTime = time.Trim();
        if (isSchedulingDecision)
        {
            var proposedDate = startsAt.Date;
            var timeOfDay = DateTime.ParseExact(normalizedTime, "h:mm tt", System.Globalization.CultureInfo.InvariantCulture).TimeOfDay;
            var learnerId = DetailValue(details, "LearnerId");
            var overlapping = _db.Records.Where(other => other.Id != id &&
                    other.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                    !other.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) &&
                    !other.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
                .Any(other =>
                {
                    var otherDetails = ParseDetails(other.Details);
                    var otherTeacherEmail = DetailValue(otherDetails, "TherapistEmail");
                    var currentTeacherEmail = DetailValue(details, "TherapistEmail");
                    var sameTeacher = otherTeacherEmail != "—" && currentTeacherEmail != "—"
                        ? otherTeacherEmail.Equals(currentTeacherEmail, StringComparison.OrdinalIgnoreCase)
                        : DetailValue(otherDetails, "Therapist", "Teacher").Equals(therapist, StringComparison.OrdinalIgnoreCase);
                    var otherLearnerId = DetailValue(otherDetails, "LearnerId");
                    var sameLearner = learnerId != "—" && otherLearnerId != "—"
                        ? learnerId.Equals(otherLearnerId, StringComparison.OrdinalIgnoreCase)
                        : other.Name.Equals(record.Name, StringComparison.OrdinalIgnoreCase) &&
                          other.Owner.Equals(record.Owner, StringComparison.OrdinalIgnoreCase);
                    return (sameTeacher || sameLearner) &&
                        DateTime.TryParse(DetailValue(otherDetails, "Date", "StartsAt"), System.Globalization.CultureInfo.InvariantCulture, out var otherDate) &&
                        otherDate.Date == proposedDate &&
                        DateTime.TryParse(DetailValue(otherDetails, "Time"), out var otherTime) && otherTime.TimeOfDay == timeOfDay;
                });
            if (overlapping) throw new InvalidOperationException("That learner or teacher already has a session at the selected date and time.");
        }

        var previousStatus = record.Status;
        var previousDetails = record.Details;
        var notificationCount = _db.Notifications.Count;
        if (isSchedulingDecision)
        {
            record.Details = SetSessionDetail(record.Details, "Date", startsAt.ToString("yyyy-MM-dd"));
            record.Details = SetSessionDetail(record.Details, "Time", normalizedTime);
        }
        if (status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            record.Details = SetSessionDetail(record.Details, "Attendance", attendance);
        if (isCancellation) record.Details = SetSessionDetail(record.Details, "Cancellation reason", cancellationReason);
        record.Status = status;
        var scheduleMessage = isSchedulingDecision
            ? $" {startsAt:MMM d, yyyy} at {normalizedTime}."
            : ".";
        if (isCancellation)
        {
            var assignedTeacherEmail = DetailValue(details, "TherapistEmail");
            var teacherEmail = _db.Users.FirstOrDefault(user => user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                user.Email.Equals(assignedTeacherEmail, StringComparison.OrdinalIgnoreCase))?.Email ??
                _db.Users.FirstOrDefault(user => user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                    user.FullName.Equals(therapist, StringComparison.OrdinalIgnoreCase))?.Email;
            var cancellationActor = isParent ? "the parent" : "the assigned teacher";
            var reasonMessage = $"{record.Name}'s session was cancelled by {cancellationActor}. Reason: {cancellationReason}";
            var notifiedEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void NotifyCancellation(string? email, string title, string message)
            {
                if (!string.IsNullOrWhiteSpace(email) && notifiedEmails.Add(email))
                    AddNotificationWithoutSaving(title, message, email, "Sessions");
            }
            NotifyCancellation(record.Owner, "Session cancelled", reasonMessage);
            NotifyCancellation(teacherEmail, "Session cancelled", reasonMessage);
            NotifyCancellation(AdminEmail, "Session cancellation notice", reasonMessage);
        }
        else
        {
            AddNotificationWithoutSaving($"Session {status.ToLowerInvariant()}",
                $"{record.Name}'s session is now {status}{scheduleMessage}", record.Owner, "Sessions");
        }
        var sessionAudit = AddAuditLog(isCancellation ? "Session cancelled" : "Session status changed", "Session", record.Id,
            $"Learner: {record.Name}; Status: {previousStatus} -> {status}; Actor: {CurrentRole}; Attendance: {(status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ? attendance : "—")}; Reason: {(isCancellation ? cancellationReason : "—")}");
        try
        {
            Save();
        }
        catch
        {
            record.Status = previousStatus;
            record.Details = previousDetails;
            _db.Notifications.RemoveRange(notificationCount, _db.Notifications.Count - notificationCount);
            _db.AuditLogs.Remove(sessionAudit);
            throw;
        }
    }

    private static string SetSessionDetail(string details, string key, string value)
    {
        var parts = details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(part => !part.StartsWith($"{key}:", StringComparison.OrdinalIgnoreCase)).ToList();
        parts.Add($"{key}: {value.Replace(";", ",")}");
        return string.Join("; ", parts);
    }

    public static IReadOnlyList<LearnEaseRecord> GetCompletedSessionsForLearner(string learnerId)
    {
        if (!CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only assigned teachers can record session progress.");
        var teacher = _db.Users.FirstOrDefault(user => user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
            user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase));
        if (teacher == null) throw new InvalidOperationException("The signed-in teacher account could not be found.");
        var loggedSessionIds = _db.Records.Where(progress => progress.Module.Equals("Progress", StringComparison.OrdinalIgnoreCase))
            .Select(progress => DetailValue(ParseDetails(progress.Details), "SessionId"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return _db.Records.Where(session => session.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                session.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(session.Details), "LearnerId").Equals(learnerId, StringComparison.OrdinalIgnoreCase) &&
                DetailValue(ParseDetails(session.Details), "Attendance") != "—" && IsSessionAssignedToTeacher(session, teacher) &&
                !loggedSessionIds.Contains(session.Id))
            .OrderByDescending(session => session.CreatedAt).ToArray();
    }

    public static LearnEaseRecord RecordProgressForSession(string learnerId, string sessionId, string goal,
        int achievement, string observation, string notes)
    {
        if (!CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only assigned teachers can record learner progress.");
        if (achievement is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(achievement), "Achievement must be between 0 and 100.");
        if (string.IsNullOrWhiteSpace(goal) || string.IsNullOrWhiteSpace(observation) || observation.Trim().Length > 1000 || notes.Trim().Length > 1000)
            throw new ArgumentException("Choose a goal, enter an observation of up to 1,000 characters, and keep notes within 1,000 characters.");
        var learner = GetTeacherAssignedLearners().FirstOrDefault(record => record.Id.Equals(learnerId, StringComparison.OrdinalIgnoreCase));
        if (learner == null) throw new InvalidOperationException("This learner is not assigned to the signed-in teacher.");
        var session = GetCompletedSessionsForLearner(learnerId).FirstOrDefault(record => record.Id.Equals(sessionId, StringComparison.OrdinalIgnoreCase));
        if (session == null) throw new InvalidOperationException("Choose a completed session assigned to you for this learner.");
        var sessionDetails = ParseDetails(session.Details);
        var attendance = DetailValue(sessionDetails, "Attendance");
        var sessionDate = DetailValue(sessionDetails, "Date", "StartsAt");
        var progress = New("Progress", learner.Name,
            $"Goal: {goal.Trim().Replace(';', ',')}; Achievement: {achievement}%; Attendance: {attendance}; Observation: {observation.Trim().Replace(';', ',')}; Notes: {notes.Trim().Replace(';', ',')}; LearnerId: {learner.Id}; SessionId: {session.Id}; SessionDate: {sessionDate}",
            "Recorded", learner.Owner);
        var auditLog = AddAuditLog("Learner progress recorded", "Progress", progress.Id,
            $"Learner: {learner.Name}; Session: {session.Id}; Goal: {goal.Trim()}; Achievement: {achievement}%");
        _db.Records.Add(progress);
        try
        {
            Save();
            return progress;
        }
        catch
        {
            _db.Records.Remove(progress);
            _db.AuditLogs.Remove(auditLog);
            throw;
        }
    }

    public static bool SubmitPaymentReference(string id, string reference, out string error, string notes = "",
        string proofFileName = "", byte[]? proofContent = null)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == id && item.Module.Equals("Payments", StringComparison.OrdinalIgnoreCase));
        if (record == null) { error = "The selected invoice could not be found."; return false; }
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        { error = "Only a parent account can submit a payment reference."; return false; }
        if (!record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
        { error = "You can only submit a reference for your own invoice."; return false; }
        reference = reference.Trim();
        proofFileName = proofFileName.Trim();
        if (string.IsNullOrWhiteSpace(reference) && (proofContent == null || proofContent.Length == 0))
        { error = "Enter a payment reference or attach a proof-of-payment file."; return false; }
        if (reference.Trim().Length > 120 || notes.Trim().Length > 500)
        { error = "The reference number must be 120 characters or fewer and notes must be 500 characters or fewer."; return false; }
        if (proofContent != null && (proofContent.Length == 0 || proofContent.Length > 5 * 1024 * 1024 ||
            !new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(proofFileName), StringComparer.OrdinalIgnoreCase)))
        { error = "Attach a non-empty PDF, JPG, or PNG proof no larger than 5 MB."; return false; }
        if ((proofContent == null) != string.IsNullOrWhiteSpace(proofFileName))
        { error = "The proof file name and contents are incomplete."; return false; }
        if (!record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) && !record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase))
        { error = "This invoice is not awaiting a payment reference."; return false; }

        var previousDetails = record.Details;
        var previousStatus = record.Status;
        var previousNotificationCount = _db.Notifications.Count;
        var detailsWithoutOldReference = string.Join("; ", record.Details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(part => !part.StartsWith("Reference:", StringComparison.OrdinalIgnoreCase) &&
                !part.StartsWith("Payment notes:", StringComparison.OrdinalIgnoreCase) &&
                !part.StartsWith("Payment proof file:", StringComparison.OrdinalIgnoreCase) &&
                !part.StartsWith("Payment proof base64:", StringComparison.OrdinalIgnoreCase)));
        var submittedReference = reference.Replace(';', ',');
        var submittedNotes = notes.Trim().Replace(';', ',');
        var submissionParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(submittedReference)) submissionParts.Add($"Reference: {submittedReference}");
        if (!string.IsNullOrWhiteSpace(submittedNotes)) submissionParts.Add($"Payment notes: {submittedNotes}");
        if (proofContent != null)
        {
            submissionParts.Add($"Payment proof file: {Path.GetFileName(proofFileName).Replace(';', ',')}");
            submissionParts.Add($"Payment proof base64: {Convert.ToBase64String(proofContent)}");
        }
        var referenceDetails = string.Join("; ", submissionParts);
        record.Details = string.IsNullOrWhiteSpace(detailsWithoutOldReference)
            ? referenceDetails
            : $"{detailsWithoutOldReference}; {referenceDetails}";
        record.Status = "Submitted";
        AddNotificationWithoutSaving("Payment submitted", $"Your payment information for {record.Name} is awaiting admin verification.", record.Owner, "Billing");
        if (AdminEmail is { Length: > 0 } adminEmail && !adminEmail.Equals(record.Owner, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving("Payment proof needs review", $"{record.Name} has submitted payment information for verification.", adminEmail, "Billing");
        var paymentSubmissionAudit = AddAuditLog("Payment information submitted", "Payment", record.Id,
            $"Invoice: {record.Name}; Reference supplied: {!string.IsNullOrWhiteSpace(submittedReference)}; Proof attached: {proofContent != null}");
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
            _db.AuditLogs.Remove(paymentSubmissionAudit);
            throw;
        }
    }

    public static IReadOnlyList<PaymentInvoiceCandidate> GetPaymentInvoiceCandidates()
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can create invoices.");

        return _db.Records
            .Where(record => record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
                record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase))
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

    public static void CreatePaymentInvoice(string learnerRecordId, string category, decimal amount, string description)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can create invoices.");
        if (!new[] { "Materials", "Assessment", "Registration", "Other" }.Contains(category, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a valid category for the additional invoice.", nameof(category));
        if (amount <= 0m || amount > 999999999.99m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Enter an additional invoice amount greater than zero and within the supported limit.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 200)
            throw new ArgumentException("Enter a clear reason for this additional invoice (up to 200 characters).", nameof(description));

        var learner = _db.Records.FirstOrDefault(record => record.Id == learnerRecordId &&
            record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
            record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase));
        var parent = learner == null ? null : _db.Users.FirstOrDefault(user => user.Email.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase) &&
            user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase));
        if (learner == null || parent == null)
            throw new InvalidOperationException("Additional invoices can be created only for an enrolled learner linked to a parent account.");

        category = category.Trim();
        description = description.Trim().Replace(';', ',');
        var program = PortalRuntime.DetailValue(PortalRuntime.ParseDetails(learner.Details), "Program", "Program name");
        var invoiceName = $"INV-{DateTime.Today:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        var invoice = New("Payments", invoiceName,
            $"Invoice type: Additional charge; Category: {category}; Learner: {learner.Name}; LearnerId: {learner.Id}; Program: {program}; Amount: {amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}; Description: {description}",
            "Due", learner.Owner);
        var previousNotificationCount = _db.Notifications.Count;
        _db.Records.Add(invoice);
        AddNotificationWithoutSaving("New additional invoice", $"{invoice.Name} for {learner.Name}: {category}, ₱{amount:N2} — {description}.", learner.Owner);
        var auditLog = AddAuditLog("Additional invoice created", "Payment", invoice.Id,
            $"Learner: {learner.Name}; Category: {category}; Amount: {amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}");
        try
        {
            Save();
        }
        catch
        {
            _db.Records.Remove(invoice);
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            _db.AuditLogs.Remove(auditLog);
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
        var canMarkPaid = currentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase);
        if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase) && !canMarkPaid ||
            status.Equals("Due", StringComparison.OrdinalIgnoreCase) && !currentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase))
        { error = "The invoice status changed. Refresh the billing list and try again."; return false; }

        var previousNotificationCount = _db.Notifications.Count;
        var enrollmentId = DetailValue(ParseDetails(invoice.Details), "EnrollmentId");
        var enrollment = string.IsNullOrWhiteSpace(enrollmentId) ? null : _db.Records.FirstOrDefault(record =>
            record.Id == enrollmentId && record.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase));
        var invoiceDetails = ParseDetails(invoice.Details);
        var learnerId = DetailValue(invoiceDetails, "LearnerId");
        var learner = string.IsNullOrWhiteSpace(learnerId) || learnerId == "—" ? null : _db.Records.FirstOrDefault(record =>
            record.Id == learnerId && record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase));
        var hasEnrollmentLink = !string.IsNullOrWhiteSpace(enrollmentId) && enrollmentId != "—";
        if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase) && hasEnrollmentLink &&
            (enrollment == null || learner == null || !invoice.Owner.Equals(enrollment.Owner, StringComparison.OrdinalIgnoreCase) ||
             !invoice.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase)))
        {
            error = "The linked enrollment or learner is missing or does not belong to this invoice. The payment was not marked paid.";
            return false;
        }
        var previousEnrollmentStatus = enrollment?.Status;
        var previousLearnerStatus = learner?.Status;
        invoice.Status = status;
        if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase) && hasEnrollmentLink)
        {
            if (!enrollment!.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase) ||
                !learner!.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase))
            {
                invoice.Status = currentStatus;
                error = "The linked enrollment is not awaiting payment. Refresh the billing list and contact an administrator.";
                return false;
            }
            enrollment.Status = "Enrolled";
            learner.Status = "Enrolled";
        }
        AddNotificationWithoutSaving(status.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Payment verified" : "Payment reference needs correction",
            status.Equals("Paid", StringComparison.OrdinalIgnoreCase)
                ? !hasEnrollmentLink
                    ? $"Your payment for {invoice.Name} has been verified."
                    : $"Payment for {learner!.Name} was verified. The learner is now enrolled."
                : $"The reference for {invoice.Name} was not verified. You can submit a corrected reference.", invoice.Owner,
            status.Equals("Paid", StringComparison.OrdinalIgnoreCase) && hasEnrollmentLink ? "Enrollment" : "Billing");
        var paymentAudit = AddAuditLog(status.Equals("Paid", StringComparison.OrdinalIgnoreCase) ? "Payment verified" : "Payment correction requested",
            "Payment", invoice.Id, $"Invoice: {invoice.Name}; Status: {currentStatus} -> {status}; Learner: {DetailValue(invoiceDetails, "Learner", "Student")}");
        try
        {
            Save();
            error = "";
            return true;
        }
        catch
        {
            invoice.Status = currentStatus;
            if (enrollment != null && previousEnrollmentStatus != null) enrollment.Status = previousEnrollmentStatus;
            if (learner != null && previousLearnerStatus != null) learner.Status = previousLearnerStatus;
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            _db.AuditLogs.Remove(paymentAudit);
            throw;
        }
    }

    public static IReadOnlyDictionary<string, string> GetUserResourceStates()
    {
        if (string.IsNullOrWhiteSpace(CurrentEmail)) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        return _db.Records.Where(record => record.Module.Equals("UserResources", StringComparison.OrdinalIgnoreCase) &&
                record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(record => record.Name, record => record.Status, StringComparer.OrdinalIgnoreCase);
    }

    public static LearnEaseRecord SubmitResource(string title, string category, string content)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase) &&
            !CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Sign in with a portal account before contributing a learning guide.");
        title = title.Trim();
        category = category.Trim();
        content = content.Trim();
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Guide title, category, and practical content are required.");

        var isAdmin = CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase);
        var owner = CurrentEmail;
        var details = $"Category: {category.Replace(";", ",")}; Content: {content.Replace(";", ",")}; Contributor: {CurrentName.Replace(";", ",")}; ContributorRole: {CurrentRole}";
        var record = New("Resources", title, details, isAdmin ? "Published" : "Pending Review", owner);
        var previousNotificationCount = _db.Notifications.Count;
        _db.Records.Add(record);
        if (!isAdmin && AdminEmail is { Length: > 0 } adminEmail && !adminEmail.Equals(owner, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving("Learning guide awaiting review", $"{CurrentName} suggested ‘{title}’ for the resource library.", adminEmail);
        if (!isAdmin)
            AddNotificationWithoutSaving("Guide submitted for review", $"‘{title}’ is awaiting admin review before it appears in the shared library.", owner);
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

    public static void ReviewResource(string id, string decision)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can review shared learning-guide suggestions.");
        if (!decision.Equals("Published", StringComparison.OrdinalIgnoreCase) &&
            !decision.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose publish or reject for this guide.", nameof(decision));
        var record = _db.Records.FirstOrDefault(item => item.Id == id &&
            item.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase) &&
            item.Status.Equals("Pending Review", StringComparison.OrdinalIgnoreCase));
        if (record == null) throw new InvalidOperationException("This guide has already been reviewed or is no longer available.");

        var previousStatus = record.Status;
        var previousNotificationCount = _db.Notifications.Count;
        record.Status = decision;
        if (!string.IsNullOrWhiteSpace(record.Owner) && !record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            AddNotificationWithoutSaving(decision.Equals("Published", StringComparison.OrdinalIgnoreCase) ? "Guide published" : "Guide suggestion reviewed",
                decision.Equals("Published", StringComparison.OrdinalIgnoreCase)
                    ? $"Your guide ‘{record.Name}’ was approved and added to the shared resource library."
                    : $"Your guide ‘{record.Name}’ was reviewed and was not added to the shared resource library.", record.Owner);
        try { Save(); }
        catch
        {
            record.Status = previousStatus;
            _db.Notifications.RemoveRange(previousNotificationCount, _db.Notifications.Count - previousNotificationCount);
            throw;
        }
    }

    public static void SetUserResourceState(string resourceId, string state)
    {
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase) && !CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only parent and teacher accounts can save learning resources.");
        var resource = _db.Records.FirstOrDefault(record => record.Id == resourceId && record.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase) &&
            (record.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)));
        if (resource == null) throw new InvalidOperationException("The selected published resource is no longer available.");
        if (!state.Equals("Saved", StringComparison.OrdinalIgnoreCase) &&
            !state.Equals("In Progress", StringComparison.OrdinalIgnoreCase) &&
            !state.Equals("Completed", StringComparison.OrdinalIgnoreCase) && state.Length > 0)
            throw new ArgumentException("Choose a valid resource-library state.", nameof(state));

        var existing = _db.Records.FirstOrDefault(record => record.Module.Equals("UserResources", StringComparison.OrdinalIgnoreCase) &&
            record.Name.Equals(resourceId, StringComparison.OrdinalIgnoreCase) && record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (existing != null && state.Length == 0)
        {
            _db.Records.Remove(existing);
            try { Save(); }
            catch { _db.Records.Add(existing); throw; }
            return;
        }
        if (existing != null)
        {
            var previousStatus = existing.Status;
            existing.Status = state;
            try { Save(); }
            catch { existing.Status = previousStatus; throw; }
            return;
        }
        if (state.Length == 0) return;
        var entry = New("UserResources", resourceId, $"ResourceId: {resourceId}", state, CurrentEmail);
        _db.Records.Add(entry);
        try { Save(); }
        catch { _db.Records.Remove(entry); throw; }
    }

    public static void UpdateResource(string id, string title, string category, string content)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can edit shared learning resources.");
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

    public static IReadOnlyList<LearnEaseRecord> GetArchivedRecords()
    {
        IEnumerable<LearnEaseRecord> records = _db.Records.Where(record => record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase));
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            records = records.Where(record => record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        return records.OrderByDescending(record => record.CreatedAt).ToArray();
    }

    public static LearnEaseRecord? GetRecordById(string id) => _db.Records.FirstOrDefault(record => record.Id == id);

    public static void ArchiveRecord(string id)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == id);
        if (record == null) throw new InvalidOperationException("The selected record is no longer available.");
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("You can only archive records owned by your account.");
        if (record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase)) return;
        if (!new[] { "Progress", "Messages", "Documents", "Payments", "Resources", "Programs", "Team", "Sessions" }
                .Contains(record.Module, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Enrollment applications and learner records are retained as the learner's audit history and cannot be archived.");
        if (record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
            !new[] { "Cancelled", "Completed" }.Contains(record.Status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only cancelled or completed sessions can be archived.");
        if (record.Module.Equals("Payments", StringComparison.OrdinalIgnoreCase) &&
            !record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only paid invoices can be archived. Due and submitted invoices must remain visible for follow-up.");
        if (record.Module.Equals("Documents", StringComparison.OrdinalIgnoreCase) &&
            DetailValue(ParseDetails(record.Details), "EnrollmentId") is string enrollmentId && enrollmentId != "—" &&
            _db.Records.Any(enrollment => enrollment.Id.Equals(enrollmentId, StringComparison.OrdinalIgnoreCase) &&
                enrollment.Module.Equals("Enrollment", StringComparison.OrdinalIgnoreCase) &&
                !new[] { "Enrolled", "Changes Requested", "Incomplete" }.Contains(enrollment.Status, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Required enrollment documents cannot be archived while an application is awaiting review or payment.");
        if (record.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase) && !CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can archive shared learning resources.");

        var previousStatus = record.Status;
        var previousDetails = record.Details;
        record.Details = $"{record.Details.TrimEnd(';', ' ')}; ArchivedStatus: {previousStatus}";
        record.Status = "Archived";
        try { Save(); }
        catch
        {
            record.Status = previousStatus;
            record.Details = previousDetails;
            throw;
        }
    }

    public static void RestoreArchivedRecord(string id)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id == id && item.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase));
        if (record == null) throw new InvalidOperationException("The archived record could not be found.");
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("You can only restore records owned by your account.");
        if (record.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase) && !CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can restore shared learning resources.");

        var previousDetails = record.Details;
        var archivedStatus = record.Details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(part => part.StartsWith("ArchivedStatus:", StringComparison.OrdinalIgnoreCase));
        var previousStatus = archivedStatus == null ? "Active" : archivedStatus[(archivedStatus.IndexOf(':') + 1)..].Trim();
        record.Details = string.Join("; ", record.Details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(part => !part.StartsWith("ArchivedStatus:", StringComparison.OrdinalIgnoreCase)));
        record.Status = string.IsNullOrWhiteSpace(previousStatus) ? "Active" : previousStatus;
        try { Save(); }
        catch
        {
            record.Status = "Archived";
            record.Details = previousDetails;
            throw;
        }
    }

    public static void DeleteRecord(string id)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only an administrator can delete shared learning resources.");
        var record = _db.Records.FirstOrDefault(item => item.Id == id);
        if (record == null) return;
        if (!record.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only shared learning resources can be deleted. Archive other records to preserve their history.");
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

    public static void AddUser(string name, string email, string password, string role) => AddStaffAccount(name, email, password, role);

    public static void AddStaffAccount(string name, string email, string password, string role)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can create staff accounts.");
        name = name.Trim();
        email = email.Trim();
        role = role.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Enter the staff member's full name.", nameof(name));
        if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            throw new ArgumentException("Enter a valid staff email address.", nameof(email));
        if (password.Length < 8) throw new ArgumentException("The staff password must be at least 8 characters long.", nameof(password));
        if (!role.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Administrators can add Teacher accounts only.");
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
        if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^09\d{9}$")) { error = "Enter an 11-digit mobile number in this format: 09XXXXXXXXX."; return false; }
        if (!IsStrongResetPassword(password, out error)) return false;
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

    public static IReadOnlyList<string> GetParentLearnerNames()
    {
        if (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase)) return Array.Empty<string>();
        return GetRecords("Learners").Select(record => record.Name)
            .Concat(GetRecords("Enrollment").Select(record => record.Name))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static void AddProgram(string name, int minimumAge, int maximumAge, decimal fee, string description)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can add learning programs.");
        name = name.Trim();
        description = description.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            throw new ArgumentException("Enter a program name of 1 to 120 characters.", nameof(name));
        if (minimumAge < 0 || maximumAge > 25 || maximumAge < minimumAge)
            throw new ArgumentException("Enter a valid age range between 0 and 25.");
        if (fee <= 0m) throw new ArgumentOutOfRangeException(nameof(fee), "Enter a program fee greater than zero.");
        if (string.IsNullOrWhiteSpace(description) || description.Length > 1000)
            throw new ArgumentException("Enter a program description of 1 to 1,000 characters.", nameof(description));
        if (ProgramCatalogController.GetCatalog().Any(program => program.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("A program with this name already exists.");

        var record = New("Programs", name,
            BuildProgramPricingDetails(new ProgramCatalogEntry(name, minimumAge, maximumAge, description, fee,
                ProgramCatalogController.StandardRegistrationFee, ProgramCatalogController.StandardAssessmentFee,
                ProgramCatalogController.StandardMaterialsFee)), "Active", CurrentEmail);
        var notificationCount = _db.Notifications.Count;
        _db.Records.Add(record);
        foreach (var parent in _db.Users.Where(user => user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase)))
            AddNotificationWithoutSaving("New learning program", $"{name} is now available in the program catalog.", parent.Email, "Programs");
        try
        {
            Save();
        }
        catch
        {
            _db.Records.Remove(record);
            _db.Notifications.RemoveRange(notificationCount, _db.Notifications.Count - notificationCount);
            throw;
        }
    }

    public static void ConfigureProgramPricing(string programName, decimal fee, decimal registrationFee,
        decimal assessmentFee, decimal materialsFee)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators can configure program fees and charges.");
        if (fee <= 0m || fee > 999999999.99m)
            throw new ArgumentOutOfRangeException(nameof(fee), "Enter a program fee greater than zero.");
        if (new[] { registrationFee, assessmentFee, materialsFee }.Any(charge => charge < 0m || charge > 999999999.99m))
            throw new ArgumentOutOfRangeException(nameof(registrationFee), "Additional charges must be zero or greater and within the supported amount.");
        var program = ProgramCatalogController.GetCatalog().FirstOrDefault(entry =>
            entry.Name.Equals(programName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (program == null) throw new InvalidOperationException("The selected program is no longer available.");

        var record = _db.Records.FirstOrDefault(entry => entry.Module.Equals("Programs", StringComparison.OrdinalIgnoreCase) &&
            entry.Name.Equals(program.Name, StringComparison.OrdinalIgnoreCase));
        var createdRecord = record == null;
        var previousDetails = record?.Details;
        if (record == null)
        {
            record = New("Programs", program.Name,
                BuildProgramPricingDetails(program with { Fee = fee, RegistrationFee = registrationFee,
                    AssessmentFee = assessmentFee, MaterialsFee = materialsFee }), "Active", CurrentEmail);
            _db.Records.Add(record);
        }
        else
        {
            var details = ParseDetails(record.Details);
            details["Minimum age"] = program.MinimumAge.ToString(System.Globalization.CultureInfo.InvariantCulture);
            details["Maximum age"] = program.MaximumAge.ToString(System.Globalization.CultureInfo.InvariantCulture);
            details["Fee"] = fee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            details["Registration fee"] = registrationFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            details["Assessment fee"] = assessmentFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            details["Materials fee"] = materialsFee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            details["Description"] = program.Description.Replace(";", ",");
            details["Fee basis"] = "Admin configured";
            record.Details = string.Join("; ", details.Select(pair => $"{pair.Key}: {pair.Value}"));
        }

        var notificationCount = _db.Notifications.Count;
        var total = fee + registrationFee + assessmentFee + materialsFee;
        foreach (var parent in _db.Users.Where(user => user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase)))
            AddNotificationWithoutSaving("Program fees updated", $"The estimated total for {program.Name} is now ₱{total:N2}.", parent.Email, "Programs");
        try
        {
            Save();
        }
        catch
        {
            if (createdRecord) _db.Records.Remove(record);
            else if (previousDetails != null) record.Details = previousDetails;
            _db.Notifications.RemoveRange(notificationCount, _db.Notifications.Count - notificationCount);
            throw;
        }
    }

    public static void ConfigureProgramFee(string programName, decimal fee)
    {
        var program = ProgramCatalogController.GetCatalog().FirstOrDefault(entry =>
            entry.Name.Equals(programName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (program == null) throw new InvalidOperationException("The selected program is no longer available.");
        ConfigureProgramPricing(programName, fee, program.RegistrationFee, program.AssessmentFee, program.MaterialsFee);
    }

    public static bool IsAgeEligibleForProgram(int age, string program, out string ageRange)
    {
        var selected = ProgramCatalogController.GetCatalog().FirstOrDefault(item => item.Name.Equals(program.Trim(), StringComparison.OrdinalIgnoreCase));
        if (selected == null)
        {
            ageRange = "—";
            return false;
        }
        ageRange = $"{selected.MinimumAge}-{selected.MaximumAge}";
        return age >= selected.MinimumAge && age <= selected.MaximumAge;
    }

    public static IReadOnlyList<LearnEaseUser> GetMessageContacts(string relatedLearner = "")
    {
        var assignedParentEmails = CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase)
            ? GetTeacherAssignedLearners().Select(learner => learner.Owner).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var assignedParentLearners = CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase)
            ? _db.Records.Where(record => record.Module.Equals("Learners", StringComparison.OrdinalIgnoreCase) &&
                record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase) &&
                record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(relatedLearner) || record.Name.Equals(relatedLearner, StringComparison.OrdinalIgnoreCase))).ToArray()
            : Array.Empty<LearnEaseRecord>();
        var activeSessions = CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase)
            ? _db.Records.Where(record => record.Module.Equals("Sessions", StringComparison.OrdinalIgnoreCase) &&
                new[] { "Confirmed", "Rescheduled", "Completed" }.Contains(record.Status, StringComparer.OrdinalIgnoreCase)).ToArray()
            : Array.Empty<LearnEaseRecord>();

        return _db.Users
            .Where(user => !user.Email.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
                (CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                 user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                 (CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase) && user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                  assignedParentLearners.Any(learner => activeSessions.Any(session =>
                  {
                      if (!IsSessionAssignedToTeacher(session, user)) return false;
                      var details = ParseDetails(session.Details);
                      var learnerId = DetailValue(details, "LearnerId");
                      return learnerId != "—"
                          ? learnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
                          : session.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase) &&
                            session.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase);
                  }))) ||
                 (CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) && user.Role.Equals("Parent", StringComparison.OrdinalIgnoreCase) &&
                  assignedParentEmails.Contains(user.Email))))
            .OrderBy(user => user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(user => user.FullName)
            .ToList();
    }

    public static IReadOnlyList<LearnEaseRecord> GetMessageConversation(string contactEmail, string relatedLearner = "")
    {
        if (!GetMessageContacts(relatedLearner).Any(user => user.Email.Equals(contactEmail, StringComparison.OrdinalIgnoreCase)))
            return Array.Empty<LearnEaseRecord>();

        var messages = _db.Records.Where(record => record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
            !record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase) &&
            ((record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
              MessageRecipient(record.Details).Equals(contactEmail, StringComparison.OrdinalIgnoreCase)) ||
             (record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
              MessageRecipient(record.Details).Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))))
            .Where(record => IsMessageInConversation(record, relatedLearner))
            .OrderBy(record => record.CreatedAt)
            .ToList();

        var unread = messages.Where(record => record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
            record.Status.Equals("Sent", StringComparison.OrdinalIgnoreCase) &&
            IsMessageInConversation(record, relatedLearner)).ToList();
        var senderMarker = $"\n[SenderEmail: {contactEmail}]";
        var relatedNotifications = _db.Notifications.Where(notification =>
            notification.UserEmail.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) && !notification.IsRead &&
            notification.Message.Contains(senderMarker, StringComparison.OrdinalIgnoreCase) &&
            IsNotificationInConversation(notification, relatedLearner) &&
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

    public static int GetUnreadMessageCount(string contactEmail, string relatedLearner = "")
    {
        if (!GetMessageContacts(relatedLearner).Any(user => user.Email.Equals(contactEmail, StringComparison.OrdinalIgnoreCase))) return 0;
        return _db.Records.Count(record =>
            record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
            record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
            MessageRecipient(record.Details).Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
            record.Status.Equals("Sent", StringComparison.OrdinalIgnoreCase) &&
            IsMessageInConversation(record, relatedLearner));
    }

    public static (string Text, DateTime? CreatedAt) GetMessagePreview(string contactEmail, string relatedLearner = "")
    {
        if (!GetMessageContacts(relatedLearner).Any(user => user.Email.Equals(contactEmail, StringComparison.OrdinalIgnoreCase)))
            return ("", null);
        var latest = _db.Records.Where(record => record.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
                !record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase) &&
                ((record.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
                  MessageRecipient(record.Details).Equals(contactEmail, StringComparison.OrdinalIgnoreCase)) ||
                 (record.Owner.Equals(contactEmail, StringComparison.OrdinalIgnoreCase) &&
                  MessageRecipient(record.Details).Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase))) &&
                IsMessageInConversation(record, relatedLearner))
            .OrderByDescending(record => record.CreatedAt)
            .FirstOrDefault();
        if (latest == null) return ("No messages yet", null);
        if (!string.IsNullOrWhiteSpace(relatedLearner) && string.IsNullOrWhiteSpace(MessageLearner(latest.Details)))
            return ("General/older message (no learner tag)", latest.CreatedAt);
        if (latest.Status.Equals("Unsent", StringComparison.OrdinalIgnoreCase)) return ("Message unsent", latest.CreatedAt);
        var text = GetMessageBody(latest).Replace('\r', ' ').Replace('\n', ' ').Trim();
        return (text.Length > 54 ? text[..51] + "..." : text, latest.CreatedAt);
    }

    public static string GetMessageBody(LearnEaseRecord record)
    {
        const string prefix = "Body: ";
        var bodyStart = record.Details.IndexOf(prefix, StringComparison.Ordinal);
        return bodyStart < 0 ? record.Details : record.Details[(bodyStart + prefix.Length)..].Trim();
    }

    public static bool IsMessageEdited(LearnEaseRecord record) =>
        record.Details.Split('\n').Any(line => line.StartsWith("[EditedAt:", StringComparison.OrdinalIgnoreCase));

    public static bool IsMessageAnnouncement(LearnEaseRecord record) =>
        record.Details.Split('\n').Any(line => line.Equals("Announcement: true", StringComparison.OrdinalIgnoreCase));

    public static void EditSentMessage(string messageId, string updatedBody)
    {
        updatedBody = updatedBody.Trim();
        if (string.IsNullOrWhiteSpace(updatedBody)) throw new ArgumentException("Write a message before saving your edit.");
        var record = GetEditableMessage(messageId);
        var bodyStart = record.Details.IndexOf("Body: ", StringComparison.Ordinal);
        if (bodyStart < 0) throw new InvalidOperationException("This message cannot be edited because its body is unavailable.");
        var header = record.Details[..bodyStart].Split('\n')
            .Where(line => !line.StartsWith("[EditedAt:", StringComparison.OrdinalIgnoreCase));
        var previousDetails = record.Details;
        record.Details = string.Join('\n', header) + $"[EditedAt: {DateTime.Now:O}]\nBody: {updatedBody}";
        try
        {
            Save();
        }
        catch
        {
            record.Details = previousDetails;
            throw;
        }
    }

    public static void UnsendMessage(string messageId)
    {
        var record = GetEditableMessage(messageId);
        var bodyMarker = "Body: ";
        var bodyStart = record.Details.IndexOf(bodyMarker, StringComparison.Ordinal);
        if (bodyStart < 0) throw new InvalidOperationException("This message cannot be unsent because its body is unavailable.");
        var previousStatus = record.Status;
        var previousDetails = record.Details;
        var header = record.Details[..bodyStart].Split('\n');
        var body = record.Details[(bodyStart + bodyMarker.Length)..];
        record.Details = string.Join('\n', header) + $"[UnsentAt: {DateTime.Now:O}]\n[UnsentPreviousStatus: {previousStatus}]\n{bodyMarker}{body}";
        record.Status = "Unsent";
        try
        {
            Save();
        }
        catch
        {
            record.Status = previousStatus;
            record.Details = previousDetails;
            throw;
        }
    }

    private static LearnEaseRecord GetEditableMessage(string messageId)
    {
        var record = _db.Records.FirstOrDefault(item => item.Id.Equals(messageId, StringComparison.OrdinalIgnoreCase) &&
            item.Module.Equals("Messages", StringComparison.OrdinalIgnoreCase) &&
            item.Owner.Equals(CurrentEmail, StringComparison.OrdinalIgnoreCase));
        if (record == null || !record.Status.Equals("Sent", StringComparison.OrdinalIgnoreCase) &&
            !record.Status.Equals("Read", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only your own sent messages can be edited or unsent.");
        if (IsMessageAnnouncement(record))
            throw new InvalidOperationException("Announcements cannot be edited or unsent from a direct conversation.");
        var recipient = MessageRecipient(record.Details);
        var learner = MessageLearner(record.Details);
        if (!GetMessageContacts(learner).Any(user => user.Email.Equals(recipient, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("This message is no longer available in your conversation access.");
        return record;
    }

    public static string GetMessageSenderName(LearnEaseRecord record) =>
        _db.Users.FirstOrDefault(user => user.Email.Equals(record.Owner, StringComparison.OrdinalIgnoreCase))?.FullName ?? record.Owner;

    private static string MessageRecipient(string details)
    {
        const string prefix = "ToEmail: ";
        var recipientLine = details.Split('\n').FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
        return recipientLine == null ? "" : recipientLine[prefix.Length..].Trim();
    }

    private static string MessageLearner(string details)
    {
        const string prefix = "Learner: ";
        var learnerLine = details.Split('\n').FirstOrDefault(line => line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return learnerLine == null ? "" : learnerLine[prefix.Length..].Trim();
    }

    private static bool IsMessageInConversation(LearnEaseRecord message, string relatedLearner)
    {
        var messageLearner = MessageLearner(message.Details);
        return string.IsNullOrWhiteSpace(relatedLearner) || string.IsNullOrWhiteSpace(messageLearner) ||
            messageLearner.Equals(relatedLearner, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNotificationInConversation(LearnEaseNotification notification, string relatedLearner)
    {
        if (string.IsNullOrWhiteSpace(relatedLearner)) return true;
        var learnerMarker = notification.Message.Split('\n')
            .FirstOrDefault(line => line.StartsWith("[Learner:", StringComparison.OrdinalIgnoreCase));
        return learnerMarker == null ||
            learnerMarker.Equals($"[Learner: {relatedLearner}]", StringComparison.OrdinalIgnoreCase);
    }

    public static int SendAnnouncement(string audience, string message)
    {
        if (!CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only administrators and teachers can send announcements.");
        message = message.Trim();
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Write an announcement before sending.");

        var allowedRoles = CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase)
            ? audience.Equals("Parents", StringComparison.OrdinalIgnoreCase)
                ? new[] { "Parent" }
                : throw new ArgumentException("Teachers can send announcements to parents only.")
            : audience switch
            {
                "Parents" => new[] { "Parent" },
                "Teachers" => new[] { "Teacher" },
                "Parents and teachers" => new[] { "Parent", "Teacher" },
                _ => throw new ArgumentException("Choose a valid announcement audience.")
            };
        var recipients = _db.Users.Where(user => allowedRoles.Contains(user.Role, StringComparer.OrdinalIgnoreCase)).ToList();
        if (CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
        {
            var assignedParentEmails = GetTeacherAssignedLearners().Select(learner => learner.Owner)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            recipients = recipients.Where(user => assignedParentEmails.Contains(user.Email)).ToList();
        }
        if (recipients.Count == 0) return 0;

        var createdRecords = recipients.Select(user => New("Messages", CurrentName,
            $"ToEmail: {user.Email}\nAnnouncement: true\nBody: {message}", "Sent", CurrentEmail)).ToList();
        var createdNotifications = recipients.Select(user => new LearnEaseNotification
        {
            UserEmail = user.Email,
            Title = "New announcement",
            Message = AddNotificationModuleMarker($"{CurrentName} shared an announcement.\n[SenderEmail: {CurrentEmail}]", "Messages")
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

    public static bool SendMessageTo(string recipientEmail, string message, out string error) =>
        SendMessageTo(recipientEmail, message, "", out error);

    public static bool SendMessageTo(string recipientEmail, string message, string relatedLearner, out string error)
    {
        recipientEmail = recipientEmail.Trim();
        message = message.Trim();
        relatedLearner = relatedLearner.Trim();
        if (!GetMessageContacts().Any(user => user.Email.Equals(recipientEmail, StringComparison.OrdinalIgnoreCase)))
        { error = "Choose a valid recipient for your account."; return false; }
        if (string.IsNullOrWhiteSpace(message))
        { error = "Write a message before sending."; return false; }
        if (!string.IsNullOrWhiteSpace(relatedLearner) &&
            (!CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase) ||
             !GetParentLearnerNames().Contains(relatedLearner, StringComparer.OrdinalIgnoreCase)))
        { error = "Choose one of your own learners for this conversation."; return false; }

        if (!GetMessageContacts(relatedLearner).Any(user => user.Email.Equals(recipientEmail, StringComparison.OrdinalIgnoreCase)))
        { error = "That recipient is not assigned to the selected learner."; return false; }

        var learnerContext = string.IsNullOrWhiteSpace(relatedLearner) ? "" : $"Learner: {relatedLearner}\n";
        var record = New("Messages", CurrentName, $"ToEmail: {recipientEmail}\n{learnerContext}Body: {message}", "Sent", CurrentEmail);
        var learnerMarker = string.IsNullOrWhiteSpace(relatedLearner) ? "" : $"\n[Learner: {relatedLearner}]";
        var notification = new LearnEaseNotification
        {
            UserEmail = recipientEmail,
            Title = "New message",
            Message = AddNotificationModuleMarker($"{CurrentName} sent you a message{(string.IsNullOrWhiteSpace(relatedLearner) ? "" : $" about {relatedLearner}")}.\n[SenderEmail: {CurrentEmail}]{learnerMarker}", "Messages")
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
        if (form is AdminEnrollment) return "Enrollment";
        if (form is AdminPrograms) return "Programs";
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
    private static bool _isNavigating;
    private static readonly Font StatusCellFont = new("Segoe UI", 9F, FontStyle.Bold);

    private static readonly Dictionary<string, Type> ParentRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Overview"] = typeof(ParentOverview), ["Programs"] = typeof(Prrograms), ["Enrollment"] = typeof(ParentEnrollment),
        ["Sessions"] = typeof(ParentSession), ["Learning Progress"] = typeof(LearningProgress), ["Documents"] = typeof(ParentDocument),
        ["Messages"] = typeof(ParentMessages), ["Billing"] = typeof(ParentBilling), ["Resources"] = typeof(ParentResources)
    };
    private static readonly Dictionary<string, Type> AdminRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Overview"] = typeof(AdminOverview), ["Learners"] = typeof(AdminLearners), ["Enrollment"] = typeof(AdminEnrollment),
        ["Sessions"] = typeof(AdminSessions), ["Team"] = typeof(AdminTeam), ["Payments"] = typeof(AdminPayments),
        ["Programs"] = typeof(AdminPrograms), ["Reports"] = typeof(AdminReports), ["Operations"] = typeof(AdminOperations),
        ["Resources"] = typeof(AdminResources), ["Messages"] = typeof(AdminMessages)
    };
    private static readonly Dictionary<string, Type> TeacherRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Overview"] = typeof(TeacherOverview), ["Learners"] = typeof(Teacher_sLearners), ["Learner's"] = typeof(Teacher_sLearners), ["Sessions"] = typeof(TeachersSession),
        ["Learning Progress"] = typeof(TeachersLearningProgress), ["Messages"] = typeof(TeachersMessages), ["Resources"] = typeof(TeachersResources)
    };

    public static void Attach(Form form)
    {
        form.Shown += (_, _) => form.BeginInvoke(new Action(() =>
        {
            if (!form.IsDisposed && form.Visible) ExecuteSafely(() => Refresh(form));
        }));
        if (!IsDedicatedForm(form))
            form.FormClosed += (_, _) =>
            {
                if (_isNavigating) return;
                AppServices.EndPortalSession();
                Application.ExitThread();
            };
        AttachAccountControls(form);
        ConfigureDedicatedForm(form);
        ConfigureScrollablePortal(form);
        ConfigureActiveNavigation(form);
        if (!IsDedicatedForm(form) && AppServices.ModuleFor(form) != "Messages" &&
            form is not (AdminResources or ParentResources or TeachersResources))
            ConfigureSchoolYearSelector(form);
        ConfigureSessionFilters(form);
        ConfigureLearnerActions(form);
        ConfigureDataGridViews(form);
        ConfigureInteractiveGridButtons(form);
        LearnEaseTheme.ApplyPortal(form);
        if (form is TeachersLearningProgress) ConfigureTeacherProgress(form);
        if (form is LearningProgress) ConfigureParentProgressInsights(form);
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
        AppServices.ReloadFromDatabase();
        var candidates = AppServices.GetPaymentInvoiceCandidates();
        if (candidates.Count == 0)
        {
            ThemedMessageBox.Show("There are no enrolled learners linked to an active parent account for an additional charge. Enrollment invoices are created during approval and appear in Billing.",
                "No eligible learners", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new PaymentInvoiceDialog(candidates);
        if (dialog.ShowDialog(owner) != DialogResult.OK || dialog.SelectedLearner == null) return;
        AppServices.CreatePaymentInvoice(dialog.SelectedLearner.RecordId, dialog.Category, dialog.Amount, dialog.Description);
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

        using var reviewDialog = new PaymentReviewDialog(invoice);
        if (reviewDialog.ShowDialog(form) != DialogResult.OK || reviewDialog.UpdatedStatus is not string status) return;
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

        if (form is AdminSessions or TeachersSession)
        {
            SetControlText(form, "guna2Button4", "Refresh Queue");
            SetControlText(form, "label11", "Parents request sessions for enrolled learners. Staff review requests and confirm or reschedule them.");
        }
        else if (form is ParentSession)
        {
            SetControlText(form, "label11", "Review your sessions here. You may cancel a requested or scheduled session by providing a reason.");
        }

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

        if (form is AdminSessions or TeachersSession)
        {
            var gridName = form is AdminSessions ? "dgvAdminSession" : "dgvTeacherSessions";
            if (FindControl(form, gridName) is DataGridView grid && !grid.Columns.Contains("sessionAction"))
            {
                grid.Columns.Add(new DataGridViewButtonColumn
                {
                    Name = "sessionAction",
                    HeaderText = "Decision",
                    UseColumnTextForButtonValue = false,
                    FillWeight = 18
                });
                grid.CellContentClick += (_, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "sessionAction") return;
                    var action = Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
                    if (action == "Review") ReviewSessionAction(form, grid, e.RowIndex);
                    else if (action == "View") ViewSessionDetails(form, grid, e.RowIndex);
                };
                grid.AccessibleName = "Session schedule and review actions";
            }
        }
        else if (form is ParentSession && FindControl(form, "dgvParentSession") is DataGridView parentGrid)
        {
            parentGrid.Enabled = true;
            parentGrid.ReadOnly = true;
            parentGrid.AllowUserToAddRows = false;
            parentGrid.AllowUserToDeleteRows = false;
            if (!parentGrid.Columns.Contains("sessionAction"))
                parentGrid.Columns.Add(new DataGridViewButtonColumn
                {
                    Name = "sessionAction",
                    HeaderText = "Action",
                    UseColumnTextForButtonValue = false,
                    FillWeight = 16
                });
            parentGrid.CellContentClick += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || parentGrid.Columns[e.ColumnIndex].Name != "sessionAction") return;
                var action = Convert.ToString(parentGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
                if (action == "Cancel") CancelParentSessionAction(form, parentGrid, e.RowIndex);
                else if (action == "View") ViewSessionDetails(form, parentGrid, e.RowIndex);
            };
            parentGrid.AccessibleName = "Your sessions and cancellation actions";
        }
    }

    private static LearnEaseRecord? FindSessionActionRecord(DataGridView grid, int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= grid.Rows.Count || grid.Rows[rowIndex].Tag is not string recordId) return null;
        return AppServices.GetRecords("Sessions").FirstOrDefault(record => record.Id == recordId);
    }

    private static void ReviewSessionAction(Form form, DataGridView grid, int rowIndex) => ExecuteSafely(() =>
    {
        var session = FindSessionActionRecord(grid, rowIndex);
        if (session == null)
        {
            ThemedMessageBox.Show("This session is no longer available. Refresh the schedule.", "Session unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SessionReviewDialog(session);
        if (dialog.ShowDialog(form) != DialogResult.OK) return;
        AppServices.UpdateSession(session.Id, dialog.SelectedStatus, dialog.SessionDate, dialog.SessionTime,
            dialog.CancellationReason, dialog.Attendance);
        Refresh(form);
        if (dialog.SelectedStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            ThemedMessageBox.Show("The session was cancelled. The parent and administrator were notified.",
                "Session cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private static void CancelParentSessionAction(Form form, DataGridView grid, int rowIndex) => ExecuteSafely(() =>
    {
        var session = FindSessionActionRecord(grid, rowIndex);
        if (session == null)
        {
            ThemedMessageBox.Show("This session is no longer available. Refresh the schedule.", "Session unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SessionCancellationDialog(session);
        if (dialog.ShowDialog(form) != DialogResult.OK) return;
        var details = ParseDetails(session.Details);
        DateTime.TryParse(DetailValue(details, "Date", "StartsAt"), System.Globalization.CultureInfo.InvariantCulture, out var startsAt);
        AppServices.UpdateSession(session.Id, "Cancelled", startsAt, DetailValue(details, "Time"), dialog.CancellationReason);
        if (FindControl(form, "guna2ComboBox2") is ComboBox statusFilter &&
            statusFilter.Items.Cast<object>().Any(item => item.ToString()?.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) == true))
            statusFilter.SelectedItem = statusFilter.Items.Cast<object>()
                .First(item => item.ToString()?.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) == true);
        Refresh(form);
        ThemedMessageBox.Show("The session was cancelled. The assigned teacher and administrator were notified.", "Session cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private static void ViewSessionDetails(Form form, DataGridView grid, int rowIndex) => ExecuteSafely(() =>
    {
        var session = FindSessionActionRecord(grid, rowIndex);
        if (session == null)
        {
            ThemedMessageBox.Show("This session is no longer available. Refresh the schedule.", "Session unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var details = ParseDetails(session.Details);
        var message = $"Learner: {session.Name}\nProgram: {DetailValue(details, "Program", "Program name")}\nTeacher: {DetailValue(details, "Therapist", "Teacher")}\nDate: {DetailValue(details, "Date", "StartsAt")}\nTime: {DetailValue(details, "Time")}\nStatus: {session.Status}\nCancellation reason: {DetailValue(details, "Cancellation reason")}\n\nNotes: {DetailValue(details, "Notes", "Description")}";
        ThemedMessageBox.Show(message, "Session details", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private static void ConfigureLearnerActions(Form form)
    {
        if (form is AdminLearners) SetControlText(form, "guna2Button4", "Review Enrollment");
        else if (form is Teacher_sLearners) SetControlText(form, "guna2Button4", "Refresh Learners");
    }

    private static void ConfigureInteractiveGridButtons(Form form)
    {
        var grid = form is ParentSession ? FindControl(form, "dgvParentSession") as DataGridView
            : form is AdminTeam ? FindControl(form, "dgvAdminSession") as DataGridView
            : null;
        if (grid == null || !grid.Columns.Cast<DataGridViewColumn>().Any(column => column is DataGridViewButtonColumn)) return;

        grid.ReadOnly = false;
        foreach (DataGridViewColumn column in grid.Columns)
            column.ReadOnly = column is not DataGridViewButtonColumn;
    }

    private static void EditTeamUserAction(Form form, DataGridView grid, int rowIndex) => ExecuteSafely(() =>
    {
        if (rowIndex < 0 || rowIndex >= grid.Rows.Count || grid.Rows[rowIndex].Tag is not string idText ||
            !Guid.TryParse(idText, out var userId))
        {
            ThemedMessageBox.Show("Select a valid user account first.", "User unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var user = AppServices.GetUsers().FirstOrDefault(account => account.Id == userId);
        if (user == null)
        {
            ThemedMessageBox.Show("This account is no longer available. Refresh the user list.", "User unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new AdminUserEditDialog(user);
        if (dialog.ShowDialog(form) != DialogResult.OK) return;
        try
        {
            AppServices.UpdateUserAccount(user.Id, dialog.FullName, dialog.Email, dialog.Phone);
        }
        catch (ArgumentException ex)
        {
            ThemedMessageBox.Show(ex.Message, "Account not updated", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Refresh(form);
        ThemedMessageBox.Show($"{dialog.FullName}'s account was updated.", "Account updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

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
            AutoScroll = form is not LearningProgress,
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

        void UpdateScrollableContentExtent()
        {
            if (form is LearningProgress) return;

            var contentBottom = contentPanel.Controls.Cast<Control>()
                .Select(control => control.Bottom)
                .DefaultIfEmpty(contentPanel.ClientSize.Height)
                .Max();
            contentPanel.AutoScrollMinSize = new Size(
                contentPanel.AutoScrollMinSize.Width,
                Math.Max(contentPanel.AutoScrollMinSize.Height, contentBottom + 16));
        }
        UpdateScrollableContentExtent();
        contentPanel.Resize += (_, _) => UpdateScrollableContentExtent();
        foreach (var control in contentControls)
            control.Resize += (_, _) => UpdateScrollableContentExtent();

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

    private static void ConfigureActiveNavigation(Form form)
    {
        var routes = AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? AdminRoutes
            : AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) ? TeacherRoutes : ParentRoutes;
        var activeRoute = routes.FirstOrDefault(route => route.Value == form.GetType()).Key;
        var sidebar = form.Controls.Cast<Control>().FirstOrDefault(control =>
            (control.Name.Equals("panel1", StringComparison.OrdinalIgnoreCase) ||
             control.Name.Equals("panel2", StringComparison.OrdinalIgnoreCase)) &&
            Descendants(control).OfType<Guna.UI2.WinForms.Guna2Button>().Any());
        if (sidebar == null) return;

        if (AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            var routeOrder = new[] { "Overview", "Learners", "Enrollment", "Sessions", "Team", "Payments", "Programs", "Reports", "Operations", "Resources", "Messages" };
            foreach (var route in routeOrder)
            {
                if (Descendants(sidebar).OfType<Guna.UI2.WinForms.Guna2Button>()
                    .Any(button => button.Text.Trim().Equals(route, StringComparison.OrdinalIgnoreCase))) continue;
                var button = new Guna.UI2.WinForms.Guna2Button
                {
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    BorderRadius = 9,
                    FillColor = Color.Transparent,
                    Font = new Font("Bahnschrift", 11F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(221, 229, 243),
                    Name = $"nav{route.Replace(" ", "")}",
                    Size = new Size(Math.Max(180, sidebar.ClientSize.Width - 24), 52),
                    Text = route,
                    TextAlign = HorizontalAlignment.Left
                };
                button.HoverState.FillColor = Color.FromArgb(38, 58, 103);
                sidebar.Controls.Add(button);
            }
            var routeButtons = Descendants(sidebar).OfType<Guna.UI2.WinForms.Guna2Button>()
                .Where(button => AdminRoutes.ContainsKey(button.Text.Trim()))
                .ToDictionary(button => button.Text.Trim(), StringComparer.OrdinalIgnoreCase);
            const int startTop = 221;
            const int routeSpacing = 52;
            for (var index = 0; index < routeOrder.Length; index++)
            {
                if (!routeButtons.TryGetValue(routeOrder[index], out var routeButton)) continue;
                routeButton.Location = new Point(12, startTop + index * routeSpacing);
                routeButton.Size = new Size(Math.Max(180, sidebar.ClientSize.Width - 29), 46);
                routeButton.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                routeButton.TextAlign = HorizontalAlignment.Center;
                routeButton.Font = new Font("Bahnschrift", 12F, FontStyle.Bold);
            }
            var settingsButton = Descendants(sidebar).OfType<Guna.UI2.WinForms.Guna2Button>()
                .FirstOrDefault(button => button.Text.Trim().Equals("Settings and Accessibility", StringComparison.OrdinalIgnoreCase));
            if (settingsButton != null)
                settingsButton.Location = new Point(12, startTop + routeOrder.Length * routeSpacing + 12);
            if (sidebar is ScrollableControl adminSidebar)
                adminSidebar.AutoScrollMinSize = new Size(0, Math.Max(1037, settingsButton?.Bottom + 16 ?? startTop + routeOrder.Length * routeSpacing + 28));
        }

        if (form is ParentOverview && FindControl(sidebar, "pnlOverviewScroll") is ScrollableControl overviewNavigation)
        {
            overviewNavigation.BackColor = Color.Navy;
            overviewNavigation.Dock = DockStyle.Fill;
            overviewNavigation.AutoScroll = true;
            var navigationButtons = sidebar.Controls.OfType<Guna.UI2.WinForms.Guna2Button>()
                .OrderBy(button => button.Top)
                .ToArray();
            foreach (var button in navigationButtons)
            {
                sidebar.Controls.Remove(button);
                overviewNavigation.Controls.Add(button);
            }

            void LayoutOverviewNavigation()
            {
                const int startTop = 221;
                const int routeSpacing = 62;
                foreach (var button in navigationButtons)
                {
                    var isSettings = button.Text.Trim().Equals("Settings and Accessibility", StringComparison.OrdinalIgnoreCase);
                    var routeIndex = Array.FindIndex(navigationButtons, item => ReferenceEquals(item, button));
                    var top = isSettings ? 905 : startTop + routeIndex * routeSpacing;
                    button.Location = new Point(12, top);
                    button.Size = new Size(Math.Max(180, overviewNavigation.ClientSize.Width - 29), 56);
                    button.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                }
                overviewNavigation.AutoScrollMinSize = new Size(0, Math.Max(1037,
                    navigationButtons.Select(button => button.Bottom).DefaultIfEmpty(overviewNavigation.Height).Max() + 16));
            }

            LayoutOverviewNavigation();
            overviewNavigation.Resize += (_, _) => LayoutOverviewNavigation();
        }

        if (sidebar is ScrollableControl scrollableSidebar)
        {
            scrollableSidebar.AutoScroll = true;
            var navigationBottom = Descendants(sidebar).OfType<Guna.UI2.WinForms.Guna2Button>()
                .Select(button => button.Bottom)
                .DefaultIfEmpty(sidebar.Height)
                .Max();
            scrollableSidebar.AutoScrollMinSize = new Size(0, Math.Max(sidebar.Height, navigationBottom + 16));
        }

        foreach (var button in Descendants(sidebar).OfType<Guna.UI2.WinForms.Guna2Button>())
        {
            button.BackColor = Color.Transparent;
            button.ForeColor = Color.FromArgb(221, 229, 243);
            button.FillColor = Color.Transparent;
            button.BorderRadius = 9;
            button.HoverState.FillColor = Color.FromArgb(38, 58, 103);
            button.HoverState.ForeColor = Color.White;
            if (string.Equals(button.Text.Trim(), activeRoute, StringComparison.OrdinalIgnoreCase))
            {
                button.BackColor = LearnEaseTheme.Blue;
                button.ForeColor = Color.White;
                button.FillColor = LearnEaseTheme.Blue;
                button.HoverState.FillColor = Color.FromArgb(65, 122, 224);
            }
        }
    }

    private static void FormatStatusCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var column = grid.Columns[e.ColumnIndex];
        if (!column.Name.Contains("status", StringComparison.OrdinalIgnoreCase) &&
            !column.HeaderText.Contains("status", StringComparison.OrdinalIgnoreCase)) return;

        var status = Convert.ToString(e.Value)?.Trim();
        if (string.IsNullOrWhiteSpace(status)) return;
        var normalized = status.ToLowerInvariant();
        var color = normalized switch
        {
            "completed" or "paid" or "enrolled" or "confirmed" or "approved" or "accepted" or "published" or "recorded" or "active" or "saved"
                => (Back: Color.FromArgb(230, 245, 236), Fore: Color.FromArgb(35, 112, 67)),
            "pending" or "requested" or "in review" or "submitted" or "rescheduled" or "under review" or "incomplete" or "changes requested" or "due"
                => (Back: Color.FromArgb(255, 246, 224), Fore: Color.FromArgb(143, 92, 15)),
            "overdue" or "cancelled" or "canceled" or "rejected" or "declined" or "absent"
                => (Back: Color.FromArgb(255, 234, 232), Fore: Color.FromArgb(160, 45, 35)),
            "archived" => (Back: Color.FromArgb(238, 241, 245), Fore: Color.FromArgb(90, 101, 117)),
            _ => (Back: Color.Empty, Fore: Color.Empty)
        };
        if (color.Back == Color.Empty) return;

        e.CellStyle.BackColor = color.Back;
        e.CellStyle.ForeColor = color.Fore;
        e.CellStyle.SelectionBackColor = color.Back;
        e.CellStyle.SelectionForeColor = color.Fore;
        e.CellStyle.Font = StatusCellFont;
        e.FormattingApplied = true;
    }

    private static void DrawEmptyGridState(object? sender, PaintEventArgs e)
    {
        if (sender is not DataGridView grid || grid.IsDisposed || grid.Rows.Count > 0) return;
        var bounds = new Rectangle(0, grid.ColumnHeadersHeight, grid.ClientSize.Width,
            Math.Max(0, grid.ClientSize.Height - grid.ColumnHeadersHeight));
        if (bounds.Height == 0) return;

        var form = grid.FindForm();
        var hasActiveFilter = form != null && Descendants(form).Any(control =>
            ((control.Name.Contains("search", StringComparison.OrdinalIgnoreCase) ||
              control.Name.Contains("filter", StringComparison.OrdinalIgnoreCase) ||
              control is TextBoxBase || control is Guna.UI2.WinForms.Guna2TextBox) &&
             !string.IsNullOrWhiteSpace(control.Text) &&
              !control.Text.StartsWith("All ", StringComparison.OrdinalIgnoreCase) &&
              !control.Text.StartsWith("Search", StringComparison.OrdinalIgnoreCase)));
        var (itemName, guidance) = grid.Name switch
        {
            "dgvTeacherLearnerProgress" or "dgvParentGoals" or "dgvCurrentGoals" or "dgvTeacherCurrentGoals" => ("progress updates", "Record a learner's goal achievement to see progress here."),
            "dgvProgressHistory" => ("progress records", "Recorded goal achievements and observations will appear here."),
            "dgvParentProgressNotes" => ("progress notes", "New observations from your learner's care team will appear here."),
            "dgvParentUpcomingSessions" or "dgvTeacherUpcomingSessions" or "dgvComingUpNext" => ("upcoming sessions", "Scheduled sessions will appear here when they are available."),
            "dgvResources" => ("learning resources", "Published guides will appear here. Try another search or category."),
            "dgvAdminPayments" or "dgvParentBilling" => ("payment records", "Payment updates will appear here when they are submitted."),
            "dgvParentDocu" => ("documents", "Uploaded learner documents will appear here."),
            "dgvAdminSession" when form is AdminTeam => ("team members", "Staff and parent accounts will appear here."),
            "dgvAdminSession" or "dgvParentSession" or "dgvTeacherSessions" => ("sessions", "Booked and requested sessions will appear here."),
            "dgvLearners" or "dgvTeacherLearners" => ("learners", "Learner profiles will appear here when they are enrolled or assigned."),
            "dgvAdminReports" => ("report records", "Records that match this report will appear here."),
            "dgvArchivedRecords" => ("archived records", "Items moved to the archive will appear here until they are restored."),
            _ => ("records", "Items for this section will appear here when they are available.")
        };
        var title = hasActiveFilter ? "No matching results" : $"No {itemName} yet";
        var description = hasActiveFilter ? "Try changing your search or clearing the active filter." : guidance;
        var centerX = bounds.Left + bounds.Width / 2;
        var contentWidth = Math.Min(460, Math.Max(180, bounds.Width - 48));
        var left = centerX - contentWidth / 2;
        if (bounds.Height < 132)
        {
            TextRenderer.DrawText(e.Graphics, title, grid.Font, bounds, LearnEaseTheme.MutedText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return;
        }

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var contentHeight = 126;
        var top = bounds.Top + Math.Max(12, (bounds.Height - contentHeight) / 2);
        var iconBounds = new Rectangle(centerX - 25, top, 50, 50);
        using (var iconBrush = new SolidBrush(Color.FromArgb(237, 244, 251)))
            e.Graphics.FillEllipse(iconBrush, iconBounds);
        using (var iconPen = new Pen(Color.FromArgb(86, 126, 169), 2))
        {
            var page = new Rectangle(centerX - 9, top + 11, 18, 27);
            e.Graphics.DrawRectangle(iconPen, page);
            e.Graphics.DrawLine(iconPen, page.Left + 4, page.Top + 9, page.Right - 4, page.Top + 9);
            e.Graphics.DrawLine(iconPen, page.Left + 4, page.Top + 15, page.Right - 4, page.Top + 15);
            e.Graphics.DrawLine(iconPen, page.Left + 4, page.Top + 21, page.Right - 4, page.Top + 21);
        }

        using var titleFont = new Font(grid.Font.FontFamily, 11F, FontStyle.Bold);
        using var detailFont = new Font(grid.Font.FontFamily, 9F, FontStyle.Regular);
        TextRenderer.DrawText(e.Graphics, title, titleFont, new Rectangle(left, top + 59, contentWidth, 24),
            LearnEaseTheme.Navy, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, description, detailFont, new Rectangle(left, top + 86, contentWidth, 40),
            LearnEaseTheme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    private static void ConfigureDataGridViews(Form form)
    {
        foreach (var progressBar in Descendants(form).OfType<Guna.UI2.WinForms.Guna2ProgressBar>())
        {
            progressBar.BorderRadius = Math.Max(progressBar.BorderRadius, 8);
            progressBar.FillColor = Color.FromArgb(223, 233, 244);
            progressBar.ProgressColor = Color.FromArgb(47, 111, 168);
            progressBar.ProgressColor2 = Color.FromArgb(73, 151, 196);
            progressBar.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            progressBar.Height = Math.Max(progressBar.Height, 18);
        }

        var grids = Descendants(form).OfType<DataGridView>().ToArray();
        foreach (var grid in grids)
        {
            if (form is AdminResources && grid.Name.Equals("dgvResources", StringComparison.Ordinal)) continue;
            var usesCustomProgressLayout = grid.Name is "dgvProgressHistory" or "dgvCurrentGoals" or
                "dgvTeacherCurrentGoals" or "dgvTeacherProgressDetails" or "dgvSessionObservations";
            grid.Enabled = true;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.Anchor = usesCustomProgressLayout
                ? AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                : AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grid.MinimumSize = Size.Empty;
            grid.AccessibleName = string.IsNullOrWhiteSpace(grid.AccessibleName)
                ? $"{form.Text} data table" : grid.AccessibleName;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = LearnEaseTheme.Navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 8, 0);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = LearnEaseTheme.Navy;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            grid.ColumnHeadersHeight = Math.Max(grid.ColumnHeadersHeight, 42);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.DefaultCellStyle.Padding = new Padding(12, 4, 8, 4);
            foreach (DataGridViewColumn column in grid.Columns)
            {
                column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                var measuredHeader = TextRenderer.MeasureText(column.HeaderText, grid.ColumnHeadersDefaultCellStyle.Font).Width + 28;
                column.MinimumWidth = Math.Max(column.MinimumWidth, measuredHeader);
                if (column is DataGridViewButtonColumn buttonColumn)
                {
                    var actionLabels = grid.Rows.Cast<DataGridViewRow>()
                        .Where(row => !row.IsNewRow)
                        .Select(row => Convert.ToString(row.Cells[column.Index].FormattedValue))
                        .Where(label => !string.IsNullOrWhiteSpace(label))
                        .Append(buttonColumn.Text)
                        .Append(column.HeaderText);
                    var measuredAction = actionLabels
                        .Select(label => TextRenderer.MeasureText(label, grid.DefaultCellStyle.Font).Width)
                        .DefaultIfEmpty(0)
                        .Max() + 48;
                    var actionWidth = Math.Clamp(measuredAction, 112, 280);
                    buttonColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    buttonColumn.MinimumWidth = actionWidth;
                    buttonColumn.Width = actionWidth;
                    buttonColumn.FillWeight = Math.Max(buttonColumn.FillWeight, 22);
                    buttonColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    buttonColumn.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
                    buttonColumn.DefaultCellStyle.Padding = new Padding(6, 4, 6, 4);
                }
            }
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.RowTemplate.Height = Math.Max(grid.RowTemplate.Height, 44);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 237, 249);
            grid.DefaultCellStyle.SelectionForeColor = LearnEaseTheme.Navy;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(247, 249, 252);
            grid.GridColor = LearnEaseTheme.Border;
            grid.RowTemplate.Height = Math.Max(grid.RowTemplate.Height, 40);
            grid.CellFormatting += FormatStatusCell;
            grid.CellToolTipTextNeeded += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
                var value = Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
                if (!string.IsNullOrWhiteSpace(value)) e.ToolTipText = value;
            };
            grid.Paint += DrawEmptyGridState;
            if (usesCustomProgressLayout)
            {
                grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
                grid.RowTemplate.Height = grid.Name.Equals("dgvProgressHistory", StringComparison.OrdinalIgnoreCase) ? 26
                    : grid.Name.Equals("dgvSessionObservations", StringComparison.OrdinalIgnoreCase) ? 30 : 36;
            }
            else
            {
                ResizeDataGridToContent(grid);
                if (grid.Parent is Control host)
                    host.Resize += (_, _) => ResizeDataGridToContent(grid);
            }
            if (form is not AdminResources) ConfigureArchiveActions(form, grid);
        }

        if (form is ParentDocument)
        {
            var documentTypeFilter = FindControl(form, "guna2ComboBox2") as ComboBox;
            if (documentTypeFilter != null)
            {
                FillCombo(form, "guna2ComboBox2", "All document types", "Birth certificate / age proof", "Medical or assessment report", "Enrollment form", "Medical record", "Assessment", "Other");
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
                ? "Enrollment invoices are created on approval. Add optional charges only for enrolled learners."
                : "View invoices, submit payment references, and track verification.");

            if (form is AdminPayments && FindControl(form, "btnCreateInvoice") is Control createInvoice)
            {
                createInvoice.Text = "Add additional charge";
                createInvoice.Click += (_, _) => CreatePaymentInvoice(form);
            }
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
                var statuses = new[] { "Incomplete", "In Review", "Changes Requested", "Approved - Payment Due", "Enrolled" }
                    .Concat(AppServices.GetRecords("Learners").Select(record => record.Status)
                        .Where(status => !string.IsNullOrWhiteSpace(status) && !status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase)))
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
                FillCombo(form, "guna2ComboBox2", "All statuses", "Incomplete", "In Review", "Changes Requested", "Approved - Payment Due", "Enrolled");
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
            WireEnrollmentStatusCard(form, "guna2Panel6", "label18", "Enrolled");
        }
        else if (form is AdminTeam)
        {
            SetControlText(form, "label10", "User accounts");
            SetControlText(form, "label11", "Edit names, contact details, and email addresses for parent and staff accounts.");
            SetControlText(form, "guna2Button4", "Add Employee");
            if (FindControl(form, "dgvAdminSession") is DataGridView userGrid)
            {
                userGrid.Enabled = true;
                userGrid.ReadOnly = true;
                userGrid.AccessibleName = "User accounts and edit actions";
                if (userGrid.Columns["program"] != null)
                    userGrid.Columns["program"].HeaderText = "Mobile number";
                if (!userGrid.Columns.Contains("editUser"))
                    userGrid.Columns.Add(new DataGridViewButtonColumn
                    {
                        Name = "editUser",
                        HeaderText = "Action",
                        Text = "Edit user",
                        UseColumnTextForButtonValue = true,
                        FillWeight = 16
                    });
                userGrid.CellContentClick += (_, e) =>
                {
                    if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && userGrid.Columns[e.ColumnIndex].Name == "editUser")
                        EditTeamUserAction(form, userGrid, e.RowIndex);
                };
            }
            if (FindControl(form, "guna2ComboBox2") is ComboBox roleFilter)
            {
                FillCombo(form, "guna2ComboBox2", "All roles", "Admin", "Teacher", "Parent");
                roleFilter.AccessibleName = "Filter user accounts by role";
                roleFilter.SelectedIndexChanged += (_, _) => RefreshRecordGrids(form);
            }

            var search = FindControl(form, "guna2TextBox1");
            if (search != null)
            {
                search.AccessibleName = "Search team members by name, email, or role";
                if (search is Guna.UI2.WinForms.Guna2TextBox textBox)
                    textBox.PlaceholderText = "Search user accounts...";
                search.TextChanged += (_, _) => RefreshRecordGrids(form);
            }
        }
    }

    private static void ConfigureArchiveActions(Form form, DataGridView grid)
    {
        if (grid.Columns.Count == 0) return;
        grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            LearnEaseRecord? record = null;
            if (e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count &&
                grid.Rows[e.RowIndex].Tag is string recordId)
                record = AppServices.GetRecordById(recordId);

            var menu = new ContextMenuStrip();
            if (record != null && !record.Status.Equals("Archived", StringComparison.OrdinalIgnoreCase) &&
                (AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                    record.Owner.Equals(AppServices.CurrentEmail, StringComparison.OrdinalIgnoreCase)) &&
                (!record.Module.Equals("Resources", StringComparison.OrdinalIgnoreCase) ||
                    AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
            {
                if (e.ColumnIndex >= 0) grid.CurrentCell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                menu.Items.Add($"Archive {record.Module.ToLowerInvariant()} record", null, (_, _) => ExecuteSafely(() =>
                {
                    AppServices.ArchiveRecord(record.Id);
                    Refresh(form);
                }));
                menu.Items.Add(new ToolStripSeparator());
            }
            menu.Items.Add($"Open archive ({AppServices.GetArchivedRecords().Count})", null, (_, _) => ShowArchiveDialog(form));
            LearnEaseTheme.StyleMenu(menu);
            menu.Show(Cursor.Position);
        };
    }

    private static void ShowArchiveDialog(Form owner)
    {
        using var dialog = new Form
        {
            BackColor = Color.White,
            Font = new Font("Bahnschrift", 10F),
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimumSize = new Size(760, 440),
            StartPosition = FormStartPosition.CenterParent,
            Text = "LearnEase — Archived records",
            Size = new Size(Math.Max(900, owner.Width - 120), Math.Max(560, owner.Height - 160))
        };
        var heading = new Label
        {
            Dock = DockStyle.Top,
            Height = 58,
            Padding = new Padding(20, 0, 0, 0),
            Text = "Archived records · restore an item to return it to its active list",
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Bahnschrift", 14F, FontStyle.Bold),
            ForeColor = Color.Navy
        };
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false,
            Name = "dgvArchivedRecords",
            ColumnHeadersHeight = 42,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.Navy, ForeColor = Color.White, Font = new Font("Bahnschrift", 10F, FontStyle.Bold), Padding = new Padding(10, 0, 6, 0) },
            DefaultCellStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9F), Padding = new Padding(10, 5, 6, 5), SelectionBackColor = Color.FromArgb(225, 237, 249), SelectionForeColor = Color.Navy }
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "module", HeaderText = "Type", FillWeight = 15 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Record", FillWeight = 24 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Archived status", FillWeight = 18 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Date", FillWeight = 15 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "details", HeaderText = "Details", FillWeight = 22 });
        grid.Columns.Add(new DataGridViewButtonColumn { Name = "restore", HeaderText = "Action", Text = "Restore", UseColumnTextForButtonValue = true, FillWeight = 12 });
        void Populate()
        {
            grid.Rows.Clear();
            foreach (var record in AppServices.GetArchivedRecords())
            {
                var previousStatus = ParseDetails(record.Details).GetValueOrDefault("ArchivedStatus", "Active");
                var row = grid.Rows.Add(record.Module, record.Name, previousStatus, record.CreatedAt.ToString("MMM d, yyyy"), record.Details);
                grid.Rows[row].Tag = record.Id;
                grid.Rows[row].Cells[4].ToolTipText = record.Details;
            }
        }
        grid.Paint += DrawEmptyGridState;
        grid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "restore" || grid.Rows[e.RowIndex].Tag is not string id) return;
            ExecuteSafely(() =>
            {
                AppServices.RestoreArchivedRecord(id);
                Refresh(owner);
                Populate();
            });
        };
        var close = new Button { Dock = DockStyle.Bottom, Height = 44, Text = "Close", DialogResult = DialogResult.Cancel };
        dialog.Controls.Add(grid);
        dialog.Controls.Add(close);
        dialog.Controls.Add(heading);
        Populate();
        dialog.CancelButton = close;
        LearnEaseTheme.StyleDialog(dialog);
        dialog.ShowDialog(owner);
    }

    private static void ResizeDataGridToContent(DataGridView grid)
    {
        var host = grid.Parent;
        if (host == null || grid.Dock != DockStyle.None) return;
        const int rightMargin = 32;
        const int bottomMargin = 32;
        var availableWidth = Math.Max(1, host.ClientSize.Width - grid.Left);
        var availableHeight = Math.Max(1, host.ClientSize.Height - grid.Top);
        grid.MinimumSize = new Size(Math.Min(320, availableWidth), Math.Min(140, availableHeight));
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
        var assignedLearners = AppServices.GetTeacherAssignedLearners();
        var learnersWithProgress = AppServices.GetRecords("Progress")
            .ToArray();
        var firstLearner = assignedLearners
            .OrderByDescending(learner => learnersWithProgress.Any(progress => ProgressBelongsToLearner(progress, learner)))
            .ThenByDescending(record => record.CreatedAt)
            .FirstOrDefault();
        if (FindControl(form, "TeachersProgLearnersDropdown") is Control learnerDropdown)
            learnerDropdown.Tag = firstLearner?.Id;
        if (FindControl(form, "label21") is Label learnerName)
            learnerName.Text = firstLearner?.Name ?? "No learners yet";
        ConfigureTeacherProgressInsights(form);
        RefreshTeacherProgress(form);
    }

    private static void ConfigureParentProgressInsights(Form form)
    {
        if (FindControl(form, "learningprogresspanelparent1") is Control metricsPanel &&
            FindControl(metricsPanel, "lblParentProgressUpdates") == null)
        {
            var cardWidth = Math.Max(180, (metricsPanel.ClientSize.Width - 54) / 2);
            AddMetricCard(metricsPanel, "Progress updates", "—", "lblParentProgressUpdates", new Point(18, 360));
            AddMetricCard(metricsPanel, "Average achievement", "—", "lblParentProgressAverage", new Point(36 + cardWidth, 360));
            AddMetricCard(metricsPanel, "Present / late logs", "—", "lblParentProgressAttendance", new Point(18, 490));
            AddMetricCard(metricsPanel, "Goals tracked", "—", "lblParentProgressGoals", new Point(36 + cardWidth, 490));
        }
    }

    private static void RefreshParentProgressInsights(Form form)
    {
        var learnerDropdown = FindControl(form, "AdminLearnerDropdown");
        var parentLearners = AppServices.GetRecords("Learners");
        var allProgress = AppServices.GetRecords("Progress");
        var selectedLearnerId = learnerDropdown?.Tag as string;
        var selectedLearner = parentLearners.FirstOrDefault(learner => learner.Id.Equals(selectedLearnerId, StringComparison.OrdinalIgnoreCase));
        if (selectedLearner == null)
        {
            selectedLearner = parentLearners.FirstOrDefault(learner => allProgress.Any(progress =>
                ProgressBelongsToLearner(progress, learner))) ?? parentLearners.FirstOrDefault();
            if (learnerDropdown != null) learnerDropdown.Tag = selectedLearner?.Id;
        }
        if (selectedLearner != null) SetControlText(form, "label21", selectedLearner.Name);

        var progress = allProgress
            .Where(record => selectedLearner != null && ProgressBelongsToLearner(record, selectedLearner))
            .ToArray();
        var parsed = progress.Select(record =>
        {
            var details = ParseDetails(record.Details);
            var achievementText = DetailValue(details, "Achievement").TrimEnd('%').Trim();
            var hasAchievement = decimal.TryParse(achievementText, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var achievement);
            return (Record: record, Goal: DetailValue(details, "Goal"), Attendance: DetailValue(details, "Attendance"),
                Observation: DetailValue(details, "Observation", "Notes"), HasAchievement: hasAchievement,
                Achievement: hasAchievement ? Math.Clamp(achievement, 0m, 100m) : 0m);
        }).ToArray();

        SetControlText(form, "lblParentProgressUpdates", parsed.Length.ToString());
        var latestGoals = GetLatestGoalAchievements(progress);
        SetControlText(form, "lblParentProgressAverage", latestGoals.Count == 0 ? "—" : $"{latestGoals.Average(item => item.Achievement):0}%");
        var attendanceEntries = parsed.Where(item => item.Attendance != "—").ToArray();
        var presentCount = attendanceEntries.Count(item => item.Attendance.Equals("Present", StringComparison.OrdinalIgnoreCase) ||
            item.Attendance.Equals("Late", StringComparison.OrdinalIgnoreCase));
        SetControlText(form, "lblParentProgressAttendance", attendanceEntries.Length == 0 ? "—" : $"{presentCount} / {attendanceEntries.Length}");
        SetControlText(form, "lblParentProgressGoals", parsed.Where(item => item.Goal != "—")
            .Select(item => item.Goal).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString());
    }

    private static void ConfigureTeacherProgressInsights(Form form)
    {
        if (FindControl(form, "LearnerProgressPanelForMoreMetrics") is Control metricsPanel &&
            FindControl(metricsPanel, "lblProgressMetricUpdates") == null)
        {
            AddMetricCard(metricsPanel, "Progress updates", "—", "lblProgressMetricUpdates", new Point(18, 350));
            AddMetricCard(metricsPanel, "Average achievement", "—", "lblProgressMetricAverage", new Point(280, 350));
            AddMetricCard(metricsPanel, "Present / late logs", "—", "lblProgressMetricAttendance", new Point(18, 492));
            AddMetricCard(metricsPanel, "Goals tracked", "—", "lblProgressMetricGoals", new Point(280, 492));
        }

        if (FindControl(form, "LearnerProgressPanelForMoreMetrics2") is Control historyPanel &&
            FindControl(historyPanel, "dgvTeacherProgressDetails") == null)
        {
            var existingGridBottom = historyPanel.Controls.OfType<DataGridView>()
                .Where(grid => !grid.Name.Equals("dgvTeacherProgressDetails", StringComparison.OrdinalIgnoreCase))
                .Select(grid => grid.Bottom)
                .DefaultIfEmpty(0)
                .Max();
            var gridTop = Math.Max(450, existingGridBottom == 0 ? 450 : existingGridBottom + 44);
            var grid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                ColumnHeadersHeight = 34,
                EnableHeadersVisualStyles = false,
                Location = new Point(18, gridTop),
                MultiSelect = false,
                Name = "dgvTeacherProgressDetails",
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(Math.Max(320, historyPanel.ClientSize.Width - 36), 230)
            };
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = LearnEaseTheme.Navy,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                SelectionBackColor = LearnEaseTheme.Navy,
                SelectionForeColor = Color.White
            };
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White,
                ForeColor = LearnEaseTheme.Text,
                SelectionBackColor = Color.FromArgb(216, 231, 244),
                SelectionForeColor = LearnEaseTheme.Navy,
                WrapMode = DataGridViewTriState.True
            };
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(242, 247, 252);
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Date", FillWeight = 15 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "goal", HeaderText = "Goal", FillWeight = 20 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "achievement", HeaderText = "Achievement", FillWeight = 14 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "attendance", HeaderText = "Attendance", FillWeight = 15 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "observation", HeaderText = "Observation", FillWeight = 36 });
            var title = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = LearnEaseTheme.Navy,
                Location = new Point(18, gridTop - 33),
                Text = "Recent progress records"
            };
            historyPanel.Controls.Add(title);
            historyPanel.Controls.Add(grid);
            void LayoutTeacherProgressDetails()
            {
                if (historyPanel.IsDisposed || grid.IsDisposed) return;
                title.Location = new Point(18, existingGridBottom + 18);
                grid.Location = new Point(18, title.Bottom + 8);
                grid.Size = new Size(Math.Max(1, historyPanel.ClientSize.Width - 36), 160);
                foreach (DataGridViewRow row in grid.Rows) row.Height = 28;
                EnsureProgressHistoryScrollExtent(historyPanel, grid.Bottom);
            }
            LayoutTeacherProgressDetails();
            historyPanel.Resize += (_, _) => LayoutTeacherProgressDetails();
            title.BringToFront();
            grid.BringToFront();
        }
    }

    private static void AddMetricCard(Control host, string title, string initialValue, string valueName, Point location)
    {
        var width = Math.Max(180, (host.ClientSize.Width - 54) / 2);
        var card = new Panel
        {
            BackColor = Color.White,
            Location = location,
            Size = new Size(width, 120),
            Name = valueName + "Card"
        };
        card.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, LearnEaseTheme.Border, ButtonBorderStyle.Solid);
        card.Controls.Add(new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = LearnEaseTheme.MutedText,
            Location = new Point(14, 14),
            Size = new Size(width - 28, 24),
            Text = title
        });
        card.Controls.Add(new Label
        {
            AutoEllipsis = true,
            Font = new Font("Segoe UI", 22F, FontStyle.Bold),
            ForeColor = LearnEaseTheme.Navy,
            Location = new Point(14, 44),
            Name = valueName,
            Size = new Size(width - 28, 52),
            Text = initialValue
        });
        host.Controls.Add(card);
        card.BringToFront();
    }

    private static void EnsureProgressHistoryScrollExtent(Control historyPanel, int contentBottom)
    {
        historyPanel.Height = Math.Max(historyPanel.Height, contentBottom + 18);
        if (historyPanel.Parent is not ScrollableControl scrollableHost) return;

        scrollableHost.AutoScroll = true;
        scrollableHost.AutoScrollMinSize = new Size(
            Math.Max(scrollableHost.ClientSize.Width, scrollableHost.AutoScrollMinSize.Width),
            Math.Max(scrollableHost.AutoScrollMinSize.Height, historyPanel.Bottom + 16));
    }

    private static void RefreshTeacherProgress(Form form)
    {
        if (FindControl(form, "label21") is not Label learnerName) return;
        var selectedLearnerId = FindControl(form, "TeachersProgLearnersDropdown")?.Tag as string;
        if (string.IsNullOrWhiteSpace(selectedLearnerId) && learnerName.Text != "No learners yet")
            selectedLearnerId = AppServices.GetTeacherAssignedLearners()
                .FirstOrDefault(learner => learner.Name.Equals(learnerName.Text, StringComparison.OrdinalIgnoreCase))?.Id;
        if (string.IsNullOrWhiteSpace(selectedLearnerId))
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
            RefreshTeacherProgressInsights(form, Array.Empty<LearnEaseRecord>());
            return;
        }

        var learner = AppServices.GetTeacherAssignedLearners()
            .FirstOrDefault(record => record.Id.Equals(selectedLearnerId, StringComparison.OrdinalIgnoreCase));
        if (learner == null)
        {
            learnerName.Text = "No learners yet";
            RefreshTeacherProgressInsights(form, Array.Empty<LearnEaseRecord>());
            return;
        }
        learnerName.Text = learner.Name;
        var progress = AppServices.GetRecords("Progress")
            .Where(record => ProgressBelongsToLearner(record, learner))
            .OrderByDescending(record => record.CreatedAt)
            .ToList();
        SetProgress(1, 0, "label37");
        SetProgress(2, 0, "label36");
        SetProgress(3, 0, "label35");
        SetControlText(form, "label33", $"Latest outcomes for {learner.Name}");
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

        RefreshTeacherProgressInsights(form, progress);
        var observations = progress.Take(3).ToArray();
        SetControlText(form, "label42", observations.Length == 0 ? "No progress recorded" : $"{observations[0].CreatedAt:d} · {DetailValue(ParseDetails(observations[0].Details), "Goal")}");
        SetControlText(form, "label6", observations.Length > 0 ? DetailValue(ParseDetails(observations[0].Details), "Observation") : "No observations have been recorded for this learner.");
        SetControlText(form, "label12", observations.Length > 1 ? DetailValue(ParseDetails(observations[1].Details), "Observation") : "");
        SetControlText(form, "label7", observations.Length > 2 ? DetailValue(ParseDetails(observations[2].Details), "Observation") : "");
        SetControlText(form, "label45", observations.Length > 0 ? DetailValue(ParseDetails(observations[0].Details), "Attendance") : "—");
        SetControlText(form, "label8", observations.Length > 1 ? DetailValue(ParseDetails(observations[1].Details), "Attendance") : "—");
        SetControlText(form, "label14", observations.Length > 2 ? DetailValue(ParseDetails(observations[2].Details), "Attendance") : "—");
    }

    private static void RefreshTeacherProgressInsights(Form form, IReadOnlyList<LearnEaseRecord> progress)
    {
        var parsed = progress.Select(record =>
        {
            var details = ParseDetails(record.Details);
            var achievementText = DetailValue(details, "Achievement").TrimEnd('%').Trim();
            var hasAchievement = decimal.TryParse(achievementText, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var achievement);
            return (Record: record, Details: details, Goal: DetailValue(details, "Goal"),
                Attendance: DetailValue(details, "Attendance"), Observation: DetailValue(details, "Observation", "Notes"),
                HasAchievement: hasAchievement, Achievement: hasAchievement ? Math.Clamp(achievement, 0m, 100m) : 0m);
        }).ToArray();

        SetControlText(form, "lblProgressMetricUpdates", parsed.Length.ToString());
        var latestGoals = GetLatestGoalAchievements(progress);
        SetControlText(form, "lblProgressMetricAverage", latestGoals.Count == 0 ? "—" : $"{latestGoals.Average(item => item.Achievement):0}%");
        var attendanceEntries = parsed.Where(item => item.Attendance != "—").ToArray();
        var presentCount = attendanceEntries.Count(item => item.Attendance.Equals("Present", StringComparison.OrdinalIgnoreCase) ||
            item.Attendance.Equals("Late", StringComparison.OrdinalIgnoreCase));
        SetControlText(form, "lblProgressMetricAttendance", attendanceEntries.Length == 0 ? "—" : $"{presentCount} / {attendanceEntries.Length}");
        SetControlText(form, "lblProgressMetricGoals", parsed.Where(item => item.Goal != "—")
            .Select(item => item.Goal).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString());

        if (FindControl(form, "dgvTeacherProgressDetails") is not DataGridView grid || grid.IsDisposed) return;
        grid.Rows.Clear();
        foreach (var item in parsed.Take(4))
        {
            var index = grid.Rows.Add(item.Record.CreatedAt.ToString("MMM d, yyyy"), item.Goal,
                item.HasAchievement ? $"{item.Achievement:0}%" : "—", item.Attendance, item.Observation);
            grid.Rows[index].Tag = item.Record.Id;
        }
        if (grid.Rows.Count == 0) grid.Rows.Add("—", "No progress records yet", "—", "—", "Log an update to see learner progress here.");
        foreach (DataGridViewRow row in grid.Rows) row.Height = 28;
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
            FillCombo(form, "guna2ComboBox1", "Teacher");

        if (form is ParentStartEnrollment)
            FillCombo(form, "guna2ComboBox4", ProgramCatalogController.GetCatalog().Select(program => program.Name).ToArray());

        if (form is ParentStartEnrollment && FindControl(form, "guna2ComboBox4") is ComboBox enrollmentProgramPicker)
        {
            form.ClientSize = new Size(912, 740);
            if (FindControl(form, "guna2Panel1") is Control consentPanel) consentPanel.Location = new Point(32, 590);
            if (FindControl(form, "guna2Button3") is Control cancelButton) cancelButton.Location = new Point(534, 680);
            if (FindControl(form, "guna2Button4") is Control submitButton) submitButton.Location = new Point(672, 680);

            if (FindControl(form, "guna2TextBox3") is Guna.UI2.WinForms.Guna2TextBox supportNeedsBox)
            {
                supportNeedsBox.Multiline = true;
                supportNeedsBox.ScrollBars = ScrollBars.Vertical;
                supportNeedsBox.TextAlign = HorizontalAlignment.Left;
                supportNeedsBox.PlaceholderText = "Describe support needs or helpful context...";
            }

            var feePreview = new Label
            {
                AccessibleName = "Selected program details, itemized charges, and estimated total",
                Text = "Select a program to see its details and estimated price.",
                BackColor = Color.FromArgb(239, 245, 255),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = LearnEaseTheme.Navy,
                Location = new Point(502, 240),
                Name = "lblEnrollmentFeePreview",
                Padding = new Padding(10, 5, 8, 4),
                Size = new Size(374, 74),
                TextAlign = ContentAlignment.MiddleLeft
            };
            form.Controls.Add(feePreview);
            enrollmentProgramPicker.SelectedIndex = -1;
            void UpdateFeePreview()
            {
                var selectedName = enrollmentProgramPicker.SelectedItem?.ToString();
                var selectedProgram = string.IsNullOrWhiteSpace(selectedName)
                    ? null
                    : ProgramCatalogController.GetCatalog().FirstOrDefault(program =>
                        program.Name.Equals(selectedName, StringComparison.OrdinalIgnoreCase));
                var hasConfiguredFee = selectedProgram != null && selectedProgram.Fee > 0m;
                feePreview.Text = selectedProgram == null
                    ? "Select a program to see its details and estimated price."
                    : !hasConfiguredFee
                        ? $"{selectedProgram.Name}\r\nFee not set — ask the center before applying."
                        : $"{selectedProgram.Name} · {selectedProgram.AgeRange}\r\nProgram: ₱{selectedProgram.Fee:N2} · Registration: ₱{selectedProgram.RegistrationFee:N2}\r\nAssessment: ₱{selectedProgram.AssessmentFee:N2} · Materials: ₱{selectedProgram.MaterialsFee:N2}\r\nEstimated total (demo): ₱{selectedProgram.TotalFee:N2}";
                if (FindControl(form, "guna2Button4") is Control submitButton)
                    submitButton.Enabled = hasConfiguredFee;
            }
            enrollmentProgramPicker.SelectedIndexChanged += (_, _) => UpdateFeePreview();
            UpdateFeePreview();

            var documentsPanel = new Panel
            {
                BackColor = Color.FromArgb(239, 245, 255),
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(32, 404),
                Name = "pnlEnrollmentDocuments",
                Size = new Size(846, 170)
            };
            documentsPanel.Controls.Add(new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = LearnEaseTheme.Navy,
                Location = new Point(12, 8),
                Text = "Required for review: upload both documents (PDF, JPG, or PNG; max 5 MB each)."
            });
            AddEnrollmentDocumentRow("Birth certificate / age proof", "lblEnrollmentBirthDocument", "btnEnrollmentBirthDocument", 46);
            AddEnrollmentDocumentRow("Medical or assessment report", "lblEnrollmentAssessmentDocument", "btnEnrollmentAssessmentDocument", 104);
            form.Controls.Add(documentsPanel);

            void AddEnrollmentDocumentRow(string title, string fileLabelName, string buttonName, int top)
            {
                documentsPanel.Controls.Add(new Label
                {
                    AutoSize = false,
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    Location = new Point(12, top + 5),
                    Size = new Size(240, 24),
                    Text = title
                });
                var fileLabel = new Label
                {
                    AutoEllipsis = true,
                    ForeColor = LearnEaseTheme.MutedText,
                    Location = new Point(260, top + 5),
                    Name = fileLabelName,
                    Size = new Size(370, 24),
                    Tag = "",
                    Text = "No file selected"
                };
                documentsPanel.Controls.Add(fileLabel);
                var choose = new Button { Location = new Point(650, top), Name = buttonName, Size = new Size(178, 32), Text = "Choose file..." };
                choose.Click += (_, _) =>
                {
                    using var picker = new OpenFileDialog
                    {
                        CheckFileExists = true,
                        Filter = "Enrollment documents (*.pdf;*.jpg;*.jpeg;*.png)|*.pdf;*.jpg;*.jpeg;*.png",
                        Title = $"Choose {title.ToLowerInvariant()}"
                    };
                    if (picker.ShowDialog(form) != DialogResult.OK) return;
                    var info = new FileInfo(picker.FileName);
                    if (info.Length == 0 || info.Length > 5 * 1024 * 1024)
                    {
                        MessageBox.Show("Choose a non-empty document no larger than 5 MB.", "Document size", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    fileLabel.Tag = picker.FileName;
                    fileLabel.Text = Path.GetFileName(picker.FileName);
                };
                documentsPanel.Controls.Add(choose);
            }
        }

        if (form is ParentBookSession)
        {
            if (FindControl(form, "guna2ComboBox1") is ComboBox learnerSelection)
            {
                var enrolledLearners = AppServices.GetEnrolledLearners();
                learnerSelection.Items.Clear();
                foreach (var learner in enrolledLearners.OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var duplicateName = enrolledLearners.Count(record => record.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase)) > 1;
                    var details = ParseDetails(learner.Details);
                    var displayName = duplicateName
                        ? $"{learner.Name} — {DetailValue(details, "Program", "Program name")}, age {DetailValue(details, "Age")}"
                        : learner.Name;
                    learnerSelection.Items.Add(new LearnerSelectionOption(learner, displayName));
                }
                if (learnerSelection.Items.Count > 0) learnerSelection.SelectedIndex = 0;
            }
            FillCombo(form, "guna2ComboBox2", ProgramCatalogController.GetCatalog().Select(program => program.Name).ToArray());
            if (FindControl(form, "guna2ComboBox1") is ComboBox learnerPicker && FindControl(form, "guna2ComboBox2") is ComboBox programPicker)
            {
                void MatchProgramToLearner()
                {
                    var learnerRecord = (learnerPicker.SelectedItem as LearnerSelectionOption)?.Learner;
                    var learnerProgram = learnerRecord == null ? "" : DetailValue(ParseDetails(learnerRecord.Details), "Program", "Program name");
                    if (learnerProgram != "—" && programPicker.Items.Contains(learnerProgram)) programPicker.SelectedItem = learnerProgram;
                }
                learnerPicker.SelectedIndexChanged += (_, _) => MatchProgramToLearner();
                MatchProgramToLearner();
            }
            FillCombo(form, "guna2ComboBox3", "9:00 AM", "10:00 AM", "11:00 AM", "1:00 PM", "2:00 PM", "3:00 PM", "4:00 PM");
            if (FindControl(form, "guna2ComboBox4") is ComboBox teacherPicker)
            {
                var teachers = AppServices.GetUsers().Where(user => user.Role.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(user => user.FullName, StringComparer.OrdinalIgnoreCase).ToArray();
                teacherPicker.Items.Clear();
                foreach (var teacher in teachers)
                {
                    var duplicateName = teachers.Count(item => item.FullName.Equals(teacher.FullName, StringComparison.OrdinalIgnoreCase)) > 1;
                    teacherPicker.Items.Add(new TeacherSelectionOption(teacher,
                        duplicateName ? $"{teacher.FullName} — {teacher.Email}" : teacher.FullName));
                }
                if (teacherPicker.Items.Count > 0) teacherPicker.SelectedIndex = 0;
            }
            var picker = FindControl(form, "guna2DateTimePicker1");
            var valueProperty = picker?.GetType().GetProperty("Value");
            if (valueProperty?.CanWrite == true) valueProperty.SetValue(picker, DateTime.Today);
        }

        if (form is TeachersLogProgress)
        {
            if (FindControl(form, "guna2ComboBox4") is ComboBox learnerPicker)
            {
                var assignedLearners = AppServices.GetTeacherAssignedLearners();
                learnerPicker.Items.Clear();
                foreach (var learner in assignedLearners.OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var duplicateName = assignedLearners.Count(record => record.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase)) > 1;
                    var details = ParseDetails(learner.Details);
                    var displayName = duplicateName
                        ? $"{learner.Name} — {DetailValue(details, "Program", "Program name")}, age {DetailValue(details, "Age")}"
                        : learner.Name;
                    learnerPicker.Items.Add(new LearnerSelectionOption(learner, displayName));
                }
                if (learnerPicker.Items.Count > 0) learnerPicker.SelectedIndex = 0;
            }
            FillCombo(form, "guna2ComboBox1", "Communication", "Reading", "Numeracy", "Daily living skills", "Social interaction");
            if (FindControl(form, "guna2ComboBox4") is ComboBox progressLearnerPicker &&
                FindControl(form, "guna2ComboBox2") is ComboBox completedSessionPicker)
            {
                progressLearnerPicker.SelectedIndexChanged += (_, _) => PopulateCompletedSessionOptions(progressLearnerPicker, completedSessionPicker);
                PopulateCompletedSessionOptions(progressLearnerPicker, completedSessionPicker);
            }
        }

        if (form is ParentStartEnrollment && FindControl(form, "guna2TextBox5") is Control parentContact && string.IsNullOrWhiteSpace(parentContact.Text))
            parentContact.Text = AppServices.CurrentPhone;

        if (form is ParentAddDocument)
        {
            if (FindControl(form, "guna2ComboBox1") is ComboBox learnerPicker)
            {
                var existingLearners = AppServices.GetRecords("Learners");
                var documentLearners = existingLearners.Concat(AppServices.GetRecords("Enrollment")
                    .Where(application => !existingLearners.Any(learner => learner.Owner.Equals(application.Owner, StringComparison.OrdinalIgnoreCase) &&
                        learner.Name.Equals(application.Name, StringComparison.OrdinalIgnoreCase))))
                    .OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase).ToArray();
                learnerPicker.Items.Clear();
                foreach (var learner in documentLearners)
                {
                    var duplicateName = documentLearners.Count(record => record.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase)) > 1;
                    var details = ParseDetails(learner.Details);
                    var displayName = duplicateName
                        ? $"{learner.Name} — {DetailValue(details, "Program", "Program name")}, age {DetailValue(details, "Age")}"
                        : learner.Name;
                    learnerPicker.Items.Add(new LearnerSelectionOption(learner, displayName));
                }
                if (learnerPicker.Items.Count > 0) learnerPicker.SelectedIndex = 0;
            }
            FillCombo(form, "guna2ComboBox2", "Enrollment form", "Birth certificate / age proof", "Medical or assessment report", "Medical record", "Assessment", "Other");
        }
    }

    private static void FillCombo(Form form, string name, params string[] values)
    {
        if (FindControl(form, name) is not ComboBox combo) return;
        combo.Items.Clear();
        combo.Items.AddRange(values.Cast<object>().ToArray());
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private sealed class LearnerSelectionOption(LearnEaseRecord learner, string displayName)
    {
        public LearnEaseRecord Learner { get; } = learner;
        public override string ToString() => displayName;
    }

    private sealed class SessionSelectionOption(LearnEaseRecord session, string displayName)
    {
        public LearnEaseRecord Session { get; } = session;
        public override string ToString() => displayName;
    }

    private static void PopulateCompletedSessionOptions(ComboBox learnerPicker, ComboBox sessionPicker)
    {
        sessionPicker.Items.Clear();
        if (learnerPicker.SelectedItem is not LearnerSelectionOption learner) return;
        foreach (var session in AppServices.GetCompletedSessionsForLearner(learner.Learner.Id))
        {
            var details = ParseDetails(session.Details);
            var date = DetailValue(details, "Date", "StartsAt");
            var time = DetailValue(details, "Time");
            var attendance = DetailValue(details, "Attendance");
            sessionPicker.Items.Add(new SessionSelectionOption(session, $"{date} · {time} · {attendance}"));
        }
        if (sessionPicker.Items.Count > 0) sessionPicker.SelectedIndex = 0;
    }

    private sealed class TeacherSelectionOption(LearnEaseUser teacher, string displayName)
    {
        public LearnEaseUser Teacher { get; } = teacher;
        public override string ToString() => displayName;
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
            bell.BringToFront();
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

        var profileDropdown = Descendants(form).FirstOrDefault(IsProfileDropdown);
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
        var expectedRoleLabel = AppServices.CurrentRole switch
        {
            "Admin" => "Administrator",
            "Parent" => "Parent / Guardian",
            _ => AppServices.CurrentRole
        };
        var roleLabel = Descendants(form).OfType<Label>().FirstOrDefault(label =>
            label.Text.Equals("Parent / Guardian", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals("Administrator", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals("Teacher", StringComparison.OrdinalIgnoreCase) ||
            label.Text.Equals(AppServices.CurrentRole, StringComparison.OrdinalIgnoreCase));
        if (roleLabel != null) roleLabel.Text = expectedRoleLabel;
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

    private static bool IsLearnerDropdown(Control control) =>
        control.Name.Contains("Learner", StringComparison.OrdinalIgnoreCase) &&
        control.Name.Contains("Dropdown", StringComparison.OrdinalIgnoreCase);

    private static bool IsProfileDropdown(Control control) =>
        control.Name.Contains("ProfDropdown", StringComparison.OrdinalIgnoreCase) ||
        control.Name.Contains("ProfileDropdown", StringComparison.OrdinalIgnoreCase);

    private static void RefreshAccountAndLearnerControls(Form form)
    {
        var profileDropdown = Descendants(form).FirstOrDefault(IsProfileDropdown);
        if (profileDropdown?.Parent is Control profileCard)
        {
            var labels = Descendants(profileCard).OfType<Label>().ToArray();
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

        var learnerRecords = form is ParentBilling
            ? AppServices.GetParentBillingLearners().AsEnumerable()
            : AppServices.GetEnrolledLearners().AsEnumerable();
        if (form is ParentDocument)
            learnerRecords = learnerRecords.Concat(AppServices.GetRecords("Enrollment"));
        var enrolledLearners = learnerRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.Name))
            .OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var learnerNames = enrolledLearners.Select(record => record.Name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (form is ParentBilling)
        {
            var selectedLearner = enrolledLearners.FirstOrDefault(record => record.Id.Equals(learnerDropdown.Tag as string, StringComparison.OrdinalIgnoreCase))
                ?? enrolledLearners.FirstOrDefault();
            if (selectedLearner == null)
            {
                learnerDropdown.Tag = null;
                if (learnerDropdown.Parent != null) learnerDropdown.Parent.Visible = false;
                return;
            }
            learnerDropdown.Tag = selectedLearner.Id;
            learnerDropdown.AccessibleDescription = $"Showing billing for {selectedLearner.Name} only.";
            if (learnerDropdown.Parent is Control billingLearnerCard)
            {
                billingLearnerCard.Visible = true;
                var billingLearnerLabel = billingLearnerCard.Controls.OfType<Label>().FirstOrDefault(label =>
                    !label.Text.Trim().TrimEnd(':').Equals("Learner", StringComparison.OrdinalIgnoreCase));
                if (billingLearnerLabel != null) billingLearnerLabel.Text = selectedLearner.Name;
            }
            return;
        }
        if (form is ParentDocument)
        {
            var selectedLearner = enrolledLearners.FirstOrDefault(record => record.Id.Equals(learnerDropdown.Tag as string, StringComparison.OrdinalIgnoreCase))
                ?? enrolledLearners.FirstOrDefault();
            if (selectedLearner == null)
            {
                learnerDropdown.Tag = null;
                if (learnerDropdown.Parent != null) learnerDropdown.Parent.Visible = false;
                return;
            }
            learnerDropdown.Tag = selectedLearner.Id;
            learnerDropdown.AccessibleDescription = $"Showing documents for {selectedLearner.Name} only.";
            if (learnerDropdown.Parent is Control documentLearnerCard)
            {
                documentLearnerCard.Visible = true;
                var learnerLabel = documentLearnerCard.Controls.OfType<Label>().FirstOrDefault(label =>
                    !label.Text.Trim().TrimEnd(':').Equals("Learner", StringComparison.OrdinalIgnoreCase));
                if (learnerLabel != null) learnerLabel.Text = selectedLearner.Name;
            }
            return;
        }
        var allSessionsSelected = form is ParentSession && learnerDropdown.Tag == null;
        if (learnerNames.Length == 0 && !allSessionsSelected)
        {
            learnerDropdown.Tag = null;
            learnerDropdown.AccessibleDescription = "No enrolled learners are linked to this account.";
            if (learnerDropdown.Parent != null) learnerDropdown.Parent.Visible = false;
            return;
        }
        if (allSessionsSelected)
        {
            learnerDropdown.AccessibleDescription = "Showing sessions for all learners.";
            if (learnerDropdown.Parent is Control allLearnersCard)
            {
                allLearnersCard.Visible = true;
                var allLearnersLabel = allLearnersCard.Controls.OfType<Label>().FirstOrDefault(label =>
                    !label.Text.Trim().TrimEnd(':').Equals("Learner", StringComparison.OrdinalIgnoreCase));
                if (allLearnersLabel != null) allLearnersLabel.Text = "All learners";
            }
            return;
        }

        if (form is ParentSession)
        {
            var selectedLearner = enrolledLearners.FirstOrDefault(record => record.Id.Equals(learnerDropdown.Tag as string, StringComparison.OrdinalIgnoreCase))
                ?? enrolledLearners.FirstOrDefault();
            if (selectedLearner == null)
            {
                learnerDropdown.Tag = null;
                if (learnerDropdown.Parent != null) learnerDropdown.Parent.Visible = false;
                return;
            }
            learnerDropdown.Tag = selectedLearner.Id;
            learnerDropdown.AccessibleDescription = $"Showing sessions for {selectedLearner.Name} only.";
            if (learnerDropdown.Parent is Control sessionLearnerCard)
            {
                sessionLearnerCard.Visible = true;
                var learnerLabel = sessionLearnerCard.Controls.OfType<Label>().FirstOrDefault(label =>
                    !label.Text.Trim().TrimEnd(':').Equals("Learner", StringComparison.OrdinalIgnoreCase));
                if (learnerLabel != null) learnerLabel.Text = selectedLearner.Name;
            }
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
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sign out", null, (_, _) =>
        {
            if (UserInterfacePreferencesStore.LoadForCurrentUser().ConfirmBeforeLogout &&
                MessageBox.Show("Are you sure you want to log out?", "LearnEase", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            AppServices.Logout(); Application.Restart();
        });
        LearnEaseTheme.StyleMenu(menu);
        menu.MinimumSize = new Size(300, 0);
        ShowAnchoredMenu(menu, anchor, true);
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
        var preferences = UserInterfacePreferencesStore.LoadForCurrentUser();
        if (!preferences.ShowNotifications)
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
                var notificationText = preferences.ShowNotificationPreviews
                    ? displayMessage
                    : "Open View details to read this notification.";
                var text = $"{prefix}{notification.Title}: {notificationText}";
                var item = new ToolStripMenuItem(text)
                {
                    AutoToolTip = preferences.ShowNotificationPreviews,
                    ToolTipText = preferences.ShowNotificationPreviews
                        ? $"{displayMessage}\nReceived {notification.CreatedAt:g}"
                        : $"Received {notification.CreatedAt:g}",
                    Width = 380
                };
                var targetModule = NotificationTargetModule(notification);
                var destination = NotificationDestination(targetModule);
                item.DropDownItems.Add(destination == null ? "No linked section" : $"Open {destination?.Key}", null, (_, _) => ExecuteSafely(() =>
                {
                    MarkNotificationReadAndRefresh(notification, bell);
                    if (destination != null) Navigate(owner, destination.Value.Value);
                })).Enabled = destination != null;
                item.DropDownItems.Add("View details", null, (_, _) => ExecuteSafely(() =>
                {
                    MarkNotificationReadAndRefresh(notification, bell);
                    ThemedMessageBox.Show($"{displayMessage}\n\nReceived {notification.CreatedAt:g}", notification.Title,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
                if (!notification.IsRead)
                    item.DropDownItems.Add("Mark as read", null, (_, _) => ExecuteSafely(() => MarkNotificationReadAndRefresh(notification, bell)));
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
        menu.MinimumSize = new Size(400, 0);
        ShowAnchoredMenu(menu, bell, false);
    }

    private static void ShowAnchoredMenu(ContextMenuStrip menu, Control anchor, bool alignRight)
    {
        var anchorScreen = anchor.PointToScreen(Point.Empty);
        var workArea = Screen.FromControl(anchor).WorkingArea;
        var preferred = menu.GetPreferredSize(Size.Empty);
        var width = Math.Min(Math.Max(preferred.Width, menu.MinimumSize.Width), workArea.Width - 16);
        var height = Math.Min(Math.Max(preferred.Height, 90), workArea.Height - 16);
        menu.MaximumSize = new Size(width, height);
        var x = alignRight ? anchorScreen.X + anchor.Width - width : anchorScreen.X;
        x = Math.Clamp(x, workArea.Left + 8, workArea.Right - width - 8);
        var y = anchorScreen.Y + anchor.Height;
        if (y + height > workArea.Bottom - 8) y = anchorScreen.Y - height;
        y = Math.Clamp(y, workArea.Top + 8, workArea.Bottom - height - 8);
        menu.Show(new Point(x, y));
    }

    private static string NotificationDisplayMessage(string message)
    {
        var senderMetadataStart = message.IndexOf("\n[SenderEmail:", StringComparison.Ordinal);
        var moduleMetadataStart = message.IndexOf("\n[Module:", StringComparison.OrdinalIgnoreCase);
        var metadataStart = senderMetadataStart < 0 ? moduleMetadataStart
            : moduleMetadataStart < 0 ? senderMetadataStart : Math.Min(senderMetadataStart, moduleMetadataStart);
        return metadataStart < 0 ? message : message[..metadataStart];
    }

    private static string NotificationTargetModule(LearnEaseNotification notification)
    {
        var marker = notification.Message.IndexOf("\n[Module:", StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
        {
            var valueStart = marker + "\n[Module:".Length;
            var valueEnd = notification.Message.IndexOf(']', valueStart);
            if (valueEnd > valueStart) return notification.Message[valueStart..valueEnd].Trim();
        }
        return AppServices.GuessNotificationModule(notification.Title, notification.Message);
    }

    private static KeyValuePair<string, Type>? NotificationDestination(string module)
    {
        var routeName = module;
        if (AppServices.CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        {
            if (module.Equals("Payments", StringComparison.OrdinalIgnoreCase)) routeName = "Billing";
            else if (module.Equals("Learners", StringComparison.OrdinalIgnoreCase)) routeName = "Enrollment";
        }
        else if (AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) &&
                 module.Equals("Learning Progress", StringComparison.OrdinalIgnoreCase)) routeName = "Learning Progress";

        var routes = AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? AdminRoutes
            : AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) ? TeacherRoutes : ParentRoutes;
        return routes.TryGetValue(routeName, out var type) ? new KeyValuePair<string, Type>(routeName, type) : null;
    }

    private static void MarkNotificationReadAndRefresh(LearnEaseNotification notification, Control bell)
    {
        AppServices.MarkNotificationRead(notification.Id);
        var remainingUnread = AppServices.UnreadNotificationCount;
        bell.AccessibleName = $"Notifications, {remainingUnread} unread";
        bell.AccessibleDescription = remainingUnread == 0 ? "All notifications have been read." : $"You have {remainingUnread} unread notifications.";
    }

    private static void ShowLearnerMenu(Control anchor)
    {
        var form = anchor.FindForm();
        var learnerLabel = anchor.Parent?.Controls.OfType<Label>().FirstOrDefault(label =>
            !label.Text.Trim().StartsWith("Learner", StringComparison.OrdinalIgnoreCase));
        var usesLearnerIdentity = form is LearningProgress or TeachersLearningProgress or ParentDocument or ParentSession;
        var ownedLearners = form is ParentDocument ? AppServices.GetRecords("Learners") : Array.Empty<LearnEaseRecord>();
        var learnerRecords = (form is ParentDocument
                ? ownedLearners.Concat(AppServices.GetRecords("Enrollment").Where(application =>
                    !ownedLearners.Any(learner => learner.Owner.Equals(application.Owner, StringComparison.OrdinalIgnoreCase) &&
                        learner.Name.Equals(application.Name, StringComparison.OrdinalIgnoreCase))))
                : AppServices.GetEnrolledLearners())
            .Where(record => !string.IsNullOrWhiteSpace(record.Name));
        var learners = (usesLearnerIdentity
                ? learnerRecords
                : learnerRecords.GroupBy(record => record.Name.Trim(), StringComparer.OrdinalIgnoreCase).Select(group => group.First()))
            .OrderBy(record => record.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var includeAllLearners = form is ParentSession;
        var popupPanel = new Panel { BackColor = Color.White, Size = new Size(300, 286) };
        var searchBox = new TextBox
        {
            Font = new Font("Segoe UI", 10F),
            Location = new Point(8, 8),
            Size = new Size(284, 32),
            PlaceholderText = "Search learners..."
        };
        var learnerList = new ListBox
        {
            Font = new Font("Segoe UI", 10F),
            IntegralHeight = false,
            Location = new Point(8, 48),
            Size = new Size(284, 230),
            BorderStyle = BorderStyle.FixedSingle,
            FormattingEnabled = true
        };
        learnerList.Format += (_, e) =>
        {
            if (e.ListItem is not LearnEaseRecord learner) return;
            var duplicateName = learners.Count(item => item.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase)) > 1;
            var details = ParseDetails(learner.Details);
            var program = DetailValue(details, "Program", "Program name");
            var age = DetailValue(details, "Age");
            e.Value = duplicateName ? $"{learner.Name} — {program}, age {age}" : learner.Name;
        };
        popupPanel.Controls.Add(learnerList);
        popupPanel.Controls.Add(searchBox);

        void PopulateLearners()
        {
            var query = searchBox.Text.Trim();
            learnerList.BeginUpdate();
            learnerList.Items.Clear();
            if (includeAllLearners && (string.IsNullOrWhiteSpace(query) || "All learners".Contains(query, StringComparison.OrdinalIgnoreCase)))
                learnerList.Items.Add("All learners");
            foreach (var learner in learners)
                if (string.IsNullOrWhiteSpace(query) || learner.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    learnerList.Items.Add(learner);
            if (learnerList.Items.Count == 0) learnerList.Items.Add("No matching learners");
            learnerList.EndUpdate();
        }

        var popup = new ToolStripDropDown { Padding = new Padding(1), AutoClose = true };
        popup.Items.Add(new ToolStripControlHost(popupPanel)
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Size = popupPanel.Size
        });
        searchBox.TextChanged += (_, _) => PopulateLearners();
        void SelectLearner()
        {
            if (learnerList.SelectedItem is string selectedName && selectedName == "All learners")
            {
                anchor.Tag = null;
                anchor.AccessibleDescription = "Showing sessions for all learners.";
                if (learnerLabel != null) learnerLabel.Text = selectedName;
            }
            else if (learnerList.SelectedItem is LearnEaseRecord learner)
            {
                anchor.Tag = form is ParentBilling || usesLearnerIdentity ? learner.Id : learner.Name;
                anchor.AccessibleDescription = form is ParentBilling
                    ? $"Showing billing for {learner.Name} only."
                    : $"Selected learner: {learner.Name}";
                if (learnerLabel != null) learnerLabel.Text = learner.Name;
            }
            else return;

            popup.Close();
            if (form != null) Refresh(form);
        }
        learnerList.Click += (_, _) => SelectLearner();
        learnerList.DoubleClick += (_, _) => SelectLearner();
        learnerList.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            SelectLearner();
        };

        PopulateLearners();
        popup.Show(anchor, new Point(Math.Min(0, anchor.Width - popupPanel.Width), anchor.Height));
        searchBox.Focus();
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
        if (text.Equals("Review Enrollment", StringComparison.OrdinalIgnoreCase))
        { TryNavigate(form, "Enrollment"); return; }
        if (text.Equals("Refresh Learners", StringComparison.OrdinalIgnoreCase) || text.Equals("Refresh Queue", StringComparison.OrdinalIgnoreCase))
        { Refresh(form); return; }
        if (text.Contains("Add Learner", StringComparison.OrdinalIgnoreCase))
        {
            if (module == "Team") { Open(typeof(AdminAddEmployee)); return; }
            if (module == "Sessions") { Refresh(form); return; }
            if (module == "Learners" && AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            { TryNavigate(form, "Enrollment"); return; }
            if (module == "Learners" && AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
            { Refresh(form); return; }
            ThemedMessageBox.Show("Learners enter the system through a parent enrollment application. Staff cannot create learner records directly.",
                "Use enrollment review", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (text.Contains("Enroll Learner", StringComparison.OrdinalIgnoreCase) || text.Contains("Start Enrollment", StringComparison.OrdinalIgnoreCase))
        { Open(typeof(ParentStartEnrollment)); return; }
        if (text.Contains("Add Resources", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Add a guide", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Suggest a guide", StringComparison.OrdinalIgnoreCase))
        {
            ResourceCatalogController.CreateResource(form);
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
            using var picker = new OpenFileDialog
            {
                Title = "Select a document",
                CheckFileExists = true,
                Filter = "Documents (*.pdf;*.jpg;*.jpeg;*.png)|*.pdf;*.jpg;*.jpeg;*.png"
            };
            if (picker.ShowDialog(form) == DialogResult.OK)
            {
                var info = new FileInfo(picker.FileName);
                if (info.Length == 0 || info.Length > 5 * 1024 * 1024)
                {
                    ThemedMessageBox.Show("Choose a non-empty document no larger than 5 MB.", "Document size", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return true;
                }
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
            else if (form is AdminAddLearner or TeacherAddLearner)
            {
                throw new InvalidOperationException("Learners must enter through a parent enrollment application. Staff cannot create learner records directly.");
            }
            else if (form is ParentStartEnrollment)
            {
                var name = FieldText(form, "guna2TextBox1");
                var ageText = FieldText(form, "guna2TextBox2");
                var program = SelectedValue(form, "guna2ComboBox4");
                var support = FieldText(form, "guna2TextBox3");
                var phone = FieldText(form, "guna2TextBox5");
                var consent = FindControl(form, "checkBox1") as CheckBox;
                if (string.IsNullOrWhiteSpace(name) || !int.TryParse(ageText, out var age) || age < 1 || age > 25 || string.IsNullOrWhiteSpace(program) || consent?.Checked != true)
                { MessageBox.Show("Enter the learner name, a valid age, program, and confirm consent.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (!AppServices.IsAgeEligibleForProgram(age, program, out var ageRequirement))
                { MessageBox.Show($"The selected program is for ages {ageRequirement}. Enter an age within that range or choose another program.", "Age requirement", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var birthProofPath = FindControl(form, "lblEnrollmentBirthDocument")?.Tag as string;
                var assessmentPath = FindControl(form, "lblEnrollmentAssessmentDocument")?.Tag as string;
                if (string.IsNullOrWhiteSpace(birthProofPath) || string.IsNullOrWhiteSpace(assessmentPath))
                { MessageBox.Show("Attach both a birth certificate or age proof and a medical or assessment report before submitting.", "Required documents", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (!File.Exists(birthProofPath) || !File.Exists(assessmentPath))
                { MessageBox.Show("One of the selected files is no longer available. Choose the documents again.", "Document not found", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var documents = new[]
                {
                    new EnrollmentDocumentUpload("Birth certificate / age proof", Path.GetFileName(birthProofPath), File.ReadAllBytes(birthProofPath)),
                    new EnrollmentDocumentUpload("Medical or assessment report", Path.GetFileName(assessmentPath), File.ReadAllBytes(assessmentPath))
                };
                AppServices.SubmitEnrollmentApplication(name, age, program, support, phone, documents);
            }
            else if (form is AdminBookSession or TeacherBookSession)
            {
                throw new InvalidOperationException("Only parents can submit session requests. Staff review requests from the Sessions queue.");
            }
            else if (form is ParentBookSession)
            {
                var learner = FindControl(form, "guna2ComboBox1") is ComboBox learnerPicker
                    ? learnerPicker.SelectedItem as LearnerSelectionOption
                    : null;
                var program = SelectedValue(form, "guna2ComboBox2");
                var time = SelectedValue(form, "guna2ComboBox3");
                var teacher = FindControl(form, "guna2ComboBox4") is ComboBox teacherPicker
                    ? teacherPicker.SelectedItem as TeacherSelectionOption
                    : null;
                if (learner == null || string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(time) || teacher == null)
                { MessageBox.Show("Choose a learner, program, time, and therapist.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var dateValue = FindControl(form, "guna2DateTimePicker1")?.GetType().GetProperty("Value")?.GetValue(FindControl(form, "guna2DateTimePicker1"));
                if (dateValue is not DateTime date || date.Date < DateTime.Today)
                { MessageBox.Show("Choose a session date that is today or later.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                AppServices.RequestSession(learner.Learner.Name, program, date, time, teacher.Teacher.FullName,
                    learner.Learner.Id, teacher.Teacher.Id.ToString("D"));
            }
            else if (form is ParentAddDocument)
            {
                var learner = FindControl(form, "guna2ComboBox1") is ComboBox learnerPicker
                    ? learnerPicker.SelectedItem as LearnerSelectionOption
                    : null;
                var documentType = SelectedValue(form, "guna2ComboBox2");
                if (form.Tag is not string source || !File.Exists(source) || learner == null || string.IsNullOrWhiteSpace(documentType))
                { MessageBox.Show("Choose a learner, document type, and file before saving.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var fileInfo = new FileInfo(source);
                if (fileInfo.Length == 0 || fileInfo.Length > 5 * 1024 * 1024 ||
                    !new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(source), StringComparer.OrdinalIgnoreCase))
                { MessageBox.Show("Choose a non-empty PDF, JPG, or PNG document no larger than 5 MB.", "Check the document", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var content = File.ReadAllBytes(source);
                var matchingApplication = AppServices.GetRecords("Enrollment")
                    .Where(application => application.Name.Equals(learner.Learner.Name, StringComparison.OrdinalIgnoreCase) &&
                        application.Owner.Equals(AppServices.CurrentEmail, StringComparison.OrdinalIgnoreCase) &&
                        new[] { "In Review", "Pending", "Changes Requested", "Incomplete" }.Contains(application.Status, StringComparer.OrdinalIgnoreCase))
                    .OrderByDescending(application => application.CreatedAt)
                    .FirstOrDefault();
                var enrollmentLink = matchingApplication == null ? "" : $"; EnrollmentId: {matchingApplication.Id}";
                AppServices.AddRecord("Documents", Path.GetFileName(source),
                    $"Learner: {learner.Learner.Name}; LearnerId: {learner.Learner.Id}; Type: {documentType}{enrollmentLink}; ContentBase64: {Convert.ToBase64String(content)}", "Uploaded");
            }
            else if (form is TeachersLogProgress)
            {
                var learnerOption = FindControl(form, "guna2ComboBox4") is ComboBox learnerPicker
                    ? learnerPicker.SelectedItem as LearnerSelectionOption
                    : null;
                var learner = learnerOption?.Learner;
                var sessionOption = FindControl(form, "guna2ComboBox2") is ComboBox sessionPicker
                    ? sessionPicker.SelectedItem as SessionSelectionOption
                    : null;
                var goal = SelectedValue(form, "guna2ComboBox1");
                var achievementText = FieldText(form, "guna2TextBox1");
                var observation = FieldText(form, "guna2TextBox2");
                var notes = FieldText(form, "guna2TextBox3");
                if (learner == null || sessionOption == null || string.IsNullOrWhiteSpace(goal) ||
                    !int.TryParse(achievementText, out var achievement) || achievement < 0 || achievement > 100 ||
                    string.IsNullOrWhiteSpace(observation))
                { MessageBox.Show("Choose a learner and completed session, select a goal, enter achievement from 0 to 100, and provide an observation.", "Check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                AppServices.RecordProgressForSession(learner.Id, sessionOption.Session.Id, goal, achievement, observation, notes);
            }

            foreach (var openForm in Application.OpenForms.Cast<Form>().Where(openForm => !ReferenceEquals(openForm, form)).ToArray())
                Refresh(openForm);
            if (form is ParentStartEnrollment)
            {
                var selectedProgramName = SelectedValue(form, "guna2ComboBox4");
                var selectedProgram = ProgramCatalogController.GetCatalog().FirstOrDefault(program =>
                    program.Name.Equals(selectedProgramName, StringComparison.OrdinalIgnoreCase));
                var feeMessage = selectedProgram == null
                    ? "The selected program fee could not be loaded. Contact the center before paying."
                    : $"Program: {selectedProgram.Name}\n{AppServices.BuildFeeBreakdown(selectedProgram)}\nEstimated total (demo): ₱{selectedProgram.TotalFee:N2}";
                MessageBox.Show($"Enrollment application submitted for review.\n\n{feeMessage}\n\nThe invoice will appear in Billing after admin approval. Enrollment is finalized after payment is verified.",
                    "Application submitted", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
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
        var relatedLearner = MessageCenterController.GetSelectedLearner(form);

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            ThemedMessageBox.Show("Choose someone from the conversations panel before sending.", "Message not sent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!AppServices.SendMessageTo(recipientEmail, message, relatedLearner, out var error))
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
        if (!AppServices.CurrentRole.Equals("Parent", StringComparison.OrdinalIgnoreCase))
        {
            ThemedMessageBox.Show("Parents submit session requests. Teachers and administrators review and confirm requests from the Sessions queue.",
                "Session requests", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (AppServices.GetEnrolledLearners().Count == 0)
        {
            ThemedMessageBox.Show("Session requests are available after a learner's enrollment is approved and payment is verified.",
                "No enrolled learner yet", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Open(typeof(ParentBookSession));
    }

    private static void ShowAccessibilitySettings(Form owner)
    {
        if (_isNavigating || owner.IsDisposed || !owner.Visible) return;

        var reduceMotion = UserInterfacePreferencesStore.LoadForCurrentUser().ReduceMotion;
        var settings = new SettingsAccessibilityForm(owner) { Opacity = reduceMotion ? 1 : 0 };
        _isNavigating = true;
        settings.Shown += (_, _) =>
        {
            if (!reduceMotion) FadeIn(settings);
            try
            {
                foreach (var openPortal in Application.OpenForms.Cast<Form>()
                    .Where(open => !ReferenceEquals(open, settings) && IsPortalRouteForm(open))
                    .ToArray())
                    openPortal.Close();
            }
            finally
            {
                _isNavigating = false;
            }
        };
        settings.FormClosed += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(AppServices.CurrentRole)) return;
            var routes = AppServices.CurrentRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? AdminRoutes
                : AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase) ? TeacherRoutes : ParentRoutes;
            if (routes.TryGetValue("Overview", out var overviewType) && Activator.CreateInstance(overviewType) is Form overview)
            {
                overview.StartPosition = FormStartPosition.CenterScreen;
                overview.Opacity = reduceMotion ? 1 : 0;
                if (!reduceMotion) overview.Shown += (_, _) => FadeIn(overview);
                overview.Show();
            }
        };
        try
        {
            settings.Show();
        }
        catch
        {
            _isNavigating = false;
            settings.Dispose();
            throw;
        }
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
            next.Opacity = 0;
            next.Shown += (_, _) =>
            {
                FadeIn(next);
                try
                {
                    foreach (var openPortal in Application.OpenForms.Cast<Form>()
                        .Where(open => !ReferenceEquals(open, next) && IsPortalRouteForm(open))
                        .ToArray())
                        openPortal.Close();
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

    private static bool IsPortalRouteForm(Form form) =>
        ParentRoutes.Values.Concat(AdminRoutes.Values).Concat(TeacherRoutes.Values).Contains(form.GetType());

    private static void FadeIn(Form form)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 8 };
        timer.Tick += (_, _) =>
        {
            if (form.IsDisposed)
            {
                timer.Stop();
                timer.Dispose();
                return;
            }

            form.Opacity = Math.Min(1, form.Opacity + 0.25);
            if (form.Opacity >= 1)
            {
                timer.Stop();
                timer.Dispose();
            }
        };
        form.FormClosed += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
        };
        timer.Start();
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
        try { AppServices.AddStaffAccount(dialog.FullName, dialog.Email, dialog.Password, dialog.Role); MessageBox.Show("Staff account created successfully."); }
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
            else if (label.Text.Equals("Administrator", StringComparison.OrdinalIgnoreCase) ||
                     label.Text.Equals("Parent / Guardian", StringComparison.OrdinalIgnoreCase) ||
                     label.Text.Equals("Teacher", StringComparison.OrdinalIgnoreCase))
                label.Text = AppServices.CurrentRole switch { "Admin" => "Administrator", "Parent" => "Parent / Guardian", _ => AppServices.CurrentRole };
        }
        RefreshAccountAndLearnerControls(form);

        if (form is ParentOverview parentOverview)
        {
            var hasLearner = AppServices.GetEnrolledLearners().Any();
            var applications = AppServices.GetRecords("Enrollment");
            var hasPendingApplication = applications.Any(record => IsPendingStatus(record.Status));
            var hasApprovedAwaitingPayment = applications.Any(record => record.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase));
            var hasChangesRequested = applications.Any(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase) ||
                record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase));
            parentOverview.UpdateDashboardEmptyState(hasLearner, hasPendingApplication, hasApprovedAwaitingPayment, hasChangesRequested);
        }
        if (form is AdminOverview or AdminReports or AdminOperations or TeacherOverview or ParentOverview) RefreshDashboardMetrics(form);
        if (form is TeachersLearningProgress) RefreshTeacherProgress(form);
        if (form is LearningProgress) RefreshParentProgressInsights(form);
        if (form is AdminEnrollment adminEnrollment) adminEnrollment.RefreshApplications();
        if (form is AdminPrograms adminPrograms) adminPrograms.RefreshPrograms();
        ProgressHistoryController.Refresh(form);
        ProgramCatalogController.Refresh(form);
        if (form is AdminMessages or ParentMessages or TeachersMessages) MessageCenterController.Refresh(form, reloadDatabase: false);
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
        var duePayments = payments.Where(IsOutstandingPayment).ToList();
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
            SetControlText(form, "lblAcrossNumActiveGoals", $"{goalsWithProgress.Count} learner-goal{(goalsWithProgress.Count == 1 ? "" : "s")} with progress");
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
                programGrid.Columns[0].FillWeight = 68;
                programGrid.Columns[1].FillWeight = 32;
                var programGroups = enrolledLearners
                    .Select(record => LearnerProgram(record))
                    .Where(program => !string.IsNullOrWhiteSpace(program) && program != "—")
                    .GroupBy(program => program, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
                foreach (var program in ProgramCatalogController.GetCatalog())
                    programGrid.Rows.Add(program.Name, programGroups.GetValueOrDefault(program.Name, 0));
                foreach (var program in programGroups.Where(group => !ProgramCatalogController.GetCatalog().Any(item =>
                    item.Name.Equals(group.Key, StringComparison.OrdinalIgnoreCase))).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
                    programGrid.Rows.Add(program.Key, program.Value);
            }
        }
        else if (form is AdminOperations operations)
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
                        record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase));
                foreach (var program in ProgramCatalogController.GetCatalog())
                {
                    var count = activeLearners.Count(record => LearnerProgram(record).Equals(program.Name, StringComparison.OrdinalIgnoreCase));
                    var rowIndex = capacityGrid.Rows.Add(program.Name, $"{count} / 8");
                    capacityGrid.Rows[rowIndex].Cells[1].ToolTipText = $"{count} active learner{(count == 1 ? "" : "s")} out of 8 capacity.";
                }
            }

            var nearTermSessions = upcomingSessions.Where(session => session.StartsAt <= DateTime.Now.AddDays(14)).ToArray();
            var scheduleRows = nearTermSessions.Take(8).Select(session =>
                (SessionLearnerName(session.Record), DetailValue(ParseDetails(session.Record.Details), "Program"),
                    $"{session.StartsAt:ddd, MMM d} · {SessionTime(session.Record, session.StartsAt)}",
                    SessionTherapist(session.Record), session.Record.Status));
            var completedThisMonth = sessions.Count(record => record.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) &&
                TryGetSessionDateTime(record, out var completedAt) &&
                completedAt.Month == DateTime.Today.Month && completedAt.Year == DateTime.Today.Year);
            operations.UpdateScheduleDashboard(scheduleRows, nearTermSessions.Length, completedThisMonth, pendingSessions);
        }
        else if (form is AdminReports)
        {
            SetControlText(form, "AdminEnrolledlearners", enrolledLearners.Count.ToString());
            SetControlText(form, "lblNumOfRecords", $"{learners.Count} total learner records");
            SetControlText(form, "AdminCompletedSessions", completedSessions.ToString());
            SetControlText(form, "lblTotalNumOfSessionRecord", $"{sessions.Count} total session records");
            SetControlText(form, "AdminCollections", $"₱{paidCollections:N2}");
            SetControlText(form, "label6", $"{payments.Count(payment => payment.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase))} verified payments");
            var learnerReportRows = enrolledLearners.Select(learner =>
            {
                var learnerPayments = payments.Where(payment =>
                {
                    var paymentDetails = ParseDetails(payment.Details);
                    var paymentLearnerId = DetailValue(paymentDetails, "LearnerId");
                    return paymentLearnerId != "—"
                        ? paymentLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
                        : payment.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase) &&
                          DetailValue(paymentDetails, "Learner", "Student").Equals(learner.Name, StringComparison.OrdinalIgnoreCase);
                }).ToArray();
                var learnerSessions = sessions.Where(session =>
                {
                    var sessionLearnerId = DetailValue(ParseDetails(session.Details), "LearnerId");
                    return sessionLearnerId != "—"
                        ? sessionLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
                        : session.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase) &&
                          SessionLearnerName(session).Equals(learner.Name, StringComparison.OrdinalIgnoreCase);
                }).ToArray();
                var learnerGoals = GetLatestGoalAchievements(progress.Where(record =>
                {
                    var progressLearnerId = DetailValue(ParseDetails(record.Details), "LearnerId");
                    return progressLearnerId != "—"
                        ? progressLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
                        : record.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase) &&
                          record.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase);
                }));
                var averageProgress = learnerGoals.Count == 0 ? "—" : $"{Math.Round(learnerGoals.Average(goal => goal.Achievement)):0}%";
                var paid = learnerPayments.Where(payment => payment.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)).Sum(ParsePaymentAmount);
                var balance = learnerPayments.Where(IsOutstandingPayment).Sum(ParsePaymentAmount);
                return (Learner: learner.Name, Program: DetailValue(ParseDetails(learner.Details), "Program", "Program name"),
                    Sessions: learnerSessions.Length, Progress: averageProgress, Paid: paid, Balance: balance);
            }).ToArray();
            var reports = (AdminReports)form;
            reports.UpdateLearnerReport(learnerReportRows);
            var reportedOutstanding = payments.Where(IsOutstandingPayment).Sum(ParsePaymentAmount);
            var averageProgress = goalsWithProgress.Count == 0 ? "—"
                : $"{Math.Round(goalsWithProgress.Average(goal => goal.Achievement), MidpointRounding.AwayFromZero):0}%";
            reports.UpdateReportSummary(sessions.Count, progress.Count, upcomingSessions.Count, averageProgress, reportedOutstanding);
            reports.UpdatePaymentStatusChart(payments);
        }
        else if (form is TeacherOverview)
        {
            var assignedSessions = sessions.Where(record => SessionTherapist(record).Equals(AppServices.CurrentName, StringComparison.OrdinalIgnoreCase)).ToList();
            var assignedLearners = enrolledLearners.Where(learner => assignedSessions.Any(session =>
            {
                var sessionLearnerId = DetailValue(ParseDetails(session.Details), "LearnerId");
                return sessionLearnerId != "—"
                    ? sessionLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
                    : SessionLearnerName(session).Equals(learner.Name, StringComparison.OrdinalIgnoreCase) &&
                      session.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase);
            })).ToList();
            var enrolledAssignedKeys = assignedLearners.Select(record => $"{record.Owner}\u001f{record.Name}")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var assignedProgress = progress.Where(record => enrolledAssignedKeys.Contains($"{record.Owner}\u001f{record.Name}")).ToList();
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
            var parentProgress = progress.Where(record => enrolledLearners.Any(learner =>
                ProgressBelongsToLearner(record, learner))).ToList();
            var latestAchievements = GetLatestGoalAchievements(parentProgress);
            var averageAchievement = latestAchievements.Count == 0
                ? (int?)null
                : (int)Math.Round(latestAchievements.Average(item => item.Achievement));
            var outstanding = duePayments.Sum(ParsePaymentAmount);
            SetControlText(form, "label1", AppServices.CurrentName);
            var approvedAwaitingPayment = AppServices.GetParentBillingLearners().Count(record => record.Status.Equals("Approved - Payment Due", StringComparison.OrdinalIgnoreCase));
            SetControlText(form, "label15", "Enrolled learners");
            SetControlText(form, "label14", enrolledLearners.Count.ToString());
            var parentProgram = enrolledLearners.FirstOrDefault() is { } learner ? LearnerProgram(learner) : "";
            SetControlText(form, "label13", string.IsNullOrWhiteSpace(parentProgram) || parentProgram == "—" ? "No program assigned" : parentProgram);
            SetControlText(form, "label17", upcomingSessions.Count.ToString());
            SetControlText(form, "label16", $"{completedSessions} completed session{(completedSessions == 1 ? "" : "s")}");
            var nextSession = upcomingSessions.FirstOrDefault();
            SetControlText(form, "label8", nextSession.Record == null ? "—" : nextSession.StartsAt.ToString("MMM d"));
            SetControlText(form, "label12", nextSession.Record == null
                ? "No upcoming session"
                : $"{SessionTime(nextSession.Record, nextSession.StartsAt)} · {DetailValue(ParseDetails(nextSession.Record.Details), "Program")}");
            SetControlText(form, "label20", averageAchievement.HasValue ? $"{averageAchievement.Value}%" : "—");
            SetControlText(form, "label19", $"Across {latestAchievements.Count} learner-goal{(latestAchievements.Count == 1 ? "" : "s")} with progress records");
            SetControlText(form, "label24", "Outstanding Balance");
            SetControlText(form, "label23", $"₱{outstanding:N0}");
            SetControlText(form, "label22", approvedAwaitingPayment > 0
                ? $"{duePayments.Count} outstanding payment{(duePayments.Count == 1 ? "" : "s")} · {approvedAwaitingPayment} approved learner{(approvedAwaitingPayment == 1 ? "" : "s")} awaiting payment"
                : $"{duePayments.Count} outstanding payment{(duePayments.Count == 1 ? "" : "s")}");
            var latestObservation = parentProgress.OrderByDescending(record => record.CreatedAt)
                .Select(record => DetailValue(ParseDetails(record.Details), "Observation", "Notes"))
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value) && value != "—");
            SetControlText(form, "label26", latestObservation ?? "No progress observation has been recorded yet.");
            SetControlText(form, "label28", "Your care team");
            if (FindControl(form, "dgvParentGoals") is DataGridView parentGoalsGrid)
            {
                parentGoalsGrid.Rows.Clear();
                foreach (var goal in latestAchievements)
                    parentGoalsGrid.Rows.Add(goal.Goal, $"{Math.Round(goal.Achievement):0}%", goal.CreatedAt.ToString("MMM d, yyyy"));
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
            }
            if (FindControl(form, "dgvParentProgressNotes") is DataGridView parentNotesGrid)
            {
                parentNotesGrid.Rows.Clear();
                var latestNotes = parentProgress.OrderByDescending(record => record.CreatedAt)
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
        .GroupBy(item => $"{ProgressLearnerIdentity(item.Record)}\u001f{item.Goal}", StringComparer.OrdinalIgnoreCase)
        .Select(group => group.OrderByDescending(item => item.Record.CreatedAt).First())
        .Select(item => (item.Goal, item.Achievement!.Value, item.Record.CreatedAt))
        .OrderByDescending(item => item.CreatedAt)
        .ToList();

    private static string ProgressLearnerIdentity(LearnEaseRecord record)
    {
        var learnerId = DetailValue(ParseDetails(record.Details), "LearnerId");
        return learnerId == "—" ? $"{record.Owner}\u001f{record.Name}" : learnerId;
    }

    private static bool ProgressBelongsToLearner(LearnEaseRecord progress, LearnEaseRecord learner)
    {
        var progressLearnerId = DetailValue(ParseDetails(progress.Details), "LearnerId");
        return progressLearnerId != "—"
            ? progressLearnerId.Equals(learner.Id, StringComparison.OrdinalIgnoreCase)
            : progress.Name.Equals(learner.Name, StringComparison.OrdinalIgnoreCase) &&
              progress.Owner.Equals(learner.Owner, StringComparison.OrdinalIgnoreCase);
    }

    private static decimal? ParseAchievement(LearnEaseRecord record)
    {
        var value = DetailValue(ParseDetails(record.Details), "Achievement").TrimEnd('%').Trim();
        return decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var achievement)
            ? Math.Clamp(achievement, 0m, 100m)
            : null;
    }

    private static void RefreshProgressAreas(Form form, IEnumerable<LearnEaseRecord> records)
    {
        if (form is TeacherOverview && FindControl(form, "dgvTeacherLearnerProgress") is DataGridView progressGrid)
        {
            var latestLearnerGoals = records
                .Select(record => (Record: record, Goal: DetailValue(ParseDetails(record.Details), "Goal"), Achievement: ParseAchievement(record)))
                .Where(item => item.Goal != "—" && item.Achievement.HasValue)
                .GroupBy(item => $"{ProgressLearnerIdentity(item.Record)}\u001f{item.Goal}", StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(item => item.Record.CreatedAt).First())
                .OrderByDescending(item => item.Record.CreatedAt)
                .Take(8)
                .ToArray();
            progressGrid.Rows.Clear();
            foreach (var item in latestLearnerGoals)
            {
                var index = progressGrid.Rows.Add(item.Record.Name, item.Goal, $"{Math.Round(item.Achievement!.Value):0}%",
                    item.Record.CreatedAt.ToString("MMM d, yyyy"));
                progressGrid.Rows[index].Tag = item.Record.Id;
            }
            if (progressGrid.Rows.Count == 0)
                progressGrid.Rows.Add("—", "No learner progress recorded", "—", "—");
            return;
        }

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
        if (FindControl(form, "dgvTeacherUpcomingSessions") is DataGridView grid)
        {
            grid.Rows.Clear();
            foreach (var session in sessions.Take(12))
                grid.Rows.Add(session.StartsAt.ToString("ddd, MMM d"), SessionTime(session.Record, session.StartsAt),
                    SessionLearnerName(session.Record), DetailValue(ParseDetails(session.Record.Details), "Program"), session.Record.Status);
            return;
        }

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

    internal static bool IsOutstandingPayment(LearnEaseRecord record) =>
        record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) ||
        record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase) ||
        record.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase);

    internal static decimal GetPaymentAmount(LearnEaseRecord record) => ParsePaymentAmount(record);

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
        if (form is ParentBilling && FindControl(form, "ParentBillingLearnerDropdown")?.Tag is string learnerId)
        {
            var selectedLearner = AppServices.GetRecords("Learners").FirstOrDefault(record => record.Id.Equals(learnerId, StringComparison.OrdinalIgnoreCase));
            if (selectedLearner != null)
            {
                invoices = invoices.Where(invoice =>
                {
                    var details = ParseDetails(invoice.Details);
                    var invoiceLearnerId = DetailValue(details, "LearnerId");
                    return invoiceLearnerId != "—"
                        ? invoiceLearnerId.Equals(selectedLearner.Id, StringComparison.OrdinalIgnoreCase)
                        : DetailValue(details, "Learner", "Student").Equals(selectedLearner.Name, StringComparison.OrdinalIgnoreCase);
                }).ToList();
            }
            else invoices = Array.Empty<LearnEaseRecord>();
        }
        var unpaid = invoices.Where(IsOutstandingPayment).ToList();
        var submitted = invoices.Where(record => record.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase)).ToList();
        var paid = invoices.Where(record => record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)).ToList();

        if (form is ParentBilling)
        {
            SetControlText(form, "label14", $"₱{unpaid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label13", "Due + submitted for verification");
            SetControlText(form, "label7", submitted.Count.ToString());
            SetControlText(form, "label6", "Awaiting admin verification");
            SetControlText(form, "label16", $"₱{paid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label12", $"{paid.Count} paid invoice{(paid.Count == 1 ? "" : "s")}");
        }
        else
        {
            SetControlText(form, "lblInvoicesAwaitingPayment", $"₱{unpaid.Sum(ParsePaymentAmount):N2}");
            SetControlText(form, "label13", "Due + submitted for verification");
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
                        ? "Submit payment" : "—"
                    : invoice.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                    ? "Review"
                    : invoice.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) || invoice.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)
                        ? "Await parent" : "—";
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
                IEnumerable<LearnEaseRecord> learnerRecords = form is Teacher_sLearners
                    ? AppServices.GetTeacherAssignedLearners()
                    : AppServices.GetRecords("Learners");
                var selectedLearnerStatus = FindControl(form, "guna2ComboBox2") is ComboBox learnerStatusFilter
                    ? learnerStatusFilter.SelectedItem?.ToString() ?? "All statuses"
                    : "All statuses";
                if (!selectedLearnerStatus.Equals("All statuses", StringComparison.OrdinalIgnoreCase))
                    learnerRecords = learnerRecords.Where(record => record.Status.Equals(selectedLearnerStatus, StringComparison.OrdinalIgnoreCase)).ToList();
                if (!string.IsNullOrWhiteSpace(query))
                    learnerRecords = learnerRecords.Where(record => record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

                var allLearners = form is Teacher_sLearners
                    ? AppServices.GetTeacherAssignedLearners()
                    : AppServices.GetRecords("Learners");
                if (form is AdminLearners)
                {
                    var applications = AppServices.GetRecords("Enrollment");
                    SetControlText(form, "label34", "Enrollment pipeline");
                    SetControlText(form, "lblNumIncomplete", applications.Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "lblNumInReview", applications.Count(record => record.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase) ||
                        record.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "lblNumOfChangesRequested", applications.Count(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label23", "Enrolled");
                    SetControlText(form, "lblNumOfConfirmed", applications.Count(record =>
                        record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToString());
                }
                else
                {
                    SetControlText(form, "label17", allLearners.Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label16", allLearners.Count(record => record.Status.Equals("In Review", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label20", allLearners.Count(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase)).ToString());
                    SetControlText(form, "label22", allLearners.Count(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToString());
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
                        "percentage" => LatestLearnerProgress(record),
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
                    enrollmentRecords = enrollmentRecords.Where(record => record.Status.Equals(selectedEnrollmentStatus, StringComparison.OrdinalIgnoreCase)).ToList();
                if (!string.IsNullOrWhiteSpace(query))
                    enrollmentRecords = enrollmentRecords.Where(record => record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

                SetControlText(form, "label8", "INCOMPLETE");
                SetControlText(form, "label14", "CHANGES REQUESTED");
                SetControlText(form, "label16", "IN REVIEW");
                SetControlText(form, "label18", "ENROLLED");
                SetControlText(form, "label12", AppServices.GetRecords("Enrollment").Count(record => record.Status.Equals("Incomplete", StringComparison.OrdinalIgnoreCase)).ToString());
                SetControlText(form, "label13", AppServices.GetRecords("Enrollment").Count(record => record.Status.Equals("Changes Requested", StringComparison.OrdinalIgnoreCase)).ToString());
                SetControlText(form, "label15", AppServices.GetRecords("Enrollment").Count(record => IsPendingStatus(record.Status)).ToString());
                SetControlText(form, "label17", AppServices.GetRecords("Enrollment").Count(record => record.Status.Equals("Enrolled", StringComparison.OrdinalIgnoreCase)).ToString());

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
                        "program" => user.Phone,
                        "role" => user.Role,
                        "status" => teamRecord?.Status ?? "Active",
                        "edituser" => "Edit user",
                        _ => ""
                    }).ToArray();
                    var rowIndex = grid.Rows.Add(values);
                    grid.Rows[rowIndex].Tag = user.Id.ToString("D");
                }
                continue;
            }

            IEnumerable<LearnEaseRecord> records = AppServices.GetRecords(module);
            var selectedLearner = Descendants(form).FirstOrDefault(IsLearnerDropdown)?.Tag as string;
            if (!string.IsNullOrWhiteSpace(selectedLearner) && (module is "Sessions" or "Documents"))
            {
                var ownedLearners = module == "Documents" ? AppServices.GetRecords("Learners") : Array.Empty<LearnEaseRecord>();
                var learnerOptions = module == "Sessions"
                    ? AppServices.GetEnrolledLearners()
                    : ownedLearners.Concat(AppServices.GetRecords("Enrollment").Where(application =>
                        !ownedLearners.Any(learner => learner.Owner.Equals(application.Owner, StringComparison.OrdinalIgnoreCase) &&
                            learner.Name.Equals(application.Name, StringComparison.OrdinalIgnoreCase)))).ToArray();
                var selectedLearnerRecord = learnerOptions.FirstOrDefault(learner =>
                    learner.Id.Equals(selectedLearner, StringComparison.OrdinalIgnoreCase));
                var selectedLearnerName = selectedLearnerRecord?.Name ?? selectedLearner;
                var hasUniqueName = learnerOptions.Count(learner =>
                    learner.Name.Equals(selectedLearnerName, StringComparison.OrdinalIgnoreCase)) == 1;

                if (module == "Sessions")
                    records = records.Where(record =>
                    {
                        var details = ParseDetails(record.Details);
                        var learnerId = DetailValue(details, "LearnerId");
                        return learnerId.Equals(selectedLearner, StringComparison.OrdinalIgnoreCase) ||
                            (learnerId == "—" && (selectedLearnerRecord == null || hasUniqueName) &&
                                SessionLearnerName(record).Equals(selectedLearnerName, StringComparison.OrdinalIgnoreCase));
                    });
                else
                    records = records.Where(record =>
                    {
                        var details = ParseDetails(record.Details);
                        var learnerId = DetailValue(details, "LearnerId");
                        return learnerId.Equals(selectedLearner, StringComparison.OrdinalIgnoreCase) ||
                            (learnerId == "—" && (selectedLearnerRecord == null || hasUniqueName) &&
                                DetailValue(details, "Learner").Equals(selectedLearnerName, StringComparison.OrdinalIgnoreCase));
                    });
            }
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
                    "description" => module.Equals("Documents", StringComparison.OrdinalIgnoreCase)
                        ? $"{DetailValue(detailValues, "Type", "Document Type")} — {DetailValue(detailValues, "Learner")}"
                        : record.Details,
                    "amount" => string.IsNullOrWhiteSpace(amount) ? "—" : amount,
                    "action" => grid.Name.Equals("dgvParentBilling", StringComparison.OrdinalIgnoreCase) &&
                        (record.Status.Equals("Due", StringComparison.OrdinalIgnoreCase) || record.Status.Equals("Overdue", StringComparison.OrdinalIgnoreCase)) ? "Submit payment" : "—",
                    "sessionaction" => form is ParentSession
                        ? (record.Status.Equals("Requested", StringComparison.OrdinalIgnoreCase) ||
                            record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                            record.Status.Equals("Rescheduled", StringComparison.OrdinalIgnoreCase)) ? "Cancel" : "View"
                        : (record.Status.Equals("Requested", StringComparison.OrdinalIgnoreCase) ||
                            record.Status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase) ||
                            record.Status.Equals("Rescheduled", StringComparison.OrdinalIgnoreCase)) ? "Review" : "View",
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

    private static string LatestLearnerProgress(LearnEaseRecord learner)
    {
        var goals = GetLatestGoalAchievements(AppServices.GetRecords("Progress")
            .Where(record => ProgressBelongsToLearner(record, learner)));
        return goals.Count == 0 ? "—" : $"{Math.Round(goals.Average(goal => goal.Achievement), MidpointRounding.AwayFromZero):0}%";
    }

    private static void ViewLearnerProgress(DataGridView grid, int rowIndex)
    {
        if (grid.Rows[rowIndex].Tag is not string recordId) return;
        var learners = AppServices.CurrentRole.Equals("Teacher", StringComparison.OrdinalIgnoreCase)
            ? AppServices.GetTeacherAssignedLearners()
            : AppServices.GetRecords("Learners");
        var learner = learners.FirstOrDefault(record => record.Id == recordId);
        if (learner == null) return;

        var progress = AppServices.GetRecords("Progress")
            .Where(record => ProgressBelongsToLearner(record, learner))
            .OrderByDescending(record => record.CreatedAt)
            .ToArray();
        using var dialog = new LearnerProgressDialog(learner, progress);
        dialog.LogProgressRequested += (_, _) =>
        {
            using var logProgress = new TeachersLogProgress();
            if (logProgress.Controls.Find("guna2ComboBox4", true).FirstOrDefault() is ComboBox learnerPicker)
                learnerPicker.SelectedItem = learnerPicker.Items.OfType<LearnerSelectionOption>()
                    .FirstOrDefault(option => option.Learner.Id.Equals(learner.Id, StringComparison.OrdinalIgnoreCase));
            logProgress.ShowDialog(dialog);
            dialog.UpdateProgress(AppServices.GetRecords("Progress")
                .Where(record => ProgressBelongsToLearner(record, learner))
                .OrderByDescending(record => record.CreatedAt)
                .ToArray());
        };
        dialog.ShowDialog(Form.ActiveForm);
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
            var details = ParseDetails(record.Details);
            var learner = DetailValue(details, "Learner", "Student");
            var learnerId = DetailValue(details, "LearnerId");
            var identity = learnerId == "—" ? $"{record.Owner}\u001f{learner}" : learnerId;
            return (Identity: identity, Learner: learner == "—" ? "Unassigned" : learner);
        });

        return groups.OrderBy(group => group.Key.Learner, StringComparer.OrdinalIgnoreCase)
            .Select(group => (
                Learner: group.Key.Learner,
                Paid: group.Where(record => record.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase)).Sum(ParsePaymentAmount),
                Balance: group.Where(IsOutstandingPayment).Sum(ParsePaymentAmount)))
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
        var displayedFile = details.ContainsKey("ContentBase64") ? record.Name : filePath;
        var summary = DetailValue(details, "Summary", "Description");
        var reviewNote = DetailValue(details, "Review note");
        var message = $"Document: {record.Name}\nType: {DetailValue(details, "Type", "Document Type")}\nLearner: {DetailValue(details, "Learner")}\nUploaded: {record.CreatedAt:g}\nStatus: {record.Status}\nFile: {displayedFile}" +
            (summary == "—" ? "" : $"\nSummary: {summary}") +
            (reviewNote == "—" ? "" : $"\nReview note: {reviewNote}");
        if (details.ContainsKey("ContentBase64"))
        {
            if (MessageBox.Show(message + "\n\nOpen this uploaded file?", "Document details", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { AppServices.OpenEnrollmentDocument(record.Id); }
                catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException)
                { MessageBox.Show(ex.Message, "Could not open document", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
            return;
        }

        if (!File.Exists(filePath))
        {
            MessageBox.Show(message, "Document details", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(message + "\n\nOpen this file?", "Document details", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
            return;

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
