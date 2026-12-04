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
