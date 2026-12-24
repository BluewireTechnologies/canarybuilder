using System;
using System.IO;
using Bluewire.Common.GitWrapper;
using CliWrap;

namespace Bluewire.Tools.Runner
{
    class ConsoleInvocationLogger : IConsoleInvocationLogger, IConsoleInvocationLogScope
    {
        private readonly TextWriter stderr;

        public ConsoleInvocationLogger(TextWriter stderr)
        {
            this.stderr = stderr;
        }

        private void WriteLine(string line)
        {
            stderr.WriteLine(line);
        }

        private void WriteElapsedTime(TimeSpan elapsed)
        {
            WriteLine($"  [TIME]  {elapsed}");
        }

        public IConsoleInvocationLogScope Create() => this;
        public  IConsoleInvocationLogScope CreateMinor() => this;

        Command IConsoleInvocationLogScope.LogOutputs(Command command)
        {
            WriteLine($" [SHELL]  {command}");

            return command
                .TeeStandardOutput(l => WriteLine($"  [STDOUT]  {l}"))
                .TeeStandardError(l => WriteLine($"  [STDERR]  {l}"));
        }

        void IConsoleInvocationLogScope.LogResult(CommandResult result, bool ignoreExitCode)
        {
            WriteElapsedTime(result.RunTime);
        }
    }
}
