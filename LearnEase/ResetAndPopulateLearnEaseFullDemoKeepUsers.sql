/*
   Destructive reset of operational demo content in LearnEaseDb.
	  Preserves every AppUsers row byte-for-byte and retains AppSettings for configuration/import safety.
   Replaces operational records and reseeds both visible and normalized program catalogs.
   Replaces operational records with a broad, linked fictional demo dataset.
	  Attachments are fictional one-page sample PDFs with no personal or health information.
   Run only against the intended demo database. The reset and seed are transactional.
*/
USE LearnEaseDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF DB_NAME() <> N'LearnEaseDb'
	THROW 51300, 'Demo reset stopped: the active database is not LearnEaseDb.', 1;
GO

BEGIN TRY
	BEGIN TRANSACTION;

	SELECT UserId, FullName, Email, PasswordHash, Role, Phone, IsActive,
		CreatedAt, UpdatedAt, FailedLoginAttempts, LockoutUntilUtc
	INTO #UserSnapshot
	FROM dbo.AppUsers;

	DECLARE @Now DATETIME2(0) = SYSDATETIME();
	DECLARE @Today DATE = CONVERT(DATE, @Now);
	DECLARE @DemoAttachmentBase64 NVARCHAR(MAX) = N'JVBERi0xLjQKMSAwIG9iago8PCAvVHlwZSAvQ2F0YWxvZyAvUGFnZXMgMiAwIFIgPj4KZW5kb2JqCjIgMCBvYmoKPDwgL1R5cGUgL1BhZ2VzIC9LaWRzIFszIDAgUl0gL0NvdW50IDEgPj4KZW5kb2JqCjMgMCBvYmoKPDwgL1R5cGUgL1BhZ2UgL1BhcmVudCAyIDAgUiAvTWVkaWFCb3ggWzAgMCAzMDAgMTAwXSAvQ29udGVudHMgNCAwIFIgL1Jlc291cmNlcyA8PCAvRm9udCA8PCAvRjEgNSAwIFIgPj4gPj4gPj4KZW5kb2JqCjQgMCBvYmoKPDwgL0xlbmd0aCA2MyA+PgpzdHJlYW0KQlQgL0YxIDEyIFRmIDIwIDUwIFRkIChERU1PIE9OTFkgLSBGSUNUSU9OQUwgU0FNUExFIEZJTEUpIFRqIEVUCmVuZHN0cmVhbQplbmRvYmoKNSAwIG9iago8PCAvVHlwZSAvRm9udCAvU3VidHlwZSAvVHlwZTEgL0Jhc2VGb250IC9IZWx2ZXRpY2EgPj4KZW5kb2JqCnhyZWYKMCA2CjAwMDAwMDAwMDAgNjU1MzUgZiAKMDAwMDAwMDAwOSAwMDAwMCBuIAowMDAwMDAwMDU4IDAwMDAwIG4gCjAwMDAwMDAxMTUgMDAwMDAgbiAKMDAwMDAwMDI0MSAwMDAwMCBuIAowMDAwMDAwMzU0IDAwMDAwIG4gCnRyYWlsZXIKPDwgL1NpemUgNiAvUm9vdCAxIDAgUiA+PgpzdGFydHhyZWYKNDI0CiUlRU9GCg==';
	DECLARE @AdminId UNIQUEIDENTIFIER;
	DECLARE @AdminEmail NVARCHAR(254);
	DECLARE @ParentCount INT;
	DECLARE @TeacherCount INT;

	SELECT TOP (1) @AdminId = UserId, @AdminEmail = Email
	FROM dbo.AppUsers
	WHERE Role = N'Admin' AND IsActive = 1
	ORDER BY Email;

	IF @AdminId IS NULL
		THROW 51301, 'Demo reset stopped: no active administrator account exists. No data was changed.', 1;

	SELECT ROW_NUMBER() OVER (ORDER BY Email) AS ParentNo, UserId, FullName, Email, Phone
	INTO #Parents
	FROM dbo.AppUsers
	WHERE Role = N'Parent' AND IsActive = 1;

	SELECT ROW_NUMBER() OVER (ORDER BY Email) AS TeacherNo, UserId, FullName, Email
	INTO #Teachers
	FROM dbo.AppUsers
	WHERE Role = N'Teacher' AND IsActive = 1;

	SELECT @ParentCount = COUNT(*) FROM #Parents;
	SELECT @TeacherCount = COUNT(*) FROM #Teachers;
	IF @ParentCount = 0 OR @TeacherCount = 0
		THROW 51302, 'Demo reset stopped: at least one active parent and teacher account are required. No data was changed.', 1;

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
	DELETE dbo.Programs;
	DELETE dbo.AppSettings
	WHERE SettingKey IN (N'DemoDataSeed202612',N'DemoDataDefenseSeed202612',N'DemoDataReset20261212');

	INSERT dbo.Programs (Name, Description, MinAge, MaxAge, IsActive)
	VALUES
		(N'ABA Communication',N'Requesting, responding, and expressive language',3,12,1),
		(N'Learning Readiness',N'Focus, following directions, independent work, and classroom routines',4,10,1),
		(N'Social Skills',N'Turn-taking, shared play, and social communication',4,10,1),
		(N'Adaptive Skills',N'Self-care, daily routines, and independence',4,10,1),
		(N'DEMO ONLY - Archived Program',N'Archived normalized catalog sample; not assigned to learners.',3,12,0);

	DECLARE @DemoLearners TABLE
	(
		LearnerNo INT NOT NULL PRIMARY KEY,
		FullName NVARCHAR(160) NOT NULL,
		ParentNo INT NOT NULL,
		TeacherNo INT NOT NULL,
		ParentName NVARCHAR(160) NOT NULL,
		ParentEmail NVARCHAR(254) NOT NULL,
		ParentPhone NVARCHAR(32) NULL,
		TeacherName NVARCHAR(160) NOT NULL,
		TeacherEmail NVARCHAR(254) NOT NULL,
		Age INT NOT NULL,
		Program NVARCHAR(120) NOT NULL,
		LearnerStatus NVARCHAR(80) NOT NULL,
		EnrollmentStatus NVARCHAR(80) NOT NULL
	);

	INSERT @DemoLearners
		(LearnerNo, FullName, ParentNo, TeacherNo, ParentName, ParentEmail, ParentPhone, TeacherName, TeacherEmail, Age, Program, LearnerStatus, EnrollmentStatus)
	SELECT seed.LearnerNo, seed.FullName,
		((seed.LearnerNo - 1) % @ParentCount) + 1,
		((seed.LearnerNo - 1) % @TeacherCount) + 1,
		parent.FullName, parent.Email, parent.Phone, teacher.FullName, teacher.Email,
		seed.Age, seed.Program,
		CASE WHEN seed.LearnerNo <= 12 THEN N'Enrolled'
			 WHEN seed.LearnerNo <= 16 THEN N'Approved - Payment Due'
			 WHEN seed.LearnerNo <= 19 THEN N'In Review'
			 WHEN seed.LearnerNo <= 22 THEN N'Incomplete'
			 WHEN seed.LearnerNo <= 27 THEN N'Changes Requested'
			 ELSE N'Pending' END,
		CASE WHEN seed.LearnerNo <= 12 THEN N'Enrolled'
			 WHEN seed.LearnerNo <= 16 THEN N'Approved - Payment Due'
			 WHEN seed.LearnerNo <= 19 THEN N'In Review'
			 WHEN seed.LearnerNo <= 22 THEN N'Incomplete'
			 WHEN seed.LearnerNo <= 27 THEN N'Changes Requested'
			 WHEN seed.LearnerNo <= 30 THEN N'Pending' END
	FROM (VALUES
		(1,N'Amara Reyes',5,N'ABA Communication'), (2,N'Eli Navarro',7,N'Learning Readiness'),
		(3,N'Sofia Villanueva',6,N'Social Skills'), (4,N'Lucas Mendoza',8,N'Adaptive Skills'),
		(5,N'Mira Santos',4,N'ABA Communication'), (6,N'Nico Garcia',9,N'Learning Readiness'),
		(7,N'Talia Cruz',5,N'Social Skills'), (8,N'Enzo Castillo',6,N'Adaptive Skills'),
		(9,N'Isla Ramos',7,N'ABA Communication'), (10,N'Mateo Flores',8,N'Learning Readiness'),
		(11,N'Lila Bautista',4,N'Social Skills'), (12,N'Andre Dela Cruz',9,N'Adaptive Skills'),
		(13,N'Zoe Navarro',5,N'ABA Communication'), (14,N'Rafael Lim',10,N'Learning Readiness'),
		(15,N'Kiara Valdez',6,N'Social Skills'), (16,N'Noah Villanueva',7,N'Adaptive Skills'),
		(17,N'Gabriela Mercado',4,N'ABA Communication'), (18,N'Joaquin Rivera',8,N'Learning Readiness'),
		(19,N'Bianca Torres',5,N'Social Skills'), (20,N'Caleb Santiago',9,N'Adaptive Skills'),
		(21,N'Yasmin Castillo',6,N'ABA Communication'), (22,N'Felix Mendoza',10,N'Learning Readiness'),
		(23,N'Anika Flores',4,N'Social Skills'), (24,N'Enrique Ramos',7,N'Adaptive Skills'),
		(25,N'Clara Bautista',5,N'ABA Communication'), (26,N'Tomas Garcia',8,N'Learning Readiness'),
		(27,N'Leah Dizon',6,N'Social Skills'), (28,N'Gabriel Cruz',9,N'Adaptive Skills'),
		(29,N'Celeste Navarro',4,N'ABA Communication'), (30,N'Anton Reyes',10,N'Learning Readiness')
	) seed(LearnerNo, FullName, Age, Program)
	INNER JOIN #Parents parent ON parent.ParentNo = ((seed.LearnerNo - 1) % @ParentCount) + 1
	INNER JOIN #Teachers teacher ON teacher.TeacherNo = ((seed.LearnerNo - 1) % @TeacherCount) + 1;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-TEAM-', REPLACE(CONVERT(NVARCHAR(36), userAccount.UserId), N'-', N'')),
		N'Team', userAccount.FullName,
		CONCAT(N'Email: ', userAccount.Email, N'; Role: ', userAccount.Role, N'; Assignment: Fictional LearnEase demo account.'),
		N'Active', userAccount.Email, @Now
	FROM dbo.AppUsers userAccount
	WHERE userAccount.IsActive = 1;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	VALUES
		(N'DEMO-FULL-PROGRAM-01',N'Programs',N'ABA Communication',N'Minimum age: 3; Maximum age: 12; Description: Functional communication, receptive language, and expressive skills; Fee: 5000.00; Registration fee: 500.00; Assessment fee: 500.00; Materials fee: 1000.00',N'Active',@AdminEmail,@Now),
		(N'DEMO-FULL-PROGRAM-02',N'Programs',N'Learning Readiness',N'Minimum age: 4; Maximum age: 10; Description: Attention, early literacy, numeracy, and classroom routines; Fee: 4000.00; Registration fee: 500.00; Assessment fee: 500.00; Materials fee: 1000.00',N'Active',@AdminEmail,@Now),
		(N'DEMO-FULL-PROGRAM-03',N'Programs',N'Social Skills',N'Minimum age: 4; Maximum age: 10; Description: Shared play, emotional understanding, and peer interaction; Fee: 3500.00; Registration fee: 500.00; Assessment fee: 500.00; Materials fee: 1000.00',N'Active',@AdminEmail,@Now),
		(N'DEMO-FULL-PROGRAM-04',N'Programs',N'Adaptive Skills',N'Minimum age: 4; Maximum age: 10; Description: Daily living, transitions, and independence; Fee: 4000.00; Registration fee: 500.00; Assessment fee: 500.00; Materials fee: 1000.00',N'Active',@AdminEmail,@Now),
		(N'DEMO-FULL-PROGRAM-05',N'Programs',N'DEMO ONLY - Archived Program',N'DEMO SAMPLE - archived program state for admin review; not assigned to learners.',N'Archived',@AdminEmail,@Now);

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)), N'Learners', learner.FullName,
		CONCAT(N'Age: ', learner.Age, N'; Program: ', learner.Program,
			N'; Guardian: ', learner.ParentName, N'; Contact: ', COALESCE(learner.ParentPhone, N'DEMO CONTACT'),
			N'; Support needs: DEMO ONLY - practice ', LOWER(learner.Program), N' with individualized pacing, clear prompts, and positive reinforcement.'),
		learner.LearnerStatus, learner.ParentEmail, DATEADD(day, -learner.LearnerNo * 2, @Now)
	FROM @DemoLearners learner;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-ENROLL-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)), N'Enrollment', learner.FullName,
		CONCAT(N'Age: ', learner.Age, N'; Program: ', learner.Program, N'; Guardian: ', learner.ParentName,
			N'; Contact: ', COALESCE(learner.ParentPhone, N'DEMO CONTACT'), N'; EnrollmentId: DEMO-FULL-ENROLL-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			N'; Quoted fee: ', CASE learner.Program WHEN N'ABA Communication' THEN N'7000.00' WHEN N'Learning Readiness' THEN N'6000.00' WHEN N'Social Skills' THEN N'5500.00' ELSE N'6000.00' END,
			N'; Fee breakdown: Program and standard registration, assessment, and materials demo charges; Support needs: DEMO ONLY - sample application.'),
		learner.EnrollmentStatus, learner.ParentEmail, DATEADD(day, -learner.LearnerNo, @Now)
	FROM @DemoLearners learner;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-SESSION-', RIGHT(CONCAT(N'000', learner.LearnerNo * 6 - 6 + slot.SessionSlot), 3)),
		N'Sessions', learner.FullName,
		CONCAT(N'Program: ', learner.Program, N'; Date: ', CONVERT(NVARCHAR(10), DATEADD(day, slot.DayOffset, @Today), 23),
			N'; Time: ', slot.SessionTime, N'; Therapist: ', learner.TeacherName, N'; Learner: ', learner.FullName,
			N'; TherapistEmail: ', learner.TeacherEmail,
			N'; LearnerId: DEMO-FULL-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			CASE WHEN slot.Attendance IS NULL THEN N'' ELSE CONCAT(N'; Attendance: ', slot.Attendance) END,
			CASE WHEN slot.SessionStatus = N'Cancelled' THEN N'; Cancellation reason: DEMO ONLY - family schedule conflict; both sides notified.' ELSE N'' END,
			N'; Notes: DEMO ONLY - practice ', LOWER(learner.Program), N' with an observable objective and caregiver follow-up.'),
		slot.SessionStatus, learner.ParentEmail, DATEADD(day, slot.DayOffset, @Now)
	FROM @DemoLearners learner
	CROSS APPLY (VALUES
		(1,N'Completed',-((learner.LearnerNo - 1) % 12 + 1),N'10:00 AM',CASE (learner.LearnerNo + 1) % 4 WHEN 0 THEN N'Present' WHEN 1 THEN N'Absent' WHEN 2 THEN N'Late' ELSE N'Excused' END),
		(2,CASE WHEN learner.LearnerNo % 2 = 0 THEN N'Confirmed' ELSE N'Requested' END, learner.LearnerNo % 18 + 2,N'1:00 PM',CAST(NULL AS NVARCHAR(20))),
		(3,CASE WHEN learner.LearnerNo % 5 = 0 THEN N'Cancelled' ELSE N'Rescheduled' END, learner.LearnerNo % 24 + 3,N'2:00 PM',CAST(NULL AS NVARCHAR(20))),
		(4,N'Changes Requested',learner.LearnerNo % 20 + 4,N'4:00 PM',CAST(NULL AS NVARCHAR(20))),
		(5,N'Completed',-(learner.LearnerNo * 2 + 12),N'11:00 AM',CASE (learner.LearnerNo + 2) % 4 WHEN 0 THEN N'Present' WHEN 1 THEN N'Absent' WHEN 2 THEN N'Late' ELSE N'Excused' END),
		(6,N'Completed',-(learner.LearnerNo * 3 + 50),N'3:00 PM',CASE (learner.LearnerNo + 3) % 4 WHEN 0 THEN N'Present' WHEN 1 THEN N'Absent' WHEN 2 THEN N'Late' ELSE N'Excused' END)
	) slot(SessionSlot, SessionStatus, DayOffset, SessionTime, Attendance)
	WHERE learner.LearnerNo <= 12;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-PROGRESS-', RIGHT(CONCAT(N'000', learner.LearnerNo * 3 - 3 + entry.EntryNo), 3)),
		N'Progress', learner.FullName,
		CONCAT(N'Goal: ', entry.Goal, N'; Achievement: ', 30 + ((learner.LearnerNo * 11 + entry.EntryNo * 13) % 70), N'%; Attendance: ',
			CASE (learner.LearnerNo + entry.EntryNo) % 4 WHEN 0 THEN N'Present' WHEN 1 THEN N'Absent' WHEN 2 THEN N'Late' ELSE N'Excused' END,
			N'; LearnerId: DEMO-FULL-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			N'; SessionId: DEMO-FULL-SESSION-', RIGHT(CONCAT(N'000', learner.LearnerNo * 6 - 6 + CASE entry.EntryNo WHEN 1 THEN 1 WHEN 2 THEN 5 ELSE 6 END), 3),
			N'; SessionDate: ', CONVERT(NVARCHAR(10), CASE entry.EntryNo WHEN 1 THEN DATEADD(day, -((learner.LearnerNo - 1) % 12 + 1), @Today) WHEN 2 THEN DATEADD(day, -(learner.LearnerNo * 2 + 12), @Today) ELSE DATEADD(day, -(learner.LearnerNo * 3 + 50), @Today) END, 23),
			N'; Observation: DEMO ONLY - ', learner.FullName, N' practiced ', LOWER(entry.Goal),
			N' using short structured activities and gradually reduced prompts. Notes: Continue brief home practice and review the next milestone.'),
		N'Recorded', learner.ParentEmail, DATEADD(day, -(entry.EntryNo * 7 + learner.LearnerNo % 5), @Now)
	FROM @DemoLearners learner
	CROSS APPLY (VALUES
		(1,CASE learner.LearnerNo % 6 WHEN 0 THEN N'Functional communication' WHEN 1 THEN N'Receptive language' WHEN 2 THEN N'Early reading' WHEN 3 THEN N'Number concepts' WHEN 4 THEN N'Social interaction' ELSE N'Daily living routine' END),
		(2,CASE learner.LearnerNo % 6 WHEN 0 THEN N'Emotional identification' WHEN 1 THEN N'Number concepts' WHEN 2 THEN N'Transitions and independence' WHEN 3 THEN N'Functional communication' WHEN 4 THEN N'Early reading' ELSE N'Receptive language' END),
		(3,CASE learner.LearnerNo % 6 WHEN 0 THEN N'Social interaction' WHEN 1 THEN N'Daily living routine' WHEN 2 THEN N'Functional communication' WHEN 3 THEN N'Emotional identification' WHEN 4 THEN N'Transitions and independence' ELSE N'Number concepts' END)
	) entry(EntryNo, Goal)
	WHERE learner.LearnerNo <= 12;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-PAYMENT-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + invoice.InvoiceSlot), 3)),
		N'Payments', CONCAT(N'DEMO-INV-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + invoice.InvoiceSlot), 3)),
		CONCAT(N'Invoice type: ', CASE invoice.InvoiceSlot WHEN 1 THEN N'Program fee' ELSE N'Additional charge' END,
			N'; Category: ', CASE invoice.InvoiceSlot WHEN 1 THEN N'Program tuition' ELSE N'Materials and learning resources' END,
			N'; Learner: ', learner.FullName, N'; LearnerId: DEMO-FULL-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			N'; Program: ', learner.Program, N'; Amount: ', CONVERT(NVARCHAR(20), CASE WHEN invoice.InvoiceSlot = 1 THEN
				CASE learner.Program WHEN N'ABA Communication' THEN 7000 WHEN N'Learning Readiness' THEN 6000 WHEN N'Social Skills' THEN 5500 ELSE 6000 END
				ELSE 750 END), N'.00',
			CASE WHEN invoice.InvoiceSlot = 1 AND learner.LearnerNo BETWEEN 13 AND 16
				THEN CONCAT(N'; EnrollmentId: DEMO-FULL-ENROLL-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)) ELSE N'' END,
			N'; Due: ', CONVERT(NVARCHAR(10), DATEADD(day, 14, @Today), 23), N'; Reference: DEMO-REF-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + invoice.InvoiceSlot), 3),
			CASE WHEN invoice.PaymentStatus = N'Submitted' THEN CONCAT(N'; Payment notes: DEMO ONLY - fictional payment submission; Payment proof file: DEMO ONLY - sample proof.pdf; Payment proof base64: ', @DemoAttachmentBase64) ELSE N'' END,
			N'; Description: DEMO ONLY - fictional invoice for presentation.'),
		invoice.PaymentStatus, learner.ParentEmail, DATEADD(day, -learner.LearnerNo * 2 - invoice.InvoiceSlot, @Now)
	FROM @DemoLearners learner
	CROSS APPLY (VALUES
		(1,CASE WHEN learner.LearnerNo <= 12 THEN N'Paid' ELSE N'Due' END),
		(2,CASE learner.LearnerNo % 4 WHEN 0 THEN N'Paid' WHEN 1 THEN N'Submitted' WHEN 2 THEN N'Overdue' ELSE N'Due' END)
	) invoice(InvoiceSlot, PaymentStatus)
	WHERE learner.LearnerNo <= 16;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-DOCUMENT-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + doc.DocumentSlot), 3)),
		N'Documents', CONCAT(N'DEMO ONLY - ', learner.FullName, N' - ', doc.DocumentType, N' sample.pdf'),
		CONCAT(N'Learner: ', learner.FullName, N'; LearnerId: DEMO-FULL-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			N'; EnrollmentId: DEMO-FULL-ENROLL-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2),
			N'; Type: ', doc.DocumentType, N'; File: DEMO ONLY - fictional sample PDF; Summary: DEMO ONLY - sample attachment contains no personal or health information; ContentBase64: ', @DemoAttachmentBase64),
		CASE WHEN learner.LearnerNo <= 17 THEN N'Accepted'
			WHEN learner.LearnerNo BETWEEN 20 AND 27 THEN N'Changes Requested'
			ELSE N'Uploaded' END,
		learner.ParentEmail, DATEADD(day, -learner.LearnerNo - doc.DocumentSlot, @Now)
	FROM @DemoLearners learner
	CROSS APPLY (VALUES
		(1,N'Birth certificate / age proof'),
		(2,N'Medical or assessment report')
	) doc(DocumentSlot, DocumentType);

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	VALUES
		(N'DEMO-FULL-RESOURCE-01',N'Resources',N'Visual schedule practice',N'Category: Adaptive Skills; Content: DEMO SAMPLE - use a short picture sequence to practice a predictable daily routine.',N'Published',@AdminEmail,DATEADD(day,-2,@Now)),
		(N'DEMO-FULL-RESOURCE-02',N'Resources',N'Communication turn-taking',N'Category: ABA Communication; Content: DEMO SAMPLE - practice short conversation turns through familiar activities.',N'Published',@AdminEmail,DATEADD(day,-4,@Now)),
		(N'DEMO-FULL-RESOURCE-03',N'Resources',N'Getting ready to learn',N'Category: Learning Readiness; Content: DEMO SAMPLE - organize a calm workspace and use a first-then activity.',N'Published',@AdminEmail,DATEADD(day,-6,@Now)),
		(N'DEMO-FULL-RESOURCE-04',N'Resources',N'Practicing social greetings',N'Category: Social Skills; Content: DEMO SAMPLE - model greetings and reinforce comfortable participation.',N'Published',@AdminEmail,DATEADD(day,-8,@Now)),
		(N'DEMO-FULL-RESOURCE-05',N'Resources',N'At-home reading routine',N'Category: Learning Readiness; Content: DEMO SAMPLE - share a short reading activity and celebrate participation.',N'Published',@AdminEmail,DATEADD(day,-10,@Now)),
		(N'DEMO-FULL-RESOURCE-06',N'Resources',N'Everyday independence checklist',N'Category: Adaptive Skills; Content: DEMO SAMPLE - break a daily routine into manageable visual steps.',N'Published',@AdminEmail,DATEADD(day,-12,@Now)),
		(N'DEMO-FULL-RESOURCE-07',N'Resources',N'Shared play ideas',N'Category: Social Skills; Content: DEMO SAMPLE - offer simple shared activities with opportunities to request a turn.',N'Published',@AdminEmail,DATEADD(day,-14,@Now)),
		(N'DEMO-FULL-RESOURCE-08',N'Resources',N'Functional communication practice',N'Category: ABA Communication; Content: DEMO SAMPLE - encourage clear requests during familiar activities.',N'Published',@AdminEmail,DATEADD(day,-16,@Now)),
		(N'DEMO-FULL-RESOURCE-09',N'Resources',N'Number sense at home',N'Category: Learning Readiness; Content: DEMO SAMPLE - count everyday objects in short, playful activities.',N'Draft',@AdminEmail,DATEADD(day,-18,@Now)),
		(N'DEMO-FULL-RESOURCE-10',N'Resources',N'Calm transition ideas',N'Category: Adaptive Skills; Content: DEMO SAMPLE - use a visual cue and a short warning before transitions.',N'Draft',@AdminEmail,DATEADD(day,-20,@Now)),
		(N'DEMO-FULL-RESOURCE-11',N'Resources',N'Listening and following directions',N'Category: ABA Communication; Content: DEMO SAMPLE - practice one familiar direction at a time.',N'Archived',@AdminEmail,DATEADD(day,-30,@Now)),
		(N'DEMO-FULL-RESOURCE-12',N'Resources',N'Emotion matching activity',N'Category: Social Skills; Content: DEMO SAMPLE - match everyday situations with simple emotion words.',N'Published',@AdminEmail,DATEADD(day,-22,@Now));

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-FULL-MESSAGE-', RIGHT(CONCAT(N'000', learner.LearnerNo * 2 - 2 + msg.MessageSlot), 3)),
		N'Messages', msg.SenderName,
		CONCAT(N'ToEmail: ', msg.RecipientEmail, N'; Learner: ', learner.FullName, N'; Body: ', msg.MessageBody),
		msg.MessageStatus, msg.SenderEmail, DATEADD(day, -learner.LearnerNo % 12 - msg.MessageSlot, @Now)
	FROM @DemoLearners learner
	CROSS APPLY (VALUES
		(1,learner.ParentEmail,learner.ParentName,learner.TeacherEmail,learner.TeacherName,
			CONCAT(N'DEMO ONLY - Hello, I would like to hear how ', learner.FullName, N' is progressing with ', LOWER(learner.Program), N'.'),N'Sent'),
		(2,learner.TeacherEmail,learner.TeacherName,learner.ParentEmail,learner.ParentName,
			CONCAT(N'DEMO ONLY - ', learner.FullName, N' practiced ', LOWER(learner.Program), N' this week. A short, encouraging activity at home may help reinforce the goal.'),N'Read')
	) msg(MessageSlot,SenderEmail,SenderName,RecipientEmail,RecipientName,MessageBody,MessageStatus);

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt)
	SELECT parent.UserId, N'DEMO update for your learner',
		CONCAT(N'DEMO ONLY - There is a sample progress and session update for your learner ', learner.FullName, N'.'),
		DATEADD(day,-learner.LearnerNo % 10,@Now)
	FROM @DemoLearners learner
	INNER JOIN #Parents parent ON parent.ParentNo = learner.ParentNo
	WHERE learner.LearnerNo % 3 = 0;

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt)
	SELECT teacher.UserId, N'DEMO learner activity',
		CONCAT(N'DEMO ONLY - Sample records are available for ', learner.FullName, N'.'),
		DATEADD(day,-learner.LearnerNo % 10,@Now)
	FROM @DemoLearners learner
	INNER JOIN #Teachers teacher ON teacher.TeacherNo = learner.TeacherNo
	WHERE learner.LearnerNo % 4 = 0;

	DECLARE @DemoParentId UNIQUEIDENTIFIER = (SELECT TOP (1) UserId FROM #Parents ORDER BY ParentNo);
	DECLARE @DemoTeacherId UNIQUEIDENTIFIER = (SELECT TOP (1) UserId FROM #Teachers ORDER BY TeacherNo);
	INSERT dbo.AuditLogs (ActorUserId, Action, EntityName, EntityId, Details, CreatedAt)
	VALUES
		(@AdminId,N'DEMO ONLY - dataset populated',N'Database',N'LearnEaseDb',N'Fictional presentation seed; existing user accounts preserved.',@Now),
		(@DemoParentId,N'DEMO ONLY - enrollment submitted',N'Enrollment',N'DEMO-FULL-ENROLL-17',N'Fictional application with two sample attachments.',DATEADD(day,-3,@Now)),
		(@AdminId,N'DEMO ONLY - documents accepted',N'Document',N'DEMO-FULL-DOCUMENT-033',N'Fictional PDF samples; no personal or health data.',DATEADD(day,-2,@Now)),
		(@DemoTeacherId,N'DEMO ONLY - session completed',N'Session',N'DEMO-FULL-SESSION-001',N'Attendance recorded on the session; linked progress history is available.',DATEADD(day,-1,@Now)),
		(@DemoParentId,N'DEMO ONLY - payment proof submitted',N'Payment',N'DEMO-FULL-PAYMENT-002',N'Fictional reference and sample PDF proof for payment review.',@Now);

	IF EXISTS
	(
		SELECT UserId, FullName, Email, PasswordHash, Role, Phone, IsActive,
			CreatedAt, UpdatedAt, FailedLoginAttempts, LockoutUntilUtc
		FROM #UserSnapshot
		EXCEPT
		SELECT UserId, FullName, Email, PasswordHash, Role, Phone, IsActive,
			CreatedAt, UpdatedAt, FailedLoginAttempts, LockoutUntilUtc
		FROM dbo.AppUsers
	) OR EXISTS
	(
		SELECT UserId, FullName, Email, PasswordHash, Role, Phone, IsActive,
			CreatedAt, UpdatedAt, FailedLoginAttempts, LockoutUntilUtc
		FROM dbo.AppUsers
		EXCEPT
		SELECT UserId, FullName, Email, PasswordHash, Role, Phone, IsActive,
			CreatedAt, UpdatedAt, FailedLoginAttempts, LockoutUntilUtc
		FROM #UserSnapshot
	)
		THROW 51303, 'Demo reset stopped: the AppUsers table changed unexpectedly. Transaction will roll back.', 1;

	COMMIT TRANSACTION;

	SELECT N'LearnEaseDb' AS DatabaseName,
		(SELECT COUNT(*) FROM dbo.AppUsers) AS PreservedUsers,
		(SELECT COUNT(*) FROM dbo.AppRecords) AS OperationalRecords,
		(SELECT COUNT(*) FROM dbo.Notifications) AS Notifications,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Learners') AS Learners,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Enrollment') AS Enrollments,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Sessions') AS Sessions,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Progress') AS ProgressEntries,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Payments') AS Payments,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Documents') AS DemoDocuments,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Resources') AS Resources,
		(SELECT COUNT(*) FROM dbo.AppRecords WHERE Module=N'Messages') AS Messages;

	SELECT Module, Status, COUNT(*) AS StatusCount
	FROM dbo.AppRecords
	GROUP BY Module, Status
	ORDER BY Module, Status;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
