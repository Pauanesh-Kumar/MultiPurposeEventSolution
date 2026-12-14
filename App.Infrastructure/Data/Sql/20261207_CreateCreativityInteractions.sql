SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;
	IF OBJECT_ID(N'dbo.Creativities', N'U') IS NULL
		THROW 50000, 'Create dbo.Creativities before applying this upgrade.', 1;

	IF OBJECT_ID(N'dbo.CreativityLikes', N'U') IS NULL
	BEGIN
		CREATE TABLE dbo.CreativityLikes
		(
			CreativityId INT NOT NULL,
			VisitorId UNIQUEIDENTIFIER NOT NULL,
			CreatedAt DATETIMEOFFSET(7) NOT NULL,
			CONSTRAINT PK_CreativityLikes PRIMARY KEY (CreativityId, VisitorId),
			CONSTRAINT FK_CreativityLikes_Creativities FOREIGN KEY (CreativityId) REFERENCES dbo.Creativities(Id) ON DELETE CASCADE
		);
	END;

	IF OBJECT_ID(N'dbo.CreativityComments', N'U') IS NULL
	BEGIN
		CREATE TABLE dbo.CreativityComments
		(
			Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CreativityComments PRIMARY KEY,
			CreativityId INT NOT NULL,
			Name NVARCHAR(100) NOT NULL,
			Content NVARCHAR(2000) NOT NULL,
			CreatedAt DATETIMEOFFSET(7) NOT NULL,
			CONSTRAINT FK_CreativityComments_Creativities FOREIGN KEY (CreativityId) REFERENCES dbo.Creativities(Id) ON DELETE CASCADE
		);
		CREATE INDEX IX_CreativityComments_CreativityId_CreatedAt_Id ON dbo.CreativityComments (CreativityId, CreatedAt DESC, Id DESC);
	END;
	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
