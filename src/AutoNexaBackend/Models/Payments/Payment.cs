using System;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Models.Others;
// Payment: abstract base. Cash = token. Pay order = car price to dealer.
namespace AutoNexaBackend.Models.Payments
{
    public abstract class Payment
    {
        // 1) Fields
        protected int paymentId;
        protected decimal amount;
        protected DateTime paymentDate;
        protected PaymentStatus status;
        protected int bookingId;

        // 2) Properties
        public int PaymentId { get { return paymentId; } set { paymentId = value; } }
        public decimal Amount
        {
            get { return amount; }
            set { if (value <= 0) throw new ArgumentException("Amount must be greater than 0."); amount = value; }
        }
        public DateTime PaymentDate { get { return paymentDate; } set { paymentDate = value; } }
        public PaymentStatus Status { get { return status; } set { status = value; } }
        public int BookingId { get { return bookingId; } set { bookingId = value; } }

        // 3) Constructors
        protected Payment() { paymentDate = DateTime.Now; status = PaymentStatus.PendingVerification; }
        protected Payment(int paymentId, decimal amount, int bookingId)
        {
            this.paymentId = paymentId; Amount = amount; this.bookingId = bookingId;
            paymentDate = DateTime.Now; status = PaymentStatus.PendingVerification;
        }

        // 4) Methods
        public abstract bool ProcessPayment();
        public virtual bool Validate() { return amount > 0 && bookingId > 0; }
        public virtual string GetReceiptText()
        { return "Payment PKR " + amount.ToString("N0") + " for booking " + bookingId; }
        // Composition: a payment creates its own receipt.
        public Receipt GenerateReceipt()
        {
            return new Receipt(0, paymentId, "RCP-" + DateTime.Now.Year + "-" + bookingId,
                               amount, "Buyer");
        }
    }
}
