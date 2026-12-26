// DealStatus: fixed choices only. An enum stops wrong spellings like "opne".
namespace AutoNexaBackend.Enums
{
    public enum DealStatus
    {
        Open, Filling, Full, Negotiating, PriceLocked, Closed, Cancelled
    }
}
