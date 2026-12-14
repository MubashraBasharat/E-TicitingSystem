/* ===================================================================
   12_Company_Reschedule_Refund_Commission.sql       Owner: Hamna (Company module)
   Adds, without touching any teammate's table, trigger or procedure:
     1. Events.Status = 'Rescheduled'
     2. EventChanges            history of every reschedule (with the reason)
     3. TicketTypes.RefundWindowDays / LateRefundPercent   refund rule per ticket type
     4. CommissionRates         platform commission per ticket type (+ vw_EventCommission)
     5. fn_RefundPercent        the refund percentage a ticket gets right now
     6. usp_RescheduleEvent     moves an event, marks it Rescheduled, records the change
   Safe to run more than once. Error numbers 50050-50059 belong to this module.
   READ 12b_Owner_Review_Rescheduled.sql: three teammate objects must accept 'Rescheduled'.
   =================================================================== */
USE SmartTicketingDB;
GO

/* ---- 1. new event status ---- */
IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = 'CK_Events_Status' AND parent_object_id = OBJECT_ID('dbo.Events')
             AND definition NOT LIKE '%Rescheduled%')
BEGIN
    ALTER TABLE dbo.Events DROP CONSTRAINT CK_Events_Status;
    ALTER TABLE dbo.Events ADD CONSTRAINT CK_Events_Status
        CHECK (Status IN ('Upcoming', 'Active', 'Rescheduled', 'Completed', 'Cancelled'));
END
GO

/* ---- 2. history of changes ---- */
IF OBJECT_ID('dbo.EventChanges', 'U') IS NULL
CREATE TABLE dbo.EventChanges (
    ChangeID      INT IDENTITY(1,1) CONSTRAINT PK_EventChanges PRIMARY KEY,
    EventID       INT           NOT NULL CONSTRAINT FK_EventChanges_Events    REFERENCES dbo.Events(EventID),
    OldStartTime  DATETIME      NOT NULL,
    OldEndTime    DATETIME      NOT NULL,
    NewStartTime  DATETIME      NOT NULL,
    NewEndTime    DATETIME      NOT NULL,
    OldVenueID    INT           NOT NULL CONSTRAINT FK_EventChanges_OldVenue  REFERENCES dbo.Venues(VenueID),
    NewVenueID    INT           NOT NULL CONSTRAINT FK_EventChanges_NewVenue  REFERENCES dbo.Venues(VenueID),
    Reason        NVARCHAR(200) NOT NULL,
    ChangedAt     DATETIME      NOT NULL CONSTRAINT DF_EventChanges_ChangedAt DEFAULT GETDATE(),
    CONSTRAINT CK_EventChanges_Times CHECK (NewEndTime > NewStartTime)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_EventChanges_Event')
    CREATE INDEX IX_EventChanges_Event ON dbo.EventChanges (EventID, ChangedAt DESC);
GO

/* ---- 3. refund rule per ticket type ----
   RefundWindowDays  : full refund until this many days before the event starts
   LateRefundPercent : percent of the price refunded after that, until the event starts
   (existing rows get 7 days / 50 percent) */
IF COL_LENGTH('dbo.TicketTypes', 'RefundWindowDays') IS NULL
    ALTER TABLE dbo.TicketTypes ADD RefundWindowDays INT NOT NULL
        CONSTRAINT DF_TicketTypes_RefundDays DEFAULT 7
        CONSTRAINT CK_TicketTypes_RefundDays CHECK (RefundWindowDays BETWEEN 0 AND 365);
GO
IF COL_LENGTH('dbo.TicketTypes', 'LateRefundPercent') IS NULL
    ALTER TABLE dbo.TicketTypes ADD LateRefundPercent INT NOT NULL
        CONSTRAINT DF_TicketTypes_LateRefund DEFAULT 50
        CONSTRAINT CK_TicketTypes_LateRefund CHECK (LateRefundPercent BETWEEN 0 AND 100);
GO

/* ---- 4. commission per ticket type (the platform keeps this percentage of each ticket) ---- */
IF OBJECT_ID('dbo.CommissionRates', 'U') IS NULL
CREATE TABLE dbo.CommissionRates (
    RateID             INT IDENTITY(1,1) CONSTRAINT PK_CommissionRates PRIMARY KEY,
    TierName           NVARCHAR(20)  NOT NULL
                       CONSTRAINT UQ_CommissionRates_Tier UNIQUE
                       CONSTRAINT CK_CommissionRates_Tier CHECK (TierName IN ('VIP', 'Standard', 'General')),
    CommissionPercent  DECIMAL(5,2)  NOT NULL
                       CONSTRAINT CK_CommissionRates_Percent CHECK (CommissionPercent BETWEEN 0 AND 100),
    UpdatedAt          DATETIME      NOT NULL CONSTRAINT DF_CommissionRates_Updated DEFAULT GETDATE()
);
GO
IF NOT EXISTS (SELECT 1 FROM dbo.CommissionRates)
    INSERT INTO dbo.CommissionRates (TierName, CommissionPercent)
    VALUES ('VIP', 12.00), ('Standard', 10.00), ('General', 8.00);
GO

-- sold tickets, gross sales, commission and the company's net, per ticket type (company dashboard)
CREATE OR ALTER VIEW dbo.vw_EventCommission
AS
SELECT  e.EventID, e.Title, tt.TicketTypeID, tt.TierName,
        ISNULL(cr.CommissionPercent, 0) AS CommissionPercent,
        SUM(CASE WHEN t.TicketID IS NOT NULL THEN 1 ELSE 0 END)                          AS TicketsSold,
        SUM(CASE WHEN t.TicketID IS NOT NULL THEN b.UnitPrice ELSE 0 END)                AS Gross,
        SUM(CASE WHEN t.TicketID IS NOT NULL
                 THEN ROUND(b.UnitPrice * ISNULL(cr.CommissionPercent, 0) / 100.0, 2) ELSE 0 END) AS Commission,
        SUM(CASE WHEN t.TicketID IS NOT NULL
                 THEN b.UnitPrice - ROUND(b.UnitPrice * ISNULL(cr.CommissionPercent, 0) / 100.0, 2) ELSE 0 END) AS Net
FROM    dbo.Events e
JOIN    dbo.TicketTypes tt      ON tt.EventID      = e.EventID
LEFT JOIN dbo.CommissionRates cr ON cr.TierName    = tt.TierName
LEFT JOIN dbo.Bookings b         ON b.TicketTypeID = tt.TicketTypeID
LEFT JOIN dbo.Tickets t          ON t.BookingID    = b.BookingID AND t.Status IN ('Active', 'Used')
GROUP BY e.EventID, e.Title, tt.TicketTypeID, tt.TierName, cr.CommissionPercent;
GO

/* ---- 5. the refund percentage a ticket would get right now ----
   100 : the event was cancelled
   100 : the event was rescheduled after the ticket was bought, for 7 days after the change
         (keep 7 in step with PortalRules.RescheduleRefundDays in the C# code)
     0 : the event has started
   100 : still before the full-refund window (RefundWindowDays before the start)
   LateRefundPercent : inside the window, before the start
   The refunds owner can call this from usp_CancelTicket (see 12b). */
CREATE OR ALTER FUNCTION dbo.fn_RefundPercent (@TicketID INT, @Now DATETIME)
RETURNS INT
AS
BEGIN
    DECLARE @Percent INT = 0;

    SELECT @Percent =
        CASE
            WHEN e.Status = 'Cancelled' THEN 100
            WHEN rc.ChangedAt IS NOT NULL AND b.BookingDate < rc.ChangedAt
                 AND @Now <= DATEADD(DAY, 7, rc.ChangedAt) AND @Now < e.StartTime THEN 100
            WHEN @Now >= e.StartTime THEN 0
            WHEN @Now <= DATEADD(DAY, -tt.RefundWindowDays, e.StartTime) THEN 100
            ELSE tt.LateRefundPercent
        END
    FROM dbo.Tickets t
    JOIN dbo.Bookings b     ON b.BookingID     = t.BookingID
    JOIN dbo.TicketTypes tt ON tt.TicketTypeID = b.TicketTypeID
    JOIN dbo.Events e       ON e.EventID       = tt.EventID
    OUTER APPLY (SELECT TOP 1 c.ChangedAt
                 FROM dbo.EventChanges c
                 WHERE c.EventID = e.EventID
                 ORDER BY c.ChangedAt DESC) rc
    WHERE t.TicketID = @TicketID;

    RETURN @Percent;
END
GO

/* ---- 6. reschedule an event ----
   Called by the company manager's planner (Reschedule button). Tickets stay valid.
   A venue clash is only a warning in the app, so it is not blocked here.
   50050 not found   50051 other company's event   50052 wrong status   50053 times
   50054 start in the past   50055 reason   50056 venue   50057 venue too small   50058 nothing changed */
CREATE OR ALTER PROCEDURE dbo.usp_RescheduleEvent
    @EventID      INT,
    @CompanyID    INT,
    @NewStartTime DATETIME,
    @NewEndTime   DATETIME,
    @Reason       NVARCHAR(200),
    @NewVenueID   INT = NULL,
    @ChangeID     INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @OldStart DATETIME, @OldEnd DATETIME, @OldVenue INT, @Status NVARCHAR(20), @Owner INT;

        SELECT @OldStart = e.StartTime, @OldEnd = e.EndTime, @OldVenue = e.VenueID,
               @Status = e.Status, @Owner = v.CompanyID
        FROM dbo.Events e WITH (UPDLOCK)
        JOIN dbo.Venues v ON v.VenueID = e.VenueID
        WHERE e.EventID = @EventID;

        IF @Owner IS NULL
            THROW 50050, 'Event not found.', 1;
        IF @Owner <> @CompanyID
            THROW 50051, 'This event belongs to another company.', 1;
        IF @Status NOT IN ('Upcoming', 'Rescheduled')
            THROW 50052, 'Only an upcoming or already rescheduled event can be rescheduled.', 1;
        IF @NewEndTime <= @NewStartTime
            THROW 50053, 'The event must end after it starts.', 1;
        IF @NewStartTime <= GETDATE()
            THROW 50054, 'The new start must be in the future.', 1;
        IF LEN(LTRIM(RTRIM(ISNULL(@Reason, N'')))) < 5
            THROW 50055, 'Tell customers why (at least 5 characters).', 1;

        DECLARE @Venue INT = ISNULL(@NewVenueID, @OldVenue);

        IF NOT EXISTS (SELECT 1 FROM dbo.Venues WHERE VenueID = @Venue AND CompanyID = @CompanyID)
            THROW 50056, 'Choose one of your own venues.', 1;

        IF (SELECT ISNULL(SUM(Capacity), 0) FROM dbo.TicketTypes WHERE EventID = @EventID)
           > (SELECT Capacity FROM dbo.Venues WHERE VenueID = @Venue)
            THROW 50057, 'The ticket types have more seats than the chosen venue holds.', 1;

        IF @NewStartTime = @OldStart AND @NewEndTime = @OldEnd AND @Venue = @OldVenue
            THROW 50058, 'Nothing has changed.', 1;

        INSERT INTO dbo.EventChanges (EventID, OldStartTime, OldEndTime, NewStartTime, NewEndTime,
                                      OldVenueID, NewVenueID, Reason)
        VALUES (@EventID, @OldStart, @OldEnd, @NewStartTime, @NewEndTime,
                @OldVenue, @Venue, LTRIM(RTRIM(@Reason)));
        SET @ChangeID = SCOPE_IDENTITY();

        UPDATE dbo.Events
        SET    StartTime = @NewStartTime, EndTime = @NewEndTime, VenueID = @Venue, Status = 'Rescheduled'
        WHERE  EventID = @EventID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO