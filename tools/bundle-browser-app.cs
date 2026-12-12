#:property PublishAot=false

using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

if (args.Length != 1) throw new ArgumentException("Usage: dotnet run tools/bundle-browser-app.cs -- <the publish's wwwroot>");
const string FrameworkFolder = "_framework";
const string IndexFile = "index.html";
const string AllFilesPattern = "*";
var site = Path.GetFullPath(args[0]);
var framework = Path.Combine(site, FrameworkFolder);
var indexPath = Path.Combine(site, IndexFile);

const string JavaScriptExtension = ".js";
const string BrotliExtension = ".br";
const string GzipExtension = ".gz";
const string EmptyMeta = "<meta name=\"simfell-bundle\" content=\"\" />";
var index = File.ReadAllText(indexPath);
if (!index.Contains(EmptyMeta, StringComparison.Ordinal))
    throw new InvalidOperationException($"{indexPath} has no empty simfell-bundle meta: the folder has a bundle already, or is not the browser app's.");

string[] files = [.. Directory.EnumerateFiles(framework, AllFilesPattern, SearchOption.AllDirectories)
    .Where(f => Path.GetExtension(f) is not (JavaScriptExtension or BrotliExtension or GzipExtension))
    .Order(StringComparer.Ordinal)];
if (files.Length == 0) throw new InvalidOperationException($"{framework} has no runtime files to bundle.");

using var bundle = new MemoryStream();
using (var gzip = new GZipStream(bundle, CompressionLevel.SmallestSize, leaveOpen: true))
using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar))
{
    foreach (var file in files)
    {
        using var data = File.OpenRead(file);
        tar.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, Path.GetRelativePath(framework, file).Replace('\\', '/'))
        {
            DataStream = data,
            ModificationTime = DateTimeOffset.UnixEpoch,
        });
    }
}

var bytes = bundle.ToArray();
var name = $"simfell.{Convert.ToHexStringLower(SHA256.HashData(bytes))}.tar.gz";
File.WriteAllBytes(Path.Combine(framework, name), bytes);

var raw = 0L;
foreach (var file in files)
{
    raw += new FileInfo(file).Length;
    File.Delete(file);
    File.Delete(file + ".br");
    File.Delete(file + ".gz");
}

File.WriteAllText(indexPath, index.Replace(EmptyMeta, $"<meta name=\"simfell-bundle\" content=\"_framework/{name}\" />", StringComparison.Ordinal));
File.Delete(indexPath + ".br");
File.Delete(indexPath + ".gz");

Console.WriteLine($"_framework/{name}: {files.Length} files, {raw:N0} bytes as {bytes.Length:N0}");
