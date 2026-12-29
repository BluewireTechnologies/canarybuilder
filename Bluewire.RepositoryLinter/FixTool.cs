using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Bluewire.Common.GitWrapper;
using Bluewire.Common.GitWrapper.Model;
using NUnit.Framework;

namespace Bluewire.RepositoryLinter
{
    [TestFixture, Ignore("This fixture contains tools for mass update of repositories. USE WITH CARE.")]
    public class FixTool
    {
        private GitSession session = null!;
        private BuildScriptsState? buildScriptsState = null;

        [SetUp]
        public void OneTimeSetUp()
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

        private GitWorkingCopy GetWorkingCopy(SubjectRepository subject)
        {
            var path = Path.Combine(LocalWorkspaceRoot, subject.Name);
            var workingCopy = new GitWorkingCopy(path);
            workingCopy.CheckExistence();
            workingCopy.GetDefaultRepository();
            return workingCopy;
        }

        [Explicit("Modify this as necessary.")]
        [TestCaseSource(typeof(Constants), nameof(Constants.Repositories))]
        public async Task Fix(SubjectRepository subject)
        {
            if (subject.Name == "canarybuilder") return;
            if (subject.Name == "epro") return;

            const string targetBranch = "bugfix/versioning-EP-53926";
            const string commitMessage = @"Fix dependency versioning

Update build scripts again and fix local variables.

refs EP-53926";

            var workingCopy = GetWorkingCopy(subject);
            await session.Fetch(workingCopy);

            // Ignore repos without standard build scripts.
            if (!await session.FileExists(workingCopy, new Ref("origin/master"), "TeamCity.Task.proj")) return;

            var buildScripts = await GetBuildScriptsState();
            try
            {
                await session.Checkout(workingCopy, new Ref(targetBranch));
                await session.ResetCompletelyClean(workingCopy, new Ref("origin/master"));
            }
            catch
            {
                if (!await session.IsClean(workingCopy))
                {
                    Assert.Ignore("Not clean.");
                    return;
                }
                await session.CreateBranch(workingCopy, targetBranch, new Ref("origin/master"));
                await session.Checkout(workingCopy, new Ref(targetBranch));
            }

            // Apply updated build scripts.
            foreach (var file in buildScripts.Files)
            {
                await File.WriteAllBytesAsync(workingCopy.Path(file.Path), file.Content);
                await session.AddFile(workingCopy, file.Path);
            }

            // Fix versioning properties in project files.
            var root = new DirectoryInfo(workingCopy.Root);
            var projectFiles = root.GetFiles("*.csproj", SearchOption.AllDirectories);
            foreach (var file in projectFiles)
            {
                try
                {
                    var xml = XDocument.Load(file.FullName, LoadOptions.PreserveWhitespace);
                    var propertyGroups = xml.Elements("Project").Elements("PropertyGroup").ToArray();
                    var versionPrefix = propertyGroups.Elements("VersionPrefix").FirstOrDefault();
                    if (versionPrefix == null) continue;

                    var version = propertyGroups.Elements("Version").FirstOrDefault();
                    if (version == null)
                    {
                        versionPrefix.AddBeforeSelf(new XElement("Version", ""));
                        versionPrefix.AddBeforeSelf(new XText("\r\n    "));
                    }

                    var treatAsLocal = (xml.Element("Project")?.Attribute("TreatAsLocalProperty")?.Value.Split(";") ?? Array.Empty<string>()).ToList();

                    if (!treatAsLocal.Contains("Version")) treatAsLocal.Insert(0, "Version");
                    if (!treatAsLocal.Contains("VersionPrefix")) treatAsLocal.Add("VersionPrefix");

                    xml.Element("Project")?.SetAttributeValue("TreatAsLocalProperty", string.Join(";", treatAsLocal));

                    // Project files don't need a DTD. If we didn't have it originally, leave it out.
                    using (var writer = XmlWriter.Create(file.FullName, new XmlWriterSettings { OmitXmlDeclaration = xml.Declaration == null }))
                    {
                        xml.Save(writer);
                    }

                    await session.AddFile(workingCopy, GetRelativePath(file));
                }
                catch
                {
                    continue;
                }
            }

            await session.Commit(workingCopy, commitMessage);

            string GetRelativePath(FileInfo file)
            {
                var path = new List<string>();
                path.Add(file.Name);
                var part = file.Directory;
                while (part != null && part.FullName != root.FullName)
                {
                    path.Add(part.Name);
                    part = part.Parent;
                }
                path.Reverse();
                return string.Join("/", path);
            }
        }
    }
}
