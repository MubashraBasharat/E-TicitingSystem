/* ===================================================================
   00_Setup.sql          Owner: Mubashra
   Creates the database and removes old objects so every script in this
   folder can be re-run safely.
   =================================================================== */
IF DB_ID('SmartTicketingDB') IS NULL
    CREATE DATABASE SmartTicketingDB;
GO
USE SmartTicketingDB;
GO

-- stored procedures
IF OBJECT_ID('dbo.usp_BookTickets',    'P') IS NOT NULL DROP PROCEDURE dbo.usp_BookTickets;
IF OBJECT_ID('dbo.usp_ValidateTicket', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_ValidateTicket;
IF OBJECT_ID('dbo.usp_CancelTicket',   'P') IS NOT NULL DROP PROCEDURE dbo.usp_CancelTicket;
IF OBJECT_ID('dbo.usp_ProcessRefund',  'P') IS NOT NULL DROP PROCEDURE dbo.usp_ProcessRefund;
-- views
IF OBJECT_ID('dbo.vw_BookingHistory',    'V') IS NOT NULL DROP VIEW dbo.vw_BookingHistory;
IF OBJECT_ID('dbo.vw_PlatformTotals',    'V') IS NOT NULL DROP VIEW dbo.vw_PlatformTotals;
IF OBJECT_ID('dbo.vw_CompanySales',      'V') IS NOT NULL DROP VIEW dbo.vw_CompanySales;
IF OBJECT_ID('dbo.vw_EventSales',        'V') IS NOT NULL DROP VIEW dbo.vw_EventSales;
IF OBJECT_ID('dbo.vw_TicketAvailability','V') IS NOT NULL DROP VIEW dbo.vw_TicketAvailability;
-- tables (children first; triggers are dropped together with their tables)
IF OBJECT_ID('dbo.EntryScans',  'U') IS NOT NULL DROP TABLE dbo.EntryScans;
IF OBJECT_ID('dbo.Refunds',     'U') IS NOT NULL DROP TABLE dbo.Refunds;
IF OBJECT_ID('dbo.Tickets',     'U') IS NOT NULL DROP TABLE dbo.Tickets;
IF OBJECT_ID('dbo.Bookings',    'U') IS NOT NULL DROP TABLE dbo.Bookings;
IF OBJECT_ID('dbo.TicketTypes', 'U') IS NOT NULL DROP TABLE dbo.TicketTypes;
IF OBJECT_ID('dbo.Events',      'U') IS NOT NULL DROP TABLE dbo.Events;
IF OBJECT_ID('dbo.Venues',      'U') IS NOT NULL DROP TABLE dbo.Venues;
IF OBJECT_ID('dbo.Categories',  'U') IS NOT NULL DROP TABLE dbo.Categories;
IF OBJECT_ID('dbo.Users',       'U') IS NOT NULL DROP TABLE dbo.Users;
IF OBJECT_ID('dbo.Companies',   'U') IS NOT NULL DROP TABLE dbo.Companies;
IF OBJECT_ID('dbo.Roles',       'U') IS NOT NULL DROP TABLE dbo.Roles;
GO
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
/* ===================================================================
   04_Venues_Events.sql  Owner: Hamna        (Modules 3 and 4)
   Categories, Venues, Events, TicketTypes
   Available seats are NOT stored: Available = Capacity - (Active + Used tickets).
   This avoids update mistakes (see view vw_TicketAvailability).
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Categories (
    CategoryID    INT IDENTITY(1,1) CONSTRAINT PK_Categories PRIMARY KEY,
    CategoryName  NVARCHAR(50) NOT NULL CONSTRAINT UQ_Categories_Name UNIQUE
);
GO
CREATE TABLE Venues (
    VenueID    INT IDENTITY(1,1) CONSTRAINT PK_Venues PRIMARY KEY,
    CompanyID  INT            NOT NULL CONSTRAINT FK_Venues_Companies REFERENCES Companies(CompanyID),
    VenueName  NVARCHAR(100)  NOT NULL,
    VenueType  NVARCHAR(20)   NOT NULL
               CONSTRAINT CK_Venues_Type CHECK (VenueType IN ('Stadium', 'Concert Hall', 'Museum', 'Park', 'Cinema')),
    City       NVARCHAR(50)   NOT NULL,
    Capacity   INT            NOT NULL CONSTRAINT CK_Venues_Capacity CHECK (Capacity > 0),
    CONSTRAINT UQ_Venues_Company_Name UNIQUE (CompanyID, VenueName)
);
GO
CREATE TABLE Events (
    EventID      INT IDENTITY(1,1) CONSTRAINT PK_Events PRIMARY KEY,
    VenueID      INT            NOT NULL CONSTRAINT FK_Events_Venues     REFERENCES Venues(VenueID),
    CategoryID   INT            NOT NULL CONSTRAINT FK_Events_Categories REFERENCES Categories(CategoryID),
    Title        NVARCHAR(150)  NOT NULL,
    Description  NVARCHAR(500)  NULL,
    StartTime    DATETIME       NOT NULL,
    EndTime      DATETIME       NOT NULL,
    Status       NVARCHAR(20)   NOT NULL CONSTRAINT DF_Events_Status DEFAULT 'Upcoming'
                 CONSTRAINT CK_Events_Status CHECK (Status IN ('Upcoming', 'Active', 'Completed', 'Cancelled')),
    CONSTRAINT CK_Events_Times CHECK (EndTime > StartTime)
);
GO
CREATE INDEX IX_Events_StartTime ON Events (StartTime) INCLUDE (Status, VenueID, CategoryID);   -- fast event search
CREATE INDEX IX_Events_Venue     ON Events (VenueID);
CREATE INDEX IX_Venues_Company   ON Venues (CompanyID);
GO
CREATE TABLE TicketTypes (
    TicketTypeID  INT IDENTITY(1,1) CONSTRAINT PK_TicketTypes PRIMARY KEY,
    EventID       INT            NOT NULL CONSTRAINT FK_TicketTypes_Events REFERENCES Events(EventID),
    TierName      NVARCHAR(20)   NOT NULL
                  CONSTRAINT CK_TicketTypes_Tier CHECK (TierName IN ('VIP', 'Standard', 'General')),
    Price         DECIMAL(10,2)  NOT NULL CONSTRAINT CK_TicketTypes_Price CHECK (Price >= 0),
    Capacity      INT            NOT NULL CONSTRAINT CK_TicketTypes_Capacity CHECK (Capacity > 0),
    CONSTRAINT UQ_TicketTypes_Event_Tier UNIQUE (EventID, TierName)      -- each tier once per event
);
GO
/* ===================================================================
   05_Bookings.sql       Owner: Mubashra     (Module 5)
   One booking = one customer buys N tickets of ONE ticket type.
   UnitPrice is the price of one ticket after the C# pricing rule
   (VIP +10%, General -5% for 5 or more); TotalAmount is calculated.
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Bookings (
    BookingID      INT IDENTITY(1,1) CONSTRAINT PK_Bookings PRIMARY KEY,
    CustomerID     INT            NOT NULL CONSTRAINT FK_Bookings_Users       REFERENCES Users(UserID),
    TicketTypeID   INT            NOT NULL CONSTRAINT FK_Bookings_TicketTypes REFERENCES TicketTypes(TicketTypeID),
    Quantity       INT            NOT NULL CONSTRAINT CK_Bookings_Quantity CHECK (Quantity BETWEEN 1 AND 6),
    UnitPrice      DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Bookings_UnitPrice CHECK (UnitPrice >= 0),
    TotalAmount    AS (UnitPrice * Quantity) PERSISTED,
    PaymentStatus  NVARCHAR(20)   NOT NULL CONSTRAINT DF_Bookings_Payment DEFAULT 'Paid'
                   CONSTRAINT CK_Bookings_Payment CHECK (PaymentStatus IN ('Paid', 'Refund Pending', 'Refunded')),
    BookingDate    DATETIME       NOT NULL CONSTRAINT DF_Bookings_Date DEFAULT GETDATE()
);
GO
CREATE INDEX IX_Bookings_Customer   ON Bookings (CustomerID);
CREATE INDEX IX_Bookings_TicketType ON Bookings (TicketTypeID);
GO
/* ===================================================================
   06_Tickets_EntryScans.sql   Owner: Amna   (Modules 6 and 7)
   Tickets    : one row per ticket, TicketCode = random unguessable code (QR text)
   EntryScans : EVERY scan attempt (valid or not) is saved here
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Tickets (
    TicketID    INT IDENTITY(1,1) CONSTRAINT PK_Tickets PRIMARY KEY,
    BookingID   INT           NOT NULL CONSTRAINT FK_Tickets_Bookings REFERENCES Bookings(BookingID),
    TicketCode  VARCHAR(40)   NOT NULL CONSTRAINT UQ_Tickets_Code UNIQUE,         -- unique index = fast ticket check
    Status      NVARCHAR(20)  NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT 'Active'
                CONSTRAINT CK_Tickets_Status CHECK (Status IN ('Active', 'Used', 'Cancelled'))
);
GO
CREATE INDEX IX_Tickets_Booking ON Tickets (BookingID);
GO
CREATE TABLE EntryScans (
    ScanID      INT IDENTITY(1,1) CONSTRAINT PK_EntryScans PRIMARY KEY,
    TicketID    INT            NULL CONSTRAINT FK_EntryScans_Tickets REFERENCES Tickets(TicketID),   -- NULL if the code does not exist
    TicketCode  VARCHAR(60)    NOT NULL,                                                              -- exactly what was scanned
    EventID     INT            NOT NULL CONSTRAINT FK_EntryScans_Events REFERENCES Events(EventID),   -- event being checked
    CheckerID   INT            NOT NULL CONSTRAINT FK_EntryScans_Users  REFERENCES Users(UserID),
    ScanTime    DATETIME       NOT NULL CONSTRAINT DF_EntryScans_Time DEFAULT GETDATE(),
    Result      NVARCHAR(20)   NOT NULL
                CONSTRAINT CK_EntryScans_Result CHECK (Result IN ('Valid', 'Invalid', 'Already Used', 'Wrong Event', 'Cancelled')),
    Reason      NVARCHAR(100)  NULL,
    CONSTRAINT CK_EntryScans_ValidNeedsTicket CHECK (Result <> 'Valid' OR TicketID IS NOT NULL)
);
GO
-- A ticket can have only ONE successful scan (fraud prevention)
CREATE UNIQUE INDEX UX_EntryScans_OneValidScan ON EntryScans (TicketID) WHERE Result = 'Valid';
CREATE INDEX IX_EntryScans_Event ON EntryScans (EventID, ScanTime);
GO
/* ===================================================================
   07_Refunds.sql        Owner: Mubashra     (Module 8)
   One refund per cancelled ticket. No real money moves: Pending -> Processed.
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Refunds (
    RefundID     INT IDENTITY(1,1) CONSTRAINT PK_Refunds PRIMARY KEY,
    TicketID     INT            NOT NULL CONSTRAINT FK_Refunds_Tickets REFERENCES Tickets(TicketID),
    Amount       DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Refunds_Amount CHECK (Amount >= 0),
    Status       NVARCHAR(20)   NOT NULL CONSTRAINT DF_Refunds_Status DEFAULT 'Pending'
                 CONSTRAINT CK_Refunds_Status CHECK (Status IN ('Pending', 'Processed')),
    CreatedAt    DATETIME       NOT NULL CONSTRAINT DF_Refunds_Created DEFAULT GETDATE(),
    ProcessedAt  DATETIME       NULL,
    ProcessedBy  INT            NULL CONSTRAINT FK_Refunds_Users REFERENCES Users(UserID),
    CONSTRAINT UQ_Refunds_Ticket UNIQUE (TicketID)                                  -- one refund per ticket
);
GO
/* ===================================================================
   08_Triggers.sql       Owners: Mubashra (Bookings, Events) and Amna (EntryScans)
   =================================================================== */
USE SmartTicketingDB;
GO

/* ---- Mubashra: block bookings for a cancelled event or an unapproved company ---- */
CREATE TRIGGER trg_Bookings_CheckEvent
ON Bookings
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1
               FROM inserted i
               JOIN TicketTypes tt ON tt.TicketTypeID = i.TicketTypeID
               JOIN Events e       ON e.EventID       = tt.EventID
               JOIN Venues v       ON v.VenueID       = e.VenueID
               JOIN Companies c    ON c.CompanyID     = v.CompanyID
               WHERE e.Status = 'Cancelled' OR c.Status <> 'Approved')
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50001, 'Booking blocked: the event is cancelled or its company is not approved.', 1;
    END
END
GO

/* ---- Hamna: only an approved company may create events ---- */
CREATE TRIGGER trg_Events_CheckCompany
ON Events
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1
               FROM inserted i
               JOIN Venues v    ON v.VenueID   = i.VenueID
               JOIN Companies c ON c.CompanyID = v.CompanyID
               WHERE c.Status <> 'Approved')
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50002, 'Only an approved company can create events.', 1;
    END
END
GO

/* ---- Mubashra: when an event becomes Cancelled -> cancel its Active tickets,
        create a Pending refund for each, mark the bookings 'Refund Pending' ---- */
CREATE TRIGGER trg_Events_Cancel
ON Events
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT UPDATE(Status) RETURN;

    DECLARE @Cancelled TABLE (EventID INT PRIMARY KEY);
    INSERT INTO @Cancelled (EventID)
    SELECT i.EventID
    FROM inserted i
    JOIN deleted d ON d.EventID = i.EventID
    WHERE i.Status = 'Cancelled' AND d.Status <> 'Cancelled';

    IF NOT EXISTS (SELECT 1 FROM @Cancelled) RETURN;

    -- 1) refunds (while the tickets are still Active)
    INSERT INTO Refunds (TicketID, Amount, Status)
    SELECT t.TicketID, b.UnitPrice, 'Pending'
    FROM Tickets t
    JOIN Bookings b     ON b.BookingID     = t.BookingID
    JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
    WHERE tt.EventID IN (SELECT EventID FROM @Cancelled)
      AND t.Status = 'Active'
      AND NOT EXISTS (SELECT 1 FROM Refunds r WHERE r.TicketID = t.TicketID);

    -- 2) cancel the tickets
    UPDATE t
    SET    t.Status = 'Cancelled'
    FROM   Tickets t
    JOIN   Bookings b     ON b.BookingID     = t.BookingID
    JOIN   TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
    WHERE  tt.EventID IN (SELECT EventID FROM @Cancelled)
      AND  t.Status = 'Active';

    -- 3) payment status of the affected bookings
    UPDATE b
    SET    b.PaymentStatus = 'Refund Pending'
    FROM   Bookings b
    JOIN   TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
    WHERE  tt.EventID IN (SELECT EventID FROM @Cancelled)
      AND  b.PaymentStatus = 'Paid'
      AND  EXISTS (SELECT 1
                   FROM Refunds r
                   JOIN Tickets t ON t.TicketID = r.TicketID
                   WHERE t.BookingID = b.BookingID AND r.Status = 'Pending');
END
GO

/* ---- Amna: a valid scan marks the ticket as Used ---- */
CREATE TRIGGER trg_EntryScans_MarkUsed
ON EntryScans
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE t
    SET    t.Status = 'Used'
    FROM   Tickets t
    JOIN   inserted i ON i.TicketID = t.TicketID
    WHERE  i.Result = 'Valid' AND t.Status = 'Active';
END
GO
/* ===================================================================
   09_Procedures.sql
   usp_BookTickets, usp_CancelTicket, usp_ProcessRefund   Owner: Mubashra
   usp_ValidateTicket                                      Owner: Amna
   Call them from C# WITHOUT starting your own transaction: each procedure
   opens, commits or rolls back its own transaction.
   Error numbers: 50010-50019 booking, 50020-50029 validation,
                  50030-50039 cancellation, 50040-50049 refunds.
   =================================================================== */
USE SmartTicketingDB;
GO

/* -------------------------------------------------------------------
   usp_BookTickets : check capacity -> save booking -> create tickets (one transaction)
   @UnitPrice is calculated in C# (Ticket.CalculatePrice()).
   Returns the new tickets (TicketID, TicketCode, Status) and @BookingID.
   ------------------------------------------------------------------- */
CREATE PROCEDURE usp_BookTickets
    @CustomerID   INT,
    @TicketTypeID INT,
    @Quantity     INT,
    @UnitPrice    DECIMAL(10,2),
    @BookingID    INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;    -- two customers cannot buy the last seat

    BEGIN TRY
        IF @Quantity NOT BETWEEN 1 AND 6
            THROW 50010, 'Quantity must be between 1 and 6.', 1;
        IF @UnitPrice < 0
            THROW 50010, 'Unit price cannot be negative.', 1;

        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM Users u JOIN Roles r ON r.RoleID = u.RoleID
                       WHERE u.UserID = @CustomerID AND r.RoleName = 'Customer' AND u.IsActive = 1)
            THROW 50011, 'Only an active customer can book tickets.', 1;

        DECLARE @EventID INT, @Capacity INT, @EventStatus NVARCHAR(20), @CompanyStatus NVARCHAR(20);

        SELECT @EventID = e.EventID, @Capacity = tt.Capacity,
               @EventStatus = e.Status, @CompanyStatus = c.Status
        FROM TicketTypes tt
        JOIN Events e    ON e.EventID   = tt.EventID
        JOIN Venues v    ON v.VenueID   = e.VenueID
        JOIN Companies c ON c.CompanyID = v.CompanyID
        WHERE tt.TicketTypeID = @TicketTypeID;

        IF @EventID IS NULL
            THROW 50012, 'Ticket type not found.', 1;
        IF @EventStatus NOT IN ('Upcoming', 'Active') OR @CompanyStatus <> 'Approved'
            THROW 50013, 'This event is not open for booking.', 1;

        -- capacity check: Active and Used tickets are "sold"
        DECLARE @Sold INT =
            (SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
             WHERE b.TicketTypeID = @TicketTypeID AND t.Status IN ('Active', 'Used'));
        IF @Sold + @Quantity > @Capacity
            THROW 50014, 'Not enough tickets left for this ticket type.', 1;

        -- limit: a customer may hold at most 6 tickets per event
        DECLARE @Mine INT =
            (SELECT COUNT(*) FROM Tickets t
             JOIN Bookings b     ON b.BookingID     = t.BookingID
             JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
             WHERE b.CustomerID = @CustomerID AND tt.EventID = @EventID AND t.Status IN ('Active', 'Used'));
        IF @Mine + @Quantity > 6
            THROW 50015, 'You can hold at most 6 tickets for one event.', 1;

        INSERT INTO Bookings (CustomerID, TicketTypeID, Quantity, UnitPrice)
        VALUES (@CustomerID, @TicketTypeID, @Quantity, @UnitPrice);
        SET @BookingID = SCOPE_IDENTITY();

        DECLARE @i INT = 1;
        WHILE @i <= @Quantity
        BEGIN
            -- random, unguessable code: TKT- + 24 hex characters
            INSERT INTO Tickets (BookingID, TicketCode)
            VALUES (@BookingID, 'TKT-' + CONVERT(VARCHAR(24), CRYPT_GEN_RANDOM(12), 2));
            SET @i += 1;
        END

        COMMIT TRANSACTION;

        SELECT TicketID, TicketCode, Status FROM Tickets WHERE BookingID = @BookingID;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* -------------------------------------------------------------------
   usp_ValidateTicket : check code, event and status, then record the scan.
   Returns one row: Result, Reason, TicketID
   Result = Valid | Invalid | Already Used | Wrong Event | Cancelled
   A ticket is accepted from 2 hours before the event starts until it ends.
   ------------------------------------------------------------------- */
CREATE PROCEDURE usp_ValidateTicket
    @TicketCode VARCHAR(60),
    @EventID    INT,
    @CheckerID  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        -- the checker must be active and work for the company that owns this event
        DECLARE @EventCompany INT =
            (SELECT v.CompanyID FROM Events e JOIN Venues v ON v.VenueID = e.VenueID WHERE e.EventID = @EventID);
        IF @EventCompany IS NULL
            THROW 50020, 'Event not found.', 1;
        IF NOT EXISTS (SELECT 1 FROM Users u JOIN Roles r ON r.RoleID = u.RoleID
                       WHERE u.UserID = @CheckerID AND r.RoleName = 'Ticket Checker'
                         AND u.IsActive = 1 AND u.CompanyID = @EventCompany)
            THROW 50021, 'This user is not a ticket checker of the event company.', 1;

        DECLARE @TicketID INT, @TStatus NVARCHAR(20), @TEvent INT, @Start DATETIME, @End DATETIME;

        SELECT @TicketID = t.TicketID, @TStatus = t.Status, @TEvent = e.EventID,
               @Start = e.StartTime, @End = e.EndTime
        FROM Tickets t WITH (UPDLOCK, HOLDLOCK)          -- two checkers cannot accept the same ticket together
        JOIN Bookings b     ON b.BookingID     = t.BookingID
        JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
        JOIN Events e       ON e.EventID       = tt.EventID
        WHERE t.TicketCode = @TicketCode;

        DECLARE @Result NVARCHAR(20), @Reason NVARCHAR(100);

        IF @TicketID IS NULL
            SELECT @Result = 'Invalid',      @Reason = 'Ticket not found';
        ELSE IF @TEvent <> @EventID
            SELECT @Result = 'Wrong Event',  @Reason = 'Ticket is for a different event';
        ELSE IF @TStatus = 'Cancelled'
            SELECT @Result = 'Cancelled',    @Reason = 'Ticket was cancelled';
        ELSE IF @TStatus = 'Used'
            SELECT @Result = 'Already Used', @Reason = 'Ticket was already scanned';
        ELSE IF GETDATE() < DATEADD(HOUR, -2, @Start) OR GETDATE() > @End
            SELECT @Result = 'Invalid',      @Reason = 'Outside the entry time (2 hours before start until end)';
        ELSE
            SELECT @Result = 'Valid',        @Reason = 'Entry allowed';

        INSERT INTO EntryScans (TicketID, TicketCode, EventID, CheckerID, Result, Reason)
        VALUES (@TicketID, @TicketCode, @EventID, @CheckerID, @Result, @Reason);   -- trigger marks Used

        COMMIT TRANSACTION;

        SELECT @Result AS Result, @Reason AS Reason, @TicketID AS TicketID;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* -------------------------------------------------------------------
   usp_CancelTicket : 24-hour rule, cancel the ticket, create a Pending refund.
   Capacity is released automatically (cancelled tickets are not counted as sold).
   ------------------------------------------------------------------- */
CREATE PROCEDURE usp_CancelTicket
    @TicketID   INT,
    @CustomerID INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @BookingID INT, @Status NVARCHAR(20), @Unit DECIMAL(10,2), @Start DATETIME;

        SELECT @BookingID = b.BookingID, @Status = t.Status, @Unit = b.UnitPrice, @Start = e.StartTime
        FROM Tickets t WITH (UPDLOCK)
        JOIN Bookings b     ON b.BookingID     = t.BookingID
        JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
        JOIN Events e       ON e.EventID       = tt.EventID
        WHERE t.TicketID = @TicketID AND b.CustomerID = @CustomerID;

        IF @BookingID IS NULL
            THROW 50030, 'Ticket not found for this customer.', 1;
        IF @Status <> 'Active'
            THROW 50031, 'Only an Active ticket can be cancelled.', 1;
        IF GETDATE() > DATEADD(HOUR, -24, @Start)
            THROW 50032, 'A ticket can be cancelled only up to 24 hours before the event.', 1;

        UPDATE Tickets SET Status = 'Cancelled' WHERE TicketID = @TicketID;
        INSERT INTO Refunds (TicketID, Amount, Status) VALUES (@TicketID, @Unit, 'Pending');
        UPDATE Bookings SET PaymentStatus = 'Refund Pending' WHERE BookingID = @BookingID;

        COMMIT TRANSACTION;

        SELECT RefundID, TicketID, Amount, Status FROM Refunds WHERE TicketID = @TicketID;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* -------------------------------------------------------------------
   usp_ProcessRefund : the company manager marks a Pending refund as Processed
   (no real money moves).
   ------------------------------------------------------------------- */
CREATE PROCEDURE usp_ProcessRefund
    @RefundID  INT,
    @ManagerID INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @RStatus NVARCHAR(20), @BookingID INT, @EventCompany INT;

        SELECT @RStatus = r.Status, @BookingID = b.BookingID, @EventCompany = v.CompanyID
        FROM Refunds r WITH (UPDLOCK)
        JOIN Tickets t      ON t.TicketID      = r.TicketID
        JOIN Bookings b     ON b.BookingID     = t.BookingID
        JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
        JOIN Events e       ON e.EventID       = tt.EventID
        JOIN Venues v       ON v.VenueID       = e.VenueID
        WHERE r.RefundID = @RefundID;

        IF @RStatus IS NULL
            THROW 50040, 'Refund not found.', 1;
        IF @RStatus <> 'Pending'
            THROW 50041, 'This refund is already processed.', 1;
        IF NOT EXISTS (SELECT 1 FROM Users u JOIN Roles ro ON ro.RoleID = u.RoleID
                       WHERE u.UserID = @ManagerID AND ro.RoleName = 'Company Manager'
                         AND u.IsActive = 1 AND u.CompanyID = @EventCompany)
            THROW 50042, 'Only a manager of the event company can process this refund.', 1;

        UPDATE Refunds
        SET Status = 'Processed', ProcessedAt = GETDATE(), ProcessedBy = @ManagerID
        WHERE RefundID = @RefundID;

        UPDATE Bookings
        SET PaymentStatus =
            CASE
              WHEN EXISTS (SELECT 1 FROM Refunds r JOIN Tickets t ON t.TicketID = r.TicketID
                           WHERE t.BookingID = @BookingID AND r.Status = 'Pending') THEN 'Refund Pending'
              WHEN NOT EXISTS (SELECT 1 FROM Tickets t
                               WHERE t.BookingID = @BookingID AND t.Status <> 'Cancelled') THEN 'Refunded'
              ELSE 'Paid'
            END
        WHERE BookingID = @BookingID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
/* ===================================================================
   10_Views_Reports.sql  Owner: Sumaiya      (Module 9 + booking history)
   =================================================================== */
USE SmartTicketingDB;
GO

-- seats left per ticket type  (sold = Active + Used tickets)
CREATE VIEW vw_TicketAvailability
AS
SELECT  tt.TicketTypeID, tt.EventID, tt.TierName, tt.Price, tt.Capacity,
        COUNT(t.TicketID)                AS Sold,
        tt.Capacity - COUNT(t.TicketID)  AS Available
FROM    TicketTypes tt
LEFT JOIN Bookings b ON b.TicketTypeID = tt.TicketTypeID
LEFT JOIN Tickets  t ON t.BookingID    = b.BookingID AND t.Status IN ('Active', 'Used')
GROUP BY tt.TicketTypeID, tt.EventID, tt.TierName, tt.Price, tt.Capacity;
GO

-- sales of every event (company dashboard: filter WHERE CompanyID = ...)
CREATE VIEW vw_EventSales
AS
SELECT  e.EventID, e.Title, e.Status AS EventStatus, c.CompanyID, c.CompanyName,
        SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN 1 ELSE 0 END)           AS TicketsSold,
        SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN b.UnitPrice ELSE 0 END) AS Revenue,
        SUM(CASE WHEN t.Status = 'Cancelled' THEN 1 ELSE 0 END)                   AS TicketsCancelled
FROM    Events e
JOIN    Venues v    ON v.VenueID   = e.VenueID
JOIN    Companies c ON c.CompanyID = v.CompanyID
LEFT JOIN TicketTypes tt ON tt.EventID      = e.EventID
LEFT JOIN Bookings b     ON b.TicketTypeID  = tt.TicketTypeID
LEFT JOIN Tickets t      ON t.BookingID     = b.BookingID
GROUP BY e.EventID, e.Title, e.Status, c.CompanyID, c.CompanyName;
GO

-- company-wise totals (Admin dashboard)
CREATE VIEW vw_CompanySales
AS
SELECT  c.CompanyID, c.CompanyName, c.Status AS CompanyStatus,
        COUNT(es.EventID)                   AS TotalEvents,
        ISNULL(SUM(es.TicketsSold), 0)      AS TicketsSold,
        ISNULL(SUM(es.Revenue), 0)          AS Revenue,
        ISNULL(SUM(es.TicketsCancelled), 0) AS TicketsCancelled
FROM    Companies c
LEFT JOIN vw_EventSales es ON es.CompanyID = c.CompanyID
GROUP BY c.CompanyID, c.CompanyName, c.Status;
GO

-- platform-wide numbers (Admin dashboard, one row)
CREATE VIEW vw_PlatformTotals
AS
SELECT  (SELECT COUNT(*) FROM Users)     AS TotalUsers,
        (SELECT COUNT(*) FROM Companies) AS TotalCompanies,
        (SELECT COUNT(*) FROM Events)    AS TotalEvents,
        (SELECT ISNULL(SUM(TicketsSold), 0)      FROM vw_EventSales) AS TicketsSold,
        (SELECT ISNULL(SUM(Revenue), 0)          FROM vw_EventSales) AS Revenue,
        (SELECT ISNULL(SUM(TicketsCancelled), 0) FROM vw_EventSales) AS TicketsCancelled;
GO

-- booking history of a customer (filter WHERE CustomerID = ...)
CREATE VIEW vw_BookingHistory
AS
SELECT  b.BookingID, b.CustomerID, e.EventID, e.Title AS EventTitle, e.StartTime,
        c.CompanyName, tt.TierName, b.Quantity, b.UnitPrice, b.TotalAmount,
        b.PaymentStatus, b.BookingDate
FROM    Bookings b
JOIN    TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
JOIN    Events e       ON e.EventID       = tt.EventID
JOIN    Venues v       ON v.VenueID       = e.VenueID
JOIN    Companies c    ON c.CompanyID     = v.CompanyID;
GO
/* ===================================================================
   11_SeedData.sql       Owner: Mubashra
   Sample data: 3 companies (2 approved, 1 pending), 8 users, 5 venues,
   8 events, ticket types, bookings and tickets.
   Dates are relative to today, so the data never goes stale.

   TEST LOGINS (password is salted + hashed, see 03_Users.sql)
     admin@ticketing.pk        / Admin@123      Admin
     manager1@lahoresports.pk  / Manager@123    Company Manager  (Lahore Sports Events)
     checker1@lahoresports.pk  / Checker@123    Ticket Checker   (Lahore Sports Events)
     manager2@heritagearts.pk  / Manager@123    Company Manager  (Heritage Arts Productions)
     checker2@heritagearts.pk  / Checker@123    Ticket Checker   (Heritage Arts Productions)
     manager3@newwave.pk       / Manager@123    Company Manager  (New Wave Events - still Pending)
     ali@example.com           / Customer@123   Customer
     sara@example.com          / Customer@123   Customer
   Ticket codes to test the checker on event 5 (live now): TKT-SEED-0006, TKT-SEED-0007
   =================================================================== */
USE SmartTicketingDB;
GO

-- Companies (IDs 1..3)
INSERT INTO Companies (CompanyName, RegistrationNo, Email, Phone, Status) VALUES
('Lahore Sports Events',      'LHR-2024-001', 'info@lahoresports.pk', '04235001001', 'Approved'),
('Heritage Arts Productions', 'LHR-2024-002', 'info@heritagearts.pk', '04235002002', 'Approved'),
('New Wave Events',           'LHR-2026-003', 'info@newwave.pk',      '04235003003', 'Pending');
GO

-- Users (IDs 1..8). Hash = SHA-256(salt + password), uppercase hex.
-- Plain text is a VARCHAR literal on purpose (same bytes as C# UTF-8 for ASCII).
INSERT INTO Users (RoleID, CompanyID, FullName, Email, PasswordSalt, PasswordHash, Phone)
SELECT v.RoleID, v.CompanyID, v.FullName, v.Email, v.Salt,
       CONVERT(CHAR(64), HASHBYTES('SHA2_256', v.Salt + v.Pwd), 2), v.Phone
FROM (VALUES
(1, NULL, 'Ayesha Admin', 'admin@ticketing.pk', 'b8ff7e0613f27c6af9058d5220db4213', 'Admin@123', '03001234567'),
(2, 1, 'Bilal Manager', 'manager1@lahoresports.pk', '4e7ee20b9dd3dfe235792b12704b9661', 'Manager@123', '03011234567'),
(3, 1, 'Usman Checker', 'checker1@lahoresports.pk', '5b134f42e7077a4f5b8dc341a0ae722e', 'Checker@123', '03021234567'),
(2, 2, 'Nida Manager', 'manager2@heritagearts.pk', 'dc2d391b6806b7ceb1263c616cbf7670', 'Manager@123', '03031234567'),
(3, 2, 'Hassan Checker', 'checker2@heritagearts.pk', 'cf7a370c2a1b21f7354814cfab09454d', 'Checker@123', '03041234567'),
(2, 3, 'Farhan Manager', 'manager3@newwave.pk', 'fcd6f13fd1a359ec0e2b0933e1216c65', 'Manager@123', '03051234567'),
(4, NULL, 'Ali Raza', 'ali@example.com', 'b6b0b23e98f83190ea4722236919e987', 'Customer@123', '03211234567'),
(4, NULL, 'Sara Ahmed', 'sara@example.com', '95ca4564f3aee5dab293ece86bacf886', 'Customer@123', '03331234567')
) AS v (RoleID, CompanyID, FullName, Email, Salt, Pwd, Phone);
GO

-- Categories (IDs 1..5)
INSERT INTO Categories (CategoryName) VALUES
('Sports'), ('Concert'), ('Exhibition'), ('Family and Park'), ('Cinema');
GO

-- Venues (IDs 1..5)
INSERT INTO Venues (CompanyID, VenueName, VenueType, City, Capacity) VALUES
(1, 'Gaddafi Stadium',   'Stadium',      'Lahore', 34000),
(1, 'Expo Centre Hall',  'Concert Hall', 'Lahore',  5000),
(2, 'Lahore Museum',     'Museum',       'Lahore',  1500),
(2, 'Jilani Park',       'Park',         'Lahore',  8000),
(2, 'Grand Cinema',      'Cinema',       'Lahore',   400);
GO

-- Events (IDs 1..8)
DECLARE @Today DATETIME = CAST(CAST(GETDATE() AS DATE) AS DATETIME);

INSERT INTO Events (VenueID, CategoryID, Title, Description, StartTime, EndTime, Status) VALUES
(1, 1, 'Super Cricket Match',        'T20 league match under floodlights.',        DATEADD(HOUR, 19, @Today + 7),  DATEADD(HOUR, 23, @Today + 7),  'Upcoming'),
(2, 2, 'Sufi Night Live',            'An evening of live Sufi music.',             DATEADD(HOUR, 20, @Today + 14), DATEADD(HOUR, 23, @Today + 14), 'Upcoming'),
(3, 3, 'Heritage Artifacts Exhibit', 'Special exhibition of Mughal-era artifacts.', DATEADD(HOUR, 9,  @Today + 3),  DATEADD(HOUR, 17, @Today + 3),  'Upcoming'),
(4, 4, 'Spring Family Festival',     'Food stalls, rides and games.',              DATEADD(HOUR, 10, @Today + 10), DATEADD(HOUR, 20, @Today + 10), 'Upcoming'),
(1, 1, 'Live Gate Test Match',       'Running now - use it to test the checker.',  DATEADD(HOUR, -1, GETDATE()),   DATEADD(HOUR, 4, GETDATE()),    'Active'),
(1, 1, 'Winter Cup Final',           'Final of the winter cricket cup.',           DATEADD(HOUR, 19, @Today - 20), DATEADD(HOUR, 23, @Today - 20), 'Completed'),
(2, 2, 'Open Air Concert',           'Used to test event cancellation.',           DATEADD(HOUR, 21, @Today + 5),  DATEADD(HOUR, 23, @Today + 5),  'Upcoming'),
(5, 5, 'Film Premiere Night',        'Premiere screening with the cast.',          DATEADD(HOUR, 20, @Today + 6),  DATEADD(HOUR, 23, @Today + 6),  'Upcoming');
GO

-- Ticket types (IDs 1..18)  Event, Tier, Price (PKR), Capacity
INSERT INTO TicketTypes (EventID, TierName, Price, Capacity) VALUES
(1, 'VIP',      8000,  200),   --  1
(1, 'Standard', 3000, 1000),   --  2
(1, 'General',  1000, 3000),   --  3
(2, 'VIP',     10000,  150),   --  4
(2, 'Standard', 5000,  800),   --  5
(2, 'General',  2000, 2000),   --  6
(3, 'Standard',  800,  300),   --  7
(3, 'General',   300,  800),   --  8
(4, 'Standard', 1500, 1000),   --  9
(4, 'General',   500, 3000),   -- 10
(5, 'VIP',      6000,  100),   -- 11
(5, 'Standard', 2500,  500),   -- 12
(5, 'General',  1000, 1500),   -- 13
(6, 'Standard', 2000,  500),   -- 14
(7, 'Standard', 3500,  600),   -- 15
(7, 'General',  1500, 1200),   -- 16
(8, 'Standard', 1200,  300),   -- 17
(8, 'General',   800,  100);   -- 18
GO

-- Bookings (IDs 1..5). UnitPrice follows the C# rules: VIP +10%, General -5% for 5 or more.
INSERT INTO Bookings (CustomerID, TicketTypeID, Quantity, UnitPrice) VALUES
(7,  1, 2, 8800),    -- 1: Ali  - 2 VIP (8000 + 10%)           Super Cricket Match
(8,  5, 3, 5000),    -- 2: Sara - 3 Standard                   Sufi Night Live
(7, 13, 2, 1000),    -- 3: Ali  - 2 General                    Live Gate Test Match
(8, 15, 2, 3500),    -- 4: Sara - 2 Standard                   Open Air Concert
(7, 14, 1, 2000);    -- 5: Ali  - 1 Standard                   Winter Cup Final (past)
GO

-- Tickets (fixed codes so you can test; real bookings get random codes from usp_BookTickets)
INSERT INTO Tickets (BookingID, TicketCode) VALUES
(1, 'TKT-SEED-0001'), (1, 'TKT-SEED-0002'),
(2, 'TKT-SEED-0003'), (2, 'TKT-SEED-0004'), (2, 'TKT-SEED-0005'),
(3, 'TKT-SEED-0006'), (3, 'TKT-SEED-0007'),
(4, 'TKT-SEED-0008'), (4, 'TKT-SEED-0009'),
(5, 'TKT-SEED-0010');
GO

-- Past entry for the old event (the trigger marks that ticket as Used) and one fake code
INSERT INTO EntryScans (TicketID, TicketCode, EventID, CheckerID, Result, Reason)
SELECT TicketID, TicketCode, 6, 3, 'Valid', 'Entry allowed' FROM Tickets WHERE TicketCode = 'TKT-SEED-0010';

INSERT INTO EntryScans (TicketID, TicketCode, EventID, CheckerID, Result, Reason)
VALUES (NULL, 'FAKE-CODE-123', 5, 3, 'Invalid', 'Ticket not found');
GO
