using System;

namespace RefCleaner
{
    public class InvalidArgumentsException : ApplicationException
    {
        public InvalidArgumentsException(string message) : base(message)
        {
        }
    }
}
