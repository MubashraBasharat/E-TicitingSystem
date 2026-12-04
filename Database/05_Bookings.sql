/* ===================================================================
   05_Bookings.sql       Owner: Mubashra     (Module 5)
   One booking = one customer buys N tickets of ONE ticket type.
   UnitPrice is the price of one ticket after the C# pricing rule
   (VIP +10%, General -5% for 5 or more); TotalAmount is calculated.
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Bookings (
    BookingID      INT IDENTITY(1,1) CONSTRAINT PK_Bookings PRIMARY KEY,
    CustomerID     INT            NOT NULL CONSTRAINT FK_Bookings_Users       REFERENCES Users(UserID),
    TicketTypeID   INT            NOT NULL CONSTRAINT FK_Bookings_TicketTypes REFERENCES TicketTypes(TicketTypeID),
    Quantity       INT            NOT NULL CONSTRAINT CK_Bookings_Quantity CHECK (Quantity BETWEEN 1 AND 6),
    UnitPrice      DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Bookings_UnitPrice CHECK (UnitPrice >= 0),
    TotalAmount    AS (UnitPrice * Quantity) PERSISTED,
    PaymentStatus  NVARCHAR(20)   NOT NULL CONSTRAINT DF_Bookings_Payment DEFAULT 'Paid'
                   CONSTRAINT CK_Bookings_Payment CHECK (PaymentStatus IN ('Paid', 'Refund Pending', 'Refunded')),
    BookingDate    DATETIME       NOT NULL CONSTRAINT DF_Bookings_Date DEFAULT GETDATE()
);
GO
CREATE INDEX IX_Bookings_Customer   ON Bookings (CustomerID);
CREATE INDEX IX_Bookings_TicketType ON Bookings (TicketTypeID);
GO
