# Database scripts - Smart E-Ticketing System

Built from the Database Systems proposal (Roles, Users, Companies, Venues, Categories, Events,
TicketTypes, Bookings, Tickets, EntryScans, Refunds; 3 triggers + 3 procedures + report views).

## Quick start
1. SSMS -> File -> Open -> `SmartTicketing_Master.sql` -> F5  (creates DB + all objects + sample data; safe to re-run)
2. Open `99_QuickTests.sql` -> F5 (every business rule is tested; it changes data, re-run Master to reset)

## Who owns which file (run order = file number)
| File | Owner | Content |
|------|-------|---------|
| 00_Setup | Mubashra | create database, drop old objects |
| 01_Roles | Sumaiya | Roles |
| 02_Companies | Hamna | Companies |
| 03_Users | Sumaiya | Users (salted hash) |
| 04_Venues_Events | Hamna | Categories, Venues, Events, TicketTypes |
| 05_Bookings | Mubashra | Bookings |
| 06_Tickets_EntryScans | Amna | Tickets, EntryScans |
| 07_Refunds | Mubashra | Refunds |
| 08_Triggers | Mubashra + Amna | 4 triggers |
| 09_Procedures | Mubashra + Amna | usp_BookTickets, usp_CancelTicket, usp_ProcessRefund, usp_ValidateTicket |
| 10_Views_Reports | Sumaiya | availability, sales, totals, booking history views |
| 11_SeedData | Mubashra | sample companies, users, events, tickets |

`SmartTicketing_Master.sql` = files 00 to 11 joined. Change a table in its own file, then rebuild the master.

## Design decisions (good for the viva)
- Third Normal Form: available seats are not stored; `Available = Capacity - (Active + Used tickets)` (view `vw_TicketAvailability`).
- Passwords: `PasswordHash = SHA-256(PasswordSalt + password)`, 64 hex characters.
- Company data separation: Venue -> Company, Event -> Venue, so every query for a manager filters by CompanyID.
- Bookings and cancellations run in transactions; booking uses SERIALIZABLE so the last seat cannot be sold twice.
- Entry: a filtered unique index allows only ONE 'Valid' scan per ticket.
- Extra items not named in the proposal: `usp_ProcessRefund` (manager marks refund Processed) and trigger
  `trg_Events_CheckCompany` (only an approved company can create events).

## Calling the procedures from C# (do NOT open your own transaction)
- `usp_BookTickets @CustomerID, @TicketTypeID, @Quantity, @UnitPrice, @BookingID OUTPUT` -> returns the new tickets
- `usp_ValidateTicket @TicketCode, @EventID, @CheckerID` -> returns Result, Reason, TicketID
- `usp_CancelTicket @TicketID, @CustomerID` -> returns the refund row
- `usp_ProcessRefund @RefundID, @ManagerID`
Errors come back as SqlException with the message text (error numbers 50001-50042).
