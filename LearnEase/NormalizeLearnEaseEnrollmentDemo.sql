SET XACT_ABORT ON;

BEGIN TRY
	BEGIN TRANSACTION;

	DECLARE @UserCountBefore int = (SELECT COUNT(*) FROM dbo.AppUsers);

	;WITH DemoRecord AS
	(
		SELECT RecordId, Module, Status,
			TRY_CONVERT(int, RIGHT(RecordId, 2)) AS LearnerNo
		FROM dbo.AppRecords
		WHERE RecordId LIKE N'DEMO-FULL-ENROLL-[0-9][0-9]'
		   OR RecordId LIKE N'DEMO-FULL-LEARNER-[0-9][0-9]'
	)
	UPDATE DemoRecord
	SET Status = CASE
		WHEN LearnerNo <= 12 THEN N'Enrolled'
		WHEN LearnerNo <= 16 THEN N'Approved - Payment Due'
		WHEN LearnerNo <= 19 THEN N'In Review'
		WHEN LearnerNo <= 22 THEN N'Incomplete'
		WHEN LearnerNo <= 27 THEN N'Changes Requested'
		ELSE N'Pending'
	END;

	UPDATE payment
	SET Status = CASE WHEN normalized.LearnerNo <= 12 THEN N'Paid' ELSE N'Due' END,
		Details = CASE
			WHEN normalized.LearnerNo BETWEEN 13 AND 16
				 AND payment.Details NOT LIKE N'%EnrollmentId:%'
				THEN CONCAT(normalized.DetailsWithAmount,
					N'; EnrollmentId: DEMO-FULL-ENROLL-', RIGHT(CONCAT(N'00', normalized.LearnerNo), 2))
			ELSE normalized.DetailsWithAmount
		END
	FROM dbo.AppRecords AS payment
	CROSS APPLY
	(
		SELECT TRY_CONVERT(int, RIGHT(payment.RecordId, 3)) AS PaymentNo
	) AS paymentNumber
	CROSS APPLY
	(
		SELECT (paymentNumber.PaymentNo + 1) / 2 AS LearnerNo,
			   CHARINDEX(N'; Amount:', payment.Details) AS AmountMarker
	) AS paymentInfoBase
	CROSS APPLY
	(
		SELECT paymentInfoBase.LearnerNo,
			   paymentInfoBase.AmountMarker,
			   paymentInfoBase.AmountMarker + DATALENGTH(N'; Amount:') / 2 AS AmountStart,
			   CHARINDEX(N';', payment.Details, paymentInfoBase.AmountMarker + DATALENGTH(N'; Amount:') / 2) AS AmountEnd,
			   CASE paymentInfoBase.LearnerNo
				   WHEN 1 THEN N'7000.00' WHEN 2 THEN N'6000.00' WHEN 3 THEN N'5500.00' WHEN 4 THEN N'6000.00'
				   WHEN 5 THEN N'7000.00' WHEN 6 THEN N'6000.00' WHEN 7 THEN N'5500.00' WHEN 8 THEN N'6000.00'
				   WHEN 9 THEN N'7000.00' WHEN 10 THEN N'6000.00' WHEN 11 THEN N'5500.00' WHEN 12 THEN N'6000.00'
				   WHEN 13 THEN N'7000.00' WHEN 14 THEN N'6000.00' WHEN 15 THEN N'5500.00' ELSE N'6000.00'
			   END AS TuitionAmount
	) AS paymentInfo
	CROSS APPLY
	(
		SELECT paymentInfo.LearnerNo,
			   CASE WHEN paymentInfo.AmountMarker > 0 AND paymentInfo.AmountEnd > paymentInfo.AmountStart
					THEN STUFF(payment.Details, paymentInfo.AmountStart,
						paymentInfo.AmountEnd - paymentInfo.AmountStart, CONCAT(N' ', paymentInfo.TuitionAmount))
					ELSE payment.Details END AS DetailsWithAmount
	) AS normalized
	WHERE payment.Module = N'Payments'
	  AND payment.RecordId LIKE N'DEMO-FULL-PAYMENT-[0-9][0-9][0-9]'
	  AND paymentNumber.PaymentNo BETWEEN 1 AND 31
	  AND paymentNumber.PaymentNo % 2 = 1;

	DELETE FROM dbo.AppRecords
	WHERE Module IN (N'Sessions', N'Progress')
	  AND RecordId LIKE N'DEMO-FULL-%'
	  AND TRY_CONVERT(int, RIGHT(RecordId, 3)) > 36;

	UPDATE dbo.AppRecords
	SET Status = N'Uploaded'
	WHERE Module = N'Documents'
	  AND RecordId LIKE N'DEMO-FULL-DOCUMENT-%';

	IF (SELECT COUNT(*) FROM dbo.AppUsers) <> @UserCountBefore
		THROW 51000, 'User account count changed during demo normalization.', 1;

	IF EXISTS
	(
		SELECT 1
		FROM dbo.AppRecords
		WHERE Module = N'Enrollment'
		  AND RecordId LIKE N'DEMO-FULL-ENROLL-%'
		  AND Status IN (N'Confirmed', N'Rejected')
	)
		THROW 51001, 'An obsolete enrollment status remains after normalization.', 1;

	COMMIT TRANSACTION;

	SELECT Module, Status, COUNT(*) AS RecordCount
	FROM dbo.AppRecords
	WHERE RecordId LIKE N'DEMO-FULL-%'
	  AND Module IN (N'Enrollment', N'Learners', N'Payments', N'Sessions', N'Progress', N'Documents')
	GROUP BY Module, Status
	ORDER BY Module, Status;

	SELECT COUNT(*) AS UserCount FROM dbo.AppUsers;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
