/* ===================================================================
   03_Users.sql          Owner: Sumaiya      (Module 1)
   Passwords are SALTED HASHES:
        PasswordHash = SHA-256( PasswordSalt + plainPassword )   written as 64 hex characters
   C# does the same: Convert.ToHexString(SHA256.HashData(UTF8(salt + password)))
   Company Managers and Ticket Checkers belong to exactly one company;
   Admins and Customers belong to no company (see CK_Users_CompanyRole).
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Users (
    UserID        INT IDENTITY(1,1) CONSTRAINT PK_Users PRIMARY KEY,
    RoleID        INT            NOT NULL CONSTRAINT FK_Users_Roles     REFERENCES Roles(RoleID),
    CompanyID     INT            NULL     CONSTRAINT FK_Users_Companies REFERENCES Companies(CompanyID),
    FullName      NVARCHAR(100)  NOT NULL,
    Email         NVARCHAR(100)  NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    PasswordSalt  CHAR(32)       NOT NULL,
    PasswordHash  CHAR(64)       NOT NULL,
    Phone         NVARCHAR(20)   NULL,
    IsActive      BIT            NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,     -- 0 = deactivated account
    CreatedAt     DATETIME       NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT GETDATE(),
    CONSTRAINT CK_Users_Email CHECK (Email LIKE '%_@_%._%'),
    CONSTRAINT CK_Users_CompanyRole CHECK (
           (RoleID IN (2, 3) AND CompanyID IS NOT NULL)      -- manager / checker -> must have a company
        OR (RoleID IN (1, 4) AND CompanyID IS NULL))         -- admin / customer  -> no company
);
GO
CREATE INDEX IX_Users_Company ON Users (CompanyID);
GO
