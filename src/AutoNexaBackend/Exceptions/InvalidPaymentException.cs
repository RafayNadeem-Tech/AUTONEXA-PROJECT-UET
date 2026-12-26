using System;
// InvalidPaymentException: Thrown when a payment fails validation.
// A custom exception gives a clear message to the user.
namespace AutoNexaBackend.Exceptions
{
    public class InvalidPaymentException : Exception
    {
        // Constructors: empty, and with a clear message.
        public InvalidPaymentException() { }
        public InvalidPaymentException(string message) : base(message) { }
    }
}
