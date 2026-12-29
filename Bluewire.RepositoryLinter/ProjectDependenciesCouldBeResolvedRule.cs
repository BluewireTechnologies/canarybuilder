using System.Collections.Generic;
using System.Collections.Immutable;
using Bluewire.Common.GitWrapper.Model;

namespace Bluewire.RepositoryLinter;

public class ProjectDependenciesCouldBeResolvedRule
{
    private readonly SubjectRepository subject;

    public ProjectDependenciesCouldBeResolvedRule(SubjectRepository subject)
    {
        this.subject = subject;
    }

    public IEnumerable<Failure> GetFailures(Ref branch, ImmutableArray<ProjectFile> projects)
    {
        if (!subject.GetBranchRules(branch).ReportLoadFailures) yield break;

        foreach (var project in projects)
        {
            foreach (var dependency in project.Dependencies)
            {
                if (dependency.Project == null)
                {
                    yield return new Failure
                    {
                        Subject = subject,
                        Message = $"Dependency {dependency.RelativePath} was not resolved.",
                        Branch = branch,
                        ProjectFile = project,
                    };
                }
            }
        }
    }
}
