using System;
using AutoNexaBackend.Exceptions;
// PayOrderPayment: car price, payable to dealer/manufacturer, never to AutoNexa.
namespace AutoNexaBackend.Models.Payments
{
    public class PayOrderPayment : Payment
    {
        // 1) Fields
        private string payOrderNumber = "";
        private string bankName;
        private string branch;
        private DateTime payOrderDate;
        private string payableTo;

        // 2) Properties
        public string PayOrderNumber
        {
            get { return payOrderNumber; }
            set { if (string.IsNullOrEmpty(value)) throw new InvalidPaymentException("Pay order number is required."); payOrderNumber = value; }
        }
        public string BankName { get { return bankName; } set { bankName = value; } }
        public string Branch { get { return branch; } set { branch = value; } }
        public DateTime PayOrderDate { get { return payOrderDate; } set { payOrderDate = value; } }
        public string PayableTo { get { return payableTo; } set { payableTo = value; } }

        // 3) Constructors
        public PayOrderPayment() : base()
        { payOrderNumber = ""; bankName = ""; branch = ""; payableTo = ""; payOrderDate = DateTime.Now; }
        public PayOrderPayment(int paymentId, decimal amount, int bookingId, string payOrderNumber,
                               string bankName, string branch, DateTime payOrderDate, string payableTo)
            : base(paymentId, amount, bookingId)
        {
            PayOrderNumber = payOrderNumber; this.bankName = bankName; this.branch = branch;
            this.payOrderDate = payOrderDate; this.payableTo = payableTo;
        }

        // 4) Methods
        public override bool Validate()
        {
            if (!base.Validate() || string.IsNullOrEmpty(payOrderNumber)
                || string.IsNullOrEmpty(bankName) || string.IsNullOrEmpty(payableTo))
                throw new InvalidPaymentException("Pay order number, bank and payable-to are required.");
            return true;
        }
        public override bool ProcessPayment()
        {
            Validate();
            status = Enums.PaymentStatus.PendingVerification; // Admin verifies proof first
            return true;
        }
        public override string GetReceiptText()
        {
            return "Pay order " + payOrderNumber + " (" + bankName + ") PKR "
                 + amount.ToString("N0") + " payable to " + payableTo;
        }
    }
}
