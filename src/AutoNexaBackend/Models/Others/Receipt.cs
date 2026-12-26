using System;
// Receipt: proof of payment, created by a Payment (composition).
namespace AutoNexaBackend.Models.Others
{
    public class Receipt
    {
        // 1) Fields
        private int receiptId;
        private int paymentId;
        private string receiptNumber;
        private DateTime issuedDate;
        private decimal amount;
        private string issuedTo;

        // 2) Properties
        public int ReceiptId { get { return receiptId; } set { receiptId = value; } }
        public int PaymentId { get { return paymentId; } set { paymentId = value; } }
        public string ReceiptNumber { get { return receiptNumber; } set { receiptNumber = value; } }
        public DateTime IssuedDate { get { return issuedDate; } set { issuedDate = value; } }
        public decimal Amount { get { return amount; } set { amount = value; } }
        public string IssuedTo { get { return issuedTo; } set { issuedTo = value; } }

        // 3) Constructors
        public Receipt() { receiptNumber = ""; issuedTo = ""; issuedDate = DateTime.Now; }
        public Receipt(int receiptId, int paymentId, string receiptNumber, decimal amount, string issuedTo)
        {
            this.receiptId = receiptId; this.paymentId = paymentId;
            this.receiptNumber = receiptNumber; this.amount = amount;
            this.issuedTo = issuedTo; issuedDate = DateTime.Now;
        }

        // 4) Methods
        public string GenerateReceipt()
        {
            return "Receipt " + receiptNumber + " | PKR " + amount.ToString("N0")
                 + " | Issued to " + issuedTo + " | " + issuedDate.ToString("dd MMM yyyy");
        }
        public void PrintReceipt()
        {
            // On mobile we show/share the receipt text instead of a printer.
            System.Diagnostics.Debug.WriteLine(GenerateReceipt());
        }
    }
}
