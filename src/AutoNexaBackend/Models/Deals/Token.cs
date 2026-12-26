using System;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Exceptions;
// Token: refundable token money owned by one Booking (composition).
namespace AutoNexaBackend.Models.Deals
{
    public class Token
    {
        // Named values, not magic numbers.
        public const decimal MinAmount = 25000m;
        public const decimal MaxAmount = 50000m;

        // 1) Fields
        private int tokenId;
        private decimal amount;
        private DateTime paymentDate;
        private TokenStatus status;
        private DateTime? refundDate;

        // 2) Properties
        public int TokenId { get { return tokenId; } set { tokenId = value; } }
        public decimal Amount
        {
            get { return amount; }
            set
            {
                // Wrong token money stops here, with a clear custom exception.
                if (value != Math.Floor(value) || value < MinAmount || value > MaxAmount)
                    throw new InvalidTokenException(
                        "Token amount PKR " + value.ToString("N0")
                        + " is outside the allowed range PKR 25,000-50,000.");
                amount = value;
            }
        }
        public DateTime PaymentDate { get { return paymentDate; } set { paymentDate = value; } }
        public TokenStatus Status { get { return status; } set { status = value; } }
        public DateTime? RefundDate { get { return refundDate; } set { refundDate = value; } }

        // 3) Constructors: default chains to parameterized with : this(...)
        public Token() : this(0, MinAmount) { }
        public Token(int tokenId, decimal amount)
        {
            this.tokenId = tokenId; Amount = amount;
            paymentDate = DateTime.UtcNow; status = TokenStatus.TokenPending; // seat reserved only
        }

        // 4) Methods
        public void Refund() { status = TokenStatus.Refunded; refundDate = DateTime.Now; }
        public void Forfeit() { status = TokenStatus.Forfeited; }
        public bool IsRefundable() { return status == TokenStatus.Held; }
        public void MarkHeld() { status = TokenStatus.Held; paymentDate = DateTime.UtcNow; }
    }
}
