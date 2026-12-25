/* ===================================================================
   13_Company_Profile_Registration.sql                 Owner: Hamna (Module 2)
   1. Companies gets the profile fields customers and the admin need
   2. usp_RegisterCompany  creates the company (Pending) AND its manager login in one transaction
                           (a Company Manager must have a CompanyID: CK_Users_CompanyRole)
   3. usp_ReviewCompany    the Admin approves / rejects / suspends, with a note
   4. vw_CompanyPublicProfile  what customers may see (approved companies only)
      vw_CompanyReviewQueue    what the Admin needs to review a company
   Safe to run more than once. Error numbers 50060-50069 belong to this script.
   Run after 12_Company_Reschedule_Refund_Commission.sql.
   =================================================================== */
USE SmartTicketingDB;
GO

/* ---- 1. new columns (old rows keep NULL; the app asks for them when the company edits its profile) ---- */
IF COL_LENGTH('dbo.Companies', 'CompanyType') IS NULL
    ALTER TABLE dbo.Companies ADD CompanyType NVARCHAR(30) NOT NULL
        CONSTRAINT DF_Companies_Type DEFAULT 'Other'
        CONSTRAINT CK_Companies_Type CHECK (CompanyType IN
            ('Sports & Stadiums', 'Concerts & Live Events', 'Museums & Exhibitions', 'Parks & Family', 'Cinema', 'Other'));
GO
IF COL_LENGTH('dbo.Companies', 'City')          IS NULL ALTER TABLE dbo.Companies ADD City          NVARCHAR(50)  NULL;
IF COL_LENGTH('dbo.Companies', 'Address')       IS NULL ALTER TABLE dbo.Companies ADD Address       NVARCHAR(200) NULL;
IF COL_LENGTH('dbo.Companies', 'Website')       IS NULL ALTER TABLE dbo.Companies ADD Website       NVARCHAR(150) NULL;
IF COL_LENGTH('dbo.Companies', 'Description')   IS NULL ALTER TABLE dbo.Companies ADD Description   NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.Companies', 'TaxNumber')     IS NULL ALTER TABLE dbo.Companies ADD TaxNumber     NVARCHAR(20)  NULL;
IF COL_LENGTH('dbo.Companies', 'ContactPerson') IS NULL ALTER TABLE dbo.Companies ADD ContactPerson NVARCHAR(100) NULL;
IF COL_LENGTH('dbo.Companies', 'ContactPhone')  IS NULL ALTER TABLE dbo.Companies ADD ContactPhone  NVARCHAR(20)  NULL;
IF COL_LENGTH('dbo.Companies', 'ReviewedAt')    IS NULL ALTER TABLE dbo.Companies ADD ReviewedAt    DATETIME      NULL;
IF COL_LENGTH('dbo.Companies', 'ReviewNote')    IS NULL ALTER TABLE dbo.Companies ADD ReviewNote    NVARCHAR(200) NULL;
GO
IF COL_LENGTH('dbo.Companies', 'ReviewedBy') IS NULL
    ALTER TABLE dbo.Companies ADD ReviewedBy INT NULL
        CONSTRAINT FK_Companies_ReviewedBy REFERENCES dbo.Users(UserID);
GO

/* ---- 2. register a company together with its manager ----
   The password is hashed in C# (salt + SHA-256, as described in 03_Users.sql); only the salt and the hash arrive here.
   50060 registration number already used     50061 e-mail already registered */
CREATE OR ALTER PROCEDURE dbo.usp_RegisterCompany
    @CompanyName    NVARCHAR(100),
    @RegistrationNo NVARCHAR(30),
    @CompanyType    NVARCHAR(30),
    @City           NVARCHAR(50),
    @ContactPerson  NVARCHAR(100),
    @ContactPhone   NVARCHAR(20),
    @ManagerName    NVARCHAR(100),
    @ManagerEmail   NVARCHAR(100),
    @PasswordSalt   CHAR(32),
    @PasswordHash   CHAR(64),
    @Address        NVARCHAR(200) = NULL,
    @Phone          NVARCHAR(20)  = NULL,
    @Email          NVARCHAR(100) = NULL,
    @Website        NVARCHAR(150) = NULL,
    @Description    NVARCHAR(500) = NULL,
    @TaxNumber      NVARCHAR(20)  = NULL,
    @ManagerPhone   NVARCHAR(20)  = NULL,
    @CompanyID      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF EXISTS (SELECT 1 FROM dbo.Companies WHERE RegistrationNo = @RegistrationNo)
            THROW 50060, 'A company with this registration number already exists.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email = @ManagerEmail)
            THROW 50061, 'This e-mail is already registered.', 1;

        INSERT INTO dbo.Companies (CompanyName, RegistrationNo, CompanyType, City, Address, Phone, Email, Website,
                                   Description, TaxNumber, ContactPerson, ContactPhone)          -- Status = Pending (default)
        VALUES (@CompanyName, @RegistrationNo, @CompanyType, @City, @Address, @Phone, @Email, @Website,
                @Description, @TaxNumber, @ContactPerson, @ContactPhone);
        SET @CompanyID = SCOPE_IDENTITY();

        INSERT INTO dbo.Users (RoleID, CompanyID, FullName, Email, PasswordSalt, PasswordHash, Phone)
        VALUES (2, @CompanyID, @ManagerName, @ManagerEmail, @PasswordSalt, @PasswordHash, @ManagerPhone);   -- 2 = Company Manager

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* ---- 3. the Admin's decision ----
   @Decision: Approved | Rejected | Suspended.   A note is required for Rejected and Suspended.
   Pending -> Approved / Rejected     Approved -> Suspended     Suspended -> Approved
   A rejected company is sent back to Pending when it edits its profile (done by the company screen).
   50062 company not found   50063 not allowed from this status   50064 note required   50065 not an active admin */
CREATE OR ALTER PROCEDURE dbo.usp_ReviewCompany
    @CompanyID   INT,
    @AdminUserID INT,
    @Decision    NVARCHAR(20),
    @Note        NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserID = @AdminUserID AND RoleID = 1 AND IsActive = 1)
            THROW 50065, 'Only an active admin can review companies.', 1;

        DECLARE @Status NVARCHAR(20) = (SELECT Status FROM dbo.Companies WITH (UPDLOCK) WHERE CompanyID = @CompanyID);
        IF @Status IS NULL
            THROW 50062, 'Company not found.', 1;

        IF NOT ((@Status = 'Pending'   AND @Decision IN ('Approved', 'Rejected'))
             OR (@Status = 'Approved'  AND @Decision = 'Suspended')
             OR (@Status = 'Suspended' AND @Decision = 'Approved'))
            THROW 50063, 'That decision is not allowed for the current status of the company.', 1;

        IF @Decision IN ('Rejected', 'Suspended') AND LEN(LTRIM(RTRIM(ISNULL(@Note, N'')))) < 5
            THROW 50064, 'Please write a reason (at least 5 characters). The company will see it.', 1;

        UPDATE dbo.Companies
        SET    Status = @Decision, ReviewedAt = GETDATE(), ReviewedBy = @AdminUserID,
               ReviewNote = CASE WHEN @Decision = 'Approved' THEN NULL ELSE LTRIM(RTRIM(@Note)) END
        WHERE  CompanyID = @CompanyID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* ---- 4a. what customers see: approved companies only, no registration or tax numbers ---- */
CREATE OR ALTER VIEW dbo.vw_CompanyPublicProfile
AS
SELECT  CompanyID, CompanyName, CompanyType, City, Address, Phone, Email, Website, Description
FROM    dbo.Companies
WHERE   Status = 'Approved';
GO

/* ---- 4b. what the Admin sees to review a company (newest requests first) ---- */
CREATE OR ALTER VIEW dbo.vw_CompanyReviewQueue
AS
SELECT  c.CompanyID, c.CompanyName, c.RegistrationNo, c.TaxNumber, c.CompanyType, c.City, c.Address,
        c.Phone, c.Email, c.Website, c.Description, c.ContactPerson, c.ContactPhone,
        c.Status, c.CreatedAt, c.ReviewedAt, c.ReviewNote,
        m.FullName AS ManagerName, m.Email AS ManagerEmail, m.Phone AS ManagerPhone
FROM    dbo.Companies c
OUTER APPLY (SELECT TOP 1 u.FullName, u.Email, u.Phone
             FROM dbo.Users u
             WHERE u.CompanyID = c.CompanyID AND u.RoleID = 2
             ORDER BY u.UserID) m;
GO