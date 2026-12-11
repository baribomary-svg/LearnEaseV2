/* WARNING: This permanently deletes LearnEaseDb and all of its data. */
USE master;
GO

IF DB_ID(N'LearnEaseDb') IS NULL
BEGIN
	PRINT N'LearnEaseDb does not exist.';
	RETURN;
END;
GO

ALTER DATABASE LearnEaseDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
GO

DROP DATABASE LearnEaseDb;
GO

PRINT N'LearnEaseDb deleted.';
