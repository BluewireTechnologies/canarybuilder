using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Common.GitWrapper.Model;

namespace Bluewire.RepositoryLinter;

public class BuildScriptsReader
{
    private readonly IGitFilesystemContext workingCopyOrRepo;

    public BuildScriptsReader(IGitFilesystemContext workingCopyOrRepo)
    {
        this.workingCopyOrRepo = workingCopyOrRepo;
    }

    public async Task<BuildScriptsState> Read(GitSession session)
    {
        // Change these to point at the build script versions to use.
        // Should be origin/master by default, unless testing changes.
        var branch = new Ref("origin/master");
        var prefix = "standard/repository-v3/";

        var items = await session.ListPaths(workingCopyOrRepo, branch,
            new ListPathsOptions
            {
                Mode = ListPathsOptions.ListPathsMode.RecursiveFilesOnly,
                PathFilter = FileShouldMatchExactly,
            });

        if (!items.Any()) throw new Exception($"No build scripts found: {prefix}");

        var files = new List<BuildScriptsState.File>();
        foreach (var item in items)
        {
            var relativePath = item.Path.Substring(prefix.Length);
            using (var ms = new MemoryStream())
            {
                await session.ReadBlob(workingCopyOrRepo, item.ObjectName, ms);
                var content = ms.ToArray();

                files.Add(new BuildScriptsState.File
                {
                    Path = relativePath,
                    Content = content,
                    Hash = HashUtil.Hash(content),
                });
            }
        }
        return new BuildScriptsState
        {
            Files = files.ToImmutableArray(),
        };

        bool FileShouldMatchExactly(string path)
        {
            // Only check scripts from the current repository pattern.
            if (!path.StartsWith(prefix)) return false;
            // Do not require README.md file to have been copied across.
            if (Path.GetFileName(path) == "README.md") return false;
            // Build.props is expected to be modified locally.
            if (Path.GetFileName(path) == "Build.props") return false;

            return true;
        }
    }
}
