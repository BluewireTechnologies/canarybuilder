using System;

namespace Bluewire.Tools.Runner
{
    public class ErrorWithReturnCodeException : ApplicationException
    {
        public int ExitCode { get; private set; }

        public bool ShowUsage { get; protected set; }

        public ErrorWithReturnCodeException(int code, string format, params object[] args)
            : base(string.Format(format, args))
        {
            this.ExitCode = code;
        }
    }
}
