using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bluewire.Common.GitWrapper.Model;
using NUnit.Framework;

namespace Bluewire.Common.GitWrapper.IntegrationTests
{
    [TestFixture]
    public class GitCommitTests
    {
        private GitSession session;
        private GitWorkingCopy workingCopy;

        [SetUp]
        public async Task SetUp()
        {
            session = await Default.GitSession();
            workingCopy = await session.Init(Default.TemporaryDirectory, "repository");
        }

        [Test]
        public async Task CanSpecifyMultiParagraphCommitMessage()
        {
            File.AppendAllText(workingCopy.Path("testfile"), "contents");

            await session.AddFile(workingCopy, "testfile");

            await session.Commit(workingCopy, @"Heading

First paragraph.

Second paragraph.");

            var log = await session.ReadLog(workingCopy, new LogOptions(), new Ref("HEAD"));
            Assert.That(log.Length, Is.EqualTo(1));
            Assert.That(log.Single().Message, Is.EqualTo(@"Heading

First paragraph.

Second paragraph.
"));
            // Trailing line break is added by Git.
        }
    }
}
