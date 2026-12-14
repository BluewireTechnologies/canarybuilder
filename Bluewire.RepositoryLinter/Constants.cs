using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Bluewire.Common.GitWrapper.Model;
using Bluewire.Conventions;

namespace Bluewire.RepositoryLinter;

public class Constants
{
    /// <summary>
    /// Repositories which need linting, and rules for selecting branches.
    /// </summary>
    public static readonly ImmutableArray<SubjectRepository> Repositories = new []
    {
        new SubjectRepository("epro")
        {
            GetBranchRules = x =>
            {
                if (new Ref("origin/master").Equals(x)) return BranchRules.All with { CheckBuildScripts = false };
                if (!RefHelper.IsInHierarchy("origin", x)) return BranchRules.None;
                var name = RefHelper.Unqualify("origin", x);
                if (!StructuredBranch.TryParse(name, out var branch)) return BranchRules.None;
                if (branch.Namespace != "release" &&
                    branch.Namespace != "backport" &&
                    branch.Namespace != "candidate")
                {
                    return BranchRules.None;
                }

                switch (branch.Name)
                {
                    // Specific versions:
                }

                if (!Version.TryParse(branch.Name, out var version)) return BranchRules.None;
                if (version >= new Version(27, 01)) return new BranchRules { CheckPreReleasePackages = true, CheckTargetFrameworks = true };
                if (version >= new Version(25, 01)) return new BranchRules { CheckPreReleasePackages = true };
                return BranchRules.None;
            },
        },
        new SubjectRepository("epro-document-backup"),
        new SubjectRepository("epro-filedrop"),
        new SubjectRepository("epro-masterfiles"),
        new SubjectRepository("epro-metaparser"),
        new SubjectRepository("epro-ocr"),
        new SubjectRepository("epro-glass"),

        new SubjectRepository("server-monitor"),
        new SubjectRepository("speech-tools"),
        new SubjectRepository("third-party-integrations"),
        new SubjectRepository("LargeCollections"),
        new SubjectRepository("Bluewire.Analysers")
        {
            GetBranchRules = x =>
            {
                if (new Ref("origin/master").Equals(x)) return BranchRules.All with { CheckBuildScripts = false };
                return BranchRules.None;
            }
        },

        new SubjectRepository("Bluewire.AI"),
        new SubjectRepository("Bluewire.Build"),
        new SubjectRepository("Bluewire.Common"),
        new SubjectRepository("Bluewire.Common.Console"),
        new SubjectRepository("Bluewire.DataTools")
        {
            GetBranchRules = x =>
            {
                if (new Ref("origin/master").Equals(x)) return BranchRules.All with { CheckBuildScripts = false };
                return BranchRules.None;
            }
        },
        new SubjectRepository("Bluewire.Deployment"),
        new SubjectRepository("Bluewire.Dictation"),
        new SubjectRepository("Bluewire.Epro.Scripting"),
        new SubjectRepository("Bluewire.Indexing"),
        new SubjectRepository("Bluewire.Licensing"),
        new SubjectRepository("Bluewire.Metrics"),
        new SubjectRepository("Bluewire.NHibernate.History"),
        new SubjectRepository("Bluewire.Snomed"),
        new SubjectRepository("Bluewire.Speech"),
        new SubjectRepository("Bluewire.Text"),
        new SubjectRepository("Bluewire.Webhooks"),

        new SubjectRepository("canarybuilder"),
        new SubjectRepository("document-splitter")
        {
            GetBranchRules = x =>
            {
                if (new Ref("origin/master").Equals(x)) return BranchRules.All with { CheckBuildScripts = false };
                return BranchRules.None;
            }
        },
        new SubjectRepository("jira-reporting"),
    }.ToImmutableArray();

    public static readonly ImmutableHashSet<string> BlessedTargetFrameworks = new []
    {
        "net48",
        //"netstandard1.0",
        //"netstandard1.3",
        //"netstandard1.6",
        "netstandard2.0",
        "netstandard2.1",
        "net6", // Used by code analysers.
        "net10.0",
        "net10.0-windows",
    }.ToImmutableHashSet();

    public static readonly ImmutableHashSet<string> ToleratePrereleasePackages = new []
    {
        "Azure.AI.OpenAI",              // AI service needs Responses API.

        // Latest Lucene major version probably won't have a non-beta release any time soon:
        "Lucene.Net",
        "Lucene.Net.Analysis.Common",
        "Lucene.Net.Sandbox",
        "Lucene.Net.Queries",
        "Lucene.Net.QueryParser",
    }.ToImmutableHashSet();

    public static readonly ImmutableDictionary<string, Version> MinimumPackageVersions = new Dictionary<string, Version>
    {
        ["CliWrap"] = new Version(3, 12, 0),
        ["log4net"] = new Version(3, 6, 0),
        ["JetBrains.dotCover.CommandLineTools"] = new Version(2023, 2, 3),
        ["McMaster.Extensions.CommandLineUtils"] = new Version(5, 1, 0),
        ["Microsoft.Data.SqlClient"] = new Version(8, 0, 0),
        ["Microsoft.NET.Test.Sdk"] = new Version(18, 13, 0),
        ["Moq"] = new Version(4, 21, 0),
        ["NHibernate"] = new Version(5, 7, 1),
        ["NUnit"] = new Version(3, 14, 0),
        ["NUnit.ConsoleRunner"] = new Version(3, 22, 0),
        ["NUnit3TestAdapter"] = new Version(6, 4, 0),
        ["System.Collections.Immutable"] = new Version(11, 0, 1),

        // Our packages.
        // These don't need to be up-to-the-minute. Subminor version bumps resulting from
        // dependency updates or build changes which don't change observed behaviour can
        // be ignored. Consumer should use assembly binding redirects if necessary.
        ["Bluewire.Common"] = new Version(15, 4, 0),
        ["Bluewire.Common.Buffers"] = new Version(2, 0, 1),
        ["Bluewire.Common.Certificates"] = new Version(2, 2, 0),
        ["Bluewire.Common.Communication"] = new Version(14, 0, 0),
        ["Bluewire.Common.Data"] = new Version(3, 1, 0),
        ["Bluewire.Common.Resource"] = new Version(13, 1, 2),
        ["Bluewire.Content"] = new Version(3, 1, 0),
        ["Bluewire.Content.Html"] = new Version(4, 1, 0),
        ["Bluewire.Contracts.Testing"] = new Version(1, 0, 1),
        ["Bluewire.Contracts.AspNetCore.Testing"] = new Version(2, 0, 0),
        ["Bluewire.DataStore.ChunkedFile"] = new Version(1, 2, 0),
        ["Bluewire.DataStore.NHibernate"] = new Version(2, 1, 0),
        ["Bluewire.Diff"] = new Version(1, 2, 0),
        ["Bluewire.Logging.Log4Net"] = new Version(4, 2, 0),
        ["Bluewire.Common.Console"] = new Version(12, 1, 0),
        ["Bluewire.Common.Console.Client"] = new Version(10, 0, 0),
        ["Bluewire.Common.Console.Formatting"] = new Version(2, 0, 1),
        ["Bluewire.Common.Console.NUnit3"] = new Version(10, 0, 1),
        ["Bluewire.Common.ProcessJanitor"] = new Version(1, 0, 0),
        ["Bluewire.Indexing.Query"] = new Version(25, 1, 0),
        ["Bluewire.Indexing.Storage"] = new Version(25, 1, 0),
        ["Bluewire.ClinicalCodingResources"] = new Version(22, 0),
        ["Schema.SnomedRF2"] = new Version(3, 1, 0),
        ["Bluewire.Audio.Formats"] = new Version(2, 0, 0),
        ["Bluewire.Audio.Ogg"] = new Version(2, 0, 0),
        ["Bluewire.Audio.Transcoding"] = new Version(2, 0, 0),
        ["Bluewire.Dictation.Storage"] = new Version(1, 2, 0),
        ["Bluewire.Speech.SoundTouch"] = new Version(2, 0, 0),
        ["Bluewire.Metrics.Json"] = new Version(3, 0, 0),
        ["Bluewire.Metrics.TimeSeries"] = new Version(2, 1, 0),
        ["Bluewire.MetricsAdapter"] = new Version(4, 1, 0),
        ["Metrics.IISApplicationCounters"] = new Version(2, 0, 0),
        ["Bluewire.Text"] = new Version(4, 5, 0),
        ["Bluewire.Bayes"] = new Version(1, 0, 0),
        ["Bluewire.NHibernate.Audit"] = new Version(13, 2, 0),
        ["Bluewire.IntervalTree"] = new Version(4, 0, 0),
        ["Bluewire.ReferenceCounting"] = new Version(2, 0, 0),
        ["Bluewire.ReferenceCounting.Tests"] = new Version(2, 1, 0),
    }.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase);

    public static readonly ImmutableDictionary<string, Version> MaximumPackageVersions = new Dictionary<string, Version>
    {
        // Primarily for the Epro repository: build agents do not have the latest C# compiler.
        // Note that repositories using .NET tools are not capped in this way.
        ["Microsoft.CodeAnalysis.CSharp"] = new Version(4, 14, 0),
        ["Microsoft.CodeAnalysis.CSharp.Workspaces"] = new Version(4, 14, 0),
        ["Microsoft.CodeAnalysis.CSharp.Workspaces.MSBuild"] = new Version(4, 14, 0),
    }.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase);

    public static readonly ImmutableHashSet<string> DeprecatedPackages = new []
    {
        "Bluewire.Common.Console",
    }.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);

    public static ImmutableDictionary<string, string> GetWellKnownDeploymentScriptVariables(ProjectFile project)
    {
        var builder = ImmutableDictionary.CreateBuilder<string, string>();

        // Convention: $serviceName is assumed to always be given the project/package/service's name (these must all be the same).
        builder.Add("serviceName", Path.GetFileNameWithoutExtension(project.Path));

        return builder.ToImmutableDictionary();
    }
}
