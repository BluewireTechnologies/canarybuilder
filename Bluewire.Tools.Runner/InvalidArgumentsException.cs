using System;

namespace Bluewire.Tools.Runner
{
    public class InvalidArgumentsException : ErrorWithReturnCodeException
    {
        public InvalidArgumentsException(Exception ex)
            : this("{0}", (object) ex.Message)
        {
        }

        public InvalidArgumentsException(string format, params object[] args)
            : base(1, format, args)
        {
            this.ShowUsage = true;
        }
    }
}
