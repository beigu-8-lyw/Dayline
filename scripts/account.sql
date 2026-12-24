-- 已有 Dayline 数据库升级。新库由 EF 模型创建。
SET XACT_ABORT ON;
BEGIN TRANSACTION;
ALTER TABLE dbo.AppUser ADD LoginName varchar(32) NULL, PasswordHash nvarchar(512) NULL;
GO
ALTER TABLE dbo.AppUser ADD CONSTRAINT CK_AppUser_Credentials CHECK (
    (LoginName IS NULL AND PasswordHash IS NULL) OR
    (LoginName IS NOT NULL AND PasswordHash IS NOT NULL));
CREATE UNIQUE INDEX UQ_AppUser_LoginName ON dbo.AppUser(LoginName) WHERE LoginName IS NOT NULL;
COMMIT;
