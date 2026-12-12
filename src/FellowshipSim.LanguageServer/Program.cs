using FellowshipSim.LanguageServer;

const string ContributesOption = "--contributes";

if (args is [ContributesOption, var packageJson, var cssFolder])
{
    ExtensionContributes.Write(packageJson, cssFolder);
    return 0;
}

var server = new SimcLanguageServer(new LspConnection(Console.OpenStandardInput(), Console.OpenStandardOutput()));
return await server.RunAsync();
