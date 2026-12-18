/*
   Adds clearly labeled fictional document metadata to the current LearnEase demo database.
   No files, personal identifiers, or real learner health details are stored.
   Safe to rerun: existing demo rows are updated and missing rows are inserted transactionally.
*/
USE LearnEaseDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF DB_NAME() <> N'LearnEaseDb'
	THROW 51200, 'Document sample seed stopped: the active database is not LearnEaseDb.', 1;
GO

BEGIN TRY
	BEGIN TRANSACTION;

	DECLARE @Now DATETIME2(0) = SYSDATETIME();
	DECLARE @DemoDocuments TABLE
	(
		RecordId NVARCHAR(64) NOT NULL PRIMARY KEY,
		Learner NVARCHAR(160) NOT NULL,
		OwnerEmail NVARCHAR(254) NOT NULL,
		DocumentType NVARCHAR(80) NOT NULL,
		Summary NVARCHAR(500) NOT NULL,
		DayOffset INT NOT NULL
	);
	INSERT @DemoDocuments (RecordId, Learner, OwnerEmail, DocumentType, Summary, DayOffset) VALUES
		(N'DEMO-RESET-DOCUMENT-01', N'Amara Reyes', N'parent@learnease.com', N'Birth certificate / age proof', N'DEMO ONLY - placeholder for age verification. No date of birth, identity number, or actual attachment is stored.', 1),
		(N'DEMO-RESET-DOCUMENT-02', N'Eli Navarro', N'parent@learnease.com', N'Birth certificate / age proof', N'DEMO ONLY - placeholder for age verification. No date of birth, identity number, or actual attachment is stored.', 2),
		(N'DEMO-RESET-DOCUMENT-03', N'Sofia Villanueva', N'elena.reyes.demo@learnease.com', N'Birth certificate / age proof', N'DEMO ONLY - placeholder for age verification. No date of birth, identity number, or actual attachment is stored.', 3),
		(N'DEMO-RESET-DOCUMENT-04', N'Lucas Mendoza', N'elena.reyes.demo@learnease.com', N'Birth certificate / age proof', N'DEMO ONLY - placeholder for age verification. No date of birth, identity number, or actual attachment is stored.', 4),
		(N'DEMO-RESET-DOCUMENT-05', N'Mira Santos', N'paolo.santos.demo@learnease.com', N'Birth certificate / age proof', N'DEMO ONLY - placeholder for age verification. No date of birth, identity number, or actual attachment is stored.', 5),
		(N'DEMO-RESET-DOCUMENT-06', N'Nico Garcia', N'paolo.santos.demo@learnease.com', N'Birth certificate / age proof', N'DEMO ONLY - placeholder for age verification. No date of birth, identity number, or actual attachment is stored.', 6),
		(N'DEMO-RESET-DOCUMENT-07', N'Amara Reyes', N'parent@learnease.com', N'Medical or assessment report', N'DEMO ONLY - placeholder for an assessment summary. No health information, diagnosis, or actual attachment is stored.', 7),
		(N'DEMO-RESET-DOCUMENT-08', N'Eli Navarro', N'parent@learnease.com', N'Medical or assessment report', N'DEMO ONLY - placeholder for an assessment summary. No health information, diagnosis, or actual attachment is stored.', 8),
		(N'DEMO-RESET-DOCUMENT-09', N'Sofia Villanueva', N'elena.reyes.demo@learnease.com', N'Medical or assessment report', N'DEMO ONLY - placeholder for an assessment summary. No health information, diagnosis, or actual attachment is stored.', 9),
		(N'DEMO-RESET-DOCUMENT-10', N'Lucas Mendoza', N'elena.reyes.demo@learnease.com', N'Medical or assessment report', N'DEMO ONLY - placeholder for an assessment summary. No health information, diagnosis, or actual attachment is stored.', 10),
		(N'DEMO-RESET-DOCUMENT-11', N'Mira Santos', N'paolo.santos.demo@learnease.com', N'Medical or assessment report', N'DEMO ONLY - placeholder for an assessment summary. No health information, diagnosis, or actual attachment is stored.', 11),
		(N'DEMO-RESET-DOCUMENT-12', N'Nico Garcia', N'paolo.santos.demo@learnease.com', N'Medical or assessment report', N'DEMO ONLY - placeholder for an assessment summary. No health information, diagnosis, or actual attachment is stored.', 12);

	IF EXISTS
	(
		SELECT 1
		FROM @DemoDocuments demo
		LEFT JOIN dbo.AppUsers parent ON parent.Email = demo.OwnerEmail AND parent.Role = N'Parent' AND parent.IsActive = 1
		WHERE parent.UserId IS NULL
	)
		THROW 51201, 'Document sample seed stopped: a demo parent account is missing. No data was changed.', 1;

	UPDATE document
	SET Name = CONCAT(N'DEMO ONLY - ', demo.Learner, N' - ', demo.DocumentType, N' placeholder'),
		Details = CONCAT(N'Learner: ', demo.Learner, N'; Type: ', demo.DocumentType,
			N'; File: DEMO ONLY - metadata sample; no actual file is attached.',
			N'; Summary: ', demo.Summary,
			N'; Review note: DEMO ONLY - sample metadata, not an uploaded or reviewed document.'),
		Status = N'Uploaded',
		OwnerEmail = demo.OwnerEmail,
		CreatedAt = DATEADD(day, -demo.DayOffset, @Now)
	FROM dbo.AppRecords document
	INNER JOIN @DemoDocuments demo ON demo.RecordId = document.RecordId
	WHERE document.Module = N'Documents';

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT demo.RecordId, N'Documents', CONCAT(N'DEMO ONLY - ', demo.Learner, N' - ', demo.DocumentType, N' placeholder'),
		CONCAT(N'Learner: ', demo.Learner, N'; Type: ', demo.DocumentType,
			N'; File: DEMO ONLY - metadata sample; no actual file is attached.',
			N'; Summary: ', demo.Summary,
			N'; Review note: DEMO ONLY - sample metadata, not an uploaded or reviewed document.'),
		N'Uploaded', demo.OwnerEmail, DATEADD(day, -demo.DayOffset, @Now)
	FROM @DemoDocuments demo
	WHERE NOT EXISTS (SELECT 1 FROM dbo.AppRecords existing WHERE existing.RecordId = demo.RecordId);

	COMMIT TRANSACTION;
	SELECT COUNT(*) AS DemoDocumentRecords
	FROM dbo.AppRecords
	WHERE Module = N'Documents' AND RecordId LIKE N'DEMO-RESET-DOCUMENT-%';
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
