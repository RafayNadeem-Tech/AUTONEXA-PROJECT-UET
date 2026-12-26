// TokenStatus: money states. TokenPending = seat reserved, NO money verified yet.
namespace AutoNexaBackend.Enums
{
    public enum TokenStatus
    {
        TokenPending, Held, RefundRequested, RefundApproved, Refunded, Cancelled, Forfeited
    }
}
