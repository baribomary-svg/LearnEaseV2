using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace LearnEase;

internal sealed class SqlLearnEaseStore
{
    private static readonly JsonSerializerOptions SnapshotOptions = new() { WriteIndented = false };
    private readonly string _connectionString;
    private readonly Dictionary<Guid, string> _userSnapshots = new();
    private readonly Dictionary<string, string> _recordSnapshots = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, string> _notificationSnapshots = new();

    private SqlLearnEaseStore(string connectionString) => _connectionString = connectionString;

    public static (SqlLearnEaseStore Store, LearnEaseDatabase Database) Connect()
    {
        var connectionString = Environment.GetEnvironmentVariable("LEARNEASE_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            connectionString = "Server=localhost\\SQLEXPRESS;Database=LearnEaseDb;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=5";

        var store = new SqlLearnEaseStore(connectionString);
        var database = store.ReadDatabase();
        store.ImportLegacyJsonIfNeeded(database);

        var passwordsMigrated = false;
        foreach (var user in database.Users)
        {
            if (user.Password.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal)) continue;
            user.Password = AppServices.HashPassword(user.Password);
            passwordsMigrated = true;
        }
        if (passwordsMigrated) store.Save(database);

        return (store, database);
    }

    public LearnEaseDatabase Reload() => ReadDatabase();

    public void Save(LearnEaseDatabase database)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        try
        {
            SyncUsers(connection, transaction, database.Users);
            SyncRecords(connection, transaction, database.Records);
            SyncNotifications(connection, transaction, database.Notifications);
            var insertedAuditLogs = SyncAuditLogs(connection, transaction, database.AuditLogs);
            transaction.Commit();
            foreach (var (log, auditLogId) in insertedAuditLogs) log.AuditLogId = auditLogId;
            RefreshSnapshots(database);
        }
        catch (SqlException ex)
        {
            transaction.Rollback();
            throw new InvalidOperationException($"SQL Server could not save LearnEase data: {ex.Message}", ex);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private LearnEaseDatabase ReadDatabase()
    {
        var database = new LearnEaseDatabase();
        using var connection = OpenConnection();

        using (var command = new SqlCommand(
            "SELECT UserId, FullName, Email, PasswordHash, Role, Phone, FailedLoginAttempts, LockoutUntilUtc FROM dbo.AppUsers WHERE IsActive = 1", connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                database.Users.Add(new LearnEaseUser
                {
                    Id = reader.GetGuid(0),
                    FullName = reader.GetString(1),
                    Email = reader.GetString(2),
                    Password = reader.GetString(3),
                    Role = reader.GetString(4),
                    Phone = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    FailedLoginAttempts = reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                    LockoutUntilUtc = reader.IsDBNull(7) ? null : DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc)
                });
        }

        using (var command = new SqlCommand(
            "SELECT RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt FROM dbo.AppRecords", connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                database.Records.Add(new LearnEaseRecord
                {
                    Id = reader.GetString(0),
                    Module = reader.GetString(1),
                    Name = reader.GetString(2),
                    Details = reader.GetString(3),
                    Status = reader.GetString(4),
                    Owner = reader.GetString(5),
                    CreatedAt = DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Local)
                });
        }

        using (var command = new SqlCommand(
            "SELECT n.NotificationId, u.Email, n.Title, n.Message, n.CreatedAt, n.ReadAt FROM dbo.Notifications n INNER JOIN dbo.AppUsers u ON u.UserId = n.UserId", connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                database.Notifications.Add(new LearnEaseNotification
                {
                    Id = reader.GetGuid(0).ToString("N"),
                    UserEmail = reader.GetString(1),
                    Title = reader.GetString(2),
                    Message = reader.GetString(3),
                    CreatedAt = DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Local),
                    IsRead = !reader.IsDBNull(5),
                    ReadAtUtc = reader.IsDBNull(5) ? null : DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc)
                });
        }

        using (var command = new SqlCommand(
            "SELECT a.AuditLogId, u.Email, a.Action, a.EntityName, a.EntityId, a.Details, a.CreatedAt FROM dbo.AuditLogs a LEFT JOIN dbo.AppUsers u ON u.UserId = a.ActorUserId ORDER BY a.AuditLogId DESC", connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                database.AuditLogs.Add(new LearnEaseAuditLog
                {
                    AuditLogId = reader.GetInt64(0),
                    ActorEmail = reader.IsDBNull(1) ? null : reader.GetString(1),
                    Action = reader.GetString(2),
                    EntityName = reader.GetString(3),
                    EntityId = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Details = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    CreatedAtUtc = DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc)
                });
        }

        RefreshSnapshots(database);
        return database;
    }

    private SqlConnection OpenConnection()
    {
        var connection = new SqlConnection(_connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch (SqlException ex)
        {
            connection.Dispose();
            throw new InvalidOperationException(
                "LearnEase could not connect to SQL Server. Confirm that LearnEaseDb and the LearnEaseSchema.sql setup exist, and set LEARNEASE_SQL_CONNECTION_STRING to your SQL Server connection string if the database is not on localhost\\SQLEXPRESS.", ex);
        }
    }

    private void ImportLegacyJsonIfNeeded(LearnEaseDatabase database)
    {
        using (var connection = OpenConnection())
        using (var command = new SqlCommand("SELECT SettingValue FROM dbo.AppSettings WHERE SettingKey=N'LegacyJsonImported'", connection))
        {
            if (command.ExecuteScalar() is string value && value == "1") return;
        }

        var legacyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LearnEase", "learnease-data.json");
        if (File.Exists(legacyPath))
        {
            LearnEaseDatabase? legacy;
            try
            {
                legacy = JsonSerializer.Deserialize<LearnEaseDatabase>(File.ReadAllText(legacyPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"Existing LearnEase data could not be imported from '{legacyPath}'. The original file was left unchanged.", ex);
            }

            if (legacy != null)
            {
                foreach (var user in legacy.Users)
                {
                    if (database.Users.Any(existing => existing.Email.Equals(user.Email, StringComparison.OrdinalIgnoreCase))) continue;
                    if (user.Id == Guid.Empty) user.Id = Guid.NewGuid();
                    if (!user.Password.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
                        user.Password = AppServices.HashPassword(user.Password);
                    database.Users.Add(user);
                }
                database.Records.AddRange(legacy.Records.Where(record => database.Records.All(existing => existing.Id != record.Id)));
                database.Notifications.AddRange(legacy.Notifications.Where(notification => database.Notifications.All(existing => existing.Id != notification.Id)));
            }
        }

        Save(database);
        using var markerConnection = OpenConnection();
        using var marker = new SqlCommand("INSERT dbo.AppSettings (SettingKey, SettingValue) VALUES (N'LegacyJsonImported', N'1')", markerConnection);
        marker.ExecuteNonQuery();
    }

    private void SyncUsers(SqlConnection connection, SqlTransaction transaction, IReadOnlyCollection<LearnEaseUser> users)
    {
        foreach (var user in users)
        {
            var snapshot = Serialize(user);
            if (_userSnapshots.TryGetValue(user.Id, out var previous) && previous == snapshot) continue;

            using var command = new SqlCommand(_userSnapshots.ContainsKey(user.Id)
                ? "UPDATE dbo.AppUsers SET FullName=@FullName, Email=@Email, PasswordHash=@PasswordHash, Role=@Role, Phone=@Phone, FailedLoginAttempts=@FailedLoginAttempts, LockoutUntilUtc=@LockoutUntilUtc, UpdatedAt=SYSUTCDATETIME() WHERE UserId=@UserId"
                : "INSERT dbo.AppUsers (UserId, FullName, Email, PasswordHash, Role, Phone, FailedLoginAttempts, LockoutUntilUtc) VALUES (@UserId, @FullName, @Email, @PasswordHash, @Role, @Phone, @FailedLoginAttempts, @LockoutUntilUtc)", connection, transaction);
            command.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = user.Id;
            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 160).Value = user.FullName;
            command.Parameters.Add("@Email", SqlDbType.NVarChar, 254).Value = user.Email;
            command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 512).Value = user.Password;
            command.Parameters.Add("@Role", SqlDbType.NVarChar, 32).Value = user.Role;
            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 32).Value = string.IsNullOrWhiteSpace(user.Phone) ? DBNull.Value : user.Phone;
            command.Parameters.Add("@FailedLoginAttempts", SqlDbType.Int).Value = user.FailedLoginAttempts;
            command.Parameters.Add("@LockoutUntilUtc", SqlDbType.DateTime2).Value = user.LockoutUntilUtc.HasValue ? user.LockoutUntilUtc.Value : DBNull.Value;
            if (command.ExecuteNonQuery() == 0 && _userSnapshots.ContainsKey(user.Id))
                throw new DBConcurrencyException($"The account '{user.Email}' was changed or removed in SQL Server while LearnEase was running.");
        }
    }

    private void SyncRecords(SqlConnection connection, SqlTransaction transaction, IReadOnlyCollection<LearnEaseRecord> records)
    {
        var currentIds = records.Select(record => record.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var deletedId in _recordSnapshots.Keys.Where(id => !currentIds.Contains(id)).ToArray())
        {
            using var delete = new SqlCommand("DELETE dbo.AppRecords WHERE RecordId=@RecordId", connection, transaction);
            delete.Parameters.Add("@RecordId", SqlDbType.NVarChar, 64).Value = deletedId;
            delete.ExecuteNonQuery();
        }

        foreach (var record in records)
        {
            var snapshot = Serialize(record);
            if (_recordSnapshots.TryGetValue(record.Id, out var previous) && previous == snapshot) continue;
            using var command = new SqlCommand(_recordSnapshots.ContainsKey(record.Id)
                ? "UPDATE dbo.AppRecords SET Module=@Module, Name=@Name, Details=@Details, Status=@Status, OwnerEmail=@Owner, CreatedAt=@CreatedAt WHERE RecordId=@RecordId"
                : "INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt) VALUES (@RecordId, @Module, @Name, @Details, @Status, @Owner, @CreatedAt)", connection, transaction);
            command.Parameters.Add("@RecordId", SqlDbType.NVarChar, 64).Value = record.Id;
            command.Parameters.Add("@Module", SqlDbType.NVarChar, 80).Value = record.Module;
            command.Parameters.Add("@Name", SqlDbType.NVarChar, 500).Value = record.Name;
            command.Parameters.Add("@Details", SqlDbType.NVarChar, -1).Value = record.Details;
            command.Parameters.Add("@Status", SqlDbType.NVarChar, 80).Value = record.Status;
            command.Parameters.Add("@Owner", SqlDbType.NVarChar, 254).Value = record.Owner;
            command.Parameters.Add("@CreatedAt", SqlDbType.DateTime2).Value = record.CreatedAt;
            if (command.ExecuteNonQuery() == 0 && _recordSnapshots.ContainsKey(record.Id))
                throw new DBConcurrencyException($"Record '{record.Id}' was changed or removed in SQL Server while LearnEase was running.");
        }
    }

    private void SyncNotifications(SqlConnection connection, SqlTransaction transaction, IReadOnlyCollection<LearnEaseNotification> notifications)
    {
        var currentIds = notifications.Select(notification => Guid.ParseExact(notification.Id, "N")).ToHashSet();
        foreach (var deletedId in _notificationSnapshots.Keys.Where(id => !currentIds.Contains(id)).ToArray())
        {
            using var delete = new SqlCommand("DELETE dbo.Notifications WHERE NotificationId=@NotificationId", connection, transaction);
            delete.Parameters.Add("@NotificationId", SqlDbType.UniqueIdentifier).Value = deletedId;
            delete.ExecuteNonQuery();
        }

        foreach (var notification in notifications)
        {
            var snapshot = Serialize(notification);
            if (_notificationSnapshots.TryGetValue(Guid.ParseExact(notification.Id, "N"), out var previous) && previous == snapshot) continue;

            var userId = GetUserId(notification.UserEmail, connection, transaction);
            var notificationId = Guid.ParseExact(notification.Id, "N");
            var exists = _notificationSnapshots.ContainsKey(notificationId);
            using var command = new SqlCommand(exists
                ? "UPDATE dbo.Notifications SET UserId=@UserId, Title=@Title, Message=@Message, CreatedAt=@CreatedAt, ReadAt=@ReadAt WHERE NotificationId=@NotificationId"
                : "INSERT dbo.Notifications (NotificationId, UserId, Title, Message, CreatedAt, ReadAt) VALUES (@NotificationId, @UserId, @Title, @Message, @CreatedAt, @ReadAt)", connection, transaction);
            command.Parameters.Add("@NotificationId", SqlDbType.UniqueIdentifier).Value = notificationId;
            command.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
            command.Parameters.Add("@Title", SqlDbType.NVarChar, 200).Value = notification.Title;
            command.Parameters.Add("@Message", SqlDbType.NVarChar, 1000).Value = notification.Message;
            command.Parameters.Add("@CreatedAt", SqlDbType.DateTime2).Value = notification.CreatedAt;
            command.Parameters.Add("@ReadAt", SqlDbType.DateTime2).Value = notification.IsRead
                ? notification.ReadAtUtc ?? notification.CreatedAt
                : DBNull.Value;
            if (command.ExecuteNonQuery() == 0 && exists)
                throw new DBConcurrencyException($"Notification '{notification.Id}' was changed or removed in SQL Server while LearnEase was running.");
        }
    }

    private static IReadOnlyList<(LearnEaseAuditLog Log, long AuditLogId)> SyncAuditLogs(SqlConnection connection,
        SqlTransaction transaction, IReadOnlyCollection<LearnEaseAuditLog> auditLogs)
    {
        var inserted = new List<(LearnEaseAuditLog Log, long AuditLogId)>();
        foreach (var log in auditLogs.Where(entry => entry.AuditLogId == 0))
        {
            using var command = new SqlCommand(
                "INSERT dbo.AuditLogs (ActorUserId, Action, EntityName, EntityId, Details) OUTPUT INSERTED.AuditLogId VALUES (@ActorUserId, @Action, @EntityName, @EntityId, @Details)",
                connection, transaction);
            command.Parameters.Add("@ActorUserId", SqlDbType.UniqueIdentifier).Value = string.IsNullOrWhiteSpace(log.ActorEmail)
                ? DBNull.Value : GetUserId(log.ActorEmail, connection, transaction);
            command.Parameters.Add("@Action", SqlDbType.NVarChar, 100).Value = log.Action;
            command.Parameters.Add("@EntityName", SqlDbType.NVarChar, 100).Value = log.EntityName;
            command.Parameters.Add("@EntityId", SqlDbType.NVarChar, 100).Value = string.IsNullOrWhiteSpace(log.EntityId)
                ? DBNull.Value : log.EntityId;
            command.Parameters.Add("@Details", SqlDbType.NVarChar, 2000).Value = string.IsNullOrWhiteSpace(log.Details)
                ? DBNull.Value : log.Details;
            inserted.Add((log, Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)));
        }
        return inserted;
    }

    private static Guid GetUserId(string email, SqlConnection connection, SqlTransaction transaction)
    {
        using var command = new SqlCommand("SELECT UserId FROM dbo.AppUsers WHERE Email=@Email", connection, transaction);
        command.Parameters.Add("@Email", SqlDbType.NVarChar, 254).Value = email;
        var result = command.ExecuteScalar();
        if (result is Guid userId) return userId;
        throw new InvalidOperationException($"Account '{email}' is missing from dbo.AppUsers.");
    }

    private void RefreshSnapshots(LearnEaseDatabase database)
    {
        _userSnapshots.Clear();
        foreach (var user in database.Users) _userSnapshots[user.Id] = Serialize(user);
        _recordSnapshots.Clear();
        foreach (var record in database.Records) _recordSnapshots[record.Id] = Serialize(record);
        _notificationSnapshots.Clear();
        foreach (var notification in database.Notifications)
            _notificationSnapshots[Guid.ParseExact(notification.Id, "N")] = Serialize(notification);
    }

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, SnapshotOptions);
}
