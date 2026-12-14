/* ===================================================================
   13_Changes.sql    Owner: Mubashra
   New rules asked by ma'am. RUN ONCE on the existing SmartTicketingDB.
     1. Commission (10-20 percent, different rate per event type)
     2. Customer cancellation policy (refund percent by hours left)
     3. Delayed / rescheduled events (keep ticket or ask refund)
   Error numbers used here: 50060-50069 (reschedule and reschedule refund).
   =================================================================== */
USE SmartTicketingDB;
GO

/* ---------- 1. COMMISSION ---------- */
CREATE TABLE CommissionRates (
    CommissionID  INT IDENTITY(1,1) CONSTRAINT PK_CommissionRates PRIMARY KEY,
    CategoryID    INT           NULL CONSTRAINT FK_CommissionRates_Categories REFERENCES Categories(CategoryID),
    RatePercent   DECIMAL(5,2)  NOT NULL
                  CONSTRAINT CK_CommissionRates_Rate CHECK (RatePercent BETWEEN 10 AND 20),
    CONSTRAINT UQ_CommissionRates_Category UNIQUE (CategoryID)      -- one rate per category, and only ONE default row (CategoryID NULL)
);
GO
INSERT INTO CommissionRates (CategoryID, RatePercent) VALUES (NULL, 10);                       -- default for any category without its own rate
INSERT INTO CommissionRates (CategoryID, RatePercent)
SELECT CategoryID,
       CASE CategoryName WHEN 'Sports' THEN 12 WHEN 'Concert' THEN 15 WHEN 'Cinema' THEN 20 ELSE 10 END
FROM Categories;
GO

ALTER TABLE Bookings ADD
    CommissionRate    DECIMAL(5,2)  NOT NULL CONSTRAINT DF_Bookings_CRate DEFAULT 0
                      CONSTRAINT CK_Bookings_CRate CHECK (CommissionRate BETWEEN 0 AND 20),
    CommissionAmount  DECIMAL(10,2) NOT NULL CONSTRAINT DF_Bookings_CAmt  DEFAULT 0,
    OrganizerAmount   DECIMAL(10,2) NOT NULL CONSTRAINT DF_Bookings_OAmt  DEFAULT 0;
GO

-- fill the old bookings too (the rate that applies today)
UPDATE b
SET    CommissionRate   = x.Rate,
       CommissionAmount = ROUND(b.UnitPrice * b.Quantity * x.Rate / 100, 2),
       OrganizerAmount  = b.UnitPrice * b.Quantity - ROUND(b.UnitPrice * b.Quantity * x.Rate / 100, 2)
FROM   Bookings b
JOIN   TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
JOIN   Events e       ON e.EventID       = tt.EventID
CROSS APPLY (SELECT COALESCE((SELECT RatePercent FROM CommissionRates cr WHERE cr.CategoryID = e.CategoryID),
                             (SELECT RatePercent FROM CommissionRates WHERE CategoryID IS NULL),
                             10) AS Rate) x;
GO

/* ---------- 2. CUSTOMER CANCELLATION POLICY ---------- */
CREATE TABLE CancellationPolicy (
    PolicyID        INT IDENTITY(1,1) CONSTRAINT PK_CancellationPolicy PRIMARY KEY,
    MinHoursBefore  INT           NOT NULL CONSTRAINT UQ_CancelPolicy_Hours UNIQUE,
    RefundPercent   DECIMAL(5,2)  NOT NULL CONSTRAINT CK_CancelPolicy_Percent CHECK (RefundPercent BETWEEN 0 AND 100)
);
GO
-- 72 hours or more before start = 100 percent, 24 to 72 hours = 50 percent, less than 24 hours = not allowed
INSERT INTO CancellationPolicy (MinHoursBefore, RefundPercent) VALUES (72, 100), (24, 50);
GO

ALTER TABLE Refunds ADD
    Reason         NVARCHAR(30)  NOT NULL CONSTRAINT DF_Refunds_Reason DEFAULT 'Event Cancelled'
                   CONSTRAINT CK_Refunds_Reason CHECK (Reason IN ('Event Cancelled', 'Customer Cancelled', 'Event Rescheduled')),
    PenaltyAmount  DECIMAL(10,2) NOT NULL CONSTRAINT DF_Refunds_Penalty DEFAULT 0;
GO

-- refund percent for a start time; NULL means "too late, cancellation not allowed"
CREATE FUNCTION fn_CancelRefundPercent (@Start DATETIME)
RETURNS DECIMAL(5,2)
AS
BEGIN
    DECLARE @Minutes INT = DATEDIFF(MINUTE, GETDATE(), @Start);
    RETURN (SELECT TOP 1 RefundPercent FROM CancellationPolicy
            WHERE MinHoursBefore * 60 <= @Minutes
            ORDER BY MinHoursBefore DESC);
END
GO

/* ---------- 3. RESCHEDULED EVENTS ---------- */
ALTER TABLE Events DROP CONSTRAINT CK_Events_Status;
ALTER TABLE Events ADD CONSTRAINT CK_Events_Status
    CHECK (Status IN ('Upcoming', 'Active', 'Completed', 'Cancelled', 'Rescheduled'));
GO

CREATE TABLE EventChanges (
    ChangeID          INT IDENTITY(1,1) CONSTRAINT PK_EventChanges PRIMARY KEY,
    EventID           INT           NOT NULL CONSTRAINT FK_EventChanges_Events REFERENCES Events(EventID),
    OldStart          DATETIME      NOT NULL,
    OldEnd            DATETIME      NOT NULL,
    NewStart          DATETIME      NOT NULL,
    NewEnd            DATETIME      NOT NULL,
    Reason            NVARCHAR(200) NULL,
    ChangedBy         INT           NOT NULL CONSTRAINT FK_EventChanges_Users REFERENCES Users(UserID),
    ChangedAt         DATETIME      NOT NULL CONSTRAINT DF_EventChanges_At DEFAULT GETDATE(),
    ResponseDeadline  DATETIME      NOT NULL,         -- customers can ask for a refund until this time
    CONSTRAINT CK_EventChanges_Times CHECK (NewEnd > NewStart)
);
GO
CREATE INDEX IX_EventChanges_Event ON EventChanges (EventID, ChangeID);
GO

/* ===================================================================
   PROCEDURES (ALTER = new version of the old ones)
   =================================================================== */

/* ---- usp_BookTickets: same as before + commission, and Rescheduled events are open ---- */
ALTER PROCEDURE usp_BookTickets
    @CustomerID   INT,
    @TicketTypeID INT,
    @Quantity     INT,
    @UnitPrice    DECIMAL(10,2),
    @BookingID    INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

    BEGIN TRY
        IF @Quantity NOT BETWEEN 1 AND 6
            THROW 50010, 'Quantity must be between 1 and 6.', 1;
        IF @UnitPrice < 0
            THROW 50010, 'Unit price cannot be negative.', 1;

        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM Users u JOIN Roles r ON r.RoleID = u.RoleID
                       WHERE u.UserID = @CustomerID AND r.RoleName = 'Customer' AND u.IsActive = 1)
            THROW 50011, 'Only an active customer can book tickets.', 1;

        DECLARE @EventID INT, @CategoryID INT, @Capacity INT, @EventStatus NVARCHAR(20), @CompanyStatus NVARCHAR(20);

        SELECT @EventID = e.EventID, @CategoryID = e.CategoryID, @Capacity = tt.Capacity,
               @EventStatus = e.Status, @CompanyStatus = c.Status
        FROM TicketTypes tt
        JOIN Events e    ON e.EventID   = tt.EventID
        JOIN Venues v    ON v.VenueID   = e.VenueID
        JOIN Companies c ON c.CompanyID = v.CompanyID
        WHERE tt.TicketTypeID = @TicketTypeID;

        IF @EventID IS NULL
            THROW 50012, 'Ticket type not found.', 1;
        IF @EventStatus NOT IN ('Upcoming', 'Active', 'Rescheduled') OR @CompanyStatus <> 'Approved'
            THROW 50013, 'This event is not open for booking.', 1;

        DECLARE @Sold INT =
            (SELECT COUNT(*) FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
             WHERE b.TicketTypeID = @TicketTypeID AND t.Status IN ('Active', 'Used'));
        IF @Sold + @Quantity > @Capacity
            THROW 50014, 'Not enough tickets left for this ticket type.', 1;

        DECLARE @Mine INT =
            (SELECT COUNT(*) FROM Tickets t
             JOIN Bookings b     ON b.BookingID     = t.BookingID
             JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
             WHERE b.CustomerID = @CustomerID AND tt.EventID = @EventID AND t.Status IN ('Active', 'Used'));
        IF @Mine + @Quantity > 6
            THROW 50015, 'You can hold at most 6 tickets for one event.', 1;

        -- commission: rate of the event type, else the default rate, else 10 percent
        DECLARE @Rate DECIMAL(5,2) =
            COALESCE((SELECT RatePercent FROM CommissionRates WHERE CategoryID = @CategoryID),
                     (SELECT RatePercent FROM CommissionRates WHERE CategoryID IS NULL),
                     10);
        DECLARE @Total DECIMAL(10,2) = @UnitPrice * @Quantity;
        DECLARE @Comm  DECIMAL(10,2) = ROUND(@Total * @Rate / 100, 2);

        INSERT INTO Bookings (CustomerID, TicketTypeID, Quantity, UnitPrice, CommissionRate, CommissionAmount, OrganizerAmount)
        VALUES (@CustomerID, @TicketTypeID, @Quantity, @UnitPrice, @Rate, @Comm, @Total - @Comm);
        SET @BookingID = SCOPE_IDENTITY();

        DECLARE @i INT = 1;
        WHILE @i <= @Quantity
        BEGIN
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

/* ---- usp_CancelTicket: refund percent from CancellationPolicy.
        Old columns stay in the same order; RefundPercent and PenaltyAmount are added at the end. ---- */
ALTER PROCEDURE usp_CancelTicket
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

        DECLARE @Percent DECIMAL(5,2) = dbo.fn_CancelRefundPercent(@Start);
        IF @Percent IS NULL
            THROW 50032, 'A ticket can be cancelled only up to 24 hours before the event.', 1;

        DECLARE @Refund  DECIMAL(10,2) = ROUND(@Unit * @Percent / 100, 2);
        DECLARE @Penalty DECIMAL(10,2) = @Unit - @Refund;

        UPDATE Tickets SET Status = 'Cancelled' WHERE TicketID = @TicketID;
        INSERT INTO Refunds (TicketID, Amount, Status, Reason, PenaltyAmount)
        VALUES (@TicketID, @Refund, 'Pending', 'Customer Cancelled', @Penalty);
        UPDATE Bookings SET PaymentStatus = 'Refund Pending' WHERE BookingID = @BookingID;

        COMMIT TRANSACTION;

        SELECT RefundID, TicketID, Amount, Status, @Percent AS RefundPercent, PenaltyAmount
        FROM Refunds WHERE TicketID = @TicketID;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* ---- usp_CancelPreview: tells the customer what he would get BEFORE he confirms ---- */
CREATE PROCEDURE usp_CancelPreview
    @TicketID   INT,
    @CustomerID INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Unit DECIMAL(10,2), @Start DATETIME, @Status NVARCHAR(20);

    SELECT @Unit = b.UnitPrice, @Start = e.StartTime, @Status = t.Status
    FROM Tickets t
    JOIN Bookings b     ON b.BookingID     = t.BookingID
    JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
    JOIN Events e       ON e.EventID       = tt.EventID
    WHERE t.TicketID = @TicketID AND b.CustomerID = @CustomerID;

    IF @Unit IS NULL
        THROW 50030, 'Ticket not found for this customer.', 1;

    DECLARE @Percent DECIMAL(5,2) = dbo.fn_CancelRefundPercent(@Start);
    SELECT CAST(CASE WHEN @Status = 'Active' AND @Percent IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS CanCancel,
           ISNULL(@Percent, 0)                          AS RefundPercent,
           ROUND(@Unit * ISNULL(@Percent, 0) / 100, 2)  AS RefundAmount,
           @Unit - ROUND(@Unit * ISNULL(@Percent, 0) / 100, 2) AS PenaltyAmount;
END
GO

/* ---- usp_RescheduleEvent: the company manager changes the time of his event ---- */
CREATE PROCEDURE usp_RescheduleEvent
    @EventID   INT,
    @ManagerID INT,
    @NewStart  DATETIME,
    @NewEnd    DATETIME,
    @Reason    NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @Status NVARCHAR(20), @OldStart DATETIME, @OldEnd DATETIME, @Company INT;
        SELECT @Status = e.Status, @OldStart = e.StartTime, @OldEnd = e.EndTime, @Company = v.CompanyID
        FROM Events e WITH (UPDLOCK) JOIN Venues v ON v.VenueID = e.VenueID
        WHERE e.EventID = @EventID;

        IF @Status IS NULL
            THROW 50060, 'Event not found.', 1;
        IF NOT EXISTS (SELECT 1 FROM Users u JOIN Roles r ON r.RoleID = u.RoleID
                       WHERE u.UserID = @ManagerID AND r.RoleName = 'Company Manager'
                         AND u.IsActive = 1 AND u.CompanyID = @Company)
            THROW 50061, 'Only a manager of the event company can reschedule this event.', 1;
        IF @Status NOT IN ('Upcoming', 'Rescheduled')
            THROW 50062, 'Only an Upcoming or Rescheduled event can be rescheduled.', 1;
        IF @NewEnd <= @NewStart OR @NewStart <= GETDATE()
            THROW 50063, 'The new time must be in the future and the end must be after the start.', 1;
        IF @NewStart = @OldStart AND @NewEnd = @OldEnd
            THROW 50063, 'The new time is the same as the old time.', 1;

        -- customers get 48 hours to decide, but never later than 1 hour before the new start
        DECLARE @Deadline DATETIME =
            CASE WHEN DATEADD(HOUR, 48, GETDATE()) < DATEADD(HOUR, -1, @NewStart)
                 THEN DATEADD(HOUR, 48, GETDATE())
                 ELSE DATEADD(HOUR, -1, @NewStart) END;

        INSERT INTO EventChanges (EventID, OldStart, OldEnd, NewStart, NewEnd, Reason, ChangedBy, ResponseDeadline)
        VALUES (@EventID, @OldStart, @OldEnd, @NewStart, @NewEnd, @Reason, @ManagerID, @Deadline);

        UPDATE Events SET StartTime = @NewStart, EndTime = @NewEnd, Status = 'Rescheduled' WHERE EventID = @EventID;

        COMMIT TRANSACTION;

        SELECT TOP 1 ChangeID, EventID, OldStart, NewStart, ResponseDeadline
        FROM EventChanges WHERE EventID = @EventID ORDER BY ChangeID DESC;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

/* ---- usp_RefundRescheduled: customer does not want the new time -> full refund.
        Keeping the ticket needs NO action: the same ticket works at the new time. ---- */
CREATE PROCEDURE usp_RefundRescheduled
    @TicketID   INT,
    @CustomerID INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @BookingID INT, @TStatus NVARCHAR(20), @Unit DECIMAL(10,2), @BookedAt DATETIME,
                @EventID INT, @EStatus NVARCHAR(20);

        SELECT @BookingID = b.BookingID, @TStatus = t.Status, @Unit = b.UnitPrice, @BookedAt = b.BookingDate,
               @EventID = e.EventID, @EStatus = e.Status
        FROM Tickets t WITH (UPDLOCK)
        JOIN Bookings b     ON b.BookingID     = t.BookingID
        JOIN TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
        JOIN Events e       ON e.EventID       = tt.EventID
        WHERE t.TicketID = @TicketID AND b.CustomerID = @CustomerID;

        IF @BookingID IS NULL
            THROW 50064, 'Ticket not found for this customer.', 1;
        IF @TStatus <> 'Active'
            THROW 50065, 'Only an Active ticket can be refunded.', 1;
        IF @EStatus <> 'Rescheduled'
            THROW 50066, 'This event was not rescheduled.', 1;

        DECLARE @ChangedAt DATETIME, @Deadline DATETIME;
        SELECT TOP 1 @ChangedAt = ChangedAt, @Deadline = ResponseDeadline
        FROM EventChanges WHERE EventID = @EventID ORDER BY ChangeID DESC;

        IF GETDATE() > @Deadline
            THROW 50067, 'The time to ask for a refund has ended. Your ticket stays valid for the new time.', 1;
        IF @BookedAt > @ChangedAt
            THROW 50068, 'You booked after the new time was announced, so this refund is not available.', 1;

        UPDATE Tickets SET Status = 'Cancelled' WHERE TicketID = @TicketID;
        INSERT INTO Refunds (TicketID, Amount, Status, Reason, PenaltyAmount)
        VALUES (@TicketID, @Unit, 'Pending', 'Event Rescheduled', 0);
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

/* ===================================================================
   VIEWS
   =================================================================== */

-- tickets the customer holds for an event that was moved (shows the new time and the refund deadline)
CREATE VIEW vw_RescheduleNotices
AS
SELECT  t.TicketID, t.TicketCode, b.CustomerID, e.EventID, e.Title,
        ec.OldStart, ec.NewStart, ec.NewEnd, ec.Reason, ec.ResponseDeadline,
        CAST(CASE WHEN GETDATE() <= ec.ResponseDeadline THEN 1 ELSE 0 END AS BIT) AS CanRefund
FROM    Tickets t
JOIN    Bookings b     ON b.BookingID     = t.BookingID
JOIN    TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
JOIN    Events e       ON e.EventID       = tt.EventID
JOIN    EventChanges ec ON ec.EventID = e.EventID
                       AND ec.ChangeID = (SELECT MAX(ChangeID) FROM EventChanges WHERE EventID = e.EventID)
WHERE   t.Status = 'Active' AND e.Status = 'Rescheduled' AND b.BookingDate <= ec.ChangedAt;
GO

-- sales + commission per event. New columns are added at the END, so old code keeps working.
-- Commission is charged on money the organizer keeps: sold tickets and cancellation penalties.
ALTER VIEW vw_EventSales
AS
SELECT  e.EventID, e.Title, e.Status AS EventStatus, c.CompanyID, c.CompanyName,
        SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN 1 ELSE 0 END)           AS TicketsSold,
        SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN b.UnitPrice ELSE 0 END) AS Revenue,
        SUM(CASE WHEN t.Status = 'Cancelled' THEN 1 ELSE 0 END)                   AS TicketsCancelled,
        ISNULL(SUM(r.PenaltyAmount), 0)                                           AS PenaltyIncome,
        ROUND(ISNULL(SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN b.UnitPrice * b.CommissionRate / 100.0 ELSE 0 END), 0)
            + ISNULL(SUM(r.PenaltyAmount * b.CommissionRate / 100.0), 0), 2)      AS Commission,
        ROUND(ISNULL(SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN b.UnitPrice ELSE 0 END), 0)
            + ISNULL(SUM(r.PenaltyAmount), 0)
            - ISNULL(SUM(CASE WHEN t.Status IN ('Active', 'Used') THEN b.UnitPrice * b.CommissionRate / 100.0 ELSE 0 END), 0)
            - ISNULL(SUM(r.PenaltyAmount * b.CommissionRate / 100.0), 0), 2)      AS NetPayout
FROM    Events e
JOIN    Venues v    ON v.VenueID   = e.VenueID
JOIN    Companies c ON c.CompanyID = v.CompanyID
LEFT JOIN TicketTypes tt ON tt.EventID      = e.EventID
LEFT JOIN Bookings b     ON b.TicketTypeID  = tt.TicketTypeID
LEFT JOIN Tickets t      ON t.BookingID     = b.BookingID
LEFT JOIN Refunds r      ON r.TicketID      = t.TicketID
GROUP BY e.EventID, e.Title, e.Status, c.CompanyID, c.CompanyName;
GO

ALTER VIEW vw_CompanySales
AS
SELECT  c.CompanyID, c.CompanyName, c.Status AS CompanyStatus,
        COUNT(es.EventID)                   AS TotalEvents,
        ISNULL(SUM(es.TicketsSold), 0)      AS TicketsSold,
        ISNULL(SUM(es.Revenue), 0)          AS Revenue,
        ISNULL(SUM(es.TicketsCancelled), 0) AS TicketsCancelled,
        ISNULL(SUM(es.Commission), 0)       AS Commission,
        ISNULL(SUM(es.NetPayout), 0)        AS NetPayout
FROM Companies c
LEFT JOIN vw_EventSales es ON es.CompanyID = c.CompanyID
GROUP BY c.CompanyID, c.CompanyName, c.Status;
GO

ALTER VIEW vw_PlatformTotals
AS
SELECT  (SELECT COUNT(*) FROM Users)     AS TotalUsers,
        (SELECT COUNT(*) FROM Companies) AS TotalCompanies,
        (SELECT COUNT(*) FROM Events)    AS TotalEvents,
        (SELECT ISNULL(SUM(TicketsSold), 0)      FROM vw_EventSales) AS TicketsSold,
        (SELECT ISNULL(SUM(Revenue), 0)          FROM vw_EventSales) AS Revenue,
        (SELECT ISNULL(SUM(TicketsCancelled), 0) FROM vw_EventSales) AS TicketsCancelled,
        (SELECT ISNULL(SUM(Commission), 0)       FROM vw_EventSales) AS PlatformCommission;
GO
