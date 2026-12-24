using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using CanaryCollector.Collectors;
using CanaryCollector.Model;
using CanaryCollector.Remote;
using CanaryCollector.Remote.Jira;
using CliWrap;
using McMaster.Extensions.CommandLineUtils;

namespace CanaryCollector
{
    class Program
    {
        static async Task<int> Main(string[] args)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);

            var pendingOption = app.Option<bool>("--pending", "Include tickets pending review.", CommandOptionType.NoValue);
            var tagOption = app.Option<string>("--tag <tag>", "Include tickets with the specified tag.", CommandOptionType.MultipleValue);
            var urlOption = app.Option<Uri>("--url <url>", "Include branches listed by the specified resource. Currently only Google Docs spreadsheets are supported.", CommandOptionType.MultipleValue);
            var jiraOption = app.Option<Uri>("--jira <url>", "Use the specified Jira URL as the source of tickets.", CommandOptionType.SingleValue);
            var repositoryOption = app.Option<string>("--repository <path>", "Use the specified repository as the source of branches.", CommandOptionType.SingleValue);
            var repoOption = app.Option<string>("--repo <path>", "Alias for --repository.", CommandOptionType.SingleValue);
            var verboseOption = app.Option<bool>("-v|--verbose", "Log debug output to the console.", CommandOptionType.NoValue);

            app.OnExecuteAsync(async token =>
            {
                var program = new Program
                {
                    IncludePending = pendingOption.ParsedValue,
                    JiraUri = jiraOption.ParsedValue,
                    RepositoryPath = repositoryOption.ParsedValue ?? repoOption.ParsedValue,
                    Verbose = verboseOption.ParsedValue,
                };
                program.IncludeTags.UnionWith(tagOption.ParsedValues);
                program.IncludeUris.UnionWith(urlOption.ParsedValues);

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

        public ISet<string> IncludeTags { get; } = new HashSet<string>();
        public ISet<Uri> IncludeUris { get; } = new HashSet<Uri>();
        public bool IncludePending { get; set; }

        public Uri JiraUri { get; set; }
        public string RepositoryPath { get; set; }

        public bool Verbose { get; set; }

        private async Task<int> Run(TextWriter stdout, TextWriter stderr)
        {
            var factory = new BranchCollectorFactory(GetTicketProviderFactory(), RepositoryPath, Verbose ? new ConsoleInvocationLogger(stderr) : null);

            var collectors = new List<IBranchCollector>();
            collectors.AddRange(factory.CreateUriCollectors(IncludeUris));
            collectors.AddRange(await factory.CreateTagCollectors(IncludeTags));
            if (IncludePending) collectors.Add(await factory.CreatePendingCollector());
            if (!collectors.Any()) throw new InvalidArgumentsException("Nothing to do. Please specify --pending, --tag or --uri.");

            var branches = new List<Branch>();
            foreach (var collector in collectors)
            {
                branches.AddRange(await collector.CollectBranches());
            }

            foreach (var branch in DeduplicateBranchesByName(branches))
            {
                stdout.WriteLine(branch.Name);
            }

            return 0;
        }

        private ITicketProviderFactory GetTicketProviderFactory()
        {
            if (JiraUri != null) return new JiraTicketProviderFactory(JiraUri);
            return new NoTicketProviderFactory();
        }

        private IEnumerable<Branch> DeduplicateBranchesByName(IEnumerable<Branch> branches)
        {
            var seen = new HashSet<string>();
            foreach (var branch in branches)
            {
                if (seen.Add(branch.Name))
                {
                    yield return branch;
                }
            }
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
