using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Common.GitWrapper.Model;
using CliWrap;
using McMaster.Extensions.CommandLineUtils;

namespace RefCleaner
{
    class Program
    {
        static async Task<int> Main(string[] args)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);

            var repositoryOption = app.Option<string>("--repository <path>", "Use the specified repository as the source of tag and branch information.", CommandOptionType.SingleValue);
            var repoOption = app.Option<string>("--repo <path>", "Alias for --repository.", CommandOptionType.SingleValue);
            var remoteOption = app.Option<string>("--remote <name>", "Target the specified remote for cleanup", CommandOptionType.SingleValue);
            var aggressiveOption = app.Option<bool>("--aggressive", "Include all branches which are not identified as 'must keep', rather than just those marked 'discardable'.", CommandOptionType.NoValue);
            var verboseOption = app.Option<bool>("-v|--verbose", "Log debug output to the console.", CommandOptionType.NoValue);

            app.OnExecuteAsync(async token =>
            {
                var program = new Program
                {
                    RepositoryPath = repositoryOption.ParsedValue ?? repoOption.ParsedValue,
                    RemoteName = remoteOption.ParsedValue,
                    Aggressive = aggressiveOption.ParsedValue,
                    Verbose = verboseOption.ParsedValue,
                };

                try
                {
                    return await program.Run(app.Out, app.Error);
                }
                catch (InvalidArgumentsException ex)
                {
                    app.Error.WriteLine(ex.Message);
                    return 1;
                }
            });

            return await app.ExecuteAsync(args);
        }

        public string RepositoryPath { get; set; }
        public string RemoteName { get; set; }
        public bool Aggressive { get; set; }
        public bool Verbose { get; set; }

        private async Task<int> Run(TextWriter stdout, TextWriter stderr)
        {
            if (string.IsNullOrWhiteSpace(RepositoryPath)) throw new InvalidArgumentsException($"The --repository parameter must be specified.");
            var factory = new RefCollectorFactory(RepositoryPath, RemoteName, Verbose ? new ConsoleInvocationLogger(stderr) : null) { Aggressive = Aggressive };

            var collectors = new List<IRefCollector>
            {
                await factory.CreateExpiredCanaryTagCollector(),
                await factory.CreateBranchCollectors()
            };

            var refs = new List<Ref>();
            foreach (var collector in collectors)
            {
                refs.AddRange(await collector.CollectRefs());
            }

            foreach (var @ref in refs.Distinct())
            {
                stdout.WriteLine(@ref);
            }

            return 0;
        }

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

            public IConsoleInvocationLogScope Create() => this;
            public IConsoleInvocationLogScope CreateMinor() => this;

            Command IConsoleInvocationLogScope.LogOutputs(Command command)
            {
                return command
                    .TeeStandardOutput(l => WriteLine($"  [STDOUT]  {l}"))
                    .TeeStandardError(l => WriteLine($"  [STDERR]  {l}"));
            }

            void IConsoleInvocationLogScope.LogResult(CommandResult result, bool ignoreExitCode) { }
        }
    }
}
