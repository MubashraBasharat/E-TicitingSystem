/* ===================================================================
   04_Venues_Events.sql  Owner: Hamna        (Modules 3 and 4)
   Categories, Venues, Events, TicketTypes
   Available seats are NOT stored: Available = Capacity - (Active + Used tickets).
   This avoids update mistakes (see view vw_TicketAvailability).
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Categories (
    CategoryID    INT IDENTITY(1,1) CONSTRAINT PK_Categories PRIMARY KEY,
    CategoryName  NVARCHAR(50) NOT NULL CONSTRAINT UQ_Categories_Name UNIQUE
);
GO
CREATE TABLE Venues (
    VenueID    INT IDENTITY(1,1) CONSTRAINT PK_Venues PRIMARY KEY,
    CompanyID  INT            NOT NULL CONSTRAINT FK_Venues_Companies REFERENCES Companies(CompanyID),
    VenueName  NVARCHAR(100)  NOT NULL,
    VenueType  NVARCHAR(20)   NOT NULL
               CONSTRAINT CK_Venues_Type CHECK (VenueType IN ('Stadium', 'Concert Hall', 'Museum', 'Park', 'Cinema')),
    City       NVARCHAR(50)   NOT NULL,
    Capacity   INT            NOT NULL CONSTRAINT CK_Venues_Capacity CHECK (Capacity > 0),
    CONSTRAINT UQ_Venues_Company_Name UNIQUE (CompanyID, VenueName)
);
GO
CREATE TABLE Events (
    EventID      INT IDENTITY(1,1) CONSTRAINT PK_Events PRIMARY KEY,
    VenueID      INT            NOT NULL CONSTRAINT FK_Events_Venues     REFERENCES Venues(VenueID),
    CategoryID   INT            NOT NULL CONSTRAINT FK_Events_Categories REFERENCES Categories(CategoryID),
    Title        NVARCHAR(150)  NOT NULL,
    Description  NVARCHAR(500)  NULL,
    StartTime    DATETIME       NOT NULL,
    EndTime      DATETIME       NOT NULL,
    Status       NVARCHAR(20)   NOT NULL CONSTRAINT DF_Events_Status DEFAULT 'Upcoming'
                 CONSTRAINT CK_Events_Status CHECK (Status IN ('Upcoming', 'Active', 'Completed', 'Cancelled')),
    CONSTRAINT CK_Events_Times CHECK (EndTime > StartTime)
);
GO
CREATE INDEX IX_Events_StartTime ON Events (StartTime) INCLUDE (Status, VenueID, CategoryID);   -- fast event search
CREATE INDEX IX_Events_Venue     ON Events (VenueID);
CREATE INDEX IX_Venues_Company   ON Venues (CompanyID);
GO
CREATE TABLE TicketTypes (
    TicketTypeID  INT IDENTITY(1,1) CONSTRAINT PK_TicketTypes PRIMARY KEY,
    EventID       INT            NOT NULL CONSTRAINT FK_TicketTypes_Events REFERENCES Events(EventID),
    TierName      NVARCHAR(20)   NOT NULL
                  CONSTRAINT CK_TicketTypes_Tier CHECK (TierName IN ('VIP', 'Standard', 'General')),
    Price         DECIMAL(10,2)  NOT NULL CONSTRAINT CK_TicketTypes_Price CHECK (Price >= 0),
    Capacity      INT            NOT NULL CONSTRAINT CK_TicketTypes_Capacity CHECK (Capacity > 0),
    CONSTRAINT UQ_TicketTypes_Event_Tier UNIQUE (EventID, TierName)      -- each tier once per event
);
GO
