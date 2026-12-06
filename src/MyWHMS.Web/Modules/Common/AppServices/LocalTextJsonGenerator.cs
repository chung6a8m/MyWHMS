using Serenity.Localization;
using System.Runtime.CompilerServices;

namespace MyWHMS.AppServices;

/// <summary>
/// Regenerates the JSON texts of the projects of this application: the base template of the texts of each project,
/// <c>*.texts.__.json</c>, from the local texts in its assembly, and the other languages from it, keeping the
/// translations. The projects are the ones that <see cref="GetTargets"/> returns, which are the ones that the
/// application has, e.g. the web project itself and the projects of the features that it uses.
/// </summary>
/// <remarks>
/// It is run from the command line, from anywhere in the repository, with <c>dotnet MyWHMS.Web.dll json-texts</c>,
/// or <c>dotnet run --project MyWHMS.Web --no-launch-profile -- json-texts</c>, which exits before the web host
/// is created, so nothing else is started. <c>node --run json-texts</c> at the root runs it from a build in a temporary
/// folder (build/run-web-command.mjs), so it works while the site is running, e.g. in the debugger.
/// </remarks>
public class LocalTextJsonGenerator : BaseJsonTextsGenerator
{
    /// <summary>
    /// Runs the generator and exits the process when the first command line argument is <c>json-texts</c>, which is
    /// before the application starts, so this needs nothing from <c>Program</c>, which is also in the templates.
    /// </summary>
    [ModuleInitializer]
    internal static void RunIfRequested()
    {
        if (Environment.GetCommandLineArgs() is not [_, Command, ..])
            return;

        Environment.Exit(new LocalTextJsonGenerator().RunIf([Command]) ?? 0);
    }

    /// <inheritdoc/>
    protected override IEnumerable<TextsTarget> GetFeatureTargets()
    {
        return [];
    }
}
