using System;
// GroupNotFullException: Thrown when a deal is closed before the group is full.
// A custom exception gives a clear message to the user.
namespace AutoNexaBackend.Exceptions
{
    public class GroupNotFullException : Exception
    {
        // Constructors: empty, and with a clear message.
        public GroupNotFullException() { }
        public GroupNotFullException(string message) : base(message) { }
    }
}
