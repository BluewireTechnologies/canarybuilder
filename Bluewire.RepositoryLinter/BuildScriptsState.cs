using System.Collections.Immutable;

namespace Bluewire.RepositoryLinter;

public class BuildScriptsState
{
    public ImmutableArray<File> Files { get; init; }

    public class File
    {
        public required string Path { get; init; }
        public required byte[] Content { get ;init; }
        public required byte[] Hash { get; init; }
    }
}
