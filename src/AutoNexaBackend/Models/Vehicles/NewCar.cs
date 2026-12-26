using System;
// NewCar: the group-deal product. Many buyers buy the same new model.
namespace AutoNexaBackend.Models.Vehicles
{
    public class NewCar : Vehicle
    {
        // 1) Fields
        private string variant;
        private string transmission;
        private int engineCapacityCc;
        private decimal groupDiscountPercent;
        private int estimatedDeliveryDays;

        // 2) Properties
        public string Variant { get { return variant; } set { variant = value; } }
        public string Transmission { get { return transmission; } set { transmission = value; } }
        public int EngineCapacityCc { get { return engineCapacityCc; } set { engineCapacityCc = value; } }
        public decimal GroupDiscountPercent
        {
            get { return groupDiscountPercent; }
            set
            {
                if (value < 0 || value > 15)
                    throw new ArgumentOutOfRangeException(nameof(value), "Discount must be 0 to 15 percent.");
                groupDiscountPercent = value;
            }
        }
        public int EstimatedDeliveryDays { get { return estimatedDeliveryDays; } set { estimatedDeliveryDays = value; } }

        // 3) Constructors
        public NewCar() : base() { variant = ""; transmission = ""; estimatedDeliveryDays = 60; }
        public NewCar(int vehicleId, string make, string model, int year, decimal basePrice, string colour,
                      string variant, string transmission, int engineCapacityCc, int estimatedDeliveryDays)
            : base(vehicleId, make, model, year, basePrice, colour)
        {
            this.variant = variant; this.transmission = transmission;
            this.engineCapacityCc = engineCapacityCc; this.estimatedDeliveryDays = estimatedDeliveryDays;
        }

        // 4) Methods
        public override string GetVehicleType() { return "New"; }
        public override decimal GetDisplayPrice()
        { return basePrice * (1 - groupDiscountPercent / 100m); }
        public override string GetDetails()
        {
            return base.GetDetails() + " " + variant + ", " + transmission + ", "
                 + engineCapacityCc + "cc, delivery about " + estimatedDeliveryDays + " days";
        }
        public void ApplyGroupDiscount(decimal percent) { GroupDiscountPercent = percent; }
    }
}
