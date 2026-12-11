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
            transaction.Commit();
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
            "SELECT UserId, FullName, Email, PasswordHash, Role, Phone FROM dbo.AppUsers WHERE IsActive = 1", connection))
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
                    Phone = reader.IsDBNull(5) ? "" : reader.GetString(5)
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
                    IsRead = !reader.IsDBNull(5)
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
                ? "UPDATE dbo.AppUsers SET FullName=@FullName, Email=@Email, PasswordHash=@PasswordHash, Role=@Role, Phone=@Phone, UpdatedAt=SYSUTCDATETIME() WHERE UserId=@UserId"
                : "INSERT dbo.AppUsers (UserId, FullName, Email, PasswordHash, Role, Phone) VALUES (@UserId, @FullName, @Email, @PasswordHash, @Role, @Phone)", connection, transaction);
            command.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = user.Id;
            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 160).Value = user.FullName;
            command.Parameters.Add("@Email", SqlDbType.NVarChar, 254).Value = user.Email;
            command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 512).Value = user.Password;
            command.Parameters.Add("@Role", SqlDbType.NVarChar, 32).Value = user.Role;
            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 32).Value = string.IsNullOrWhiteSpace(user.Phone) ? DBNull.Value : user.Phone;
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
        foreach (var notification in notifications)
        {
            var snapshot = Serialize(notification);
            if (_notificationSnapshots.TryGetValue(Guid.ParseExact(notification.Id, "N"), out var previous) && previous == snapshot) continue;

            var userId = usersUserId(notification.UserEmail, connection, transaction);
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
            command.Parameters.Add("@ReadAt", SqlDbType.DateTime2).Value = notification.IsRead ? notification.CreatedAt : DBNull.Value;
            if (command.ExecuteNonQuery() == 0 && exists)
                throw new DBConcurrencyException($"Notification '{notification.Id}' was changed or removed in SQL Server while LearnEase was running.");
        }
    }

    private static Guid usersUserId(string email, SqlConnection connection, SqlTransaction transaction)
    {
        using var command = new SqlCommand("SELECT UserId FROM dbo.AppUsers WHERE Email=@Email", connection, transaction);
        command.Parameters.Add("@Email", SqlDbType.NVarChar, 254).Value = email;
        var result = command.ExecuteScalar();
        if (result is Guid userId) return userId;
        throw new InvalidOperationException($"Notification recipient account '{email}' is missing from dbo.AppUsers.");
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
