using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Conventions;
using Bluewire.Tools.Builds.FindBuild;
using Bluewire.Tools.Builds.Shared;
using Bluewire.Tools.GitRepository;
using McMaster.Extensions.CommandLineUtils;

namespace Bluewire.Tools.Runner.FindBuild
{
    public class ToolRunner : IToolRunner
    {
        public string Name => "find-build";

        public void Describe(TextWriter writer)
        {
            writer.WriteLine($"  {Name}: Determine build versions containing a given commit or pull request.");
        }

        public async Task<int> RunMain(string[] args, string parentArgs)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);
            app.Name += parentArgs;

            var pullRequestOption = app.Option<string>("-p|--pull-request <identifier>", "Resolve a pull request's merge commit to a build version.", CommandOptionType.SingleValue);
            var commitOption = app.Option<string>("-c|--commit|--sha1 <identifier>", "Resolve a commit hash to a build version.", CommandOptionType.SingleValue);
            var ticketOption = app.Option<string>("-t|--ticket <identifier>", "Resolve a ticket identifier to a build version.", CommandOptionType.SingleValue);
            var repositoryOption = app.Option<string>("--repository <path>", "Specify the repository to use. Default: current directory.", CommandOptionType.SingleValue);
            var repoOption = app.Option<string>("--repo <path>", "Alias for --repository.", CommandOptionType.SingleValue, x => x.DefaultValue = Environment.CurrentDirectory);
            var verboseOption = app.Option<bool>("-v|--verbose", "Log debug output to the console.", CommandOptionType.NoValue);

            app.UnrecognizedArgumentHandling = UnrecognizedArgumentHandling.CollectAndContinue;

            app.OnExecuteAsync(async token =>
            {
                var tool = new Impl
                {
                    WorkingCopyOrRepo = repositoryOption.ParsedValue ?? repoOption.ParsedValue,
                    Verbose = verboseOption.ParsedValue,
                    Out = app.Out,
                    Error = app.Error,
                };
                if (pullRequestOption.HasValue()) tool.Request(RequestType.PullRequest, pullRequestOption.ParsedValue);
                if (commitOption.HasValue()) tool.Request(RequestType.Commit, commitOption.ParsedValue);
                if (ticketOption.HasValue()) tool.Request(RequestType.TicketIdentifier, ticketOption.ParsedValue);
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

        class Impl
        {
            public RequestType RequestType { get; private set; }
            public string Identifier { get; private set; }

            public void Request(RequestType type, string identifier)
            {
                if (RequestType != RequestType.None) throw new InvalidArgumentsException("Only one of --commit, --pull-request or --ticket may be specified.");
                RequestType = type;
                Identifier = identifier;
            }

            public string WorkingCopyOrRepo { get; set; } = Environment.CurrentDirectory;
            public List<string> ArgumentList { get; } = new List<string>();

            public bool Verbose { get; set; }

            public TextWriter Out { get; set; }
            public TextWriter Error { get; set; }

            public async Task<int> Run()
            {
                try
                {
                    TryInferArgumentsFromList();

                    var job = CreateJob();

                    var git = await new GitFinder().FromEnvironment();
                    var gitSession = new GitSession(git, Verbose ? new ConsoleInvocationLogger(Error) : null);

                    var gitRepository = GetGitRepository(WorkingCopyOrRepo);

                    var buildNumbers = await job.ResolveBuildVersions(gitSession, gitRepository);

                    foreach (var buildNumber in buildNumbers) Out.WriteLine(buildNumber);

                    return 0;
                }
                catch (RepositoryStructureException ex)
                {
                    throw new ErrorWithReturnCodeException(3, ex.Message);
                }
                catch (RefNotFoundException ex)
                {
                    throw new ErrorWithReturnCodeException(3, ex.Message);
                }
                catch (PullRequestMergeNotFoundException ex)
                {
                    throw new ErrorWithReturnCodeException(3, ex.Message);
                }
                catch (PullRequestMergesHaveNoCommonParentException ex)
                {
                    throw new ErrorWithReturnCodeException(3, $"{ex.Message} Please specify a commit instead.");
                }
                catch (CannotDetermineBuildNumberException ex)
                {
                    throw new ErrorWithReturnCodeException(4, ex.Message);
                }
                catch (NoCommitsReferenceTicketIdentifierException ex)
                {
                    throw new ErrorWithReturnCodeException(3, ex.Message);
                }
            }

            private void TryInferArgumentsFromList()
            {
                if (!ArgumentList.Any()) return;
                if (RequestType != RequestType.None)
                {
                    Error.WriteLine($"Excess arguments detected: {String.Join(" ", ArgumentList)}");
                    return;
                }
                if (ArgumentList.Count > 1)
                {
                    Error.WriteLine($"Excess arguments detected: {String.Join(" ", ArgumentList.Skip(1))}");
                    // Continue parsing the first argument.
                }

                var unqualifiedArgument = ArgumentList.First().Trim();

                if (unqualifiedArgument.StartsWith("#"))
                {
                    Request(RequestType.PullRequest, unqualifiedArgument);
                }
                else if (Patterns.TicketIdentifierOnly.IsMatch(unqualifiedArgument))
                {
                    Request(RequestType.TicketIdentifier, unqualifiedArgument);
                }
                else
                {
                    Request(RequestType.Commit, unqualifiedArgument);
                }
            }

            private IBuildVersionResolutionJob CreateJob()
            {
                switch (RequestType)
                {
                    case RequestType.Commit:
                        if (Verbose) Error.WriteLine($"Resolving build versions from commit {Identifier}");
                        return new ResolveBuildVersionsFromCommit(Identifier);

                    case RequestType.TicketIdentifier:
                        var trimmedTicketNumber = Identifier.Trim();
                        if (!Patterns.TicketIdentifierOnly.IsMatch(trimmedTicketNumber)) throw new ErrorWithReturnCodeException(3, $"Ticket identifier {trimmedTicketNumber} did not match the expected format.");

                        if (Verbose) Error.WriteLine($"Resolving build versions from ticket identifier {trimmedTicketNumber}");
                        return new ResolveBuildVersionsFromTicketIdentifier(trimmedTicketNumber);

                    case RequestType.PullRequest:
                        int prNumber;
                        if (!int.TryParse(Identifier.Trim().TrimStart('#'), out prNumber)) throw new ErrorWithReturnCodeException(3, $"Could not parse PR number {Identifier}.");

                        if (Verbose) Error.WriteLine($"Resolving build versions from GitHub PR #{prNumber}");
                        return new ResolveBuildVersionsFromGitHubPullRequest(prNumber);
                }
                throw new InvalidArgumentsException("One of --commit, --pull-request or --ticket must be specified.");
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

        public enum RequestType
        {
            None,
            PullRequest,
            Commit,
            TicketIdentifier
        }
    }
}
