 // IPriceCalculable: contract for every Vehicle.
// NewCar and UsedCar calculate price in different ways.
namespace AutoNexaBackend.Interfaces
{
    public interface IPriceCalculable
    {
        decimal CalculateFinalPrice();
        decimal CalculateSaving();
    }
}
