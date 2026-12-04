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
