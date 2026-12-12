#:property PublishAot=false

using System.Diagnostics;
using System.IO.Compression;

const string RidOption = "--rid";
const string VersionOption = "--version";
const string WindowsRidPrefix = "win";
const string MacRidPrefix = "osx";
const UnixFileMode ExecutableFileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
const long BytesPerMegabyte = 1024 * 1024;
var rid = "win-x64";
string? version = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case RidOption: rid = args[++i]; break;
        case VersionOption: version = args[++i]; break;
        default: throw new ArgumentException($"Unknown option {args[i]}. Options: --rid <runtime>, --version <major.minor.patch>.");
    }
}
var windows = rid.StartsWith(WindowsRidPrefix, StringComparison.Ordinal);

var root = FindRoot();
var package = Path.Combine(root, "bin", "package");
var app = Path.Combine(package, "SimFell");
var runtime = Path.Combine(app, "Runtime");
var zip = Path.Combine(package, $"SimFell-{rid}.zip");

if (Directory.Exists(app)) Directory.Delete(app, recursive: true);
Directory.CreateDirectory(app);

var publish = new List<string> { "publish", "src/FellowshipSim.Service", "-c", "Release", "-r", rid, "--self-contained", "true",
    "-p:SatelliteResourceLanguages=en", "-o", runtime };
if (version != null) publish.Add($"-p:SimFellVersion={version}");
Run([.. publish]);

if (windows)
{
    var launcher = Path.Combine(package, "launcher");
    Run("build", "src/FellowshipSim.Launcher", "-c", "Release", "-o", launcher);
    File.Copy(Path.Combine(launcher, "SimFell.exe"), Path.Combine(app, "SimFell.exe"));
    Directory.Delete(launcher, recursive: true);
}
else
{
    var script = "#!/bin/sh\n# Starts SimFell: it opens in your browser; close this window to stop it.\n" +
                    "cd \"$(dirname \"$0\")/Runtime\" && exec ./FellowshipSim.Service --Local=true \"$@\"\n";
    var name = rid.StartsWith(MacRidPrefix, StringComparison.Ordinal) ? "SimFell.command" : "simfell.sh";
    File.WriteAllText(Path.Combine(app, name), script.Replace("\r\n", "\n"));
    if (!OperatingSystem.IsWindows())
    {
        File.SetUnixFileMode(Path.Combine(app, name), ExecutableFileMode);
        File.SetUnixFileMode(Path.Combine(runtime, "FellowshipSim.Service"), ExecutableFileMode);
    }
}

File.Copy(Path.Combine(root, "LICENSE"), Path.Combine(app, "LICENSE.txt"));

foreach (var pdb in Directory.EnumerateFiles(runtime, "*.pdb")) File.Delete(pdb);

if (File.Exists(zip)) File.Delete(zip);
ZipFile.CreateFromDirectory(app, zip, CompressionLevel.Optimal, includeBaseDirectory: true);
Console.WriteLine($"{app}{Environment.NewLine}{zip} ({new FileInfo(zip).Length / BytesPerMegabyte} MB)");
return 0;

void Run(params string[] args)
{
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = root };
    foreach (var arg in args) start.ArgumentList.Add(arg);
    start.ArgumentList.Add($"-maxcpucount:{Environment.ProcessorCount}");
    using var process = Process.Start(start)!;
    process.WaitForExit();
    if (process.ExitCode != 0) throw new InvalidOperationException($"dotnet {string.Join(' ', args)} failed ({process.ExitCode}).");
}

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "FellowshipSim.slnx"))) return dir.FullName;
    }
    throw new InvalidOperationException("Run this from inside the SimFell checkout.");
}
