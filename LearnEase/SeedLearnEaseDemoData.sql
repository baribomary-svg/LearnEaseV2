/* Adds clearly labeled sample records used by LearnEase's current dbo.AppRecords store.
   Safe to rerun: the seed marker is written in the same transaction as the rows. */
USE LearnEaseDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRY
	BEGIN TRANSACTION;

	DECLARE @LearnerNames TABLE (LearnerNo INT PRIMARY KEY, FullName NVARCHAR(160) NOT NULL);
	INSERT @LearnerNames (LearnerNo, FullName) VALUES
		(1, N'Amara Reyes'), (2, N'Eli Navarro'), (3, N'Sofia Villanueva'), (4, N'Lucas Mendoza'),
		(5, N'Mira Santos'), (6, N'Nico Garcia'), (7, N'Talia Cruz'), (8, N'Enzo Castillo'),
		(9, N'Isla Ramos'), (10, N'Mateo Flores'), (11, N'Lila Bautista'), (12, N'Andre Dela Cruz');

	IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE SettingKey = N'DemoDataSeed202612')
	BEGIN
		DECLARE @ParentEmail NVARCHAR(254) = N'parent@learnease.com';
		DECLARE @AdminEmail NVARCHAR(254) = N'admin@learnease.com';
		DECLARE @TeacherName NVARCHAR(160) = N'Tessa Mercado';
		DECLARE @ParentExists BIT = CASE WHEN EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = @ParentEmail AND IsActive = 1) THEN 1 ELSE 0 END;
		DECLARE @AdminExists BIT = CASE WHEN EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = @AdminEmail AND IsActive = 1) THEN 1 ELSE 0 END;

		IF @ParentExists = 0 OR @AdminExists = 0
			THROW 51001, 'Required demo parent/admin accounts are missing. No demo records were inserted.', 1;

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-LEARNER-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Learners',
			   learner.FullName,
			   CONCAT(N'Age: ', 4 + n.Id % 7, N'; Program: ', p.Program),
			   CASE WHEN n.Id % 7 = 0 THEN N'In Review' ELSE N'Enrolled' END,
			   @ParentEmail, DATEADD(day, -n.Id * 2, SYSDATETIME())
		FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12)) n(Id)
		INNER JOIN @LearnerNames learner ON learner.LearnerNo = n.Id
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Adaptive Skills' WHEN 1 THEN N'ABA Communication' WHEN 2 THEN N'Learning Readiness' ELSE N'Social Skills' END)) p(Program);

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-ENROLL-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Enrollment',
			   learner.FullName,
			   CONCAT(N'Age: ', 4 + n.Id % 7, N'; Program: ', p.Program, N'; Guardian: Aileen Santiago'),
			   CASE n.Id % 4 WHEN 0 THEN N'In Review' WHEN 1 THEN N'Confirmed' WHEN 2 THEN N'Changes Requested' ELSE N'Pending' END,
			   @ParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8)) n(Id)
		INNER JOIN @LearnerNames learner ON learner.LearnerNo = n.Id
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Adaptive Skills' WHEN 1 THEN N'ABA Communication' WHEN 2 THEN N'Learning Readiness' ELSE N'Social Skills' END)) p(Program);

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-SESSION-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Sessions',
			   (SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1),
			   CONCAT(N'Program: ', p.Program, N'; Date: ', CONVERT(NVARCHAR(10), d.SessionDate, 23),
					  N'; Time: ', t.SessionTime, N'; Therapist: ', @TeacherName),
			   CASE WHEN n.Id % 6 = 0 THEN N'Completed'
					WHEN n.Id % 5 = 0 THEN N'Requested'
					WHEN n.Id % 4 = 0 THEN N'Rescheduled'
					ELSE N'Confirmed' END,
			   @ParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),
					 (13),(14),(15),(16),(17),(18),(19),(20),(21),(22),(23),(24)) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Adaptive Skills' WHEN 1 THEN N'ABA Communication' WHEN 2 THEN N'Learning Readiness' ELSE N'Social Skills' END)) p(Program)
		CROSS APPLY (VALUES (CASE WHEN n.Id % 6 = 0 THEN DATEADD(day, -(n.Id % 27 + 1), CONVERT(date, SYSDATETIME()))
								  ELSE DATEADD(day, n.Id % 25 + 1, CONVERT(date, SYSDATETIME())) END)) d(SessionDate)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'9:00 AM' WHEN 1 THEN N'10:00 AM' WHEN 2 THEN N'1:00 PM' ELSE N'2:00 PM' END)) t(SessionTime);

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-PROGRESS-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Progress',
			   (SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1),
			   CONCAT(N'Goal: ', g.Goal, N'; Achievement: ', (n.Id * 13) % 101,
					  N'%; Attendance: ', CASE n.Id % 5 WHEN 0 THEN N'Late' ELSE N'Present' END,
					  N'; Observation: Demo progress update ', RIGHT(CONCAT(N'00', n.Id), 2),
					  N' - practice completed with teacher support; Notes: Sample record for dashboard testing.'),
			   N'Recorded', @ParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),
					 (16),(17),(18),(19),(20),(21),(22),(23),(24),(25),(26),(27),(28),(29),(30)) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 6 WHEN 0 THEN N'Communication' WHEN 1 THEN N'Reading' WHEN 2 THEN N'Numeracy'
								  WHEN 3 THEN N'Daily living skills' WHEN 4 THEN N'Social interaction' ELSE N'Adaptive skills' END)) g(Goal);

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-PAYMENT-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Payments',
			   CONCAT(N'DEMO-INV-', RIGHT(CONCAT(N'000', n.Id), 3)),
			   CONCAT(N'DEMO monthly program fee; Amount: ', 3500 + (n.Id % 5) * 500, N'; Due: ', CONVERT(NVARCHAR(10), DATEADD(day, n.Id, CONVERT(date, SYSDATETIME())), 23)),
			   CASE n.Id % 5 WHEN 0 THEN N'Paid' WHEN 1 THEN N'Submitted' WHEN 2 THEN N'Overdue' ELSE N'Due' END,
			   @ParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15)) n(Id);

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-DOCUMENT-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Documents',
			   CONCAT((SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1), N' - ', d.DocumentType, N'.pdf'),
			   CONCAT(N'Learner: ', (SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1), N'; Type: ', d.DocumentType, N'; File: Demo sample document reference'),
			   CASE n.Id % 4 WHEN 0 THEN N'Under Review' WHEN 1 THEN N'Accepted' ELSE N'Uploaded' END,
			   @ParentEmail, DATEADD(day, -n.Id * 2, SYSDATETIME())
		FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10)) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Enrollment form' WHEN 1 THEN N'Medical record' WHEN 2 THEN N'Assessment' ELSE N'Other' END)) d(DocumentType);

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-RESOURCE-', RIGHT(CONCAT(N'00', r.Id), 2)), N'Resources', r.Title,
			   CONCAT(N'Category: ', r.Category, N'; Content: DEMO SAMPLE - ', r.Content),
			   N'Published', @AdminEmail, DATEADD(day, -r.Id * 3, SYSDATETIME())
		FROM (VALUES
			(1, N'Visual schedule practice', N'Adaptive Skills', N'Use picture prompts to practice a predictable daily routine.'),
			(2, N'Communication turn-taking', N'ABA Communication', N'Practice short conversation turns using familiar activities.'),
			(3, N'Getting ready to learn', N'Learning Readiness', N'Use a calm workspace and a short first-then activity.'),
			(4, N'Practicing social greetings', N'Social Skills', N'Model greetings and reinforce comfortable participation.'),
			(5, N'At-home reading routine', N'Learning Readiness', N'Read together for a few minutes and celebrate participation.'),
			(6, N'Everyday independence checklist', N'Adaptive Skills', N'Break a self-care routine into manageable visual steps.'),
			(7, N'Shared play ideas', N'Social Skills', N'Offer simple shared activities with opportunities to request a turn.'),
			(8, N'Functional communication practice', N'ABA Communication', N'Encourage clear requests during familiar everyday activities.')
		) r(Id, Title, Category, Content);

		INSERT dbo.AppSettings (SettingKey, SettingValue)
		VALUES (N'DemoDataSeed202612', N'1');
	END;

	IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE SettingKey = N'DemoDataDefenseSeed202612')
	BEGIN
		DECLARE @DefenseParentEmail NVARCHAR(254) = N'parent@learnease.com';
		DECLARE @DefenseTeacherName NVARCHAR(160) = N'Tessa Mercado';

		IF NOT EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = @DefenseParentEmail AND IsActive = 1)
			THROW 51002, 'The demo parent account is missing. Defense sample records were not inserted.', 1;

		UPDATE payment
		SET Details = CONCAT(payment.Details, N'; Learner: ', (SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1),
			N'; Program: ', p.Program, N'; Reference: DEMO-REF-', RIGHT(CONCAT(N'000', n.Id), 3))
		FROM dbo.AppRecords payment
		CROSS APPLY (VALUES (TRY_CONVERT(int, RIGHT(payment.RecordId, 2)))) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Adaptive Skills' WHEN 1 THEN N'ABA Communication'
			WHEN 2 THEN N'Learning Readiness' ELSE N'Social Skills' END)) p(Program)
		WHERE payment.Module = N'Payments' AND payment.RecordId LIKE N'DEMO-202612-PAYMENT-%'
			AND n.Id BETWEEN 1 AND 15 AND payment.Details NOT LIKE N'%; Learner:%';

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-SESSION-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Sessions',
			(SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1),
			CONCAT(N'Program: ', p.Program, N'; Date: ', CONVERT(NVARCHAR(10), d.SessionDate, 23),
				N'; Time: ', t.SessionTime, N'; Therapist: ', @DefenseTeacherName),
			CASE WHEN n.Id % 6 = 0 THEN N'Completed' WHEN n.Id % 5 = 0 THEN N'Requested'
				WHEN n.Id % 4 = 0 THEN N'Rescheduled' ELSE N'Confirmed' END,
			@DefenseParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),
					 (37),(38),(39),(40),(41),(42),(43),(44),(45),(46),(47),(48)) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Adaptive Skills' WHEN 1 THEN N'ABA Communication'
			WHEN 2 THEN N'Learning Readiness' ELSE N'Social Skills' END)) p(Program)
		CROSS APPLY (VALUES (CASE WHEN n.Id % 6 = 0 THEN DATEADD(day, -(n.Id % 27 + 1), CONVERT(date, SYSDATETIME()))
			ELSE DATEADD(day, n.Id % 25 + 1, CONVERT(date, SYSDATETIME())) END)) d(SessionDate)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'9:00 AM' WHEN 1 THEN N'10:00 AM'
			WHEN 2 THEN N'1:00 PM' ELSE N'2:00 PM' END)) t(SessionTime)
		WHERE NOT EXISTS (SELECT 1 FROM dbo.AppRecords existing WHERE existing.RecordId = CONCAT(N'DEMO-202612-SESSION-', RIGHT(CONCAT(N'00', n.Id), 2)));

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-PROGRESS-', RIGHT(CONCAT(N'00', n.Id), 2)), N'Progress',
			(SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1),
			CONCAT(N'Goal: ', g.Goal, N'; Achievement: ', (n.Id * 17) % 101,
				N'%; Attendance: ', CASE n.Id % 5 WHEN 0 THEN N'Late' ELSE N'Present' END,
				N'; Observation: Defense sample progress update ', RIGHT(CONCAT(N'00', n.Id), 2),
				N' - learner practiced the target skill with guided support; Notes: Clearly labeled demonstration record.'),
			N'Recorded', @DefenseParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (31),(32),(33),(34),(35),(36),(37),(38),(39),(40),(41),(42),(43),(44),
					 (45),(46),(47),(48),(49),(50),(51),(52),(53),(54),(55),(56),(57),(58),
					 (59),(60),(61),(62),(63),(64),(65),(66),(67),(68),(69),(70),(71),(72)) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 6 WHEN 0 THEN N'Communication' WHEN 1 THEN N'Reading'
			WHEN 2 THEN N'Numeracy' WHEN 3 THEN N'Daily living skills'
			WHEN 4 THEN N'Social interaction' ELSE N'Adaptive skills' END)) g(Goal)
		WHERE NOT EXISTS (SELECT 1 FROM dbo.AppRecords existing WHERE existing.RecordId = CONCAT(N'DEMO-202612-PROGRESS-', RIGHT(CONCAT(N'00', n.Id), 2)));

		INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
		SELECT CONCAT(N'DEMO-202612-PAYMENT-', RIGHT(CONCAT(N'000', n.Id), 3)), N'Payments',
			CONCAT(N'DEMO-INV-', RIGHT(CONCAT(N'000', n.Id), 3)),
			CONCAT(N'DEMO defense sample program fee; Learner: ', (SELECT FullName FROM @LearnerNames WHERE LearnerNo = ((n.Id - 1) % 12) + 1),
				N'; Program: ', p.Program, N'; Amount: ', 3500 + (n.Id % 5) * 500,
				N'; Due: ', CONVERT(NVARCHAR(10), DATEADD(day, n.Id, CONVERT(date, SYSDATETIME())), 23),
				N'; Reference: DEMO-REF-', RIGHT(CONCAT(N'000', n.Id), 3)),
			CASE n.Id % 5 WHEN 0 THEN N'Paid' WHEN 1 THEN N'Submitted' WHEN 2 THEN N'Overdue' ELSE N'Due' END,
			@DefenseParentEmail, DATEADD(day, -n.Id, SYSDATETIME())
		FROM (VALUES (16),(17),(18),(19),(20),(21),(22),(23),(24),(25),(26),(27),(28),(29),(30)) n(Id)
		CROSS APPLY (VALUES (CASE n.Id % 4 WHEN 0 THEN N'Adaptive Skills' WHEN 1 THEN N'ABA Communication'
			WHEN 2 THEN N'Learning Readiness' ELSE N'Social Skills' END)) p(Program)
		WHERE NOT EXISTS (SELECT 1 FROM dbo.AppRecords existing
			WHERE existing.RecordId = CONCAT(N'DEMO-202612-PAYMENT-', RIGHT(CONCAT(N'00', n.Id), 2)));

		INSERT dbo.AppSettings (SettingKey, SettingValue)
		VALUES (N'DemoDataDefenseSeed202612', N'1');
	END;

	COMMIT TRANSACTION;
	PRINT 'LearnEase demo records are populated. Re-running this script will not add duplicates.';
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
