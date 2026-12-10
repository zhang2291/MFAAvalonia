using System;
using System.IO;

namespace MFAAvalonia.Helper;

internal static class MbccDesktopRuntime
{
    public static string ResolvePython(string root, string? configuredPython, string? searchPath)
    {
        var bundled = Path.Combine(root, "agent", "python", "python.exe");
        if (File.Exists(bundled))
            return bundled;

        if (!string.IsNullOrWhiteSpace(configuredPython))
        {
            var configured = Path.GetFullPath(configuredPython.Trim().Trim('"'), root);
            if (File.Exists(configured))
                return configured;
            throw new FileNotFoundException("MFA_PYTHON_EXECUTABLE 指向的 Python 不存在，请检查设置。", configured);
        }

        foreach (var entry in (searchPath ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = entry.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory))
                continue;
            var candidate = Path.Combine(directory, "python.exe");
            if (File.Exists(candidate))
                return candidate;
        }
        throw new FileNotFoundException("找不到 Python，请使用带内置 Python 的安装包，或安装 Python 并加入 PATH。");
    }

    public static bool IsBundledPythonPath(string relativePath)
    {
        var parts = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 &&
            string.Equals(parts[0], "agent", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(parts[1], "python", StringComparison.OrdinalIgnoreCase);
    }
}
