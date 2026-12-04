/* ===================================================================
   07_Refunds.sql        Owner: Mubashra     (Module 8)
   One refund per cancelled ticket. No real money moves: Pending -> Processed.
   =================================================================== */
USE SmartTicketingDB;
GO
CREATE TABLE Refunds (
    RefundID     INT IDENTITY(1,1) CONSTRAINT PK_Refunds PRIMARY KEY,
    TicketID     INT            NOT NULL CONSTRAINT FK_Refunds_Tickets REFERENCES Tickets(TicketID),
    Amount       DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Refunds_Amount CHECK (Amount >= 0),
    Status       NVARCHAR(20)   NOT NULL CONSTRAINT DF_Refunds_Status DEFAULT 'Pending'
                 CONSTRAINT CK_Refunds_Status CHECK (Status IN ('Pending', 'Processed')),
    CreatedAt    DATETIME       NOT NULL CONSTRAINT DF_Refunds_Created DEFAULT GETDATE(),
    ProcessedAt  DATETIME       NULL,
    ProcessedBy  INT            NULL CONSTRAINT FK_Refunds_Users REFERENCES Users(UserID),
    CONSTRAINT UQ_Refunds_Ticket UNIQUE (TicketID)                                  -- one refund per ticket
);
GO
