/* ===================================================================
   12b_Owner_Review_Rescheduled.sql      FOR THE OWNERS - do not run blindly
   Prepared by Hamna. These objects belong to teammates, so they were NOT changed.
   Without these edits a 'Rescheduled' event cannot be booked or shown to customers.
   =================================================================== */

/* ---- 1. Mubashra: usp_BookTickets (09_Procedures.sql) ----
   Old line:
       IF @EventStatus NOT IN ('Upcoming', 'Active') OR @CompanyStatus <> 'Approved'
   New line:
       IF @EventStatus NOT IN ('Upcoming', 'Rescheduled', 'Active') OR @CompanyStatus <> 'Approved'
*/

/* ---- 2. Mubashra: BookingRepository.SearchEvents (C#, Data/) and anything that lists events for customers ----
   Wherever the status filter is  Status IN ('Upcoming', 'Active')  add 'Rescheduled'.
   Show the "Rescheduled" label (Theme.StatusColors has no colour for it; CompanyFormKit.EventStatusColors does).
*/

/* ---- 3. Mubashra: usp_CancelTicket (refund amount) ----
   Today every cancellation refunds 100 percent (@Unit) and is allowed until 24 hours before the event.
   The company now sets a refund rule per ticket type. To use it, replace the refund INSERT with:

       DECLARE @Pct INT = dbo.fn_RefundPercent(@TicketID, GETDATE());
       INSERT INTO Refunds (TicketID, Amount, Status)
       VALUES (@TicketID, ROUND(@Unit * @Pct / 100.0, 2), 'Pending');

   and decide with the team whether the "24 hours before" rule stays (it blocks the late-refund percentage
   inside the last day) or is replaced by the event start.
   fn_RefundPercent already returns 100 for a cancelled event and for 7 days after a reschedule
   (only for tickets bought before the change).
*/

/* ---- 4. Amna: usp_ValidateTicket ----
   Checked: it does not look at Events.Status, so nothing to change.
*/

/* ---- 5. Admin module (later): CommissionRates ----
   The table is seeded (VIP 12, Standard 10, General 8). Only the platform admin should edit it.
   vw_EventCommission gives gross, commission and net per event and ticket type.
*/