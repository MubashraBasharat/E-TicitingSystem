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
