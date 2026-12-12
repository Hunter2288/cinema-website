/* Add optional assignment to one of the three mobile show equipment kits. */
USE PokazTiney;
GO

IF COL_LENGTH(N'dbo.CorporateRequests', N'EquipmentKitNumber') IS NULL
BEGIN
    ALTER TABLE dbo.CorporateRequests ADD EquipmentKitNumber INT NULL;
END;
GO

IF OBJECT_ID(N'dbo.CK_CR_EquipmentKitNumber', N'C') IS NULL
BEGIN
    ALTER TABLE dbo.CorporateRequests WITH CHECK
        ADD CONSTRAINT CK_CR_EquipmentKitNumber
        CHECK (EquipmentKitNumber IS NULL OR EquipmentKitNumber BETWEEN 1 AND 3);
END;
GO
