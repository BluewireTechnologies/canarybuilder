using System;

namespace CanaryCollector
{
    public class InvalidArgumentsException : ApplicationException
    {
        public InvalidArgumentsException(string message) : base(message)
        {
        }
    }
}
