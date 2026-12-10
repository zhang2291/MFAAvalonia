using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MFAAvalonia.Helper;

internal static class MbccResourceRevision
{
    public static string Capture(string root)
    {
        var stamp = new StringBuilder();
        foreach (var name in new[] { MbccResourceManifest.MarkerFile, "interface.json", "interface.jsonc" })
            Append(stamp, root, Path.Combine(root, name));

        var agent = Path.Combine(root, "agent");
        foreach (var path in AgentScripts(agent).OrderBy(path => path, StringComparer.Ordinal))
            Append(stamp, root, path);

        var resource = Path.Combine(root, "resource");
        if (Directory.Exists(resource))
        {
            var bundleOptions = new EnumerationOptions
            {
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false,
            };
            var pipelines = Directory.EnumerateDirectories(resource, "*", bundleOptions)
                .Select(directory => Path.Combine(directory, "pipeline"))
                .Append(Path.Combine(resource, "pipeline"))
                .Where(Directory.Exists)
                .OrderBy(path => path, StringComparer.Ordinal);
            var pipelineOptions = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false,
            };
            foreach (var pipeline in pipelines)
            {
                foreach (var file in Directory.EnumerateFiles(pipeline, "*.json*", pipelineOptions)
                             .Where(path => Path.GetExtension(path) is ".json" or ".jsonc")
                             .OrderBy(path => path, StringComparer.Ordinal))
                    Append(stamp, root, file);
            }
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp.ToString())));
    }

    private static IEnumerable<string> AgentScripts(string directory)
    {
        if (!Directory.Exists(directory)) yield break;
        var options = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
        };
        foreach (var file in Directory.EnumerateFiles(directory, "*.py", options))
            yield return file;
        foreach (var child in Directory.EnumerateDirectories(directory, "*", options))
        {
            if (Path.GetFileName(child) is "python" or "__pycache__") continue;
            foreach (var file in AgentScripts(child))
                yield return file;
        }
    }

    private static void Append(StringBuilder stamp, string root, string path)
    {
        var file = new FileInfo(path);
        if (file.Exists)
            stamp.Append(Path.GetRelativePath(root, path)).Append('\0')
                .Append(file.LastWriteTimeUtc.Ticks).Append(':').Append(file.Length).Append('\n');
    }
}
