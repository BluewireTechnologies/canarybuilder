using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Bluewire.Common.GitWrapper.Model;

namespace Bluewire.RepositoryLinter;

public class TestProjectsHaveNecessaryDependenciesRule
{
    private readonly SubjectRepository subject;

    public TestProjectsHaveNecessaryDependenciesRule(SubjectRepository subject)
    {
        this.subject = subject;
    }

    public IEnumerable<Failure> GetFailures(Ref branch, ImmutableArray<ProjectFile> projects)
    {
        if (!subject.GetBranchRules(branch).CheckTargetFrameworks) yield break;

        foreach (var project in projects)
        {
            // If it doesn't end in 'Tests' or 'Test' it's not a test project.
            if (!project.Name.EndsWith("Tests") && !project.Name.EndsWith("Test")) continue;
            // If it targets .NET Framework it probably doesn't need specific dependencies.
            if (!RequiresTestProjectDependencies(project)) continue;

            var required = GetRequiredPackageNames(project);
            if (!required.Any())
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = "Unrecognised test framework",
                    Branch = branch,
                    ProjectFile = project,
                };
                continue;
            }

            var missing = required.Except(project.Packages.Select(x => x.Name)).ToArray();
            if (missing.Any())
            {
                foreach (var package in missing)
                {
                    yield return new Failure
                    {
                        Subject = subject,
                        Message = $"Missing test dependency: {package}",
                        Branch = branch,
                        ProjectFile = project,
                    };
                }
            }
        }
    }

    private static string[] NUnitRequiredPackages => new []
    {
        "Microsoft.NET.Test.Sdk",
        "NUnit3TestAdapter",
        "TeamCity.VSTest.TestAdapter",
    };

    private static string[] XUnitRequiredPackages => new []
    {
        "Microsoft.NET.Test.Sdk",
        "xunit.runner.visualstudio",
    };

    private static string[] GetRequiredPackageNames(ProjectFile project)
    {
        if (project.Packages.Select(p => p.Name).Contains("NUnit", StringComparer.OrdinalIgnoreCase)) return NUnitRequiredPackages;
        if (project.Packages.Select(p => p.Name).Contains("xunit", StringComparer.OrdinalIgnoreCase)) return XUnitRequiredPackages;

        // Unknown.
        return Array.Empty<string>();
    }

    private static bool RequiresTestProjectDependencies(ProjectFile project)
    {
        foreach (var framework in project.TargetFrameworks)
        {
            var m = rxNetVersion.Match(framework.Trim());
            if (!m.Success) continue;

            var versionString = m.Groups["version"].Value;
            if (!decimal.TryParse(versionString, CultureInfo.InvariantCulture, out var version)) continue;

            // .NET 5+ should specify one decimal place to distinguish from .NET Framework, eg. net11 vs net11.0.
            if (versionString.Contains(".0")) return true;

            switch (versionString)
            {
                // Known .NET Framework versions.
                case "11":
                case "20":
                case "35":
                case "40":
                case "403":
                case "45":
                case "451":
                case "452":
                case "46":
                case "461":
                case "462":
                case "47":
                case "471":
                case "472":
                case "48":
                case "481":
                    continue;
            }

            // Probably modern .NET.
            return true;
        }
        return false;
    }

    // For this purpose, we only care about a subset of valid TFMs.
    private static readonly Regex rxNetVersion = new Regex(@"^net?(?<version>\d+(\.\d+)?)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
}
