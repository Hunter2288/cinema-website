/* Add temporary login lockout fields to an existing PokazTiney database. */
USE PokazTiney;
GO

IF COL_LENGTH(N'dbo.Users', N'FailedLoginAttempts') IS NULL
BEGIN
    ALTER TABLE dbo.Users
        ADD FailedLoginAttempts INT NOT NULL
            CONSTRAINT DF_Users_FailedLoginAttempts DEFAULT 0;
END;
GO

IF COL_LENGTH(N'dbo.Users', N'LockoutEnd') IS NULL
BEGIN
    ALTER TABLE dbo.Users
        ADD LockoutEnd DATETIME2 NULL;
END;
GO
