// PaymentStatus: PendingVerification until Admin sees real proof. Never auto-Completed.
namespace AutoNexaBackend.Enums
{
    public enum PaymentStatus
    {
        PendingVerification, Completed, Rejected, Failed, Refunded
    }
}
