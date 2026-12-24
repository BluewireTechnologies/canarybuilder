using System.IO;
using System.Threading.Tasks;

namespace Bluewire.Tools.Runner
{
    interface IToolRunner
    {
        string Name { get; }
        void Describe(TextWriter writer);
        Task<int> RunMain(string[] args, string parentArgs);
    }
}
