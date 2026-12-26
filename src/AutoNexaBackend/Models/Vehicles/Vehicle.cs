using System;
using AutoNexaBackend.Interfaces;
// Vehicle: abstract base for NewCar and UsedCar.
namespace AutoNexaBackend.Models.Vehicles
{
    public abstract class Vehicle : IPriceCalculable
    {
        // 1) Fields
        protected int vehicleId;
        protected string make;
        protected string model;
        protected int year;
        protected decimal basePrice;
        protected string colour;
        protected bool isAvailable;

        // 2) Properties with validation
        public int VehicleId { get { return vehicleId; } set { vehicleId = value; } }
        public string Make { get { return make; } set { make = value; } }
        public string Model { get { return model; } set { model = value; } }
        public int Year
        {
            get { return year; }
            set
            {
                if (value < 1990 || value > DateTime.Now.Year + 1)
                    throw new ArgumentException("Year is not valid.");
                year = value;
            }
        }
        public decimal BasePrice
        {
            get { return basePrice; }
            set { if (value <= 0) throw new ArgumentException("Price must be greater than 0."); basePrice = value; }
        }
        public string Colour { get { return colour; } set { colour = value; } }
        public bool IsAvailable { get { return isAvailable; } set { isAvailable = value; } }

        // 3) Constructors
        protected Vehicle() { make = ""; model = ""; colour = ""; year = DateTime.Now.Year; isAvailable = true; }
        protected Vehicle(int vehicleId, string make, string model, int year, decimal basePrice, string colour)
        {
            this.vehicleId = vehicleId; this.make = make; this.model = model;
            Year = year; BasePrice = basePrice; this.colour = colour; isAvailable = true;
        }

        // 4) Methods
        public abstract string GetVehicleType();
        // Virtual: NewCar applies group discount, UsedCar adjusts for condition.
        public virtual decimal GetDisplayPrice() { return basePrice; }
        public virtual string GetDetails()
        { return make + " " + model + " " + year + " (" + colour + ")"; }
        // IPriceCalculable: uses the overridden price (polymorphism).
        public decimal CalculateFinalPrice() { return GetDisplayPrice(); }
        public decimal CalculateSaving() { return basePrice - GetDisplayPrice(); }
    }
}
