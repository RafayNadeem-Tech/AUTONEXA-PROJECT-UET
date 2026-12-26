using System;
// UsedCar: sold one by one, never in a group deal. Needs inspection.
namespace AutoNexaBackend.Models.Vehicles
{
    public class UsedCar : Vehicle
    {
        // 1) Fields
        private int mileageKm;
        private string condition;
        private string inspectionStatus;
        private string registrationNumber;
        private string chassisNumber;
        private int numberOfOwners;

        // 2) Properties
        public int MileageKm
        {
            get { return mileageKm; }
            set { if (value < 0) throw new ArgumentException("Mileage cannot be negative."); mileageKm = value; }
        }
        public string Condition { get { return condition; } set { condition = value; } }
        public string InspectionStatus { get { return inspectionStatus; } set { inspectionStatus = value; } }
        public string RegistrationNumber { get { return registrationNumber; } set { registrationNumber = value; } }
        public string ChassisNumber { get { return chassisNumber; } set { chassisNumber = value; } }
        public int NumberOfOwners { get { return numberOfOwners; } set { numberOfOwners = value; } }

        // 3) Constructors
        public UsedCar() : base()
        { condition = "Good"; inspectionStatus = "Not Inspected"; registrationNumber = ""; chassisNumber = ""; }
        public UsedCar(int vehicleId, string make, string model, int year, decimal basePrice, string colour,
                       int mileageKm, string condition, string registrationNumber, string chassisNumber)
            : base(vehicleId, make, model, year, basePrice, colour)
        {
            MileageKm = mileageKm; this.condition = condition;
            this.registrationNumber = registrationNumber; this.chassisNumber = chassisNumber;
            inspectionStatus = "Not Inspected";
        }

        // 4) Methods
        public override string GetVehicleType() { return "Used"; }
        public override decimal GetDisplayPrice()
        {
            // "Needs Work" cars list 10% below asking price.
            return condition == "Needs Work" ? basePrice * 0.90m : basePrice;
        }
        public override string GetDetails()
        {
            return base.GetDetails() + ", " + mileageKm + " km, " + condition
                 + ", owners " + numberOfOwners + ", inspection " + inspectionStatus;
        }
        public bool IsInspectionPassed() { return inspectionStatus == "Passed"; }
        public void UpdateInspectionStatus(string status) { inspectionStatus = status; }
    }
}
