using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Common.GitWrapper.Model;
using NUnit.Framework;

namespace Bluewire.RepositoryLinter
{
    [TestFixture]
    public class LintTests
    {
        private GitSession session = null!;
        private BuildScriptsState? buildScriptsState = null;

        [SetUp]
        public async Task OneTimeSetUp()
        {
            buildScriptsState = null;
        }

        private async Task<BuildScriptsState> GetBuildScriptsState()
        {
            if (buildScriptsState != null) return buildScriptsState;
            var reader = new BuildScriptsReader(GetWorkingCopy(new SubjectRepository("build-tools")));
            buildScriptsState = await reader.Read(await Default.GitSession());
            return buildScriptsState;
        }

        [SetUp]
        public async Task SetUp()
        {
            session = await Default.GitSession();
        }

        private const string LocalWorkspaceRoot = @"e:\dev";

        private IGitFilesystemContext GetWorkingCopy(SubjectRepository subject)
        {
            var path = Path.Combine(LocalWorkspaceRoot, subject.Name);
            var workingCopy = new GitWorkingCopy(path);
            workingCopy.CheckExistence();
            workingCopy.GetDefaultRepository();
            return workingCopy;
        }

        /// <summary>
        /// Checks all rules at once. Faster than doing them individually as information is fetched only once.
        /// </summary>
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task AllRules(SubjectRepository subject)
        {
            var buildScripts = await GetBuildScriptsState();
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.HasAnyRules))
            {
                var failures = new List<Failure>();
                failures.AddRange(new ProjectCouldBeExploredRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new ProjectDependenciesCouldBeResolvedRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new BuildScriptsAreUpToDateRule(subject, workingCopy, session, buildScripts).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new NoPreReleasePackagesRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new TargetFrameworkVersionsAreBlessedRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new PackagesAreUpToDateRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new PackagesAreSupportedByBuildAgentsRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new SemVerProjectsHaveLocalVersionPrefixRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new OctopusVariablesMatchDocumentationRule(subject, workingCopy, session).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new Log4NetLoggersUseAppenderRefRule(subject, workingCopy, session).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new TestProjectsHaveNecessaryDependenciesRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));
                failures.AddRange(new DeprecatedPackagesAreNotUsedRule(subject).GetFailures(branchCase.Branch, branchCase.Projects));

                if (!failures.Any()) continue;

                TestContext.WriteLine($"Branch {branchCase.Branch}: {failures.Count} failure(s)");
                foreach (var failure in failures.Where(x => x.ProjectFile == null))
                {
                    TestContext.WriteLine($"   * {failure.Message}");
                }
                foreach (var byProject in failures.Where(x => x.ProjectFile != null).GroupBy(x => x.ProjectFile))
                {
                    TestContext.WriteLine($" * Project {byProject.Key!.Path}: {byProject.Count()} failure(s)");
                    foreach (var failure in byProject)
                    {
                        TestContext.WriteLine($"   * {failure.Message}");
                    }
                }
                failureCount += failures.Count;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task ProjectCouldBeExplored(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.ReportLoadFailures))
            {
                var failures = new ProjectCouldBeExploredRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task ProjectDependenciesCouldBeResolved(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.ReportLoadFailures))
            {
                var failures = new ProjectDependenciesCouldBeResolvedRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task BuildScriptsAreUpToDate(SubjectRepository subject)
        {
            var buildScripts = await GetBuildScriptsState();
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckBuildScripts))
            {
                var failures = new BuildScriptsAreUpToDateRule(subject, workingCopy, session, buildScripts).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task NoPreReleasePackages(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckPreReleasePackages))
            {
                var failures = new NoPreReleasePackagesRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task TargetFrameworkVersionsAreBlessed(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckTargetFrameworks))
            {
                var failures = new TargetFrameworkVersionsAreBlessedRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task PackagesAreUpToDate(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckMinimumPackageVersions))
            {
                var failures = new PackagesAreUpToDateRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task PackagesAreSupportedByBuildAgents(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckMaximumPackageVersions))
            {
                var failures = new PackagesAreSupportedByBuildAgentsRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task SemVerProjectsHaveLocalVersionPrefix(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckSemVerProjectsHaveLocalVersionPrefix))
            {
                var failures = new SemVerProjectsHaveLocalVersionPrefixRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task OctopusVariablesMatchDocumentation(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckOctopusVariablesMatchDocumentation))
            {
                var failures = new OctopusVariablesMatchDocumentationRule(subject, workingCopy, session).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task Log4NetLoggersUseAppenderRef(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckLog4NetLoggersUseAppenderRef))
            {
                var failures = new Log4NetLoggersUseAppenderRefRule(subject, workingCopy, session).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task TestProjectsHaveNecessaryDependencies(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckTestProjectDependencies))
            {
                var failures = new TestProjectsHaveNecessaryDependenciesRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        [Explicit]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task DeprecatedPackagesAreNotUsed(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);

            var failureCount = 0;
            await foreach (var branchCase in explorer.GetProjectFiles(session, x => x.CheckDeprecatedPackages))
            {
                var failures = new DeprecatedPackagesAreNotUsedRule(subject).GetFailures(branchCase.Branch, branchCase.Projects).ToArray();
                ReportForSingleRule(branchCase.Branch, failures);
                failureCount += failures.Length;
            }
            Assert.That(failureCount, Is.Zero);
        }

        private static void ReportForSingleRule(Ref branch, IReadOnlyCollection<Failure> failures)
        {
            TestContext.WriteLine($"Branch {branch}: {failures.Count} failure(s)");
            foreach (var failure in failures)
            {
                if (failure.ProjectFile != null)
                {
                    TestContext.WriteLine($" * Project {failure.ProjectFile.Path}: {failure.Message}");
                }
                else
                {
                    TestContext.WriteLine($" * {failure.Message}");
                }
            }
        }
    }
}
