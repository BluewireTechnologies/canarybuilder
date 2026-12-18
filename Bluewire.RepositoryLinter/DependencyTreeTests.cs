using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper;
using Bluewire.Common.GitWrapper.Model;
using NUnit.Framework;
using QuikGraph;
using QuikGraph.Algorithms.TopologicalSort;

namespace Bluewire.RepositoryLinter
{
    [TestFixture, Explicit]
    public class DependencyTreeTests
    {
        private GitSession session = null!;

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

        [Test]
        public async Task RenderOriginMasterGraph()
        {
            var tasks = await Task.WhenAll(Constants.Repositories.Select(GetProjects));
            var allProjects = tasks.SelectMany(x => x).ToArray();
            var allProjectsByName = allProjects.ToLookup(x => x.Project.Name);

            var graph = new BidirectionalGraph<SubjectRepository, Edge<SubjectRepository>>(allowParallelEdges: false);
            foreach (var source in allProjects)
            {
                graph.AddVertex(source.Repository);
                foreach (var dependency in source.Project.Packages)
                {
                    var matches = allProjectsByName[dependency.Name].ToArray();
                    if (!matches.Any()) continue;
                    // Ignore references to the same repository.
                    // If the project name is ambiguous, it probably refers to the instance in the same repository.
                    if (matches.Any(m => m.Repository == source.Repository)) continue;
                    if (matches.Length > 1)
                    {
                        Console.WriteLine($"Ambiguous project name: {dependency}");
                    }
                    foreach (var match in matches)
                    {
                        graph.AddVerticesAndEdge(new Edge<SubjectRepository>(source.Repository, match.Repository));
                    }
                }
            }

            var cycles = FindAllCycles(graph).ToArray();
            if (cycles.Any())
            {
                Console.WriteLine("Cycles detected:");
                foreach (var cycle in cycles)
                {
                    Console.WriteLine($" * {string.Join(" -> ", cycle.Select(x => x.Name))}");
                }
                BreakCycles(graph, cycles);
                Console.WriteLine();
            }

            var sort = new TopologicalSortAlgorithm<SubjectRepository, Edge<SubjectRepository>>(graph);
            sort.Compute();
            Console.WriteLine("Suggested update order:");
            foreach (var subject in sort.SortedVertices.Reverse())
            {
                TestContext.WriteLine($" * {subject.Name} (depends on {graph.OutDegree(subject)}, depended upon by {graph.InDegree(subject)})");
            }
        }

        private void BreakCycles(BidirectionalGraph<SubjectRepository, Edge<SubjectRepository>> graph, SubjectRepository[][] cycles)
        {
            if (!cycles.Any()) return;
            var remaining = cycles.ToList();
            while (remaining.Any())
            {
                var mostCommonVertex = cycles
                    .SelectMany(x => x)
                    .GroupBy(x => x)
                    .OrderByDescending(x => x.Count())
                    .Select(x => x.Key)
                    .First();
                var nextRemaining = new List<SubjectRepository[]>();
                foreach (var cycle in remaining)
                {
                    var index = Array.IndexOf(cycle,mostCommonVertex);
                    if (index < 0)
                    {
                        nextRemaining.Add(cycle);
                        continue;
                    }
                    var previousIndex = (index + cycle.Length - 1) % cycle.Length;
                    var previousVertex = cycle[previousIndex];
                    if (graph.TryGetEdge(previousVertex, mostCommonVertex, out var edge))
                    {
                        Console.WriteLine($"Ignoring dependency on {mostCommonVertex.Name} from {previousVertex.Name}");
                        graph.RemoveEdge(edge);
                    }
                }
                remaining = nextRemaining;
            }
        }

        private IEnumerable<SubjectRepository[]> FindAllCycles(IVertexListGraph<SubjectRepository, Edge<SubjectRepository>> graph)
        {
            foreach (var start in graph.Vertices)
            {
                var path = new List<SubjectRepository> { start };
                var onPath = new HashSet<SubjectRepository> { start };

                foreach (var cycle in Search(start)) yield return cycle.ToArray();

                IEnumerable<IReadOnlyList<SubjectRepository>> Search(SubjectRepository current)
                {
                    foreach (var edge in graph.OutEdges(current))
                    {
                        var next = edge.Target;

                        if (next == start)
                        {
                            yield return path.ToArray();
                        }
                        else if (StringComparer.OrdinalIgnoreCase.Compare(next.Name, start.Name) >= 0 && onPath.Add(next))
                        {
                            path.Add(next);

                            foreach (var cycle in Search(next)) yield return cycle;

                            path.RemoveAt(path.Count - 1);
                            onPath.Remove(next);
                        }
                    }
                }
            }
        }

        private async Task<ProjectSource[]> GetProjects(SubjectRepository subject)
        {
            var workingCopy = GetWorkingCopy(subject);
            var explorer = new RepositoryExplorer(workingCopy, subject);
            var projects = await explorer.GetProjectFiles(session, new Ref("origin/master"));
            return projects.Select(p => new ProjectSource { Project = p, Repository = subject }).ToArray();
        }

        public class ProjectSource
        {
            public ProjectFile Project { get; init; } = null!;
            public SubjectRepository Repository { get; init; } = null!;
        }
    }
}
