using System;
using System.Collections.Generic;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Exceptions;
using AutoNexaBackend.Models.Users;
using AutoNexaBackend.Models.Vehicles;
// GroupDeal: heart of the system. One deal = one good-condition used car + a group of buyers bargaining together.
namespace AutoNexaBackend.Models.Deals
{
    public class GroupDeal
    {
        public const int MinGroupSize = 10;
        public const int MaxGroupSize = 15;

        // 1) Fields
        private int dealId;
        private NewCar vehicle = null!;      // aggregation: car exists in catalogue alone
        private Dealer dealer = null!;       // aggregation: dealer exists alone
        private List<Booking> bookings; // composition: deal owns its bookings
        private int targetGroupSize;
        private DealStatus status;
        private DateTime createdDate;
        private DateTime deadlineDate;
        private decimal? negotiatedPrice;
        private decimal discountPercent;
        private decimal commissionPercent;

        // 2) Properties
        public int DealId { get { return dealId; } set { dealId = value; } }
        public NewCar Vehicle { get { return vehicle; } set { vehicle = value; } }
        public Dealer Dealer { get { return dealer; } set { dealer = value; } }
        public int TargetGroupSize
        {
            get { return targetGroupSize; }
            set
            {
                if (value < MinGroupSize || value > MaxGroupSize)
                    throw new ArgumentOutOfRangeException(nameof(value),
                        "Group size must be 10 to 15 buyers.");
                targetGroupSize = value;
            }
        }
        public DealStatus Status { get { return status; } set { status = value; } }
        public DateTime CreatedDate { get { return createdDate; } set { createdDate = value; } }
        public DateTime DeadlineDate { get { return deadlineDate; } set { deadlineDate = value; } }
        public decimal? NegotiatedPrice { get { return negotiatedPrice; } set { negotiatedPrice = value; } }
        public decimal DiscountPercent { get { return discountPercent; } set { discountPercent = value; } }
        public decimal CommissionPercent { get { return commissionPercent; } set { commissionPercent = value; } }
        // Computed, no setter: it can never disagree with the bookings list.
        public int CurrentGroupSize { get { return bookings.Count; } }

        // Display helpers for DealsPage cards (read-only).
        public string DealTitle
        { get { return vehicle == null ? "Group Deal" : vehicle.Make + " " + vehicle.Model + " " + vehicle.Variant; } }
        public string ProgressText
        { get { return CurrentGroupSize + " / " + targetGroupSize + " buyers joined"; } }
        public double ProgressValue
        { get { return targetGroupSize == 0 ? 0 : (double)CurrentGroupSize / targetGroupSize; } }
        public string PriceText
        {
            get
            {
                if (vehicle == null) return "";
                decimal finalPrice = negotiatedPrice ?? vehicle.GetDisplayPrice();
                return "PKR " + finalPrice.ToString("N0") + "  (was PKR " + vehicle.BasePrice.ToString("N0") + ")";
            }
        }
        public string SavingText
        {
            get
            {
                if (vehicle == null) return "";
                decimal finalPrice = negotiatedPrice ?? vehicle.GetDisplayPrice();
                return "You save about PKR " + (vehicle.BasePrice - finalPrice).ToString("N0")
                     + " | " + status + " | Deadline " + deadlineDate.ToString("dd MMM yyyy");
            }
        }

        // 3) Constructors: bookings list is created here (composition).
        public GroupDeal()
        {
            bookings = new List<Booking>(); targetGroupSize = MinGroupSize;
            status = DealStatus.Open; createdDate = DateTime.Now;
            deadlineDate = DateTime.Now.AddDays(30); commissionPercent = 1m;
        }
        public GroupDeal(int dealId, NewCar vehicle, int targetGroupSize, DateTime deadlineDate)
        {
            this.dealId = dealId; this.vehicle = vehicle;
            TargetGroupSize = targetGroupSize; this.deadlineDate = deadlineDate;
            bookings = new List<Booking>(); status = DealStatus.Open;
            createdDate = DateTime.Now; commissionPercent = 1m;
        }

        // 4) Methods
        public void AddBooking(Booking booking)
        {
            if (IsFull()) throw new GroupNotFullException("This group is already full.");
            if (status == DealStatus.Closed || status == DealStatus.Cancelled)
                throw new GroupNotFullException("This deal is closed.");
            bookings.Add(booking);
            status = IsFull() ? DealStatus.Full : DealStatus.Filling;
        }
        public void RemoveBooking(Booking booking) { bookings.Remove(booking); }
        public bool IsFull() { return CurrentGroupSize >= targetGroupSize; }
        public void AssignDealer(Dealer dealer) { this.dealer = dealer; }
        public void CloseDeal()
        {
            if (!IsFull())
                throw new GroupNotFullException(
                    "Group has " + CurrentGroupSize + " of " + targetGroupSize
                    + " buyers; cannot lock the deal yet.");
            status = DealStatus.PriceLocked;
        }
        public void CancelDeal()
        {
            status = DealStatus.Cancelled;
            foreach (Booking b in bookings) if (b.Token != null) b.Token.Refund();
        }
        public decimal CalculateSavingPerBuyer()
        {
            if (vehicle == null) return 0;
            decimal finalPrice = negotiatedPrice ?? vehicle.GetDisplayPrice();
            // Net saving per design: base price - negotiated price - commission.
            decimal commissionPerBuyer = commissionPercent / 100m * vehicle.BasePrice;
            return vehicle.BasePrice - finalPrice - commissionPerBuyer;
        }
        public decimal CalculateCommission()
        {
            if (vehicle == null) return 0;
            return commissionPercent / 100m * vehicle.BasePrice * CurrentGroupSize;
        }
        // Return a copy, never the internal list (encapsulation).
        public List<Booking> GetBookings() { return new List<Booking>(bookings); }
    }
}
