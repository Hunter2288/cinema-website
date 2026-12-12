/* Add password reset token metadata to an existing PokazTiney database. */
USE PokazTiney;
GO

IF COL_LENGTH(N'dbo.Users', N'PasswordResetTokenHash') IS NULL
    ALTER TABLE dbo.Users ADD PasswordResetTokenHash NVARCHAR(64) NULL;
GO
IF COL_LENGTH(N'dbo.Users', N'PasswordResetExpiresAt') IS NULL
    ALTER TABLE dbo.Users ADD PasswordResetExpiresAt DATETIME2 NULL;
GO
IF COL_LENGTH(N'dbo.Users', N'PasswordResetLastSentAt') IS NULL
    ALTER TABLE dbo.Users ADD PasswordResetLastSentAt DATETIME2 NULL;
GO
