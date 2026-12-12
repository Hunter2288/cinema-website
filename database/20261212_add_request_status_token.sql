/* Store only the hash of guest request status access tokens. */
USE PokazTiney;
GO

IF COL_LENGTH(N'dbo.CorporateRequests', N'StatusTokenHash') IS NULL
    ALTER TABLE dbo.CorporateRequests ADD StatusTokenHash NVARCHAR(64) NULL;
GO
