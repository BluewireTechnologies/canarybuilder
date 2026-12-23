using System;
using System.Threading.Tasks;
using CanaryBuilder.Logging;
using CanaryBuilder.Merge;
using CanaryBuilder.Parsers;
using McMaster.Extensions.CommandLineUtils;

namespace CanaryBuilder
{
    public class Program
    {
        public static async Task<int> Main(string[] args)
        {
            var app = new CommandLineApplication();
            app.HelpOption(true);

            app.Command("diagnostics", c =>
            {
                c.Description = "Show diagnostics and environment information.";
                c.OnExecuteAsync(async token => await new Diagnostics().Run(app.Out));
            });

            app.Command("merge", c =>
            {
                var scriptPathArgument = c.Argument<string>("script path", "Merge script to execute.", x => x.IsRequired(false));
                var workingCopyArgument = c.Argument<string>("working copy", "Working copy to perform merges within.", x => x.IsRequired(false));

                c.OnExecuteAsync(async token =>
                {
                    using (var console = new ConsoleLogWriter())
                    {
                        var logger = new PlainTextJobLogger(console);
                        try
                        {
                            await new MergeJob(workingCopyArgument.ParsedValue, scriptPathArgument.ParsedValue).Run(logger);
                            return 0;
                        }
                        catch (JobScriptException ex)
                        {
                            logger.Error(ex);
                            return 4;
                        }
                        catch (JobRunnerException ex)
                        {
                            logger.Error(ex);
                            return 5;
                        }
                    }
                });
            });

            return await app.ExecuteAsync(args);
        }
    }
}
