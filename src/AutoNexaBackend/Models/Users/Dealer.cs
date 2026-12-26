using System;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Interfaces;
using AutoNexaBackend.Models.Deals;
// Dealer: a dealership that gives price quotes. Inherits from User.
namespace AutoNexaBackend.Models.Users
{
    public class Dealer : User, IVerifiable
    {
        // 1) Fields
        private string dealershipName;
        private string showroomAddress;
        private string city;
        private string ntn;
        private bool isVerified;
        private DateTime? verifiedOn;
        private double rating;
        private int totalDealsCompleted;

        // 2) Properties
        public string DealershipName { get { return dealershipName; } set { dealershipName = value; } }
        public string ShowroomAddress { get { return showroomAddress; } set { showroomAddress = value; } }
        public string City { get { return city; } set { city = value; } }
        public string Ntn { get { return ntn; } set { ntn = value; } }
        public bool IsVerified { get { return isVerified; } set { isVerified = value; } }
        public DateTime? VerifiedOn { get { return verifiedOn; } }
        public string VerificationStatus { get { return isVerified ? "Verified" : "Unverified"; } }
        public double Rating
        {
            get { return rating; }
            set { rating = Math.Max(0.0, Math.Min(5.0, value)); } // clamp 0 to 5
        }
        public int TotalDealsCompleted { get { return totalDealsCompleted; } set { totalDealsCompleted = value; } }

        // 3) Constructors
        public Dealer() : base()
        { dealershipName = ""; showroomAddress = ""; city = ""; ntn = ""; }
        public Dealer(int userId, string fullName, string cnic, string phoneNumber, string email,
                      string password, string dealershipName, string showroomAddress, string city, string ntn)
            : base(userId, fullName, cnic, phoneNumber, email, password, UserRole.Dealer)
        {
            this.dealershipName = dealershipName; this.showroomAddress = showroomAddress;
            this.city = city; this.ntn = ntn;
        }

        // 4) Methods
        public override string GetDashboardSummary()
        { return "Dealer dashboard: deals quoted on, deals won, rating " + rating + "."; }
        public override string GetDisplayName() { return dealershipName + " (" + fullName + ")"; }
        public override string GetContactInfo()
        { return base.GetContactInfo() + " | " + dealershipName + ", " + showroomAddress + ", " + city; }

        // IVerifiable: NTN + showroom address must be present.
        public bool Verify()
        {
            bool ok = !string.IsNullOrEmpty(ntn) && !string.IsNullOrEmpty(showroomAddress);
            isVerified = ok; verifiedOn = ok ? DateTime.Now : (DateTime?)null;
            return ok;
        }
        public Quote SubmitQuote(GroupDeal deal, decimal quotedPrice, int validityDays, int deliveryDays)
        {
            return new Quote(0, this, deal.DealId, quotedPrice, DateTime.Today.AddDays(validityDays), deliveryDays);
        }
        public void CompleteDeal(GroupDeal deal) { totalDealsCompleted++; }
    }
}
