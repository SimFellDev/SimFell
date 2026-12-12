using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FellowshipSim.Launcher;

internal static class Program
{
    private const string RuntimeFolder = "Runtime";

    private const string AppExe = "FellowshipSim.Service.exe";

    private const string AppArguments = "--Local=true";

    [STAThread]
    private static int Main(string[] args)
    {
        var runtime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, RuntimeFolder);
        var app = Path.Combine(runtime, AppExe);
        if (!File.Exists(app))
        {
            MessageBox.Show($"SimFell could not find {Path.Combine(RuntimeFolder, AppExe)} beside SimFell.exe. Extract the whole SimFell folder from the zip and run SimFell.exe from it.",
                "SimFell", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        try
        {
            Process.Start(new ProcessStartInfo(app, string.Join(" ", new[] { AppArguments }.Concat(args.Select(Quote))))
            {
                WorkingDirectory = runtime,
                UseShellExecute = false,
            });
            return 0;
        }
        catch (Exception exception)
        {
            MessageBox.Show($"SimFell could not start: {exception.Message}", "SimFell", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static string Quote(string arg) => arg.Length > 0 && arg.IndexOfAny([' ', '\t', '"']) < 0 ? arg : "\"" + arg.Replace("\"", "\\\"") + "\"";
}
