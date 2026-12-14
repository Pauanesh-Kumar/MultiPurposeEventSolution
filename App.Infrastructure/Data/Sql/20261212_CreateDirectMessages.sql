SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;
	IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
		THROW 50000, 'Create dbo.Users before applying this upgrade.', 1;

	IF OBJECT_ID(N'dbo.DirectMessages', N'U') IS NULL
	BEGIN
		CREATE TABLE dbo.DirectMessages
		(
			Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DirectMessages PRIMARY KEY,
			SenderId INT NOT NULL,
			RecipientId INT NOT NULL,
			Content NVARCHAR(2000) NOT NULL,
			CreatedAt DATETIMEOFFSET(7) NOT NULL,
			DeletedBySender BIT NOT NULL CONSTRAINT DF_DirectMessages_DeletedBySender DEFAULT 0,
			DeletedByRecipient BIT NOT NULL CONSTRAINT DF_DirectMessages_DeletedByRecipient DEFAULT 0,
			CONSTRAINT FK_DirectMessages_Sender FOREIGN KEY (SenderId) REFERENCES dbo.Users(Id),
			CONSTRAINT FK_DirectMessages_Recipient FOREIGN KEY (RecipientId) REFERENCES dbo.Users(Id),
			CONSTRAINT CK_DirectMessages_DifferentUsers CHECK (SenderId <> RecipientId)
		);
		CREATE INDEX IX_DirectMessages_SenderId_RecipientId_Id ON dbo.DirectMessages(SenderId, RecipientId, Id);
		CREATE INDEX IX_DirectMessages_RecipientId_SenderId_Id ON dbo.DirectMessages(RecipientId, SenderId, Id);
	END;
	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;
