
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Bluewire.Common.GitWrapper;
using Bluewire.Common.GitWrapper.Model;

namespace Bluewire.RepositoryLinter;

public class BuildScriptsAreUpToDateRule
{
    private readonly SubjectRepository subject;
    private readonly IGitFilesystemContext workingCopyOrRepo;
    private readonly GitSession session;
    private readonly BuildScriptsState buildScripts;

    public BuildScriptsAreUpToDateRule(SubjectRepository subject, IGitFilesystemContext workingCopyOrRepo, GitSession session, BuildScriptsState buildScripts)
    {
        this.subject = subject;
        this.workingCopyOrRepo = workingCopyOrRepo;
        this.session = session;
        this.buildScripts = buildScripts;
    }

    public IEnumerable<Failure> GetFailures(Ref branch, ImmutableArray<ProjectFile> projects)
    {
        if (!subject.GetBranchRules(branch).CheckBuildScripts) yield break;

        var filePaths = buildScripts.Files.Select(x => x.Path).ToHashSet();

        var items = session.ListPaths(workingCopyOrRepo, branch,
            new ListPathsOptions
            {
                Mode = ListPathsOptions.ListPathsMode.RecursiveFilesOnly,
                PathFilter = x => filePaths.Contains(x),
            }).GetAwaiter().GetResult();

        if (!items.Any())
        {
            yield return new Failure
            {
                Subject = subject,
                Message = "No build scripts found.",
                Branch = branch,
                ProjectFile = null,
            };
            yield break;
        }

        var files = new List<BuildScriptsState.File>();
        foreach (var item in items)
        {
            using (var ms = new MemoryStream())
            {
                session.ReadBlob(workingCopyOrRepo, item.ObjectName, ms).GetAwaiter().GetResult();
                var content = ms.ToArray();

                files.Add(new BuildScriptsState.File
                {
                    Path = item.Path,
                    Content = content,
                    Hash = HashUtil.Hash(content),
                });
            }
        }

        foreach (var source in buildScripts.Files)
        {
            var target = files.FirstOrDefault(x => x.Path == source.Path);
            if (target == null)
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = $"Build script not present: {source.Path}",
                    Branch = branch,
                    ProjectFile = null,
                };
                continue;
            }
            if (!source.Hash.SequenceEqual(target.Hash))
            {
                yield return new Failure
                {
                    Subject = subject,
                    Message = $"Build script does not match current version: {source.Path}",
                    Branch = branch,
                    ProjectFile = null,
                };
            }
        }
    }
}
