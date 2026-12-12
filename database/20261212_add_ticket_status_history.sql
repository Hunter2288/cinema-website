/* Add ticket status history for automatic expiration to an existing database. */
USE PokazTiney;
GO

IF OBJECT_ID(N'dbo.TicketStatusHistory', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TicketStatusHistory (
        Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TicketStatusHistory PRIMARY KEY,
        TicketId       INT NOT NULL,
        PreviousStatus INT NOT NULL,
        [Status]       INT NOT NULL,
        Reason         NVARCHAR(500) NOT NULL,
        ChangedAt      DATETIME2 NOT NULL CONSTRAINT DF_TicketStatusHistory_ChangedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_TicketStatusHistory_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets (Id) ON DELETE CASCADE,
        CONSTRAINT CK_TicketStatusHistory_Status CHECK ([Status] IN (0, 1, 2))
    );
    CREATE INDEX IX_TicketStatusHistory_TicketId ON dbo.TicketStatusHistory (TicketId);
END;
GO
