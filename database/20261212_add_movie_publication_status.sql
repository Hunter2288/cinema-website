/* Adds publication status for admin catalog actions. Existing movies remain visible. */
IF COL_LENGTH(N'dbo.Movies', N'PublicationStatus') IS NULL
BEGIN
    ALTER TABLE dbo.Movies
        ADD PublicationStatus NVARCHAR(16) NOT NULL
            CONSTRAINT DF_Movies_PublicationStatus DEFAULT N'Published';
END;
GO
