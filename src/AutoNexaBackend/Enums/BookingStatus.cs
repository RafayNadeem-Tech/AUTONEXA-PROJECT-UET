// BookingStatus: TokenPending first; TokenPaid only after proof verification.
namespace AutoNexaBackend.Enums
{
    public enum BookingStatus
    {
        TokenPending, TokenPaid, PayOrderPending, Confirmed, Cancelled, Completed
    }
}
