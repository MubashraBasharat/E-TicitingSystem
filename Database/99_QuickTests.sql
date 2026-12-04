/* ===================================================================
   99_QuickTests.sql     Run AFTER the master script (or 00..11).
   Each block prints its result; errors are shown as a message, not a crash.
   NOTE: this file changes data. Re-run the master script to reset.
   =================================================================== */
USE SmartTicketingDB;
GO

PRINT '--- 1. Seats left per ticket type of event 1';
SELECT * FROM vw_TicketAvailability WHERE EventID = 1;

PRINT '--- 2. Book 2 General tickets for Sara (usp_BookTickets)';
DECLARE @B INT;
EXEC usp_BookTickets @CustomerID = 8, @TicketTypeID = 3, @Quantity = 2, @UnitPrice = 1000, @BookingID = @B OUTPUT;
SELECT @B AS NewBookingID;
GO

PRINT '--- 3. Ali already holds 2 tickets of event 1; 6 more must fail (limit 6)';
BEGIN TRY
    DECLARE @B2 INT;
    EXEC usp_BookTickets @CustomerID = 7, @TicketTypeID = 3, @Quantity = 6, @UnitPrice = 1000, @BookingID = @B2 OUTPUT;
END TRY
BEGIN CATCH
    SELECT ERROR_NUMBER() AS ErrorNo, ERROR_MESSAGE() AS ErrorMessage;
END CATCH
GO

PRINT '--- 4. Gate: valid ticket, then the same ticket again, wrong event, fake code (event 5, checker 3)';
EXEC usp_ValidateTicket @TicketCode = 'TKT-SEED-0006', @EventID = 5, @CheckerID = 3;   -- Valid
EXEC usp_ValidateTicket @TicketCode = 'TKT-SEED-0006', @EventID = 5, @CheckerID = 3;   -- Already Used
EXEC usp_ValidateTicket @TicketCode = 'TKT-SEED-0007', @EventID = 1, @CheckerID = 3;   -- Wrong Event
EXEC usp_ValidateTicket @TicketCode = 'NOT-A-TICKET',  @EventID = 5, @CheckerID = 3;   -- Invalid
GO
SELECT TOP 10 ScanID, TicketCode, EventID, Result, Reason, ScanTime FROM EntryScans ORDER BY ScanID DESC;
GO

PRINT '--- 5. Ali cancels ticket 1 (event is 7 days away, so allowed)';
EXEC usp_CancelTicket @TicketID = 1, @CustomerID = 7;
GO
PRINT '--- 6. Same ticket again must fail';
BEGIN TRY
    EXEC usp_CancelTicket @TicketID = 1, @CustomerID = 7;
END TRY
BEGIN CATCH
    SELECT ERROR_NUMBER() AS ErrorNo, ERROR_MESSAGE() AS ErrorMessage;
END CATCH
GO

PRINT '--- 7. Company cancels event 7: trigger cancels tickets 8 and 9 and creates Pending refunds';
UPDATE Events SET Status = 'Cancelled' WHERE EventID = 7;
SELECT TicketID, TicketCode, Status FROM Tickets WHERE TicketCode IN ('TKT-SEED-0008', 'TKT-SEED-0009');
SELECT * FROM Refunds;
GO

PRINT '--- 8. Booking on the cancelled event must fail';
BEGIN TRY
    DECLARE @B3 INT;
    EXEC usp_BookTickets @CustomerID = 7, @TicketTypeID = 15, @Quantity = 1, @UnitPrice = 3500, @BookingID = @B3 OUTPUT;
END TRY
BEGIN CATCH
    SELECT ERROR_NUMBER() AS ErrorNo, ERROR_MESSAGE() AS ErrorMessage;
END CATCH
GO

PRINT '--- 9. Manager of company 1 processes the first pending refund';
DECLARE @R INT = (SELECT TOP 1 RefundID FROM Refunds WHERE Status = 'Pending' ORDER BY RefundID);
EXEC usp_ProcessRefund @RefundID = @R, @ManagerID = 2;
SELECT * FROM Refunds;
GO

PRINT '--- 10. Reports';
SELECT * FROM vw_PlatformTotals;
SELECT * FROM vw_CompanySales;
SELECT * FROM vw_EventSales ORDER BY Revenue DESC;
SELECT * FROM vw_BookingHistory WHERE CustomerID = 7;
GO
