using System.Globalization;
using System.IO.Compression;
using Serilog;
using Serilog.Templates;
using Serilog.Templates.Themes;
using tvardero.DVDedicatedServer.Server.Util;

namespace tvardero.DVDedicatedServer.Server.Extensions;

public static partial class ApplicationBuilderExtensions
{
    private const string _MESSAGE_TEMPLATE = "[{@t:HH:mm:ss} {@l:u3} {Coalesce(SourceContext, '<none>')}] {@m}\n{@x}";

    // using custom color theme because it looks good both on light and dark terminal backgrounds
    private static readonly Dictionary<TemplateThemeStyle, string> _consoleColorTheme = new()
    {
        [TemplateThemeStyle.Text] = string.Empty,
        [TemplateThemeStyle.SecondaryText] = string.Empty,
        [TemplateThemeStyle.TertiaryText] = string.Empty,
        [TemplateThemeStyle.Invalid] = "\e[33m",
        [TemplateThemeStyle.Null] = "\e[34m",
        [TemplateThemeStyle.Name] = string.Empty,
        [TemplateThemeStyle.String] = "\e[36m",
        [TemplateThemeStyle.Number] = "\e[35m",
        [TemplateThemeStyle.Boolean] = "\e[34m",
        [TemplateThemeStyle.Scalar] = "\e[32m",
        [TemplateThemeStyle.LevelVerbose] = string.Empty,
        [TemplateThemeStyle.LevelDebug] = "\e[1m",
        [TemplateThemeStyle.LevelInformation] = "\e[36;1m",
        [TemplateThemeStyle.LevelWarning] = "\e[33;1m",
        [TemplateThemeStyle.LevelError] = "\e[31;1m",
        [TemplateThemeStyle.LevelFatal] = "\e[31;1m",
    };

    public static WebApplicationBuilder ConfigureServerLogging(this WebApplicationBuilder builder, ServerPaths paths)
    {
        var consoleMessageFormatter =
            new ExpressionTemplate(_MESSAGE_TEMPLATE, CultureInfo.InvariantCulture, theme: new TemplateTheme(_consoleColorTheme));

        var fileMessageFormatter = new ExpressionTemplate(_MESSAGE_TEMPLATE, CultureInfo.InvariantCulture);

        Serilog.Core.Logger logger = new LoggerConfiguration()
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(consoleMessageFormatter)
            .WriteTo.File(fileMessageFormatter, Path.Combine(paths.Temp, "server-.log"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(logger, dispose: true);

        Log.Logger = logger;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => FlushLogsOnCrash(e.ExceptionObject as Exception);

        return builder;
    }

    private static void FlushLogsOnCrash(Exception? exception)
    {
        try
        {
            Log.Fatal(exception, "CRASH! Unhandled exception on main thread!");
            Log.CloseAndFlush();
        }
        catch
        {
            // must never throw out of a crash handler
        }
    }
}
