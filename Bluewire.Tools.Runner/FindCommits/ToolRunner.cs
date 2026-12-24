using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Tools.Builds.Shared;
using Bluewire.Tools.Builds.FindBuild;
using Bluewire.Conventions;
using McMaster.Extensions.CommandLineUtils;

namespace Bluewire.Tools.Runner.FindCommits
{
    public class ToolRunner : IToolRunner
    {
        public string Name => "find-commits";

        public void Describe(TextWriter writer)
        {
            writer.WriteLine($"  {Name}: Find the commit hash(es) for the specified semantic version (release, build number and optional semantic tag).");
        }

        public async Task<int> RunMain(string[] args, string parentArgs)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);
            app.Name += parentArgs;

            var semverOption = app.Option<string>("-s|--semver <version>", "Resolve a commit hash for a semantic version (<major>.<minor>.<build>[-semtag]). Omit the semtag if you want all semantic version tags to be searched.", CommandOptionType.SingleValue);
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
                if (semverOption.HasValue()) tool.Request(RequestType.SemanticVersion, semverOption.ParsedValue);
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

                    var builds = await job.ResolveCommits(gitSession, gitRepository);

                    if (builds.Length == 0)
                    {
                        Console.Error.WriteLine("No commits found for that build. Try running 'git fetch' to update your repo.");
                        return 1;
                    }
                    else
                    {
                        var originalBuilds = await FindOriginalBuildNumbers(builds, gitSession, gitRepository);
                        var selectedBuilds = BuildUtils.DeduplicateAndPrioritiseResult(originalBuilds);
                        foreach (var build in selectedBuilds)
                        {
                            Console.WriteLine(build);
                        }
                    }

                    return 0;
                }
                catch (RefNotFoundException ex)
                {
                    throw new ErrorWithReturnCodeException(3, ex.Message);
                }
            }

            private async static Task<Build[]> FindOriginalBuildNumbers(Build[] builds, GitSession session, Common.GitWrapper.GitRepository repository)
            {
                List<Build> originalBuilds = new List<Build>();

                // The actual build number to be rendered to the user needs to be calculated because otherwise builds
                // that were originally built as beta will be marked as rc or release if those branches have since been created.
                foreach (var build in builds)
                {
                    var originalBuildVersions = await new ResolveBuildVersionsFromCommit(build.Commit).ResolveBuildVersions(session, repository);
                    originalBuilds.Add(new Build() { SemanticVersion = SemanticVersion.FindEarliestSemanticTag(originalBuildVersions), Commit = build.Commit});
                }

                return originalBuilds.ToArray();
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

                Request(RequestType.SemanticVersion, unqualifiedArgument);
            }

            private Builds.FindCommits.IBuildVersionResolutionJob CreateJob()
            {
                switch (RequestType)
                {
                    case RequestType.SemanticVersion:
                        if (Verbose) Error.WriteLine($"Resolving commit from semantic version {Identifier}");
                        return new Builds.FindCommits.ResolveCommitFromSemanticVersion(Identifier);
                }
                throw new InvalidArgumentsException("Semantic version (--semver) must be specified.");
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
            SemanticVersion
        }
    }
}
