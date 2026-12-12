IF OBJECT_ID(N'dbo.EmailOutbox', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmailOutbox
    (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmailOutbox PRIMARY KEY,
        Recipient nvarchar(254) NOT NULL,
        Subject nvarchar(300) NOT NULL,
        HtmlBody nvarchar(max) NOT NULL,
        Status nvarchar(16) NOT NULL,
        Attempts int NOT NULL,
        CreatedAt datetime2 NOT NULL,
        NextAttemptAt datetime2 NOT NULL,
        LastAttemptAt datetime2 NULL,
        SentAt datetime2 NULL,
        LastError nvarchar(2000) NULL
    );

END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.EmailOutbox') AND name = N'IX_EmailOutbox_Status_NextAttemptAt')
    CREATE INDEX IX_EmailOutbox_Status_NextAttemptAt ON dbo.EmailOutbox(Status, NextAttemptAt);
