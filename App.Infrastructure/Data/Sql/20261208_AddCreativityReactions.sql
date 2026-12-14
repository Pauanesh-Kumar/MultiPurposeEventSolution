SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;
	IF OBJECT_ID(N'dbo.CreativityLikes', N'U') IS NULL
		THROW 50000, 'Create dbo.CreativityLikes before applying this upgrade.', 1;

	IF COL_LENGTH(N'dbo.CreativityLikes', N'Reaction') IS NULL
		EXEC(N'ALTER TABLE dbo.CreativityLikes ADD Reaction NVARCHAR(20) NOT NULL CONSTRAINT DF_CreativityLikes_Reaction DEFAULT (N''Like'') WITH VALUES');

	IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.CreativityLikes') AND name = N'CK_CreativityLikes_Reaction')
		EXEC(N'ALTER TABLE dbo.CreativityLikes WITH CHECK ADD CONSTRAINT CK_CreativityLikes_Reaction CHECK (Reaction IN (N''Like'', N''Love'', N''Angry'', N''Wow'', N''Proud'', N''JayHind'', N''Sorrow''))');
	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
	THR
