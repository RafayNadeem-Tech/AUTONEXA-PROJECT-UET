using AutoNexaBackend.Enums;
using AutoNexaBackend.Interfaces;
using AutoNexaBackend.Models.Deals;
using System;
// Admin: platform operator. Inherits from User.
namespace AutoNexaBackend.Models.Users
{
    public class Admin : User
    {
        // 1) Fields
        private string adminLevel;
        private DateTime? lastLogin;

        // 2) Properties
        public string AdminLevel { get { return adminLevel; } set { adminLevel = value; } }
        public DateTime? LastLogin { get { return lastLogin; } set { lastLogin = value; } }

        // 3) Constructors
        public Admin() : base() { adminLevel = "Moderator"; }
        public Admin(int userId, string fullName, string cnic, string phoneNumber, string email,
                     string password, string adminLevel)
            : base(userId, fullName, cnic, phoneNumber, email, password, UserRole.Admin)
        { this.adminLevel = adminLevel; }

        // 4) Methods
        public override string GetDashboardSummary()
        { return "Admin dashboard: total users, live deals, tokens held."; }
        public override string GetDisplayName() { return "[Admin] " + fullName; }
        public void ApproveDeal(GroupDeal deal)
        { if (deal != null && deal.IsFull()) deal.Status = DealStatus.Negotiating; }
        // Polymorphism: one method accepts Buyer OR Dealer via the interface.
        public void VerifyUser(IVerifiable user) { if (user != null) user.Verify(); }
        public void ManageUsers() { /* Activate/deactivate is done from Admin Dashboard. */ }
        public string GenerateReport()
        { return "Report: deals closed, commission earned and tokens held are shown on Admin Dashboard."; }
    }
}
