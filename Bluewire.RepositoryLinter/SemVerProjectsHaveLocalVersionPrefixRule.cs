using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Bluewire.Common.GitWrapper.Model;

namespace Bluewire.RepositoryLinter;

public class SemVerProjectsHaveLocalVersionPrefixRule
{
    private readonly SubjectRepository subject;

    public SemVerProjectsHaveLocalVersionPrefixRule(SubjectRepository subject)
    {
        this.subject = subject;
    }

    public IEnumerable<Failure> GetFailures(Ref branch, ImmutableArray<ProjectFile> projects)
    {
        if (!subject.GetBranchRules(branch).CheckSemVerProjectsHaveLocalVersionPrefix) yield break;

        foreach (var project in projects)
        {
            if (!project.Properties.Any(x => x.Name == "VersionPrefix")) continue;

            // Assume that if VersionPrefix is explicit then the build is set up to SemVer this project.

            if (!project.LocalPropertyNames.Contains("VersionPrefix"))
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = "Project specifies VersionPrefix but does not declare it TreatAsLocalProperty.",
                    Branch = branch,
                    ProjectFile = project,
                };
            }

            // Also need to suppress global Version values.
            if (!project.LocalPropertyNames.Contains("Version"))
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = "Project specifies VersionPrefix but does not declare Version as TreatAsLocalProperty.",
                    Branch = branch,
                    ProjectFile = project,
                };
            }
            else if (!project.Properties.Any(x => x.Name == "Version"))
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = "Project declares Version as TreatAsLocalProperty but does not define it.",
                    Branch = branch,
                    ProjectFile = project,
                };
            }
            else if (project.Properties.Any(x => x.Name == "Version" && x.Value != ""))
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = "Project specifies VersionPrefix but does not clear Version.",
                    Branch = branch,
                    ProjectFile = project,
                };
            }

            if (!project.UsesTargetFrameworksProperty && IsProbablyLibrary(project))
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = "Project specifies VersionPrefix but does not use TargetFrameworks.",
                    Branch = branch,
                    ProjectFile = project,
                };
            }
        }
    }

    private static bool IsProbablyLibrary(ProjectFile project)
    {
        if (project.Sdk?.Contains("Web") == true) return false;
        if (project.Properties.Any(x => x.Name == "OutputType" && x.Value == "Exe")) return false;
        return true;
    }
}
