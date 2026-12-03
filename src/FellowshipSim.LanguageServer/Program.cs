using FellowshipSim.LanguageServer;

if (args is ["--contributes", var packageJson, var cssFolder])
{
    ExtensionContributes.Write(packageJson, cssFolder);
    return 0;
}

var server = new SimcLanguageServer(new LspConnection(Console.OpenStandardInput(), Console.OpenStandardOutput()));
return await server.RunAsync();
