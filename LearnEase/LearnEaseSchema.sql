/* LearnEase database setup: rerunnable and safe for an existing database. */
USE master;
GO

IF DB_ID(N'LearnEaseDb') IS NULL
	CREATE DATABASE LearnEaseDb;
GO

USE LearnEaseDb;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.AppUsers
	(
		UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AppUsers PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		FullName NVARCHAR(160) NOT NULL,
		Email NVARCHAR(254) NOT NULL,
		PasswordHash NVARCHAR(512) NOT NULL,
		Role NVARCHAR(32) NOT NULL,
		Phone NVARCHAR(32) NULL,
		IsActive BIT NOT NULL CONSTRAINT DF_AppUsers_IsActive DEFAULT 1,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AppUsers_CreatedAt DEFAULT SYSUTCDATETIME(),
		UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AppUsers_UpdatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT UQ_AppUsers_Email UNIQUE (Email),
		CONSTRAINT CK_AppUsers_Role CHECK (Role IN (N'Admin', N'Parent', N'Teacher', N'Enrollment Officer', N'Coordinator'))
	);
END;
GO

IF COL_LENGTH(N'dbo.AppUsers', N'Phone') IS NULL
	ALTER TABLE dbo.AppUsers ADD Phone NVARCHAR(32) NULL;
GO

IF COL_LENGTH(N'dbo.AppUsers', N'FailedLoginAttempts') IS NULL
	ALTER TABLE dbo.AppUsers ADD FailedLoginAttempts INT NOT NULL CONSTRAINT DF_AppUsers_FailedLoginAttempts DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.AppUsers', N'LockoutUntilUtc') IS NULL
	ALTER TABLE dbo.AppUsers ADD LockoutUntilUtc DATETIME2(0) NULL;
GO

/* Shared persistence table used by the current LearnEase forms and dashboard queries. */
IF OBJECT_ID(N'dbo.AppRecords', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.AppRecords
	(
		RecordId NVARCHAR(64) NOT NULL CONSTRAINT PK_AppRecords PRIMARY KEY,
		Module NVARCHAR(80) NOT NULL,
		Name NVARCHAR(500) NOT NULL,
		Details NVARCHAR(MAX) NOT NULL,
		Status NVARCHAR(80) NOT NULL,
		OwnerEmail NVARCHAR(254) NOT NULL CONSTRAINT DF_AppRecords_OwnerEmail DEFAULT N'',
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AppRecords_CreatedAt DEFAULT SYSUTCDATETIME()
	);
END;
GO

IF OBJECT_ID(N'dbo.AppSettings', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.AppSettings
	(
		SettingKey NVARCHAR(100) NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
		SettingValue NVARCHAR(500) NOT NULL,
		UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AppSettings_UpdatedAt DEFAULT SYSUTCDATETIME()
	);
END;
GO

IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.PasswordResetTokens
	(
		ResetTokenId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PasswordResetTokens PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		UserId UNIQUEIDENTIFIER NOT NULL,
		TokenSalt VARBINARY(16) NOT NULL,
		TokenHash VARBINARY(32) NOT NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_PasswordResetTokens_CreatedAt DEFAULT SYSUTCDATETIME(),
		ExpiresAt DATETIME2(0) NOT NULL,
		UsedAt DATETIME2(0) NULL,
		FailedAttempts TINYINT NOT NULL CONSTRAINT DF_PasswordResetTokens_FailedAttempts DEFAULT 0,
		CONSTRAINT FK_PasswordResetTokens_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE,
		CONSTRAINT CK_PasswordResetTokens_FailedAttempts CHECK (FailedAttempts <= 5)
	);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.PasswordResetTokens') AND name = N'IX_PasswordResetTokens_User_CreatedAt')
	CREATE INDEX IX_PasswordResetTokens_User_CreatedAt ON dbo.PasswordResetTokens(UserId, CreatedAt DESC);
GO

IF OBJECT_ID(N'dbo.ParentProfiles', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ParentProfiles
	(
		ParentUserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ParentProfiles PRIMARY KEY,
		AddressLine NVARCHAR(250) NULL,
		City NVARCHAR(100) NULL,
		Province NVARCHAR(100) NULL,
		PostalCode NVARCHAR(20) NULL,
		EmergencyContactName NVARCHAR(160) NULL,
		EmergencyContactPhone NVARCHAR(32) NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ParentProfiles_CreatedAt DEFAULT SYSUTCDATETIME(),
		UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ParentProfiles_UpdatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_ParentProfiles_AppUsers FOREIGN KEY (ParentUserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO

IF OBJECT_ID(N'dbo.Programs', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Programs
	(
		ProgramId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Programs PRIMARY KEY,
		Name NVARCHAR(120) NOT NULL,
		Description NVARCHAR(1000) NULL,
		MinAge INT NOT NULL CONSTRAINT DF_Programs_MinAge DEFAULT 3,
		MaxAge INT NOT NULL CONSTRAINT DF_Programs_MaxAge DEFAULT 12,
		IsActive BIT NOT NULL CONSTRAINT DF_Programs_IsActive DEFAULT 1,
		CONSTRAINT UQ_Programs_Name UNIQUE (Name),
		CONSTRAINT CK_Programs_Ages CHECK (MinAge >= 0 AND MaxAge >= MinAge)
	);
END;
GO

IF OBJECT_ID(N'dbo.Learners', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Learners
	(
		LearnerId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Learners PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		FullName NVARCHAR(160) NOT NULL,
		DateOfBirth DATE NULL,
		GuardianUserId UNIQUEIDENTIFIER NOT NULL,
		ContactPhone NVARCHAR(32) NULL,
		SupportNeeds NVARCHAR(2000) NULL,
		Status NVARCHAR(32) NOT NULL CONSTRAINT DF_Learners_Status DEFAULT N'In Review',
		CreatedByUserId UNIQUEIDENTIFIER NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Learners_CreatedAt DEFAULT SYSUTCDATETIME(),
		UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Learners_UpdatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_Learners_Guardian FOREIGN KEY (GuardianUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT FK_Learners_CreatedBy FOREIGN KEY (CreatedByUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT CK_Learners_Status CHECK (Status IN (N'In Review', N'Enrolled', N'Inactive', N'Changes Requested'))
	);
END;
GO

IF OBJECT_ID(N'dbo.LearnerTeachers', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.LearnerTeachers
	(
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		TeacherUserId UNIQUEIDENTIFIER NOT NULL,
		AssignedAt DATETIME2(0) NOT NULL CONSTRAINT DF_LearnerTeachers_AssignedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT PK_LearnerTeachers PRIMARY KEY (LearnerId, TeacherUserId),
		CONSTRAINT FK_LearnerTeachers_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId) ON DELETE CASCADE,
		CONSTRAINT FK_LearnerTeachers_Teacher FOREIGN KEY (TeacherUserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO

IF OBJECT_ID(N'dbo.Enrollments', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Enrollments
	(
		EnrollmentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Enrollments PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		ProgramId INT NOT NULL,
		SubmittedByUserId UNIQUEIDENTIFIER NOT NULL,
		Status NVARCHAR(32) NOT NULL CONSTRAINT DF_Enrollments_Status DEFAULT N'In Review',
		SubmittedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Enrollments_SubmittedAt DEFAULT SYSUTCDATETIME(),
		ReviewedByUserId UNIQUEIDENTIFIER NULL,
		ReviewedAt DATETIME2(0) NULL,
		ReviewNotes NVARCHAR(1000) NULL,
		CONSTRAINT FK_Enrollments_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId),
		CONSTRAINT FK_Enrollments_Program FOREIGN KEY (ProgramId) REFERENCES dbo.Programs(ProgramId),
		CONSTRAINT FK_Enrollments_SubmittedBy FOREIGN KEY (SubmittedByUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT FK_Enrollments_ReviewedBy FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT CK_Enrollments_Status CHECK (Status IN (N'In Review', N'Approved', N'Changes Requested', N'Withdrawn', N'Completed'))
	);
END;
GO

IF OBJECT_ID(N'dbo.Sessions', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Sessions
	(
		SessionId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Sessions PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		ProgramId INT NOT NULL,
		TherapistUserId UNIQUEIDENTIFIER NOT NULL,
		RequestedByUserId UNIQUEIDENTIFIER NOT NULL,
		StartsAt DATETIME2(0) NOT NULL,
		EndsAt DATETIME2(0) NULL,
		Status NVARCHAR(32) NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT N'Requested',
		Notes NVARCHAR(2000) NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Sessions_CreatedAt DEFAULT SYSUTCDATETIME(),
		UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Sessions_UpdatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_Sessions_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId),
		CONSTRAINT FK_Sessions_Program FOREIGN KEY (ProgramId) REFERENCES dbo.Programs(ProgramId),
		CONSTRAINT FK_Sessions_Therapist FOREIGN KEY (TherapistUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT FK_Sessions_RequestedBy FOREIGN KEY (RequestedByUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT CK_Sessions_Status CHECK (Status IN (N'Requested', N'Confirmed', N'Rescheduled', N'Completed', N'Cancelled', N'Changes Requested')),
		CONSTRAINT CK_Sessions_Times CHECK (EndsAt IS NULL OR EndsAt > StartsAt)
	);
END;
GO

IF OBJECT_ID(N'dbo.ProgressGoals', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ProgressGoals
	(
		GoalId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProgressGoals PRIMARY KEY,
		ProgramId INT NULL,
		Name NVARCHAR(160) NOT NULL,
		Description NVARCHAR(1000) NULL,
		IsActive BIT NOT NULL CONSTRAINT DF_ProgressGoals_IsActive DEFAULT 1,
		CONSTRAINT FK_ProgressGoals_Program FOREIGN KEY (ProgramId) REFERENCES dbo.Programs(ProgramId)
	);
END;
GO

IF OBJECT_ID(N'dbo.ProgressEntries', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ProgressEntries
	(
		ProgressEntryId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ProgressEntries PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		GoalId INT NOT NULL,
		TeacherUserId UNIQUEIDENTIFIER NOT NULL,
		SessionId UNIQUEIDENTIFIER NULL,
		AchievementPercent DECIMAL(5,2) NOT NULL,
		Attendance NVARCHAR(16) NOT NULL,
		Observation NVARCHAR(2000) NOT NULL,
		Notes NVARCHAR(2000) NULL,
		RecordedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ProgressEntries_RecordedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_ProgressEntries_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId),
		CONSTRAINT FK_ProgressEntries_Goal FOREIGN KEY (GoalId) REFERENCES dbo.ProgressGoals(GoalId),
		CONSTRAINT FK_ProgressEntries_Teacher FOREIGN KEY (TeacherUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT FK_ProgressEntries_Session FOREIGN KEY (SessionId) REFERENCES dbo.Sessions(SessionId),
		CONSTRAINT CK_ProgressEntries_Achievement CHECK (AchievementPercent BETWEEN 0 AND 100),
		CONSTRAINT CK_ProgressEntries_Attendance CHECK (Attendance IN (N'Present', N'Absent', N'Late', N'Excused'))
	);
END;
GO

IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Payments
	(
		PaymentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Payments PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		InvoiceNumber NVARCHAR(40) NOT NULL,
		Description NVARCHAR(500) NOT NULL,
		Amount DECIMAL(12,2) NOT NULL,
		Currency CHAR(3) NOT NULL CONSTRAINT DF_Payments_Currency DEFAULT N'PHP',
		DueAt DATE NULL,
		PaidAt DATETIME2(0) NULL,
		PaymentReference NVARCHAR(120) NULL,
		Status NVARCHAR(24) NOT NULL CONSTRAINT DF_Payments_Status DEFAULT N'Due',
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT UQ_Payments_InvoiceNumber UNIQUE (InvoiceNumber),
		CONSTRAINT FK_Payments_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId),
		CONSTRAINT CK_Payments_Amount CHECK (Amount >= 0),
		CONSTRAINT CK_Payments_Status CHECK (Status IN (N'Due', N'Submitted', N'Paid', N'Overdue', N'Waived', N'Refunded'))
	);
END;
GO

IF OBJECT_ID(N'dbo.Resources', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Resources
	(
		ResourceId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Resources PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		Title NVARCHAR(200) NOT NULL,
		Description NVARCHAR(2000) NULL,
		Category NVARCHAR(100) NULL,
		Uri NVARCHAR(2048) NULL,
		Status NVARCHAR(24) NOT NULL CONSTRAINT DF_Resources_Status DEFAULT N'Published',
		CreatedByUserId UNIQUEIDENTIFIER NOT NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Resources_CreatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_Resources_CreatedBy FOREIGN KEY (CreatedByUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT CK_Resources_Status CHECK (Status IN (N'Draft', N'Published', N'Archived'))
	);
END;
GO

IF OBJECT_ID(N'dbo.Documents', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Documents
	(
		DocumentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Documents PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		UploadedByUserId UNIQUEIDENTIFIER NOT NULL,
		DocumentType NVARCHAR(80) NOT NULL,
		FileName NVARCHAR(260) NOT NULL,
		StorageUri NVARCHAR(2048) NOT NULL,
		Status NVARCHAR(24) NOT NULL CONSTRAINT DF_Documents_Status DEFAULT N'Uploaded',
		UploadedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Documents_UploadedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_Documents_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId),
		CONSTRAINT FK_Documents_UploadedBy FOREIGN KEY (UploadedByUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT CK_Documents_Status CHECK (Status IN (N'Uploaded', N'Under Review', N'Accepted', N'Rejected'))
	);
END;
GO

IF OBJECT_ID(N'dbo.Conversations', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Conversations
	(
		ConversationId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Conversations PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		LearnerId UNIQUEIDENTIFIER NULL,
		ParentUserId UNIQUEIDENTIFIER NULL,
		StaffUserId UNIQUEIDENTIFIER NULL,
		ConversationType NVARCHAR(20) NOT NULL CONSTRAINT DF_Conversations_Type DEFAULT N'Direct',
		Title NVARCHAR(200) NULL,
		CreatedByUserId UNIQUEIDENTIFIER NULL,
		LastMessageAt DATETIME2(0) NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Conversations_CreatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_Conversations_Learner FOREIGN KEY (LearnerId) REFERENCES dbo.Learners(LearnerId),
		CONSTRAINT FK_Conversations_Parent FOREIGN KEY (ParentUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT FK_Conversations_Staff FOREIGN KEY (StaffUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT FK_Conversations_CreatedBy FOREIGN KEY (CreatedByUserId) REFERENCES dbo.AppUsers(UserId)
	);
END;
ELSE
BEGIN
	IF COL_LENGTH(N'dbo.Conversations', N'ParentUserId') IS NOT NULL
	   AND (SELECT is_nullable FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Conversations') AND name = N'ParentUserId') = 0
		ALTER TABLE dbo.Conversations ALTER COLUMN ParentUserId UNIQUEIDENTIFIER NULL;

	IF COL_LENGTH(N'dbo.Conversations', N'StaffUserId') IS NOT NULL
	   AND (SELECT is_nullable FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Conversations') AND name = N'StaffUserId') = 0
		ALTER TABLE dbo.Conversations ALTER COLUMN StaffUserId UNIQUEIDENTIFIER NULL;

	IF COL_LENGTH(N'dbo.Conversations', N'ConversationType') IS NULL
		ALTER TABLE dbo.Conversations ADD ConversationType NVARCHAR(20) NOT NULL CONSTRAINT DF_Conversations_Type DEFAULT N'Direct';

	IF COL_LENGTH(N'dbo.Conversations', N'Title') IS NULL
		ALTER TABLE dbo.Conversations ADD Title NVARCHAR(200) NULL;

	IF COL_LENGTH(N'dbo.Conversations', N'CreatedByUserId') IS NULL
		ALTER TABLE dbo.Conversations ADD CreatedByUserId UNIQUEIDENTIFIER NULL;

	IF COL_LENGTH(N'dbo.Conversations', N'LastMessageAt') IS NULL
		ALTER TABLE dbo.Conversations ADD LastMessageAt DATETIME2(0) NULL;
END;
GO

IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Messages
	(
		MessageId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Messages PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		ConversationId UNIQUEIDENTIFIER NOT NULL,
		SenderUserId UNIQUEIDENTIFIER NOT NULL,
		Body NVARCHAR(MAX) NOT NULL,
		SentAt DATETIME2(0) NOT NULL CONSTRAINT DF_Messages_SentAt DEFAULT SYSUTCDATETIME(),
		ReadAt DATETIME2(0) NULL,
		CONSTRAINT FK_Messages_Conversation FOREIGN KEY (ConversationId) REFERENCES dbo.Conversations(ConversationId) ON DELETE CASCADE,
		CONSTRAINT FK_Messages_Sender FOREIGN KEY (SenderUserId) REFERENCES dbo.AppUsers(UserId)
	);
END;
GO

IF OBJECT_ID(N'dbo.MessageReadReceipts', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.MessageReadReceipts
	(
		MessageId UNIQUEIDENTIFIER NOT NULL,
		UserId UNIQUEIDENTIFIER NOT NULL,
		ReadAt DATETIME2(0) NOT NULL CONSTRAINT DF_MessageReadReceipts_ReadAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT PK_MessageReadReceipts PRIMARY KEY (MessageId, UserId),
		CONSTRAINT FK_MessageReadReceipts_Message FOREIGN KEY (MessageId) REFERENCES dbo.Messages(MessageId) ON DELETE CASCADE,
		CONSTRAINT FK_MessageReadReceipts_User FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO

IF OBJECT_ID(N'dbo.ConversationParticipants', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ConversationParticipants
	(
		ConversationId UNIQUEIDENTIFIER NOT NULL,
		UserId UNIQUEIDENTIFIER NOT NULL,
		IsArchived BIT NOT NULL CONSTRAINT DF_ConversationParticipants_IsArchived DEFAULT 0,
		JoinedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ConversationParticipants_JoinedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT PK_ConversationParticipants PRIMARY KEY (ConversationId, UserId),
		CONSTRAINT FK_ConversationParticipants_Conversation FOREIGN KEY (ConversationId) REFERENCES dbo.Conversations(ConversationId) ON DELETE CASCADE,
		CONSTRAINT FK_ConversationParticipants_User FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO

IF OBJECT_ID(N'dbo.MessageAttachments', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.MessageAttachments
	(
		AttachmentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MessageAttachments PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		MessageId UNIQUEIDENTIFIER NOT NULL,
		FileName NVARCHAR(260) NOT NULL,
		ContentType NVARCHAR(150) NULL,
		FileSizeBytes BIGINT NOT NULL,
		StorageUri NVARCHAR(2048) NOT NULL,
		UploadedAt DATETIME2(0) NOT NULL CONSTRAINT DF_MessageAttachments_UploadedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_MessageAttachments_Message FOREIGN KEY (MessageId) REFERENCES dbo.Messages(MessageId) ON DELETE CASCADE,
		CONSTRAINT CK_MessageAttachments_FileSize CHECK (FileSizeBytes >= 0)
	);
END;
GO

IF OBJECT_ID(N'dbo.Announcements', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Announcements
	(
		AnnouncementId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Announcements PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		SenderUserId UNIQUEIDENTIFIER NOT NULL,
		Audience NVARCHAR(30) NOT NULL,
		Title NVARCHAR(200) NOT NULL,
		Body NVARCHAR(MAX) NOT NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Announcements_CreatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_Announcements_Sender FOREIGN KEY (SenderUserId) REFERENCES dbo.AppUsers(UserId),
		CONSTRAINT CK_Announcements_Audience CHECK (Audience IN (N'Parents', N'Teachers', N'Parents and teachers'))
	);
END;
GO

IF OBJECT_ID(N'dbo.AnnouncementRecipients', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.AnnouncementRecipients
	(
		AnnouncementId UNIQUEIDENTIFIER NOT NULL,
		UserId UNIQUEIDENTIFIER NOT NULL,
		IsRead BIT NOT NULL CONSTRAINT DF_AnnouncementRecipients_IsRead DEFAULT 0,
		ReadAt DATETIME2(0) NULL,
		CONSTRAINT PK_AnnouncementRecipients PRIMARY KEY (AnnouncementId, UserId),
		CONSTRAINT FK_AnnouncementRecipients_Announcement FOREIGN KEY (AnnouncementId) REFERENCES dbo.Announcements(AnnouncementId) ON DELETE CASCADE,
		CONSTRAINT FK_AnnouncementRecipients_User FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO

IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Notifications
	(
		NotificationId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
		UserId UNIQUEIDENTIFIER NOT NULL,
		Title NVARCHAR(200) NOT NULL,
		Message NVARCHAR(1000) NOT NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT SYSUTCDATETIME(),
		ReadAt DATETIME2(0) NULL,
		CONSTRAINT FK_Notifications_User FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.AuditLogs
	(
		AuditLogId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
		ActorUserId UNIQUEIDENTIFIER NULL,
		Action NVARCHAR(100) NOT NULL,
		EntityName NVARCHAR(100) NOT NULL,
		EntityId NVARCHAR(100) NULL,
		Details NVARCHAR(2000) NULL,
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AuditLogs_CreatedAt DEFAULT SYSUTCDATETIME(),
		CONSTRAINT FK_AuditLogs_Actor FOREIGN KEY (ActorUserId) REFERENCES dbo.AppUsers(UserId)
	);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Messages') AND name = N'IX_Messages_Conversation_SentAt')
	CREATE INDEX IX_Messages_Conversation_SentAt ON dbo.Messages(ConversationId, SentAt);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Notifications') AND name = N'IX_Notifications_User_ReadAt_CreatedAt')
	CREATE INDEX IX_Notifications_User_ReadAt_CreatedAt ON dbo.Notifications(UserId, ReadAt, CreatedAt DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Learners') AND name = N'IX_Learners_Guardian_Status')
	CREATE INDEX IX_Learners_Guardian_Status ON dbo.Learners(GuardianUserId, Status);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Sessions') AND name = N'IX_Sessions_Learner_StartsAt')
	CREATE INDEX IX_Sessions_Learner_StartsAt ON dbo.Sessions(LearnerId, StartsAt);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.MessageReadReceipts') AND name = N'IX_MessageReadReceipts_User_ReadAt')
	CREATE INDEX IX_MessageReadReceipts_User_ReadAt ON dbo.MessageReadReceipts(UserId, ReadAt);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.ConversationParticipants') AND name = N'IX_ConversationParticipants_User')
	CREATE INDEX IX_ConversationParticipants_User ON dbo.ConversationParticipants(UserId, IsArchived, ConversationId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AnnouncementRecipients') AND name = N'IX_AnnouncementRecipients_User_IsRead')
	CREATE INDEX IX_AnnouncementRecipients_User_IsRead ON dbo.AnnouncementRecipients(UserId, IsRead);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = N'admin@learnease.com')
	INSERT dbo.AppUsers (FullName, Email, PasswordHash, Role)
	VALUES (N'LearnEase Administrator', N'admin@learnease.com', N'Admin123!', N'Admin');

IF NOT EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = N'teacher@learnease.com')
	INSERT dbo.AppUsers (FullName, Email, PasswordHash, Role)
	VALUES (N'Tessa Mercado', N'teacher@learnease.com', N'Teacher123!', N'Teacher');

IF NOT EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = N'parent@learnease.com')
	INSERT dbo.AppUsers (FullName, Email, PasswordHash, Role, Phone)
	VALUES (N'Aileen Santiago', N'parent@learnease.com', N'Parent123!', N'Parent', N'09123456789');

IF NOT EXISTS (SELECT 1 FROM dbo.Programs WHERE Name = N'ABA Communication')
	INSERT dbo.Programs (Name, Description, MinAge, MaxAge) VALUES (N'ABA Communication', N'Communication and social interaction support.', 3, 12);

IF NOT EXISTS (SELECT 1 FROM dbo.Programs WHERE Name = N'Learning Readiness')
	INSERT dbo.Programs (Name, Description, MinAge, MaxAge) VALUES (N'Learning Readiness', N'School readiness and foundational learning support.', 4, 10);

IF NOT EXISTS (SELECT 1 FROM dbo.Programs WHERE Name = N'Social Skills')
	INSERT dbo.Programs (Name, Description, MinAge, MaxAge) VALUES (N'Social Skills', N'Social interaction and relationship support.', 4, 10);

IF NOT EXISTS (SELECT 1 FROM dbo.Programs WHERE Name = N'Adaptive Skills')
	INSERT dbo.Programs (Name, Description, MinAge, MaxAge) VALUES (N'Adaptive Skills', N'Daily living and independent living support.', 4, 10);

PRINT 'LearnEase database setup completed.';
GO
