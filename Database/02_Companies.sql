/* ===================================================================
   02_Companies.sql      Owner: Hamna        (Module 2)
   A company registers as Pending; the Admin approves / rejects / suspends it.
   Only an Approved company can create events and sell tickets.
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Companies (
    CompanyID       INT IDENTITY(1,1) CONSTRAINT PK_Companies PRIMARY KEY,
    CompanyName     NVARCHAR(100)  NOT NULL,
    RegistrationNo  NVARCHAR(30)   NOT NULL CONSTRAINT UQ_Companies_RegNo UNIQUE,
    Email           NVARCHAR(100)  NULL,
    Phone           NVARCHAR(20)   NULL,
    Status          NVARCHAR(20)   NOT NULL CONSTRAINT DF_Companies_Status DEFAULT 'Pending'
                    CONSTRAINT CK_Companies_Status CHECK (Status IN ('Pending', 'Approved', 'Rejected', 'Suspended')),
    CreatedAt       DATETIME       NOT NULL CONSTRAINT DF_Companies_CreatedAt DEFAULT GETDATE()
);
GO
