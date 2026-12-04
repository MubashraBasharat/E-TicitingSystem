/* ===================================================================
   06_Tickets_EntryScans.sql   Owner: Amna   (Modules 6 and 7)
   Tickets    : one row per ticket, TicketCode = random unguessable code (QR text)
   EntryScans : EVERY scan attempt (valid or not) is saved here
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Tickets (
    TicketID    INT IDENTITY(1,1) CONSTRAINT PK_Tickets PRIMARY KEY,
    BookingID   INT           NOT NULL CONSTRAINT FK_Tickets_Bookings REFERENCES Bookings(BookingID),
    TicketCode  VARCHAR(40)   NOT NULL CONSTRAINT UQ_Tickets_Code UNIQUE,         -- unique index = fast ticket check
    Status      NVARCHAR(20)  NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT 'Active'
                CONSTRAINT CK_Tickets_Status CHECK (Status IN ('Active', 'Used', 'Cancelled'))
);
GO
CREATE INDEX IX_Tickets_Booking ON Tickets (BookingID);
GO
CREATE TABLE EntryScans (
    ScanID      INT IDENTITY(1,1) CONSTRAINT PK_EntryScans PRIMARY KEY,
    TicketID    INT            NULL CONSTRAINT FK_EntryScans_Tickets REFERENCES Tickets(TicketID),   -- NULL if the code does not exist
    TicketCode  VARCHAR(60)    NOT NULL,                                                              -- exactly what was scanned
    EventID     INT            NOT NULL CONSTRAINT FK_EntryScans_Events REFERENCES Events(EventID),   -- event being checked
    CheckerID   INT            NOT NULL CONSTRAINT FK_EntryScans_Users  REFERENCES Users(UserID),
    ScanTime    DATETIME       NOT NULL CONSTRAINT DF_EntryScans_Time DEFAULT GETDATE(),
    Result      NVARCHAR(20)   NOT NULL
                CONSTRAINT CK_EntryScans_Result CHECK (Result IN ('Valid', 'Invalid', 'Already Used', 'Wrong Event', 'Cancelled')),
    Reason      NVARCHAR(100)  NULL,
    CONSTRAINT CK_EntryScans_ValidNeedsTicket CHECK (Result <> 'Valid' OR TicketID IS NOT NULL)
);
GO
-- A ticket can have only ONE successful scan (fraud prevention)
CREATE UNIQUE INDEX UX_EntryScans_OneValidScan ON EntryScans (TicketID) WHERE Result = 'Valid';
CREATE INDEX IX_EntryScans_Event ON EntryScans (EventID, ScanTime);
GO
