using System;
using System.Collections.Generic;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Exceptions;
using AutoNexaBackend.Interfaces;
using AutoNexaBackend.Models.Deals;
// Buyer: a customer who joins group deals. Inherits from User.
namespace AutoNexaBackend.Models.Users
{
    public class Buyer : User, IVerifiable
    {
        // 1) Fields
        private bool isVerified;
        private DateTime? verifiedOn;
        private decimal budget;
        private string preferredModel;
        private bool isFinanced;
        private string bankPreApprovalRef;

        // 2) Properties
        public bool IsVerified { get { return isVerified; } set { isVerified = value; } }
        public DateTime? VerifiedOn { get { return verifiedOn; } }
        public string VerificationStatus { get { return isVerified ? "Verified" : "Unverified"; } }
        public decimal Budget
        {
            get { return budget; }
            set { if (value <= 0) throw new ArgumentException("Budget must be greater than 0."); budget = value; }
        }
        public string PreferredModel { get { return preferredModel; } set { preferredModel = value; } }
        public bool IsFinanced { get { return isFinanced; } set { isFinanced = value; } }
        public string BankPreApprovalRef { get { return bankPreApprovalRef; } set { bankPreApprovalRef = value; } }

        // 3) Constructors: : base(...) is constructor chaining.
        public Buyer() : base() { preferredModel = ""; bankPreApprovalRef = ""; }
        public Buyer(int userId, string fullName, string cnic, string phoneNumber, string email,
                     string password, decimal budget, string preferredModel, bool isFinanced)
            : base(userId, fullName, cnic, phoneNumber, email, password, UserRole.Buyer)
        {
            Budget = budget; this.preferredModel = preferredModel; this.isFinanced = isFinanced;
            bankPreApprovalRef = "";
        }

        // 4) Methods
        public override string GetDashboardSummary()
        { return "Buyer dashboard: open deals, my bookings, tokens held."; }
        public override string GetDisplayName()
        { return isVerified ? fullName + " (Verified)" : fullName; }

        // IVerifiable: CNIC + phone, and bank letter if financed.
        public bool Verify()
        {
            bool ok = cnic.Length == 13 && !string.IsNullOrEmpty(phoneNumber)
                      && (!isFinanced || !string.IsNullOrEmpty(bankPreApprovalRef));
            isVerified = ok;
            verifiedOn = ok ? DateTime.Now : (DateTime?)null;
            return ok;
        }
        // Join a deal: creates a Booking inside the deal (composition).
        public Booking JoinGroup(GroupDeal deal)
        {
            if (deal == null) throw new ArgumentNullException(nameof(deal));
            if (deal.Status == DealStatus.Closed || deal.Status == DealStatus.Cancelled)
                throw new GroupNotFullException("This deal is closed. You cannot join it.");
            Booking booking = new Booking(0, this, deal.DealId);
            deal.AddBooking(booking); // throws if the group is already full
            booking.ReserveSeat();
            return booking;
        }
        public void CancelBooking(Booking booking) { if (booking != null) booking.CancelBooking(); }
        // API loads real bookings from DatabaseHelper; model keeps no SQL.
        public List<Booking> GetMyBookings() { return new List<Booking>(); }
    }
}
