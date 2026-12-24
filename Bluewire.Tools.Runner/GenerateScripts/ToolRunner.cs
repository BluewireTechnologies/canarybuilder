using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using McMaster.Extensions.CommandLineUtils;

namespace Bluewire.Tools.Runner.GenerateScripts
{
    public class ToolRunner : IToolRunner
    {
        private readonly string[] toolNames;

        public ToolRunner(string[] toolNames)
        {
            this.toolNames = toolNames;
        }

        public string Name => "generate-scripts";

        public void Describe(TextWriter writer)
        {
            writer.WriteLine($"  {Name}: Generate invoker scripts for each known tool.");
        }

        public async Task<int> RunMain(string[] args, string parentArgs)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);
            app.Name += parentArgs;

            var directoryOption = app.Option<string>("-d|--directory <target>", "Produce scripts in the specified directory. Default: same directory as this runner.", CommandOptionType.SingleValue);
            var runnerOption = app.Option<string>("-r|--runner <path>", "Specify the path to the runner, relative to the directory which will contain the scripts.", CommandOptionType.SingleValue);
            var verboseOption = app.Option<bool>("-v|--verbose", "Log debug output to the console.", CommandOptionType.NoValue);

            app.OnExecuteAsync(async token =>
            {
                var tool = new Impl(toolNames)
                {
                    TargetDirectory = directoryOption.ParsedValue,
                    RunnerPath = runnerOption.ParsedValue,
                    Verbose = verboseOption.ParsedValue,
                    Out = app.Out,
                    Error = app.Error,
                };

                try
                {
                    return await tool.Run();
                }
                catch (ErrorWithReturnCodeException ex)
                {
                    app.Error.WriteLine(ex.Message);
                    if (ex.ShowUsage) app.ShowHelp();
                    return ex.ExitCode;
                }
            });

            return await app.ExecuteAsync(args);
        }

        class Impl
        {
            public string TargetDirectory { get; set; }
            public string RunnerPath { get; set; }

            public bool Verbose { get; set; }

            public TextWriter Out { get; set; }
            public TextWriter Error { get; set; }

            private readonly string[] toolNames;

            public Impl(string[] toolNames)
            {
                this.toolNames = toolNames;

                var applicationLocation = Environment.GetCommandLineArgs().FirstOrDefault();
                TargetDirectory = applicationLocation == null ? AppDomain.CurrentDomain.BaseDirectory : Path.GetDirectoryName(applicationLocation);
            }

            public Task<int> Run()
            {
                var targetDirectory = Path.GetFullPath(TargetDirectory);
                if (Verbose) Error.WriteLine($"Scripts will be produced in: {targetDirectory}");

                var runnerInvocation = GetRunnerInvocation(targetDirectory, RunnerPath);
                var shellRunnerInvocation = ToLinuxPath(runnerInvocation);
                if (Verbose) Error.WriteLine($"Using Linux runner invocation: {shellRunnerInvocation}");

                if (!Directory.Exists(targetDirectory))
                {
                    if (Verbose) Error.WriteLine("Target directory does not exist. It will be created.");
                    Directory.CreateDirectory(targetDirectory);
                }

                foreach (var toolName in toolNames)
                {
                    var nameRoot = Path.Combine(targetDirectory, toolName);
                    if (Verbose) Error.WriteLine($"Writing {nameRoot}...");
                    File.WriteAllText(nameRoot, GetShellScriptContent(shellRunnerInvocation, toolName));
                    if (Verbose) Error.WriteLine($"Writing {nameRoot}.cmd...");
                    File.WriteAllText($"{nameRoot}.cmd", GetCommandFileContent(runnerInvocation, toolName));
                }
                return Task.FromResult(0);
            }

            private string GetShellScriptContent(string shellRunnerInvocation, string toolName)
            {
                return $@"#!/bin/sh
{shellRunnerInvocation} --tool {toolName} ""$@""
";
            }
            private string GetCommandFileContent(string runnerInvocation, string toolName)
            {
                return $@"@echo off
{runnerInvocation} --tool {toolName} %*
";
            }

            private static string ToLinuxPath(string fullPath)
            {
                if (!Path.IsPathRooted(fullPath))
                {
                    return fullPath.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');
                }
                var directory = Path.GetDirectoryName(fullPath)?.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');
                var fileName = Path.GetFileName(fullPath);
                var root = Path.GetPathRoot(fullPath);
                if (root?.EndsWith(":") == true)
                {
                    return $"/{root.TrimEnd(':')}{directory}/{fileName}";
                }
                return $"{directory}/{fileName}";
            }

            private string GetRunnerInvocation(string targetDirectory, string runnerPath)
            {
                var defaultRunnerExecutable = $"{Assembly.GetExecutingAssembly().GetName().Name}.exe";
                if (String.IsNullOrWhiteSpace(runnerPath))
                {
                    // Default to just using the name of the runner's executable, trusting that it is in the user's PATH.
                    if (Verbose) Error.WriteLine($"Using default runner invocation: {defaultRunnerExecutable}");
                    return defaultRunnerExecutable;
                }
                var absoluteRunnerPath = Path.Combine(targetDirectory, runnerPath);
                if (Directory.Exists(absoluteRunnerPath))
                {
                    // If we determine that the path points to a directory, look for the runner inside it.
                    var possibleRunnerPath = Path.Combine(runnerPath, defaultRunnerExecutable);
                    var possibleAbsoluteRunnerPath = Path.Combine(runnerPath, defaultRunnerExecutable);
                    if (File.Exists(possibleAbsoluteRunnerPath))
                    {
                        if (Verbose) Error.WriteLine($"Using runner invocation: {possibleRunnerPath}");
                        if (Verbose) Error.WriteLine($"(Found at: {possibleAbsoluteRunnerPath})");
                        return possibleRunnerPath;
                    }
                }
                if (File.Exists(absoluteRunnerPath))
                {
                    if (Verbose) Error.WriteLine($"Using runner invocation: {runnerPath}");
                    if (Verbose) Error.WriteLine($"(Found at: {absoluteRunnerPath})");
                    return runnerPath;
                }
                if (Verbose) Error.WriteLine($"Using runner invocation (unverified): {runnerPath}");
                if (Verbose) Error.WriteLine("(Unverified)");
                return runnerPath;
            }
        }

        public enum RequestType
        {
            None,
            PullRequest,
            Commit,
            TicketIdentifier
        }
    }
}
