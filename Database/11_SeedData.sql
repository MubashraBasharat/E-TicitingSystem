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
