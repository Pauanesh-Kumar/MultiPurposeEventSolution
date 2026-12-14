SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;
	IF OBJECT_ID(N'dbo.CreativityComments', N'U') IS NULL
		THROW 50000, 'Create dbo.CreativityComments before applying this upgrade.', 1;
	IF COL_LENGTH(N'dbo.CreativityComments', N'ParentId') IS NULL
		EXEC(N'ALTER TABLE dbo.CreativityComments ADD ParentId INT NULL');
	IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.CreativityComments') AND name = N'FK_CreativityComments_Parent')
		EXEC(N'ALTER TABLE dbo.CreativityComments WITH CHECK ADD CONSTRAINT FK_CreativityComments_Parent FOREIGN KEY (ParentId) REFERENCES dbo.CreativityComments(Id)');
	IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CreativityComments') AND name = N'IX_CreativityComments_Thread')
		EXEC(N'CREATE INDEX IX_CreativityComments_Thread ON dbo.CreativityComments (CreativityId, ParentId, CreatedAt DESC, Id DESC)');
	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
