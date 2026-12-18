/*
   Destructive demo reset for LearnEaseDb.
   Keeps the three LearnEase demo accounts and static program catalogue.
   Removes other accounts and all operational records, then inserts connected,
   clearly labeled demonstration data. Run only against the intended demo database.
   The entire reset is transactional and rolls back if any step fails.
*/
USE LearnEaseDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRY
	BEGIN TRANSACTION;

	DECLARE @AdminId UNIQUEIDENTIFIER;
	DECLARE @TeacherId UNIQUEIDENTIFIER;
	DECLARE @ParentId UNIQUEIDENTIFIER;
	DECLARE @AdminEmail NVARCHAR(254) = N'admin@learnease.com';
	DECLARE @TeacherEmail NVARCHAR(254) = N'teacher@learnease.com';
	DECLARE @ParentEmail NVARCHAR(254) = N'parent@learnease.com';
	DECLARE @Now DATETIME2(0) = SYSDATETIME();
	DECLARE @Today DATE = CONVERT(date, @Now);

	SELECT @AdminId = UserId FROM dbo.AppUsers WHERE Email = @AdminEmail AND Role = N'Admin' AND IsActive = 1;
	SELECT @TeacherId = UserId FROM dbo.AppUsers WHERE Email = @TeacherEmail AND Role = N'Teacher' AND IsActive = 1;
	SELECT @ParentId = UserId FROM dbo.AppUsers WHERE Email = @ParentEmail AND Role = N'Parent' AND IsActive = 1;

	IF @AdminId IS NULL OR @TeacherId IS NULL OR @ParentId IS NULL
		THROW 51010, 'Reset stopped: one or more active demo accounts are missing. No data was changed.', 1;

	IF DB_NAME() <> N'LearnEaseDb'
		THROW 51011, 'Reset stopped: the active database is not LearnEaseDb.', 1;

	INSERT dbo.Programs (Name, Description, MinAge, MaxAge)
	SELECT seed.Name, seed.Description, seed.MinAge, seed.MaxAge
	FROM (VALUES
		(N'ABA Communication', N'Demo program for functional communication, receptive language, and supported expressive skills.', 3, 12),
		(N'Learning Readiness', N'Demo program for attention, early literacy, numeracy, and classroom routines.', 4, 10),
		(N'Social Skills', N'Demo program for shared play, emotional understanding, and peer interaction.', 4, 10),
		(N'Adaptive Skills', N'Demo program for daily living, transitions, and independence.', 4, 10)
	) seed(Name, Description, MinAge, MaxAge)
	WHERE NOT EXISTS (SELECT 1 FROM dbo.Programs existing WHERE existing.Name = seed.Name);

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

	DELETE dbo.AppUsers
	WHERE Email NOT IN (@AdminEmail, @TeacherEmail, @ParentEmail);

	UPDATE dbo.AppUsers SET FullName = N'LearnEase Administrator' WHERE UserId = @AdminId;
	UPDATE dbo.AppUsers SET FullName = N'Tessa Mercado' WHERE UserId = @TeacherId;
	UPDATE dbo.AppUsers SET FullName = N'Aileen Santiago', Phone = N'09123456789' WHERE UserId = @ParentId;

	INSERT dbo.ParentProfiles (ParentUserId, AddressLine, City, Province, PostalCode, EmergencyContactName, EmergencyContactPhone)
	VALUES (@ParentId, N'Demo Family Residence', N'Manila', N'Metro Manila', N'1000', N'Demo Emergency Contact', N'09123456789');

	DECLARE @ProgramGoals TABLE (GoalName NVARCHAR(160) NOT NULL, ProgramName NVARCHAR(120) NOT NULL, GoalDescription NVARCHAR(1000) NOT NULL);
	INSERT @ProgramGoals (GoalName, ProgramName, GoalDescription) VALUES
		(N'Functional communication', N'ABA Communication', N'Use an appropriate communication method to make a request, answer, or share information.'),
		(N'Receptive language', N'ABA Communication', N'Follow a familiar one-step direction with an appropriate visual or verbal cue.'),
		(N'Early reading', N'Learning Readiness', N'Recognize familiar letters and engage with a short shared reading activity.'),
		(N'Number concepts', N'Learning Readiness', N'Match, count, or compare small groups of objects in a supported activity.'),
		(N'Social interaction', N'Social Skills', N'Participate in a shared activity and practice turn-taking with support.'),
		(N'Emotional identification', N'Social Skills', N'Identify a familiar emotion and select a helpful communication or regulation strategy.'),
		(N'Daily living routine', N'Adaptive Skills', N'Complete familiar self-care or classroom routine steps with gradually reduced prompting.'),
		(N'Transitions and independence', N'Adaptive Skills', N'Use a visual sequence to move between activities and prepare needed materials.');

	INSERT dbo.ProgressGoals (ProgramId, Name, Description)
	SELECT program.ProgramId, goal.GoalName, goal.GoalDescription
	FROM @ProgramGoals goal
	INNER JOIN dbo.Programs program ON program.Name = goal.ProgramName;

	CREATE TABLE #Learners
	(
		LearnerNo INT NOT NULL PRIMARY KEY,
		FullName NVARCHAR(160) NOT NULL,
		ProgramName NVARCHAR(120) NOT NULL,
		Age INT NOT NULL,
		LearnerId UNIQUEIDENTIFIER NULL,
		LearnerStatus NVARCHAR(32) NOT NULL,
		EnrollmentStatus NVARCHAR(32) NOT NULL
	);
	INSERT #Learners (LearnerNo, FullName, ProgramName, Age, LearnerStatus, EnrollmentStatus) VALUES
		(1, N'Amara Reyes', N'ABA Communication', 5, N'Enrolled', N'Approved'),
		(2, N'Eli Navarro', N'Learning Readiness', 6, N'Enrolled', N'Approved'),
		(3, N'Sofia Villanueva', N'Social Skills', 7, N'Enrolled', N'Approved'),
		(4, N'Lucas Mendoza', N'Adaptive Skills', 8, N'Enrolled', N'Approved'),
		(5, N'Mira Santos', N'ABA Communication', 4, N'Enrolled', N'Approved'),
		(6, N'Nico Garcia', N'Learning Readiness', 9, N'Enrolled', N'Approved'),
		(7, N'Talia Cruz', N'Social Skills', 5, N'Enrolled', N'Approved'),
		(8, N'Enzo Castillo', N'Adaptive Skills', 6, N'Enrolled', N'Approved'),
		(9, N'Isla Ramos', N'ABA Communication', 7, N'Enrolled', N'Approved'),
		(10, N'Mateo Flores', N'Learning Readiness', 8, N'Enrolled', N'Approved'),
		(11, N'Lila Bautista', N'Social Skills', 4, N'Enrolled', N'In Review'),
		(12, N'Andre Dela Cruz', N'Adaptive Skills', 9, N'In Review', N'Changes Requested');

	INSERT dbo.Learners (FullName, DateOfBirth, GuardianUserId, ContactPhone, SupportNeeds, Status, CreatedByUserId, CreatedAt)
	SELECT learner.FullName, DATEADD(day, -((learner.LearnerNo * 37) % 365), DATEADD(year, -learner.Age, @Today)),
		@ParentId, N'09123456789',
		CONCAT(N'DEMO ONLY - Individualized support for ', LOWER(learner.ProgramName), N'; adapt pacing, prompts, and sensory supports to the learner.'),
		learner.LearnerStatus, @ParentId, DATEADD(day, -learner.LearnerNo * 4, @Now)
	FROM #Learners learner;

	UPDATE learner SET LearnerId = saved.LearnerId
	FROM #Learners learner
	INNER JOIN dbo.Learners saved ON saved.FullName = learner.FullName AND saved.GuardianUserId = @ParentId;

	INSERT dbo.LearnerTeachers (LearnerId, TeacherUserId, AssignedAt)
	SELECT LearnerId, @TeacherId, DATEADD(day, -LearnerNo * 3, @Now) FROM #Learners;

	INSERT dbo.Enrollments (LearnerId, ProgramId, SubmittedByUserId, Status, SubmittedAt, ReviewedByUserId, ReviewedAt, ReviewNotes)
	SELECT learner.LearnerId, program.ProgramId, @ParentId, learner.EnrollmentStatus,
		DATEADD(day, -learner.LearnerNo * 2, @Now),
		CASE WHEN learner.EnrollmentStatus = N'Approved' THEN @AdminId ELSE NULL END,
		CASE WHEN learner.EnrollmentStatus = N'Approved' THEN DATEADD(day, -learner.LearnerNo, @Now) ELSE NULL END,
		CASE learner.EnrollmentStatus
			WHEN N'Approved' THEN N'DEMO: enrollment reviewed and approved for the selected learning program.'
			WHEN N'In Review' THEN N'DEMO: application is awaiting an administrator review.'
			ELSE N'DEMO: please provide the requested supporting information before review.' END
	FROM #Learners learner
	INNER JOIN dbo.Programs program ON program.Name = learner.ProgramName;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-LEARNER-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)), N'Learners', learner.FullName,
		CONCAT(N'Age: ', learner.Age, N'; Program: ', learner.ProgramName, N'; Guardian: Aileen Santiago; Contact: 09123456789; Support needs: Demonstration profile for ', LOWER(learner.ProgramName)),
		learner.LearnerStatus, @ParentEmail, DATEADD(day, -learner.LearnerNo * 4, @Now)
	FROM #Learners learner;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-ENROLL-', RIGHT(CONCAT(N'00', learner.LearnerNo), 2)), N'Enrollment', learner.FullName,
		CONCAT(N'Age: ', learner.Age, N'; Program: ', learner.ProgramName, N'; Guardian: Aileen Santiago; Contact: 09123456789; Support needs: Demo enrollment review record.'),
		CASE learner.EnrollmentStatus WHEN N'Approved' THEN N'Confirmed' WHEN N'In Review' THEN N'In Review' ELSE N'Changes Requested' END,
		@ParentEmail, DATEADD(day, -learner.LearnerNo * 2, @Now)
	FROM #Learners learner;

	CREATE TABLE #Sessions
	(
		SessionNo INT NOT NULL PRIMARY KEY,
		LearnerNo INT NOT NULL,
		SessionId UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
		StartsAt DATETIME2(0) NOT NULL,
		SessionStatus NVARCHAR(32) NOT NULL,
		SessionTime NVARCHAR(20) NOT NULL
	);
	INSERT #Sessions (SessionNo, LearnerNo, StartsAt, SessionStatus, SessionTime)
	SELECT number.Id, ((number.Id - 1) % 12) + 1,
		DATEADD(minute, CASE number.Id % 4 WHEN 0 THEN 540 WHEN 1 THEN 600 WHEN 2 THEN 780 ELSE 840 END,
			CONVERT(DATETIME2(0), DATEADD(day,
				CASE WHEN number.Id <= 12 OR number.Id % 6 = 0 THEN -(number.Id % 20 + 1) ELSE (number.Id * 3) % 14 + 1 END, @Today))),
		CASE WHEN number.Id <= 12 OR number.Id % 6 = 0 THEN N'Completed' WHEN number.Id % 5 = 0 THEN N'Requested'
			WHEN number.Id % 4 = 0 THEN N'Rescheduled' ELSE N'Confirmed' END,
		CASE number.Id % 4 WHEN 0 THEN N'9:00 AM' WHEN 1 THEN N'10:00 AM' WHEN 2 THEN N'1:00 PM' ELSE N'2:00 PM' END
	FROM (VALUES
		(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),(21),(22),(23),(24),
		(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),(41),(42),(43),(44),(45),(46),(47),(48)
	) number(Id);

	INSERT dbo.Sessions (SessionId, LearnerId, ProgramId, TherapistUserId, RequestedByUserId, StartsAt, EndsAt, Status, Notes, CreatedAt)
	SELECT session.SessionId, learner.LearnerId, program.ProgramId, @TeacherId, @ParentId, session.StartsAt,
		DATEADD(minute, 50, session.StartsAt), session.SessionStatus,
		N'DEMO: structured session record. Coordinate the learner goal, pacing, caregiver hand-off, and follow-up activity.',
		DATEADD(day, -session.SessionNo, @Now)
	FROM #Sessions session
	INNER JOIN #Learners learner ON learner.LearnerNo = session.LearnerNo
	INNER JOIN dbo.Programs program ON program.Name = learner.ProgramName;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-SESSION-', RIGHT(CONCAT(N'000', session.SessionNo), 3)), N'Sessions', learner.FullName,
		CONCAT(N'Program: ', learner.ProgramName, N'; Date: ', CONVERT(NVARCHAR(10), session.StartsAt, 23),
			N'; Time: ', session.SessionTime, N'; Therapist: Tessa Mercado; Learner: ', learner.FullName,
			N'; Notes: Demonstration session with an observable objective and caregiver follow-up.'),
		session.SessionStatus, @ParentEmail, DATEADD(day, -session.SessionNo, @Now)
	FROM #Sessions session
	INNER JOIN #Learners learner ON learner.LearnerNo = session.LearnerNo;

	CREATE TABLE #Progress
	(
		ProgressNo INT NOT NULL PRIMARY KEY,
		LearnerNo INT NOT NULL,
		GoalName NVARCHAR(160) NOT NULL,
		Achievement DECIMAL(5,2) NOT NULL,
		Attendance NVARCHAR(16) NOT NULL,
		RecordedAt DATETIME2(0) NOT NULL,
		Observation NVARCHAR(2000) NOT NULL,
		Notes NVARCHAR(2000) NOT NULL
	);
	INSERT #Progress (ProgressNo, LearnerNo, GoalName, Achievement, Attendance, RecordedAt, Observation, Notes)
	SELECT number.Id, ((number.Id - 1) % 12) + 1,
		CASE number.Id % 8 WHEN 0 THEN N'Functional communication' WHEN 1 THEN N'Receptive language'
			WHEN 2 THEN N'Early reading' WHEN 3 THEN N'Number concepts' WHEN 4 THEN N'Social interaction'
			WHEN 5 THEN N'Emotional identification' WHEN 6 THEN N'Daily living routine' ELSE N'Transitions and independence' END,
		CONVERT(DECIMAL(5,2), 8 + ((number.Id * 17) % 91)),
		CASE number.Id % 11 WHEN 0 THEN N'Late' WHEN 1 THEN N'Excused' ELSE N'Present' END,
		DATEADD(day, -(number.Id % 60), DATEADD(hour, -(number.Id % 8), @Now)),
		CASE number.Id % 8
			WHEN 0 THEN N'DEMO observation: the learner used a familiar communication method to make a purposeful request, with a visual cue available and fewer adult prompts than in the previous practice.'
			WHEN 1 THEN N'DEMO observation: the learner followed a familiar one-step direction after the teacher paused, gained attention, and paired the spoken direction with a clear visual prompt.'
			WHEN 2 THEN N'DEMO observation: the learner selected familiar letters during a short shared-reading routine and stayed engaged when the activity was divided into brief, predictable turns.'
			WHEN 3 THEN N'DEMO observation: the learner counted a small set of objects with guided pointing and checked the answer by matching each object to one number word.'
			WHEN 4 THEN N'DEMO observation: the learner remained in a shared play activity, waited for a partner, and completed several supported turn exchanges.'
			WHEN 5 THEN N'DEMO observation: the learner identified a familiar feeling from picture choices and selected a calming or communication strategy with a brief model.'
			WHEN 6 THEN N'DEMO observation: the learner completed several routine steps in sequence and benefited from a visual checklist for the step that is still emerging.'
			ELSE N'DEMO observation: the learner used a first-then cue to prepare materials and transition to the next activity with reduced verbal reminders.' END,
		CONCAT(N'DEMO teaching note: practice the same target in a short, low-pressure activity at home. Record the prompt level, independent attempts, and what helped the learner re-engage. Sample entry ', RIGHT(CONCAT(N'00', number.Id), 2), N'.')
	FROM (VALUES
		(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),(21),(22),(23),(24),
		(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),(41),(42),(43),(44),(45),(46),(47),(48),
		(49),(50),(51),(52),(53),(54),(55),(56),(57),(58),(59),(60),(61),(62),(63),(64),(65),(66),(67),(68),(69),(70),(71),(72)
	) number(Id);

	INSERT dbo.ProgressEntries (LearnerId, GoalId, TeacherUserId, SessionId, AchievementPercent, Attendance, Observation, Notes, RecordedAt)
	SELECT learner.LearnerId, goal.GoalId, @TeacherId, completed.SessionId, progress.Achievement,
		progress.Attendance, progress.Observation, progress.Notes, progress.RecordedAt
	FROM #Progress progress
	INNER JOIN #Learners learner ON learner.LearnerNo = progress.LearnerNo
	INNER JOIN dbo.ProgressGoals goal ON goal.Name = progress.GoalName
	OUTER APPLY
	(
		SELECT TOP (1) session.SessionId
		FROM #Sessions session
		WHERE session.LearnerNo = progress.LearnerNo AND session.SessionStatus = N'Completed'
		ORDER BY session.SessionNo
	) completed;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-PROGRESS-', RIGHT(CONCAT(N'000', progress.ProgressNo), 3)), N'Progress', learner.FullName,
		CONCAT(N'Goal: ', progress.GoalName, N'; Achievement: ', CONVERT(NVARCHAR(8), CONVERT(INT, progress.Achievement)),
			N'%; Attendance: ', progress.Attendance, N'; Observation: ', progress.Observation, N'; Notes: ', progress.Notes),
		N'Recorded', @ParentEmail, progress.RecordedAt
	FROM #Progress progress
	INNER JOIN #Learners learner ON learner.LearnerNo = progress.LearnerNo;

	CREATE TABLE #Payments
	(
		PaymentNo INT NOT NULL PRIMARY KEY,
		LearnerNo INT NOT NULL,
		Amount DECIMAL(12,2) NOT NULL,
		DueAt DATE NOT NULL,
		PaymentStatus NVARCHAR(24) NOT NULL
	);
	INSERT #Payments (PaymentNo, LearnerNo, Amount, DueAt, PaymentStatus)
	SELECT number.Id, ((number.Id - 1) % 12) + 1,
		CONVERT(DECIMAL(12,2), 3500 + (number.Id % 5) * 500),
		DATEADD(day, CASE WHEN number.Id % 5 IN (0,2) THEN -(number.Id % 20 + 1) ELSE number.Id % 21 + 1 END, @Today),
		CASE number.Id % 5 WHEN 0 THEN N'Paid' WHEN 1 THEN N'Submitted' WHEN 2 THEN N'Overdue' ELSE N'Due' END
	FROM (VALUES
		(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),
		(16),(17),(18),(19),(20),(21),(22),(23),(24),(25),(26),(27),(28),(29),(30)
	) number(Id);

	INSERT dbo.Payments (LearnerId, InvoiceNumber, Description, Amount, DueAt, PaidAt, PaymentReference, Status, CreatedAt)
	SELECT learner.LearnerId, CONCAT(N'DEMO-INV-', RIGHT(CONCAT(N'000', payment.PaymentNo), 3)),
		CONCAT(N'DEMO monthly learning program fee - ', learner.ProgramName), payment.Amount, payment.DueAt,
		CASE WHEN payment.PaymentStatus = N'Paid' THEN DATEADD(day, -2, CONVERT(DATETIME2(0), payment.DueAt)) ELSE NULL END,
		CASE WHEN payment.PaymentStatus IN (N'Paid',N'Submitted') THEN CONCAT(N'DEMO-REF-', RIGHT(CONCAT(N'000', payment.PaymentNo), 3)) ELSE NULL END,
		payment.PaymentStatus, DATEADD(day, -payment.PaymentNo, @Now)
	FROM #Payments payment
	INNER JOIN #Learners learner ON learner.LearnerNo = payment.LearnerNo;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-PAYMENT-', RIGHT(CONCAT(N'000', payment.PaymentNo), 3)), N'Payments',
		CONCAT(N'DEMO-INV-', RIGHT(CONCAT(N'000', payment.PaymentNo), 3)),
		CONCAT(N'DEMO monthly learning program fee; Learner: ', learner.FullName, N'; Program: ', learner.ProgramName,
			N'; Amount: ', CONVERT(NVARCHAR(20), payment.Amount), N'; Due: ', CONVERT(NVARCHAR(10), payment.DueAt, 23),
			CASE WHEN payment.PaymentStatus IN (N'Paid',N'Submitted') THEN CONCAT(N'; Reference: DEMO-REF-', RIGHT(CONCAT(N'000', payment.PaymentNo), 3)) ELSE N'' END),
		payment.PaymentStatus, @ParentEmail, DATEADD(day, -payment.PaymentNo, @Now)
	FROM #Payments payment
	INNER JOIN #Learners learner ON learner.LearnerNo = payment.LearnerNo;

	CREATE TABLE #Resources
	(
		ResourceNo INT NOT NULL PRIMARY KEY,
		Title NVARCHAR(200) NOT NULL,
		Category NVARCHAR(100) NOT NULL,
		Content NVARCHAR(2000) NOT NULL,
		ResourceStatus NVARCHAR(24) NOT NULL,
		OwnerEmail NVARCHAR(254) NOT NULL,
		ResourceId UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID()
	);
	INSERT #Resources (ResourceNo, Title, Category, Content, ResourceStatus, OwnerEmail) VALUES
		(1, N'Build a calm first-then routine', N'Learning Readiness', N'Purpose: make the next step predictable without turning the visual into a demand. Prepare two simple pictures labelled First and Then. Choose one short, familiar task and one motivating follow-up. Point to First, give the learner time to respond, and acknowledge any attempt to begin. When the task is finished, move the picture and show Then. Keep the sequence short, offer a break when needed, and record which prompt helped. Caregiver reflection: which part of the routine became easier when the next step was visible?', N'Published', @AdminEmail),
		(2, N'Practice meaningful requests during play', N'ABA Communication', N'Purpose: create natural opportunities for the learner to communicate during a preferred activity. Place a wanted item in view but not in reach, then pause and wait without withholding something needed for comfort or safety. Accept the learner''s established communication method, including speech, gesture, picture, or device. Respond promptly to the request and model one slightly richer phrase only when the learner is ready. Repeat a few times, then let the learner lead the play. Note the communication form and whether the adult needed to model it.', N'Published', @AdminEmail),
		(3, N'Shared reading in five-minute turns', N'Learning Readiness', N'Choose a familiar picture book and sit beside the learner rather than requiring eye contact or a fixed posture. Read one short page, pause, and invite the learner to point, turn a page, name a picture, or simply listen. Follow the learner''s interest and describe what they notice. Use a predictable finish cue and stop while the experience is still comfortable. Over several days, note preferred topics, the longest comfortable shared turn, and any supports that helped attention.', N'Published', @AdminEmail),
		(4, N'Turn-taking with a favorite activity', N'Social Skills', N'Select a simple activity with a clear turn such as rolling a ball, adding a block, or choosing a song. Show whose turn it is with a small visual or spoken cue. Keep early turns brief and allow extra processing time. Model waiting by narrating your own turn, then invite the learner to take a turn in their preferred way. Do not require eye contact or a spoken response. End with a positive, predictable finish and record what made sharing comfortable.', N'Published', @AdminEmail),
		(5, N'Visual checklist for getting ready', N'Adaptive Skills', N'Break the routine into a few observable actions such as find the bag, place the folder inside, check the water bottle, and stand by the door. Use photos or clear icons that match the learner''s real items. Point to one step at a time and allow the learner to complete it before offering help. Fade prompts gradually rather than removing the visual. If a step is difficult, make it smaller and try again later. Track independent steps, helpful prompts, and barriers such as time or sensory discomfort.', N'Published', @AdminEmail),
		(6, N'Name feelings and choose a support', N'Social Skills', N'Use a calm moment to introduce a small set of emotion pictures or words that are already familiar. Connect each feeling to observable body clues without judging it as good or bad. Offer two practical supports such as a quiet space, movement break, water, or a request for help. During a difficult moment, use fewer words and point to the options. Practice again after the learner is comfortable. Record which options the learner chose and what adults can change in the environment.', N'Published', @AdminEmail),
		(7, N'Count real objects during daily routines', N'Learning Readiness', N'Use a small group of safe everyday objects such as spoons, blocks, or crayons. Invite the learner to move each object as you count so each item matches one number word. Start with a quantity the learner can manage and avoid turning practice into a timed test. If counting is difficult, model two objects and finish together. Ask the learner to show the group in a preferred way. Note the quantity, prompt level, and whether moving the objects helped.', N'Published', @AdminEmail),
		(8, N'Help a learner transition between activities', N'Adaptive Skills', N'Give a clear transition warning that matches the learner''s communication needs. Show the current activity and next activity on a small visual sequence. Offer a meaningful choice when possible, such as which item to carry or which route to take. Allow extra time to finish a step and avoid adding several new instructions at once. Praise communication and recovery, not just speed. Record which warning, choice, or transition object supported a calmer change.', N'Published', @AdminEmail),
		(9, N'Use wait time to support communication', N'ABA Communication', N'After a familiar question or invitation, pause quietly for several seconds so the learner can process and respond. Keep your expression relaxed and avoid repeating the prompt rapidly. Accept speech, movement, gesture, picture, or device-based communication. If there is no response, simplify the choices or model once, then pause again. Respond to the learner''s message so communication has a clear outcome. Record the wait time and prompt that supported participation.', N'Published', @AdminEmail),
		(10, N'Create a low-pressure learning space', N'Learning Readiness', N'Choose a comfortable, predictable spot with only the materials needed for one short activity. Consider light, noise, seating, movement, and access to a break. Offer a visual start and finish cue. Let the learner choose between two equivalent materials when possible. Keep the activity brief and adjust it if signs of fatigue or distress appear. Record what environmental change improved comfort, attention, or participation rather than focusing only on task completion.', N'Published', @AdminEmail),
		(11, N'Practice asking for help', N'ABA Communication', N'Pick a familiar task where help is naturally useful, such as opening a container or finding a missing piece. Make sure the learner can access a communication method for help. Pause and wait, then model the learner''s established signal if needed. Provide help immediately after the request and acknowledge the communication. Do not create frustration deliberately. Repeat only while the learner remains comfortable. Record which signal the learner used and how adults can respond consistently.', N'Published', @AdminEmail),
		(12, N'Build a predictable bedtime wind-down', N'Adaptive Skills', N'Create a short sequence with a few realistic steps such as choose pajamas, wash up, select a quiet story, and dim the lights. Use the same visual or spoken cues each evening while allowing reasonable flexibility. Prepare materials ahead of time and reduce rushed transitions. Offer a calm choice within the routine. If a step is difficult, adapt the environment and consult the care team. Track which steps feel settled and which need support.', N'Published', @AdminEmail),
		(13, N'Celebrate flexible problem solving', N'Social Skills', N'Use a familiar game or building activity where a small change can be introduced gently, such as choosing a different color or taking another route. Preview the change and offer the learner a way to ask for a pause or help. Model a simple coping phrase or visual choice. Keep the change manageable and return to predictability if stress rises. Notice communication, recovery, and creative alternatives. Record the support that made flexibility feel safe.', N'Published', @AdminEmail),
		(14, N'Use picture choices for everyday decisions', N'ABA Communication', N'Prepare two clear pictures or objects for a genuine choice such as which book to read or which snack is available. Place them within comfortable reach and name each option once. Wait for the learner''s preferred response, including looking, touching, pointing, speaking, or using a device. Honour the choice when possible. Avoid offering choices when there is no real choice. Record the communication method and whether the options were meaningful.', N'Published', @AdminEmail),
		(15, N'Support independence with prompt fading', N'Adaptive Skills', N'Choose one routine step the learner is already beginning to do. Identify the least intrusive prompt that works, such as a visual cue before a verbal reminder. Give processing time after the cue, then reduce adult help gradually across practice opportunities. If success drops, return to the last helpful level instead of adding pressure. Keep safety supports in place. Record independent attempts and the prompt level so the team can use a consistent approach.', N'Published', @AdminEmail),
		(16, N'Make a simple home-school progress note', N'Learning Readiness', N'Write one specific observation about what the learner did, the support offered, and the context. Include a practical next step that can be tried in either setting. Use neutral, respectful language and avoid labels or assumptions about motivation. Share only information needed by the learner''s care team. Invite caregivers to add what they noticed at home. A useful note connects an observable skill to a consistent support across settings.', N'Published', @AdminEmail),
		(17, N'Caregiver suggestion: low-cost communication board', N'ABA Communication', N'DEMO CONTRIBUTION: start with a small set of useful words for the learner''s real routines, such as help, stop, more, finished, and favorite activities. Use clear photos or symbols and keep the board available where communication happens. Model pointing while speaking naturally, without requiring the learner to imitate. Honour communication attempts and update symbols with the learner. This suggested guide is awaiting administrator review.', N'Pending Review', @ParentEmail),
		(18, N'Teacher suggestion: transition preview cards', N'Adaptive Skills', N'DEMO CONTRIBUTION: prepare simple cards for common transitions and show the next activity before the current one ends. Pair the card with a consistent short phrase and allow extra processing time. Offer a small choice about how to move or what to carry. Note which transitions still require support and coordinate the same cues with caregivers. This suggested guide is awaiting administrator review.', N'Pending Review', @TeacherEmail),
		(19, N'Teacher suggestion: make practice easier to repeat', N'Learning Readiness', N'DEMO CONTRIBUTION: select one measurable learning step and prepare a few short opportunities using familiar materials. Record the cue, the learner''s response, and the level of independence. Stop or adapt the task when the learner needs regulation or a break. Share successful supports with the family so the skill can be practiced naturally. This suggested guide is awaiting administrator review.', N'Pending Review', @TeacherEmail),
		(20, N'Parent suggestion: celebrate small daily wins', N'Social Skills', N'DEMO CONTRIBUTION: notice and describe a specific effort such as waiting, asking for help, or returning to an activity. Keep praise genuine and matched to the learner''s preferences. Share the observation with the care team so progress across settings is visible. Celebrate communication and comfort as well as completed tasks. This suggested guide is awaiting administrator review.', N'Pending Review', @ParentEmail);

	INSERT dbo.Resources (ResourceId, Title, Description, Category, Uri, Status, CreatedByUserId, CreatedAt)
	SELECT resource.ResourceId, resource.Title, resource.Content, resource.Category, NULL,
		CASE WHEN resource.ResourceStatus = N'Published' THEN N'Published' ELSE N'Draft' END,
		CASE WHEN resource.OwnerEmail = @ParentEmail THEN @ParentId WHEN resource.OwnerEmail = @TeacherEmail THEN @TeacherId ELSE @AdminId END,
		DATEADD(day, -resource.ResourceNo * 2, @Now)
	FROM #Resources resource;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-RESOURCE-', RIGHT(CONCAT(N'00', resource.ResourceNo), 2)), N'Resources', resource.Title,
		CONCAT(N'Category: ', resource.Category, N'; Content: ', resource.Content,
			N'; Contributor: ', CASE resource.OwnerEmail WHEN @ParentEmail THEN N'Aileen Santiago' WHEN @TeacherEmail THEN N'Tessa Mercado' ELSE N'LearnEase Administrator' END,
			N'; ContributorRole: ', CASE resource.OwnerEmail WHEN @ParentEmail THEN N'Parent' WHEN @TeacherEmail THEN N'Teacher' ELSE N'Admin' END),
		resource.ResourceStatus, resource.OwnerEmail, DATEADD(day, -resource.ResourceNo * 2, @Now)
	FROM #Resources resource;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-USERRESOURCE-', RIGHT(CONCAT(N'00', state.ResourceNo), 2), N'-P'), N'UserResources',
		CONCAT(N'DEMO-RESET-RESOURCE-', RIGHT(CONCAT(N'00', state.ResourceNo), 2)),
		CONCAT(N'ResourceId: DEMO-RESET-RESOURCE-', RIGHT(CONCAT(N'00', state.ResourceNo), 2)), state.ResourceState, @ParentEmail,
		DATEADD(day, -state.ResourceNo, @Now)
	FROM (VALUES (1,N'Completed'),(2,N'In Progress'),(3,N'Saved'),(4,N'Completed'),(5,N'In Progress'),(7,N'Saved'),(9,N'Completed'),(12,N'Saved')) state(ResourceNo, ResourceState);

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-USERRESOURCE-', RIGHT(CONCAT(N'00', state.ResourceNo), 2), N'-T'), N'UserResources',
		CONCAT(N'DEMO-RESET-RESOURCE-', RIGHT(CONCAT(N'00', state.ResourceNo), 2)),
		CONCAT(N'ResourceId: DEMO-RESET-RESOURCE-', RIGHT(CONCAT(N'00', state.ResourceNo), 2)), state.ResourceState, @TeacherEmail,
		DATEADD(day, -state.ResourceNo, @Now)
	FROM (VALUES (1,N'In Progress'),(2,N'Completed'),(3,N'Saved'),(6,N'Completed'),(8,N'In Progress'),(10,N'Saved'),(14,N'Completed'),(15,N'Saved')) state(ResourceNo, ResourceState);

	CREATE TABLE #Documents
	(
		DocumentNo INT NOT NULL PRIMARY KEY,
		LearnerNo INT NOT NULL,
		DocumentType NVARCHAR(80) NOT NULL,
		DocumentStatus NVARCHAR(24) NOT NULL
	);
	INSERT #Documents (DocumentNo, LearnerNo, DocumentType, DocumentStatus)
	SELECT number.Id, ((number.Id - 1) % 12) + 1,
		CASE number.Id % 4 WHEN 0 THEN N'Enrollment form' WHEN 1 THEN N'Medical record' WHEN 2 THEN N'Assessment' ELSE N'Other' END,
		CASE number.Id % 6 WHEN 0 THEN N'Under Review' WHEN 1 THEN N'Accepted' WHEN 2 THEN N'Rejected' ELSE N'Uploaded' END
	FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),(21),(22),(23),(24)) number(Id);

	INSERT dbo.Documents (LearnerId, UploadedByUserId, DocumentType, FileName, StorageUri, Status, UploadedAt)
	SELECT learner.LearnerId, @ParentId, document.DocumentType,
		CONCAT(N'DEMO-', RIGHT(CONCAT(N'00', document.LearnerNo), 2), N'-', REPLACE(document.DocumentType, N' ', N'-'), N'-', RIGHT(CONCAT(N'00', document.DocumentNo), 2), N'.pdf'),
		CONCAT(N'demo://learnease/documents/', RIGHT(CONCAT(N'00', document.LearnerNo), 2), N'/', RIGHT(CONCAT(N'00', document.DocumentNo), 2)),
		document.DocumentStatus, DATEADD(day, -document.DocumentNo * 2, @Now)
	FROM #Documents document INNER JOIN #Learners learner ON learner.LearnerNo = document.LearnerNo;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-DOCUMENT-', RIGHT(CONCAT(N'00', document.DocumentNo), 2)), N'Documents',
		CONCAT(learner.FullName, N' - ', document.DocumentType, N' - Demo ', RIGHT(CONCAT(N'00', document.DocumentNo), 2), N'.pdf'),
		CONCAT(N'Learner: ', learner.FullName, N'; Type: ', document.DocumentType,
			N'; File: DEMO SAMPLE DOCUMENT - reference only, no real learner file is attached.'),
		document.DocumentStatus, @ParentEmail, DATEADD(day, -document.DocumentNo * 2, @Now)
	FROM #Documents document INNER JOIN #Learners learner ON learner.LearnerNo = document.LearnerNo;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-PROGRAM-', RIGHT(CONCAT(N'00', program.ProgramId), 2)), N'Programs', program.Name,
		CONCAT(N'Program: ', program.Name, N'; Description: ', program.Description, N'; Age range: ', program.MinAge, N'-', program.MaxAge),
		CASE WHEN program.IsActive = 1 THEN N'Active' ELSE N'Inactive' END, @AdminEmail, @Now
	FROM dbo.Programs program
	WHERE program.Name IN (N'ABA Communication',N'Learning Readiness',N'Social Skills',N'Adaptive Skills');

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	VALUES
		(N'DEMO-RESET-TEAM-ADMIN', N'Team', N'LearnEase Administrator', N'Email: admin@learnease.com; Role: Admin; Assignment: Demo center administration and reporting.', N'Active', @AdminEmail, @Now),
		(N'DEMO-RESET-TEAM-TEACHER', N'Team', N'Tessa Mercado', N'Email: teacher@learnease.com; Role: Teacher; Assignment: Demo learning programs and learner progress.', N'Active', @TeacherEmail, @Now),
		(N'DEMO-RESET-TEAM-PARENT', N'Team', N'Aileen Santiago', N'Email: parent@learnease.com; Role: Parent; Assignment: Demo caregiver account.', N'Active', @ParentEmail, @Now);

	CREATE TABLE #Conversations
	(
		LearnerNo INT NOT NULL PRIMARY KEY,
		ConversationId UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
		LearnerId UNIQUEIDENTIFIER NOT NULL,
		LastMessageAt DATETIME2(0) NOT NULL
	);
	INSERT #Conversations (LearnerNo, LearnerId, LastMessageAt)
	SELECT learner.LearnerNo, learner.LearnerId, DATEADD(hour, -learner.LearnerNo, @Now)
	FROM #Learners learner;

	INSERT dbo.Conversations (ConversationId, LearnerId, ParentUserId, StaffUserId, ConversationType, Title, CreatedByUserId, LastMessageAt, CreatedAt)
	SELECT conversation.ConversationId, conversation.LearnerId, @ParentId, @TeacherId, N'Direct',
		CONCAT(learner.FullName, N' · care team'), @ParentId, conversation.LastMessageAt, DATEADD(day, -learner.LearnerNo * 3, @Now)
	FROM #Conversations conversation INNER JOIN #Learners learner ON learner.LearnerNo = conversation.LearnerNo;

	INSERT dbo.ConversationParticipants (ConversationId, UserId, JoinedAt)
	SELECT conversation.ConversationId, participant.UserId, DATEADD(day, -conversation.LearnerNo, @Now)
	FROM #Conversations conversation
	CROSS JOIN (VALUES (@ParentId),(@TeacherId)) participant(UserId);

	CREATE TABLE #Messages
	(
		MessageNo INT NOT NULL PRIMARY KEY,
		LearnerNo INT NOT NULL,
		SenderRole INT NOT NULL,
		Body NVARCHAR(MAX) NOT NULL,
		MessageStatus NVARCHAR(24) NOT NULL,
		SentAt DATETIME2(0) NOT NULL
	);
	INSERT #Messages (MessageNo, LearnerNo, SenderRole, Body, MessageStatus, SentAt)
	SELECT number.Id, ((number.Id - 1) % 12) + 1,
		CASE WHEN number.Id % 12 IN (0,6) THEN 3 WHEN number.Id % 2 = 0 THEN 2 ELSE 1 END,
		CASE number.Id % 8
			WHEN 0 THEN CONCAT(N'Hello! I am sharing a short update for ', learner.FullName, N'. We practiced the current goal in a calm, familiar activity and allowed extra processing time. The learner completed several attempts with a visual cue. At home, please keep practice optional and let us know which supports feel comfortable.')
			WHEN 1 THEN CONCAT(N'Thank you for the update about ', learner.FullName, N'. The visual cue and short activity worked well at home too. We will continue the same approach and share which steps the learner is beginning to do more independently.')
			WHEN 2 THEN CONCAT(N'For our next session with ', learner.FullName, N', I plan to continue ', learner.ProgramName, N' and use a first-then visual. Please let me know if there is a routine or interest we should include so the activity feels familiar.')
			WHEN 3 THEN CONCAT(N'The family has noticed that ', learner.FullName, N' responds best when there is a little more time to answer. We will keep using the same communication method and avoid repeating directions too quickly. Thank you for coordinating the support.')
			WHEN 4 THEN CONCAT(N'Could you share the current home practice idea for ', learner.FullName, N'? We would like to use the same language and prompt level so the goal is consistent between home and the learning center.')
			WHEN 5 THEN CONCAT(N'Absolutely. A short turn-taking activity with a clear start and finish has been helpful for ', learner.FullName, N'. We are focusing on comfortable participation and communication rather than speed or eye contact.')
			WHEN 6 THEN CONCAT(N'Please note that ', learner.FullName, N' may benefit from a brief movement break before the next structured activity. We can prepare the materials in advance and review the plan with the care team.')
			ELSE CONCAT(N'Thanks for coordinating. We will record the prompt, response, and any environmental support used with ', learner.FullName, N'. This should make the next progress review more useful and give us a clear follow-up step.') END,
		CASE WHEN number.Id % 4 = 0 THEN N'Read' ELSE N'Sent' END,
		DATEADD(minute, -((37 - number.Id) * 95), @Now)
	FROM (VALUES
		(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),(21),(22),(23),(24),
		(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36)
	) number(Id)
	INNER JOIN #Learners learner ON learner.LearnerNo = ((number.Id - 1) % 12) + 1;

	INSERT dbo.Messages (ConversationId, SenderUserId, Body, SentAt, ReadAt)
	SELECT conversation.ConversationId,
		CASE WHEN message.SenderRole = 1 THEN @ParentId ELSE @TeacherId END,
		message.Body, message.SentAt, CASE WHEN message.MessageStatus = N'Read' THEN DATEADD(minute, 5, message.SentAt) ELSE NULL END
	FROM #Messages message
	INNER JOIN #Conversations conversation ON conversation.LearnerNo = message.LearnerNo
	WHERE message.SenderRole IN (1,2);

	INSERT dbo.MessageReadReceipts (MessageId, UserId, ReadAt)
	SELECT message.MessageId, CASE WHEN message.SenderUserId = @ParentId THEN @TeacherId ELSE @ParentId END, message.SentAt
	FROM dbo.Messages message
	INNER JOIN dbo.Conversations conversation ON conversation.ConversationId = message.ConversationId
	WHERE message.ReadAt IS NOT NULL;

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-MSG-', RIGHT(CONCAT(N'000', message.MessageNo), 3)), N'Messages',
		CASE sender.RoleNo WHEN 1 THEN N'Aileen Santiago' WHEN 2 THEN N'Tessa Mercado' ELSE N'LearnEase Administrator' END,
		CONCAT(N'ToEmail: ', recipient.Email, NCHAR(10), N'Body: ', message.Body), message.MessageStatus,
		sender.Email, message.SentAt
	FROM #Messages message
	CROSS APPLY (VALUES
		(CASE message.SenderRole WHEN 1 THEN @ParentEmail WHEN 2 THEN @TeacherEmail ELSE @AdminEmail END,
		 CASE message.SenderRole WHEN 1 THEN @TeacherEmail WHEN 2 THEN @ParentEmail ELSE CASE WHEN message.MessageNo % 2 = 0 THEN @ParentEmail ELSE @TeacherEmail END END,
		 message.SenderRole)
	) sender(Email, RecipientEmail, RoleNo)
	INNER JOIN dbo.AppUsers recipient ON recipient.Email = sender.RecipientEmail;

	CREATE TABLE #Announcements
	(
		AnnouncementNo INT NOT NULL PRIMARY KEY,
		AnnouncementId UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
		Audience NVARCHAR(30) NOT NULL,
		Title NVARCHAR(200) NOT NULL,
		Body NVARCHAR(MAX) NOT NULL,
		CreatedAt DATETIME2(0) NOT NULL
	);
	INSERT #Announcements (AnnouncementNo, Audience, Title, Body, CreatedAt) VALUES
		(1, N'Parents', N'Demo family learning update', N'DEMO ANNOUNCEMENT: We are using this sample message to demonstrate parent communications. Please review the learner progress and upcoming session tabs. For a real center, replace this content with current dates, approved program information, and contact details. Families can reply to their teacher through Messages.', DATEADD(day, -1, @Now)),
		(2, N'Teachers', N'Demo progress documentation reminder', N'DEMO ANNOUNCEMENT: This sample staff notice demonstrates a role-targeted announcement. For the demonstration, open Learning Progress and review the example goals, observations, attendance, and follow-up notes. Do not treat this sample as a real clinical or educational directive.', DATEADD(day, -2, @Now)),
		(3, N'Parents and teachers', N'Demo center schedule and resource notice', N'DEMO ANNOUNCEMENT: The shared library contains long-form sample guides with practical steps and caregiver reflection prompts. Please explore Resources and the upcoming session schedule. These records are fictional examples prepared for a system demonstration.', DATEADD(day, -3, @Now));

	INSERT dbo.Announcements (AnnouncementId, SenderUserId, Audience, Title, Body, CreatedAt)
	SELECT AnnouncementId, @AdminId, Audience, Title, Body, CreatedAt FROM #Announcements;

	INSERT dbo.AnnouncementRecipients (AnnouncementId, UserId, IsRead, ReadAt)
	SELECT announcement.AnnouncementId, recipient.UserId,
		CASE WHEN ROW_NUMBER() OVER (PARTITION BY announcement.AnnouncementNo ORDER BY recipient.Email) % 2 = 0 THEN 1 ELSE 0 END,
		CASE WHEN ROW_NUMBER() OVER (PARTITION BY announcement.AnnouncementNo ORDER BY recipient.Email) % 2 = 0 THEN announcement.CreatedAt ELSE NULL END
	FROM #Announcements announcement
	CROSS JOIN dbo.AppUsers recipient
	WHERE (announcement.Audience = N'Parents' AND recipient.Role = N'Parent')
		OR (announcement.Audience = N'Teachers' AND recipient.Role = N'Teacher')
		OR (announcement.Audience = N'Parents and teachers' AND recipient.Role IN (N'Parent',N'Teacher'));

	INSERT dbo.AppRecords (RecordId, Module, Name, Details, Status, OwnerEmail, CreatedAt)
	SELECT CONCAT(N'DEMO-RESET-ANN-', announcement.AnnouncementNo, N'-', recipient.UserId), N'Messages',
		N'LearnEase Administrator', CONCAT(N'ToEmail: ', recipient.Email, NCHAR(10), N'Announcement: true', NCHAR(10), N'Body: ', announcement.Body),
		N'Sent', @AdminEmail, announcement.CreatedAt
	FROM #Announcements announcement
	CROSS JOIN dbo.AppUsers recipient
	WHERE (announcement.Audience = N'Parents' AND recipient.Role = N'Parent')
		OR (announcement.Audience = N'Teachers' AND recipient.Role = N'Teacher')
		OR (announcement.Audience = N'Parents and teachers' AND recipient.Role IN (N'Parent',N'Teacher'));

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt, ReadAt)
	SELECT recipient.UserId, N'New message',
		CONCAT(sender.FullName, N' sent you a message.', NCHAR(10), N'[SenderEmail: ', sender.Email, N']'),
		message.SentAt,
		CASE WHEN message.MessageStatus = N'Read' THEN message.SentAt ELSE NULL END
	FROM #Messages message
	CROSS APPLY (VALUES
		(CASE message.SenderRole WHEN 1 THEN @ParentEmail WHEN 2 THEN @TeacherEmail ELSE @AdminEmail END,
		 CASE message.SenderRole WHEN 1 THEN @TeacherEmail WHEN 2 THEN @ParentEmail ELSE CASE WHEN message.MessageNo % 2 = 0 THEN @ParentEmail ELSE @TeacherEmail END END)
	) pair(SenderEmail, RecipientEmail)
	INNER JOIN dbo.AppUsers sender ON sender.Email = pair.SenderEmail
	INNER JOIN dbo.AppUsers recipient ON recipient.Email = pair.RecipientEmail;

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt, ReadAt)
	SELECT recipient.UserId, N'New announcement',
		CONCAT(N'LearnEase Administrator shared an announcement.', NCHAR(10), N'[SenderEmail: ', @AdminEmail, N']'),
		announcement.CreatedAt,
		CASE WHEN ROW_NUMBER() OVER (PARTITION BY announcement.AnnouncementNo ORDER BY recipient.Email) % 2 = 0 THEN announcement.CreatedAt ELSE NULL END
	FROM #Announcements announcement
	CROSS JOIN dbo.AppUsers recipient
	WHERE (announcement.Audience = N'Parents' AND recipient.Role = N'Parent')
		OR (announcement.Audience = N'Teachers' AND recipient.Role = N'Teacher')
		OR (announcement.Audience = N'Parents and teachers' AND recipient.Role IN (N'Parent',N'Teacher'));

	INSERT dbo.Notifications (UserId, Title, Message, CreatedAt, ReadAt)
	SELECT recipient.UserId, seed.Title, seed.Message, DATEADD(day, -seed.DayOffset, @Now),
		CASE WHEN seed.IsRead = 1 THEN DATEADD(day, -seed.DayOffset, @Now) ELSE NULL END
	FROM (VALUES
		(@ParentId, N'Enrollment update', N'DEMO: enrollment review examples are available in the Enrollment tab.', 1, 0),
		(@ParentId, N'Learning guide added', N'DEMO: new practical guides are available in the shared resource library.', 2, 1),
		(@ParentId, N'Upcoming sessions', N'DEMO: review the sample schedule and contact the teacher if a real appointment needs to change.', 3, 0),
		(@TeacherId, N'Progress records ready', N'DEMO: example progress observations and goals are available for the learner caseload.', 1, 0),
		(@TeacherId, N'Caregiver resource suggestion', N'DEMO: a parent-submitted guide is waiting for administrator review.', 2, 1),
		(@AdminId, N'Demo dataset refreshed', N'DEMO: the sample operational records were repopulated while demo accounts were retained.', 1, 1)
	) seed(UserId, Title, Message, DayOffset, IsRead)
	INNER JOIN dbo.AppUsers recipient ON recipient.UserId = seed.UserId;

	INSERT dbo.AuditLogs (ActorUserId, Action, EntityName, EntityId, Details, CreatedAt)
	SELECT @AdminId, N'Demo seed', seed.EntityName, seed.EntityId, seed.Details, DATEADD(hour, -seed.HourOffset, @Now)
	FROM (VALUES
		(N'Learners', N'DEMO-RESET-LEARNER-01', N'DEMO sample learner profiles created for portal walkthrough.', 1),
		(N'Enrollments', N'DEMO-RESET-ENROLL-01', N'DEMO sample enrollment approved by the administrator.', 2),
		(N'Sessions', N'DEMO-RESET-SESSION-001', N'DEMO sample session scheduled with the demo teacher.', 3),
		(N'Progress', N'DEMO-RESET-PROGRESS-001', N'DEMO sample goal observation recorded for the learner.', 4),
		(N'Payments', N'DEMO-RESET-PAYMENT-001', N'DEMO sample invoice created for demonstration only.', 5),
		(N'Resources', N'DEMO-RESET-RESOURCE-01', N'DEMO long-form learning resource published to the shared library.', 6),
		(N'Messages', N'DEMO-RESET-MSG-001', N'DEMO sample family and teacher conversation created.', 7)
	) seed(EntityName, EntityId, Details, HourOffset);

	MERGE dbo.AppSettings AS target
	USING (VALUES (N'DemoDataSeed202612', N'1'), (N'DemoDataDefenseSeed202612', N'1'), (N'DemoDataReset20261212', N'1')) AS source(SettingKey, SettingValue)
		ON target.SettingKey = source.SettingKey
	WHEN MATCHED THEN UPDATE SET SettingValue = source.SettingValue, UpdatedAt = SYSUTCDATETIME()
	WHEN NOT MATCHED THEN INSERT (SettingKey, SettingValue) VALUES (source.SettingKey, source.SettingValue);

	COMMIT TRANSACTION;

	SELECT N'LearnEase demo reset completed.' AS Result;
	SELECT Module, COUNT(*) AS RecordCount
	FROM dbo.AppRecords
	GROUP BY Module
	ORDER BY Module;
	SELECT Role, COUNT(*) AS AccountCount FROM dbo.AppUsers GROUP BY Role ORDER BY Role;
	SELECT N'Normalized data' AS Dataset,
		(SELECT COUNT(*) FROM dbo.Learners) AS Learners,
		(SELECT COUNT(*) FROM dbo.Sessions) AS Sessions,
		(SELECT COUNT(*) FROM dbo.ProgressEntries) AS ProgressEntries,
		(SELECT COUNT(*) FROM dbo.Payments) AS Payments,
		(SELECT COUNT(*) FROM dbo.Resources) AS Resources,
		(SELECT COUNT(*) FROM dbo.Documents) AS Documents,
		(SELECT COUNT(*) FROM dbo.Messages) AS DirectMessages,
		(SELECT COUNT(*) FROM dbo.Announcements) AS Announcements,
		(SELECT COUNT(*) FROM dbo.Notifications) AS Notifications;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
