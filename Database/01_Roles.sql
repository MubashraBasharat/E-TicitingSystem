/* ===================================================================
   01_Roles.sql          Owner: Sumaiya      (Module 1)
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Roles (
    RoleID    INT           NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,      -- fixed IDs 1..4 (not IDENTITY)
    RoleName  NVARCHAR(30)  NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE
);
GO
INSERT INTO Roles (RoleID, RoleName) VALUES
(1, 'Admin'),
(2, 'Company Manager'),
(3, 'Ticket Checker'),
(4, 'Customer');
GO
