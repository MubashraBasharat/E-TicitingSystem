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
