using System;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Models.Users;
// Booking: one buyer's seat in one group deal. It owns its Token.
namespace AutoNexaBackend.Models.Deals
{
    public class Booking
    {
        // 1) Fields
        private int bookingId;
        private Buyer buyer = null!;
        private int dealId;
        private Token token; // composition: booking owns token
        private DateTime bookingDate;
        private BookingStatus status;

        // 2) Properties
        public int BookingId { get { return bookingId; } set { bookingId = value; } }
        public Buyer Buyer { get { return buyer; } set { buyer = value; } }
        public int DealId { get { return dealId; } set { dealId = value; } }
        // No setter: composition. The booking creates and owns its token,
        // so nobody can replace it or set it to null from outside.
        public Token Token { get { return token; } }
        public DateTime BookingDate { get { return bookingDate; } set { bookingDate = value; } }
        public BookingStatus Status { get { return status; } set { status = value; } }
        // Display helpers for MyBookingsPage (read-only).
        public string SummaryText { get { return GetBookingSummary(); } }

        // 3) Constructors: token is created here, so it is never null.
        public Booking()
        { token = new Token(); bookingDate = DateTime.Now; status = BookingStatus.TokenPending; }
        public Booking(int bookingId, Buyer buyer, int dealId)
        {
            this.bookingId = bookingId; this.buyer = buyer; this.dealId = dealId;
            token = new Token(); bookingDate = DateTime.Now; status = BookingStatus.TokenPending;
        }

        // 4) Methods
        public void ReserveSeat() { status = BookingStatus.TokenPending; } // no money verified yet
        public void PayToken(decimal amount)
        {
            token.Amount = amount; // throws InvalidTokenException if out of range
            token.MarkHeld(); // call only after Admin verifies proof
            status = BookingStatus.TokenPaid;
        }
        public void CancelBooking()
        {
            status = BookingStatus.Cancelled;
            if (token != null && token.IsRefundable()) token.Refund();
        }
        public string GetBookingSummary()
        {
            string name = buyer != null ? buyer.FullName : "Buyer";
            return "Booking #" + bookingId + " | Deal #" + dealId + " | " + name
                 + " | " + status + " | Token PKR " + token.Amount.ToString("N0")
                 + " (" + token.Status + ")";
        }
    }
}
