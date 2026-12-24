using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Tools.Builds.Shared;
using Bluewire.Tools.GitRepository;
using McMaster.Extensions.CommandLineUtils;

namespace Bluewire.Tools.Runner.FindTickets
{
    public class ToolRunner : IToolRunner
    {
        public string Name => "find-tickets";

        public void Describe(TextWriter writer)
        {
            writer.WriteLine($"  {Name}: Find the tickets mentioned between two semantic versions (release, build number and optional semantic tag). Supply only one semantic version to produce a list of tickets to the head of the branch that build is found on.");
        }

        public async Task<int> RunMain(string[] args, string parentArgs)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);
            app.Name += parentArgs;

            var startSemverOption = app.Option<string>("-s|--start-semver <version>", "Starting (lower) semantic version (<major>.<minor>.<build>[-semtag]). Omit the semtag if you want all semantic version tags to be searched for a match in this order: release, rc, beta.", CommandOptionType.SingleValue);
            var endSemverOption = app.Option<string>("-e|--end-semver <version>", "Ending (higher) semantic version (<major>.<minor>.<build>[-semtag]). Omit the semtag if you want all semantic version tags to be searched for a match in this order: release, rc, beta.", CommandOptionType.SingleValue);
            var repositoryOption = app.Option<string>("--repository <path>", "Specify the repository to use. Default: current directory.", CommandOptionType.SingleValue);
            var repoOption = app.Option<string>("--repo <path>", "Alias for --repository.", CommandOptionType.SingleValue, x => x.DefaultValue = Environment.CurrentDirectory);
            var verboseOption = app.Option<bool>("-v|--verbose", "Log debug output to the console.", CommandOptionType.NoValue);

            app.UnrecognizedArgumentHandling = UnrecognizedArgumentHandling.CollectAndContinue;

            app.OnExecuteAsync(async token =>
            {
                var tool = new Impl
                {
                    StartSemanticVersion = startSemverOption.ParsedValue,
                    EndSemanticVersion = endSemverOption.ParsedValue,
                    WorkingCopyOrRepo = repositoryOption.ParsedValue ?? repoOption.ParsedValue,
                    Verbose = verboseOption.ParsedValue,
                    Out = app.Out,
                    Error = app.Error,
                };
                tool.ArgumentList.AddRange(app.RemainingArguments);

                try
                {
                    return await tool.Run();
                }
                catch (ErrorWithReturnCodeException ex)
                {
                    app.Error.WriteLine(ex.Message);
                    if (ex.ShowUsage) app.ShowHelp();
                    return ex.ExitCode;
                }
            });

            return await app.ExecuteAsync(args);
        }

        internal class Impl
        {
            public string StartSemanticVersion { get; set; }
            public string EndSemanticVersion { get; set; }

            public string WorkingCopyOrRepo { get; set; } = Environment.CurrentDirectory;
            public List<string> ArgumentList { get; } = new List<string>();

            public bool Verbose { get; set; }

            public TextWriter Out { get; set; }
            public TextWriter Error { get; set; }

            public async Task<int> Run()
            {
                TryInferArgumentsFromList();

                var git = await new GitFinder().FromEnvironment();
                var gitSession = new GitSession(git, Verbose ? new ConsoleInvocationLogger(Error) : null);
                var gitRepository = GetGitRepository(WorkingCopyOrRepo);

                var startCommitJob = new Builds.FindCommits.ResolveCommitFromSemanticVersion(StartSemanticVersion);
                var startBuilds = await startCommitJob.ResolveCommits(gitSession, gitRepository);
                if (startBuilds.Length > 1)
                {
                    Error.WriteLine("Ambiguous start build. Please supply a semantic tag.");
                    return 1;
                }
                if (startBuilds.Length == 0)
                {
                    Error.WriteLine("Could not find start build. Please check it's correct and your repo is up to date.");
                    return 2;
                }
                var startBuild = startBuilds[0];
                Build endBuild;

                if (!string.IsNullOrEmpty(EndSemanticVersion))
                {
                    var endCommitJob = new Builds.FindCommits.ResolveCommitFromSemanticVersion(EndSemanticVersion);
                    var endBuilds = await endCommitJob.ResolveCommits(gitSession, gitRepository);
                    if (endBuilds.Length > 1)
                    {
                        Error.WriteLine("Ambiguous end build. Please supply a semantic tag.");
                        return 3;
                    }
                    if (endBuilds.Length == 0)
                    {
                        Error.WriteLine("Could not find end build. Please check it's correct and your repo is up to date.");
                        return 4;
                    }
                    endBuild = endBuilds[0];
                }
                else
                {
                    var endCommit = await new RepositoryStructureInspector(gitSession).ResolveTagOrTipOfBranchForVersion(gitRepository, startBuild.SemanticVersion);
                    endBuild = new Build() { Commit = endCommit, SemanticVersion = null };
                }

                if (Verbose) Error.WriteLine($"Finding tickets between semantic version {startBuild.SemanticVersion} and {endBuild.SemanticVersion?.ToString() ?? endBuild.Commit}");
                var job = new Builds.FindTickets.ResolveTicketsBetweenRefs(startBuild.Commit, endBuild.Commit);
                var tickets = await job.ResolveTickets(gitSession, gitRepository);
                RenderTickets(tickets, Out);
                return 0;
            }

            private static void RenderTickets(string[] tickets, TextWriter writer)
            {
                foreach (var ticket in tickets)
                {
                    writer.WriteLine(ticket);
                }
            }

            private void TryInferArgumentsFromList()
            {
                if (!ArgumentList.Any()) return;
                if (ArgumentList.Count > 2)
                {
                    Error.WriteLine($"Excess arguments detected: {string.Join(" ", ArgumentList.Skip(1))}");
                    // Continue parsing the first two arguments.
                }

                StartSemanticVersion = ArgumentList.First().Trim();
                EndSemanticVersion = ArgumentList.ElementAtOrDefault(1)?.Trim();
            }

            private static Common.GitWrapper.GitRepository GetGitRepository(string path)
            {
                try
                {
                    return Common.GitWrapper.GitRepository.Find(path);
                }
                catch (Exception ex)
                {
                    throw new InvalidArgumentsException(ex);
                }
            }
        }
    }
}
