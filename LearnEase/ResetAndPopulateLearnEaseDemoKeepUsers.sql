/*
   Destructive reset of operational data in LearnEaseDb.
   Keeps every existing AppUsers row unchanged, as well as Programs and AppSettings.
   Adds three fictional accounts and a small connected demo dataset.
   Run only against the intended demo database; all changes are transactional.
*/
USE LearnEaseDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF DB_NAME() <> N'LearnEaseDb'
	THROW 51100, 'Reset stopped: the active database is not LearnEaseDb.', 1;
GO

BEGIN TRY
	BEGIN TRANSACTION;

	IF EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email = N'maya.dizon.demo@learnease.com' AND Role <> N'Teacher')
	   OR EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email IN (N'elena.reyes.demo@learnease.com', N'paolo.santos.demo@learnease.com') AND Role <> N'Parent')
		THROW 51101, 'Reset stopped: a demo email already belongs to a different role. No data was changed.', 1;

	IF EXISTS (SELECT 1 FROM dbo.AppUsers WHERE Email IN
		(N'maya.dizon.demo@learnease.com', N'elena.reyes.demo@learnease.com', N'paolo.santos.demo@learnease.com') AND IsActive = 0)
		THROW 51102, 'Reset stopped: a demo account email is already reserved by an inactive account. No data was changed.', 1;

	INSERT dbo.AppUsers (FullName, Email, PasswordHash, Role, Phone)
	SELECT seed.FullName, seed.Email, seed.PasswordHash, seed.Role, seed.Phone
	FROM (VALUES
		(N'Maya Dizon', N'maya.dizon.demo@learnease.com', N'PBKDF2-SHA256$210000$0hm1c9h6wqOv4rWbfxG6uQ==$dqJYcJfN5mQrySrFX5JkyJwYmP2VJ6/zY2AKYkcsdrA=', N'Teacher', CAST(NULL AS NVARCHAR(32))),
		(N'Elena Reyes', N'elena.reyes.demo@learnease.com', N'PBKDF2-SHA256$210000$Wf9hjxw1l/Lk2ckiVRmGPA==$XqVV2n0OGOfWT25qYEoRzNjdFw1E+2rUjzwbhG+Erxg=', N'Parent', N'09123456780'),
		(N'Paolo Santos', N'paolo.santos.demo@learnease.com', N'PBKDF2-SHA256$210000$B/ha8R8BDBCJmZ76pGM4Jg==$g8UsF5jCiDEqqnnxVuURrgQQYTfb9c87nMzSXfg30lE=', N'Parent', N'09123456781')
	) seed(FullName, Email, PasswordHash, Role, Phone)
	WHERE NOT EXISTS (SELECT 1 FROM dbo.AppUsers existing WHERE existing.Email = seed.Email);

	DELETE dbo.MessageAttachments;
	DELETE dbo.MessageReadReceipts;
	DELETE dbo.Messages;
	DELETE dbo.ConversationParticipants;
	DELETE dbo.Conversations;
	DELETE dbo.AnnouncementRecipients;
	DELETE dbo.Announcements;
	DELETE dbo.Notifications;
	DELETE dbo.AuditLogs;
	DELETE dbo.PasswordResetTokens;
	DELETE dbo.Documents;
	DELETE dbo.Payments;
	DELETE dbo.ProgressEntries;
	DELETE dbo.Sessions;
	DELETE dbo.Enrollments;
	DELETE dbo.LearnerTeachers;
	DELETE dbo.Learners;
	DELETE dbo.Resources;
	DELETE dbo.ProgressGoals;
	DELETE dbo.ParentProfiles;
	DELETE dbo.AppRecords;

	DECLARE @Now DATETIME2(0) = SYSDATETIME();
	DECLARE @Today DATE = CONVERT(DATE, @Now);
	DECLARE @AdminEmail NVARCHAR(254) = N'admin@learnease.com';
	DECLARE @ParentEmail NVARCHAR(254) = N'parent@learnease.com';
	DECLARE @TeacherEmail NVARCHAR(254) = N'teacher@learnease.com';
	DECLARE @NewTeacherEmail NVARCHAR(254) = N'maya.dizon.demo@learnease.com';

	DECLARE @DemoLearners TABLE
	(
		LearnerNo INT NOT NULL PRIMARY KEY,
		FullName NVARCHAR(160) NOT NULL,
		ParentEmail NVARCHAR(254) NOT NULL,
		TeacherEmail NVARCHAR(254) NOT NULL,
		TeacherName NVARCHAR(160) NOT NULL,
		Age INT NOT NULL,
		Program NVARCHAR(120) NOT NULL
	);
	INSERT @DemoLearners (LearnerNo, FullName, ParentEmail, TeacherEmail, TeacherName, Age, Program) VALUES
		(1, N'Amara Reyes', N'parent@learnease.com', N'teacher@learnease.com', N'Tessa Mercado', 5, N'ABA Communication'),
		(2, N'Eli Navarro', N'parent@learnease.com', N'teacher@learnease.com', N'Tessa Mercado', 7, N'Learning Readiness'),
		(3, N'Sofia Villanueva', N'elena.reyes.demo@learnease.com', N'maya.dizon.demo@learnease.com', N'Maya Dizon', 6, N'Social Skills'),
		(4, N'Lucas Mendoza', N'elena.reyes.demo@learnease.com', N'maya.dizon.demo@learnease.com', N'Maya Dizon', 8, N'Adaptive Skills'),
		(5, N'Mira Santos', N'paolo.santos.demo@learnease.com', N'maya.dizon.demo@learnease.com', N'Maya Dizon', 4, N'ABA Communication'),
		(6, N'Nico Garcia', N'paolo.santos.demo@learnease.com', N'maya.dizon.demo@learnease.com', N'Maya Dizon', 9, N'Learning Readiness');

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-TEAM-', REPLACE(CONVERT(NVARCHAR(36), userAccount.UserId), N'-', N'')),
		N'Team', userAccount.FullName,
		CONCAT(N'Email: ', userAccount.Email, N'; Role: ', userAccount.Role, N'; Assignment: Fictional LearnEase demo account.'),
		N'Active', userAccount.Email, @Now
	FROM dbo.AppUsers userAccount
	WHERE userAccount.IsActive = 1;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)),
		N'Learners', learner.FullName,
		CONCAT(N'Age: ', learner.Age, N'; Program: ', learner.Program,
			N'; Guardian: ', parent.FullName, N'; Contact: ', COALESCE(parent.Phone, N''),
			N'; Support needs: DEMO ONLY - practice ', LOWER(learner.Program), N' with individualized pacing and prompts.'),
		N'Enrolled', learner.ParentEmail, DATEADD(day, -learner.LearnerNo * 3, @Now)
	FROM @DemoLearners learner
	INNER JOIN dbo.AppUsers parent ON parent.Email = learner.ParentEmail;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-ENROLL-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)),
		N'Enrollment', learner.FullName,
		CONCAT(N'Age: ', learner.Age, N'; Program: ', learner.Program, N'; Guardian: ', parent.FullName,
			N'; Contact: ', COALESCE(parent.Phone, N''), N'; Support needs: DEMO enrollment record.'),
		N'Confirmed', learner.ParentEmail, DATEADD(day, -learner.LearnerNo * 2, @Now)
	FROM @DemoLearners learner
	INNER JOIN dbo.AppUsers parent ON parent.Email = learner.ParentEmail;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-SESSION-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + slot.SessionSlot), 3)),
		N'Sessions', learner.FullName,
		CONCAT(N'Program: ', learner.Program, N'; Date: ', CONVERT(NVARCHAR(10), DATEADD(day, slot.DayOffset, @Today), 23),
			N'; Time: ', slot.SessionTime, N'; Therapist: ', learner.TeacherName, N'; Learner: ', learner.FullName,
			N'; LearnerId: DEMO-RESET-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			N'; Notes: DEMO session for practicing ', LOWER(learner.Program), N' with a clear objective and caregiver follow-up.'),
		slot.SessionStatus, learner.ParentEmail, DATEADD(day, slot.DayOffset, @Now)
	FROM @DemoLearners learner
	CROSS JOIN (VALUES (1, N'Completed', -14, N'10:00 AM'), (2, N'Confirmed', 5, N'1:00 PM')) slot(SessionSlot, SessionStatus, DayOffset, SessionTime);

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-PROGRESS-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + entry.EntryNo), 3)),
		N'Progress', learner.FullName,
		CONCAT(N'Goal: ', entry.Goal, N'; Achievement: ', 42 + learner.LearnerNo * 6 + entry.EntryNo * 4,
			N'%; Attendance: Present; Observation: DEMO observation: ', learner.FullName,
			N' practiced ', LOWER(entry.Goal), N' with a visual cue and completed several supported attempts. Notes: Continue short practice and track independent attempts.'),
		N'Recorded', learner.ParentEmail, DATEADD(day, -entry.EntryNo * 7 - learner.LearnerNo, @Now)
	FROM @DemoLearners learner
	CROSS APPLY (VALUES
		(1, CASE learner.LearnerNo WHEN 1 THEN N'Functional communication' WHEN 2 THEN N'Early reading' WHEN 3 THEN N'Social interaction' WHEN 4 THEN N'Daily living routine' WHEN 5 THEN N'Receptive language' ELSE N'Number concepts' END),
		(2, CASE learner.LearnerNo WHEN 1 THEN N'Receptive language' WHEN 2 THEN N'Number concepts' WHEN 3 THEN N'Emotional identification' WHEN 4 THEN N'Transitions and independence' WHEN 5 THEN N'Functional communication' ELSE N'Early reading' END)
	) entry(EntryNo, Goal);

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-PAYMENT-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)),
		N'Payments', CONCAT(N'DEMO-INV-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)),
		CONCAT(N'Learner: ', learner.FullName, N'; Program: ', learner.Program, N'; Amount: ', 3500 + learner.LearnerNo * 250,
			N'; Due: ', CONVERT(NVARCHAR(10), DATEADD(day, 14, @Today), 23), N'; Reference: DEMO-REF-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)),
		CASE learner.LearnerNo WHEN 1 THEN N'Paid' WHEN 3 THEN N'Submitted' ELSE N'Due' END,
		learner.ParentEmail, DATEADD(day, -learner.LearnerNo, @Now)
	FROM @DemoLearners learner;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-DOCUMENT-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)),
		N'Documents', CONCAT(learner.FullName, N' - Enrollment form.pdf'),
		CONCAT(N'Learner: ', learner.FullName, N'; Type: Enrollment form; File: DEMO ONLY - sample document reference.'),
		CASE learner.LearnerNo WHEN 1 THEN N'Accepted' ELSE N'Uploaded' END,
		learner.ParentEmail, DATEADD(day, -learner.LearnerNo, @Now)
	FROM @DemoLearners learner
	WHERE learner.LearnerNo IN (1, 2, 3, 5);

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	VALUES
		(N'DEMO-RESET-RESOURCE-01', N'Resources', N'Visual schedule practice', N'Category: Adaptive Skills; Content: DEMO SAMPLE - use picture prompts to practice a predictable daily routine.', N'Published', @AdminEmail, DATEADD(day, -4, @Now)),
		(N'DEMO-RESET-RESOURCE-02', N'Resources', N'Communication turn-taking', N'Category: ABA Communication; Content: DEMO SAMPLE - practice short conversation turns using familiar activities.', N'Published', @AdminEmail, DATEADD(day, -3, @Now)),
		(N'DEMO-RESET-RESOURCE-03', N'Resources', N'Getting ready to learn', N'Category: Learning Readiness; Content: DEMO SAMPLE - use a calm workspace and a short first-then activity.', N'Published', @AdminEmail, DATEADD(day, -2, @Now)),
		(N'DEMO-RESET-RESOURCE-04', N'Resources', N'Practicing social greetings', N'Category: Social Skills; Content: DEMO SAMPLE - model greetings and reinforce comfortable participation.', N'Published', @AdminEmail, DATEADD(day, -1, @Now));

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-MESSAGE-', RIGHT(CONCAT(N'00', learner.LearnerNo * 2 - 2 + content.MessageSlot), 3)),
		N'Messages', content.SenderName,
		CONCAT(N'ToEmail: ', recipient.Email, NCHAR(10), N'Learner: ', learner.FullName, NCHAR(10), N'Body: ', content.MessageBody),
		content.MessageStatus, content.SenderEmail, DATEADD(day, -2, @Now)
	FROM @DemoLearners learner
	INNER JOIN dbo.AppUsers parent ON parent.Email = learner.ParentEmail
	INNER JOIN dbo.AppUsers sender ON sender.Email = learner.TeacherEmail
	CROSS APPLY (VALUES
		(1, parent.Email, parent.FullName, sender.Email, sender.FullName,
			N'Thank you for the update. We will practice the same goal in short activities this week.', N'Sent'),
		(2, sender.Email, sender.FullName, parent.Email, parent.FullName,
			CONCAT(N'DEMO update: ', learner.FullName, N' practiced ', LOWER(learner.Program), N' with encouraging progress. We will share the next steps after the upcoming session.'), N'Read')
	) content(MessageSlot, SenderEmail, SenderName, RecipientEmail, RecipientName, MessageBody, MessageStatus)
	INNER JOIN dbo.AppUsers recipient ON recipient.Email = content.RecipientEmail;

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt)
	SELECT teacher.UserId, N'New message',
		CONCAT(parent.FullName, N' sent you a message about ', learner.FullName, N'.', NCHAR(10),
			N'[SenderEmail: ', parent.Email, N']', NCHAR(10), N'[Learner: ', learner.FullName, N']'),
		DATEADD(day, -2, @Now)
	FROM @DemoLearners learner
	INNER JOIN dbo.AppUsers parent ON parent.Email = learner.ParentEmail
	INNER JOIN dbo.AppUsers teacher ON teacher.Email = learner.TeacherEmail;

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt)
	SELECT userAccount.UserId, N'Your LearnEase demo account is ready',
		N'DEMO ONLY - Sign in with the demo credentials provided with the reset summary.', @Now
	FROM dbo.AppUsers userAccount
	WHERE userAccount.Email IN
		(N'maya.dizon.demo@learnease.com', N'elena.reyes.demo@learnease.com', N'paolo.santos.demo@learnease.com');

	COMMIT TRANSACTION;

	SELECT N'LearnEaseDb' AS DatabaseName,
		(SELECT COUNT(*) FROM dbo.AppUsers) AS PreservedAndAddedUsers,
		(SELECT COUNT(*) FROM dbo.AppRecords) AS DemoRecords,
		(SELECT COUNT(*) FROM dbo.Notifications) AS DemoNotifications,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module = N'Learners') AS DemoLearners,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module = N'Sessions') AS DemoSessions,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module = N'Progress') AS DemoProgressEntries;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
