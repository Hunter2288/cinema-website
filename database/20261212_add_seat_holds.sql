/* Add server-side temporary seat holds to an existing PokazTiney database. */
USE PokazTiney;
GO

IF OBJECT_ID(N'dbo.SeatHolds', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SeatHolds (
        Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SeatHolds PRIMARY KEY,
        SessionId  INT NOT NULL,
        SeatNumber NVARCHAR(16) NOT NULL,
        HoldToken  NVARCHAR(36) NOT NULL,
        CreatedAt  DATETIME2 NOT NULL CONSTRAINT DF_SeatHolds_CreatedAt DEFAULT SYSUTCDATETIME(),
        ExpiresAt  DATETIME2 NOT NULL,
        CONSTRAINT FK_SeatHolds_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.Sessions (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_SeatHolds_Session_Seat ON dbo.SeatHolds (SessionId, SeatNumber);
    CREATE INDEX IX_SeatHolds_ExpiresAt ON dbo.SeatHolds (ExpiresAt);
END;
GO
