-- OTP codes are stored here (only a salted hash of the code, never the code itself).
-- The app also creates this table by itself the first time an OTP is sent, so running this file is optional.
USE SmartTicketingDB;
GO
IF OBJECT_ID('dbo.OtpCodes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OtpCodes (
        OtpID     INT IDENTITY(1,1) PRIMARY KEY,
        Email     NVARCHAR(256) NOT NULL,
        CodeSalt  VARCHAR(40)   NOT NULL,
        CodeHash  VARCHAR(100)  NOT NULL,
        SentAt    DATETIME      NOT NULL CONSTRAINT DF_OtpCodes_SentAt DEFAULT GETDATE(),
        ExpiresAt DATETIME      NOT NULL,
        Attempts  INT           NOT NULL CONSTRAINT DF_OtpCodes_Attempts DEFAULT 0,
        UsedAt    DATETIME      NULL
    );
    CREATE INDEX IX_OtpCodes_Email ON dbo.OtpCodes (Email, UsedAt);
END
GO
SELECT TOP 5 * FROM OtpCodes ORDER BY OtpID DESC;
