/* Add request status history to an existing PokazTiney database. */
USE PokazTiney;
GO

IF OBJECT_ID(N'dbo.RequestStatusHistory', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RequestStatusHistory (
        Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RequestStatusHistory PRIMARY KEY,
        RequestId       INT NOT NULL,
        PreviousStatus  INT NULL,
        [Status]        INT NOT NULL,
        Reason          NVARCHAR(MAX) NULL,
        ChangedByUserId INT NULL,
        ChangedAt       DATETIME2 NOT NULL CONSTRAINT DF_RequestStatusHistory_ChangedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_RequestStatusHistory_CorporateRequests FOREIGN KEY (RequestId)
            REFERENCES dbo.CorporateRequests (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_RequestStatusHistory_RequestId ON dbo.RequestStatusHistory (RequestId);
END;
GO
