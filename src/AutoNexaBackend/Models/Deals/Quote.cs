using System;
using AutoNexaBackend.Models.Users;
// Quote: a dealer's written price offer for one deal.
namespace AutoNexaBackend.Models.Deals
{
    public class Quote
    {
        // 1) Fields
        private int quoteId;
        private Dealer dealer = null!;
        private int dealId;
        private decimal quotedPrice;
        private decimal discountPercent;
        private DateTime validUntil;
        private int deliveryDays;
        private string notes;
        private string status;

        // 2) Properties
        public int QuoteId { get { return quoteId; } set { quoteId = value; } }
        public Dealer Dealer { get { return dealer; } set { dealer = value; } }
        public int DealId { get { return dealId; } set { dealId = value; } }
        public decimal QuotedPrice { get { return quotedPrice; } set { quotedPrice = value; } }
        public decimal DiscountPercent { get { return discountPercent; } set { discountPercent = value; } }
        public DateTime ValidUntil
        {
            get { return validUntil; }
            set { if (value < DateTime.Today) throw new ArgumentException("Quote validity must be a future date."); validUntil = value; }
        }
        public int DeliveryDays { get { return deliveryDays; } set { deliveryDays = value; } }
        public string Notes { get { return notes; } set { notes = value; } }
        public string Status { get { return status; } set { status = value; } }

        // 3) Constructors
        public Quote() { status = "Pending"; notes = ""; validUntil = DateTime.Today.AddDays(7); }
        public Quote(int quoteId, Dealer dealer, int dealId, decimal quotedPrice,
                     DateTime validUntil, int deliveryDays)
        {
            this.quoteId = quoteId; this.dealer = dealer; this.dealId = dealId;
            this.quotedPrice = quotedPrice; ValidUntil = validUntil;
            this.deliveryDays = deliveryDays; status = "Pending"; notes = "";
        }

        // 4) Methods
        public bool IsValid() { return validUntil >= DateTime.Today && status == "Pending"; }
        public void Accept() { status = "Accepted"; }
        public void Reject() { status = "Rejected"; }
        public decimal GetEffectiveSaving(decimal marketPrice) { return marketPrice - quotedPrice; }
    }
}
