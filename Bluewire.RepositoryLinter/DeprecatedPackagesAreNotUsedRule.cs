using System.Collections.Generic;
using System.Collections.Immutable;
using Bluewire.Common.GitWrapper.Model;

namespace Bluewire.RepositoryLinter;

public class DeprecatedPackagesAreNotUsedRule
{
    private readonly SubjectRepository subject;

    public DeprecatedPackagesAreNotUsedRule(SubjectRepository subject)
    {
        this.subject = subject;
    }

    public IEnumerable<Failure> GetFailures(Ref branch, ImmutableArray<ProjectFile> projects)
    {
        if (!subject.GetBranchRules(branch).CheckDeprecatedPackages) yield break;

        foreach (var project in projects)
        {
            foreach (var package in project.Packages)
            {
                if (!Constants.DeprecatedPackages.Contains(package.Name)) continue;

                yield return new Failure
                {
                    Subject = subject,
                    Message = $"Package {package.Name} is deprecated",
                    Branch = branch,
                    ProjectFile = project,
                };
            }
        }
    }
}
