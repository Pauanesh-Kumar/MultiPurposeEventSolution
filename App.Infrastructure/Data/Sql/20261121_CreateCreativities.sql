SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;

	IF OBJECT_ID(N'dbo.Creativities', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.Poems', N'U') IS NOT NULL
		THROW 50000, 'Both Poems and Creativities exist. Resolve the data manually before upgrading.', 1;

	IF OBJECT_ID(N'dbo.Creativities', N'U') IS NULL AND OBJECT_ID(N'dbo.Poems', N'U') IS NOT NULL
		EXEC sp_rename N'dbo.Poems', N'Creativities';

	IF OBJECT_ID(N'dbo.Creativities', N'U') IS NULL
	BEGIN
		CREATE TABLE dbo.Creativities
		(
			Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Creativities PRIMARY KEY,
			AuthorId INT NOT NULL,
			Type NVARCHAR(50) NOT NULL,
			Title NVARCHAR(200) NOT NULL,
			Content NVARCHAR(MAX) NOT NULL,
			Category NVARCHAR(100) NULL,
			Tags NVARCHAR(1000) NULL,
			Dedication NVARCHAR(500) NULL,
			Mood NVARCHAR(100) NULL,
			MediaUrl NVARCHAR(2048) NULL,
			Status INT NOT NULL CONSTRAINT DF_Creativities_Status DEFAULT (0),
			CreatedAt DATETIMEOFFSET(7) NOT NULL,
			UpdatedAt DATETIMEOFFSET(7) NOT NULL,
			CONSTRAINT CK_Creativities_Status CHECK (Status IN (0, 1, 2)),
			CONSTRAINT FK_Creativities_Users_AuthorId FOREIGN KEY (AuthorId) REFERENCES dbo.Users (Id)
		);
	END;

	IF COL_LENGTH(N'dbo.Creativities', N'Type') IS NULL
		EXEC(N'ALTER TABLE dbo.Creativities ADD Type NVARCHAR(50) NOT NULL CONSTRAINT DF_Creativities_Type DEFAULT (N''Poetry'') WITH VALUES');

	IF COL_LENGTH(N'dbo.Creativities', N'MediaUrl') IS NULL
		EXEC(N'ALTER TABLE dbo.Creativities ADD MediaUrl NVARCHAR(2048) NULL');

	IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Creativities_Type' AND parent_object_id = OBJECT_ID(N'dbo.Creativities'))
		EXEC(N'ALTER TABLE dbo.Creativities WITH CHECK ADD CONSTRAINT CK_Creativities_Type CHECK (Type IN (N''Poetry'', N''Story'', N''Song'', N''VisualArt'', N''Photography'', N''Other''))');

	IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Creativities_AuthorId_Type_CreatedAt' AND object_id = OBJECT_ID(N'dbo.Creativities'))
		EXEC(N'CREATE INDEX IX_Creativities_AuthorId_Type_CreatedAt ON dbo.Creativities (AuthorId, Type, CreatedAt)');

	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
