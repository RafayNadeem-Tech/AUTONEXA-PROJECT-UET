using System;
using System.Security.Cryptography;
using System.Text;
using AutoNexaBackend.Enums;
// User: abstract base class for Buyer, Dealer and Admin.
// Abstract means we never make a plain User object.
namespace AutoNexaBackend.Models.Users
{
    public abstract class User
    {
        // 1) Fields: data is protected, not public. This is encapsulation.
        protected int userId;
        protected string fullName;
        protected string cnic = "";
        protected string phoneNumber;
        protected string email;
        private string passwordHash = ""; // private: nobody can read it directly
        protected DateTime dateRegistered;
        protected UserRole role;

        // 2) Properties: safe doors to read/write the fields.
        public int UserId { get { return userId; } set { userId = value; } }
        public string FullName { get { return fullName; } set { fullName = value; } }
        public string Cnic
        {
            get { return cnic; }
            set
            {
                // CNIC must be exactly 13 digits.
                if (string.IsNullOrEmpty(value) || value.Length != 13)
                    throw new ArgumentException("CNIC must be exactly 13 digits.");
                foreach (char c in value)
                    if (!char.IsDigit(c)) throw new ArgumentException("CNIC must contain digits only.");
                cnic = value;
            }
        }
        public string PhoneNumber { get { return phoneNumber; } set { phoneNumber = value; } }
        public string Email { get { return email; } set { email = value; } }
        public DateTime DateRegistered { get { return dateRegistered; } set { dateRegistered = value; } }
        public UserRole Role { get { return role; } set { role = value; } }

        // 3) Constructors: default and parameterized.
        protected User()
        {
            fullName = ""; cnic = ""; phoneNumber = ""; email = ""; passwordHash = "";
            dateRegistered = DateTime.Now; role = UserRole.Buyer;
        }
        protected User(int userId, string fullName, string cnic, string phoneNumber,
                       string email, string password, UserRole role)
        {
            this.userId = userId; this.fullName = fullName; Cnic = cnic;
            this.phoneNumber = phoneNumber; this.email = email;
            dateRegistered = DateTime.Now; this.role = role;
            SetPassword(password);
        }

        // 4) Methods.
        // Abstract: every child MUST write its own dashboard summary.
        public abstract string GetDashboardSummary();
        // Virtual: child classes may override this name style.
        public virtual string GetDisplayName() { return fullName; }
        public virtual string GetContactInfo()
        { return fullName + " | " + phoneNumber + " | " + email; }

        // Store only a SHA-256 hash, never the plain password.
        public void SetPassword(string plainPassword)
        {
            if (string.IsNullOrEmpty(plainPassword)) { passwordHash = ""; return; }
            // If the value already looks like our stored hash, keep it as-is.
            if (plainPassword.Length == 64) { passwordHash = plainPassword; return; }
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(plainPassword));
                StringBuilder sb = new StringBuilder();
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                passwordHash = sb.ToString();
            }
        }
        public bool CheckPassword(string plainPassword)
        {
            string old = passwordHash;
            SetPassword(plainPassword);
            bool ok = (passwordHash == old);
            passwordHash = old;
            return ok;
        }
        // Used only by DatabaseHelper when saving to MySQL.
        // internal = only code inside this app can call it, not public.
        internal string GetPasswordHashForDatabase() { return passwordHash; }
    }
}
