USE LearnEaseDb;
GO

IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
	RAISERROR('dbo.AppUsers was not found. Run this migration against an existing LearnEaseDb database.', 16, 1);
	RETURN;
END
GO

IF COL_LENGTH(N'dbo.AppUsers', N'Phone') IS NULL
BEGIN
	ALTER TABLE dbo.AppUsers ADD Phone NVARCHAR(32) NULL;
END;
GO

IF COL_LENGTH(N'dbo.AppUsers', N'FailedLoginAttempts') IS NULL
	ALTER TABLE dbo.AppUsers ADD FailedLoginAttempts INT NOT NULL CONSTRAINT DF_AppUsers_FailedLoginAttempts DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.AppUsers', N'LockoutUntilUtc') IS NULL
	ALTER TABLE dbo.AppUsers ADD LockoutUntilUtc DATETIME2(0) NULL;
GO

IF OBJECT_ID(N'dbo.CK_AppUsers_Role', N'C') IS NOT NULL
BEGIN
	ALTER TABLE dbo.AppUsers DROP CONSTRAINT CK_AppUsers_Role;
END;
GO

ALTER TABLE dbo.AppUsers
ADD CONSTRAINT CK_AppUsers_Role
CHECK (Role IN (N'Admin', N'Parent', N'Teacher', N'Enrollment Officer', N'Coordinator'));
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
		CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ParentProfiles_CreatedAt DEFAULT (SYSUTCDATETIME()),
		UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_ParentProfiles_UpdatedAt DEFAULT (SYSUTCDATETIME()),
		CONSTRAINT FK_ParentProfiles_AppUsers FOREIGN KEY (ParentUserId) REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE
	);
END;
GO
