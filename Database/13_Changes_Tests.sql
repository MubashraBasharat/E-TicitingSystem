/* 13_Changes_Tests.sql  - run AFTER 13_Changes.sql. Read the result of each block. */
USE SmartTicketingDB;
GO
-- 1) commission rates (default row has CategoryID NULL)
SELECT cr.CategoryID, c.CategoryName, cr.RatePercent
FROM CommissionRates cr LEFT JOIN Categories c ON c.CategoryID = cr.CategoryID;

-- 2) old bookings now carry commission
SELECT TOP 5 BookingID, UnitPrice, Quantity, CommissionRate, CommissionAmount, OrganizerAmount FROM Bookings;

-- 3) cancel preview (use a TicketID of ali@example.com; change 1 if needed)
DECLARE @Ali INT = (SELECT UserID FROM Users WHERE Email = 'ali@example.com');
DECLARE @T INT = (SELECT TOP 1 t.TicketID FROM Tickets t JOIN Bookings b ON b.BookingID = t.BookingID
                  WHERE b.CustomerID = @Ali AND t.Status = 'Active' ORDER BY t.TicketID DESC);
EXEC usp_CancelPreview @TicketID = @T, @CustomerID = @Ali;

-- 4) reschedule event 1 (Lahore Sports Events manager), 3 days later  -> status becomes Rescheduled
DECLARE @M INT = (SELECT UserID FROM Users WHERE Email = 'manager1@lahoresports.pk');
DECLARE @S DATETIME = DATEADD(DAY, 3, (SELECT StartTime FROM Events WHERE EventID = 1));
DECLARE @E DATETIME = DATEADD(HOUR, 4, @S);
EXEC usp_RescheduleEvent @EventID = 1, @ManagerID = @M, @NewStart = @S, @NewEnd = @E, @Reason = N'Weather';

-- 5) customer notices, then refund one ticket
SELECT * FROM vw_RescheduleNotices;
-- EXEC usp_RefundRescheduled @TicketID = <TicketID from the list above>, @CustomerID = <CustomerID from the list>;

-- 6) commission in the dashboard views
SELECT * FROM vw_EventSales;
SELECT * FROM vw_PlatformTotals;
