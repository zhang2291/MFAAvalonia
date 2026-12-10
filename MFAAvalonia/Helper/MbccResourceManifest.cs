using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MFAAvalonia.Helper;

internal sealed record MbccResourceManifest(string Version, string DownloadUrl, string Sha256)
{
    public const string MarkerFile = ".resource-version";

    public static Uri BuildUri(string owner, string repository)
    {
        if (!Regex.IsMatch(owner, @"\A[A-Za-z0-9-]+\z") ||
            !Regex.IsMatch(repository, @"\A[A-Za-z0-9_.-]+\z") || repository is "." or "..")
            throw new InvalidDataException("MBCCtools GitHub 仓库名称无效。");
        return new Uri($"https://raw.githubusercontent.com/{owner}/{repository}/resource-manifest/resource-update.json");
    }

    public static MbccResourceManifest Parse(string json, string owner, string repository)
    {
        _ = BuildUri(owner, repository);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        static string Read(JsonElement root, string name) =>
            root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) &&
            value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() ?? "" : "";
        var version = Read(root, "version");
        var tag = Read(root, "tag");
        var url = Read(root, "asset_url");
        var hash = Read(root, "sha256");
        if (hash.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) hash = hash[7..];
        var expectedUrl = $"https://github.com/{owner}/{repository}/releases/download/resource-v{version}/MBCCtools-resource.zip";
        if (!IsTimestamp(version) || tag != "resource-v" + version ||
            !string.Equals(url, expectedUrl, StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(hash, @"\A[0-9a-fA-F]{64}\z"))
            throw new InvalidDataException("MBCCtools 资源清单的版本、下载地址或 SHA-256 无效。");
        return new(version, expectedUrl, hash.ToLowerInvariant());
    }

    public static string? ReadInstalledVersion(string root)
    {
        var marker = Path.Combine(root, MarkerFile);
        var info = new FileInfo(marker);
        if (!info.Exists) return null;
        if (info.Length > 64)
            throw new InvalidDataException("本地资源版本标记无效，已暂停更新。");
        var version = File.ReadAllText(marker).Trim();
        if (!IsTimestamp(version))
            throw new InvalidDataException("本地资源版本标记无效，已暂停更新。");
        return version;
    }

    public static bool IsTimestamp(string? version) =>
        DateTime.TryParseExact(version, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static bool IsNewer(string version, string? installed) =>
        IsTimestamp(version) && (installed == null || IsTimestamp(installed) &&
            StringComparer.Ordinal.Compare(version, installed) > 0);

    public static void RequireNotOlder(string? version, string? installed)
    {
        if (installed != null && (!IsTimestamp(version) || StringComparer.Ordinal.Compare(version, installed) < 0))
            throw new InvalidDataException("资源包版本早于当前版本，或缺少可比较的资源版本标记。");
    }

    public static bool IsResourcePayloadPath(string relativePath)
    {
        var path = relativePath.Replace('\\', '/');
        if (Array.Exists(path.Split('/'), part => part is "" or "." or ".."))
            return false;
        return path is "interface.json" or MarkerFile ||
            path.StartsWith("resource/", StringComparison.Ordinal) || path.StartsWith("agent/", StringComparison.Ordinal);
    }
}
