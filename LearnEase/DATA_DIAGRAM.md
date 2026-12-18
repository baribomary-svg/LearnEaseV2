# LearnEase data diagram

## Current application database (SQL Server)

The current WinForms application persists account and operational data through `SqlLearnEaseStore` into `dbo.AppUsers`, `dbo.AppRecords`, and `dbo.Notifications`. `dbo.AppSettings` stores setup/seed settings but is not part of the store's runtime record synchronization.

```mermaid
erDiagram
	APP_USERS {
		UNIQUEIDENTIFIER UserId PK
		NVARCHAR FullName
		NVARCHAR Email UK
		NVARCHAR PasswordHash
		NVARCHAR Role
		NVARCHAR Phone
		BIT IsActive
		DATETIME2 CreatedAt
	}

	APP_RECORDS {
		NVARCHAR RecordId PK
		NVARCHAR Module
		NVARCHAR Name
		NVARCHAR Details
		NVARCHAR Status
		NVARCHAR OwnerEmail
		DATETIME2 CreatedAt
	}

	NOTIFICATIONS {
		UNIQUEIDENTIFIER NotificationId PK
		UNIQUEIDENTIFIER UserId FK
		NVARCHAR Title
		NVARCHAR Message
		DATETIME2 CreatedAt
		DATETIME2 ReadAt
	}

	APP_SETTINGS {
		NVARCHAR SettingKey PK
		NVARCHAR SettingValue
		DATETIME2 UpdatedAt
	}

	APP_USERS ||--o{ NOTIFICATIONS : receives
```

`AppUsers -> Notifications` is a real SQL foreign-key relationship. `AppRecords.OwnerEmail` is an application-level account association and is **not** enforced by a foreign key. Operational record types share `AppRecords`; their module-specific fields are encoded in `Details`.

## Logical links between operational records

These are application-level links carried in record details/identifiers, not SQL foreign keys. A record's `Module` determines which workflow interprets its fields.

```mermaid
flowchart LR
	User[AppUsers account]
	Program[AppRecords: Programs]
	Learner[AppRecords: Learners]
	Enrollment[AppRecords: Enrollment]
	Session[AppRecords: Sessions]
	Progress[AppRecords: Progress]
	Payment[AppRecords: Payments]
	Document[AppRecords: Documents]
	Resource[AppRecords: Resources]
	Message[AppRecords: Messages]
	Team[AppRecords: Team]

	User -. OwnerEmail .-> Learner
	User -. OwnerEmail .-> Enrollment
	User -. OwnerEmail .-> Session
	User -. OwnerEmail .-> Progress
	User -. OwnerEmail .-> Payment
	User -. OwnerEmail .-> Document
	User -. Sender / recipient email .-> Message
	User -. OwnerEmail .-> Team

	Program -. Program name in Details .-> Learner
	Program -. Program name in Details .-> Enrollment
	Program -. Program name in Details .-> Session
	Program -. Category / program name .-> Resource

	Learner -. Learner name or LearnerId in Details .-> Enrollment
	Learner -. Learner name or LearnerId in Details .-> Session
	Learner -. Learner name or LearnerId in Details .-> Progress
	Learner -. Learner name or LearnerId in Details .-> Payment
	Learner -. Learner name or LearnerId in Details .-> Document
	Learner -. Learner name in Details .-> Message

	Session -. optional session context .-> Progress
```

## Important distinction

`LearnEaseSchema.sql` also defines a normalized relational model (`Learners`, `Enrollments`, `Sessions`, `Payments`, `Documents`, `Resources`, messaging tables, and others) with database-enforced foreign keys. The current application's `SqlLearnEaseStore` does not read or write those normalized tables; current application workflows and the demo reset use `AppRecords` instead. Do not interpret the logical links above as enforced foreign keys.
