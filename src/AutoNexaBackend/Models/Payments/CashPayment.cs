// CashPayment: used only for the small refundable token.
namespace AutoNexaBackend.Models.Payments
{
    public class CashPayment : Payment
    {
        // 1) Fields
        private string receivedBy;
        private string receiptNumber;

        // 2) Properties
        public string ReceivedBy { get { return receivedBy; } set { receivedBy = value; } }
        public string ReceiptNumber { get { return receiptNumber; } set { receiptNumber = value; } }

        // 3) Constructors
        public CashPayment() : base() { receivedBy = ""; receiptNumber = ""; }
        public CashPayment(int paymentId, decimal amount, int bookingId, string receivedBy)
            : base(paymentId, amount, bookingId)
        { this.receivedBy = receivedBy; receiptNumber = ""; }

        // 4) Methods
        public override bool Validate()
        { return base.Validate() && !string.IsNullOrEmpty(receivedBy); }
        public override bool ProcessPayment()
        {
            if (!Validate()) return false;
            status = Enums.PaymentStatus.Completed;
            receiptNumber = "RCP-" + bookingId;
            return true;
        }
        public override string GetReceiptText()
        { return "Cash token received: PKR " + amount.ToString("N0") + " by " + receivedBy; }
    }
}
