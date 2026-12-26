using System;
// InvalidTokenException: Thrown when token money is outside PKR 25,000 to 50,000.
// A custom exception gives a clear message to the user.
namespace AutoNexaBackend.Exceptions
{
    public class InvalidTokenException : Exception
    {
        // Constructors: empty, and with a clear message.
        public InvalidTokenException() { }
        public InvalidTokenException(string message) : base(message) { }
    }
}
