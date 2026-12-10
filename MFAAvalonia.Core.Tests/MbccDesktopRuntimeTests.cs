using System;
using System.IO;
using MFAAvalonia.Extensions.MaaFW;
using MFAAvalonia.Helper;
using Xunit;

namespace MFAAvalonia.Core.Tests;

public class MbccDesktopRuntimeTests
{
    private sealed record TaskRow(string Name, string? Override = null);

    [Theory]
    [InlineData("抽卡记录")]
    [InlineData("仓库识别")]
    public void HiddenToolTaskKeepsItsOriginalPipelineOverride(string taskName)
    {
        var tool = new TaskRow(taskName, """{"archive":"record/gacha/test","stop_on_known":false}""");
        var oldFirst = new TaskRow("日常");
        var oldSecond = new TaskRow("日常");
        var first = new TaskRow("日常", "first");
        var second = new TaskRow("日常", "second");

        var rebound = TaskRequestRebinding.Rebind([oldSecond, tool], [oldFirst, oldSecond], [first, second],
            row => row.Name, keepStandalone: true);

        Assert.Same(second, rebound[0]);
        Assert.Same(tool, rebound[1]);
        Assert.Equal(tool.Override, rebound[1].Override);
        Assert.Empty(TaskRequestRebinding.Rebind([tool], [oldFirst], [first], row => row.Name, keepStandalone: false));
        Assert.Empty(TaskRequestRebinding.Rebind([oldSecond], [oldFirst, oldSecond], [first],
            row => row.Name, keepStandalone: true));
    }

    [Fact]
    public void ResolvesBundledThenConfiguredThenPathPython()
    {
        using var directory = new TempDirectory();
        var root = directory.Path;
        var configured = Path.Combine(root, "override.exe");
        var pathPython = Path.Combine(root, "python.exe");
        File.WriteAllText(configured, "");
        File.WriteAllText(pathPython, "");

        Assert.Equal(pathPython, MbccDesktopRuntime.ResolvePython(root, null, root));
        Assert.Equal(configured, MbccDesktopRuntime.ResolvePython(root, configured, root));
        Assert.Throws<FileNotFoundException>(() => MbccDesktopRuntime.ResolvePython(root, "missing.exe", root));

        var bundled = Path.Combine(root, "agent", "python", "python.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(bundled)!);
        File.WriteAllText(bundled, "");
        Assert.Equal(bundled, MbccDesktopRuntime.ResolvePython(root, configured, root));
    }

    [Theory]
    [InlineData("agent/python", true)]
    [InlineData("AGENT\\Python\\python.exe", true)]
    [InlineData("agent/python/Lib/site.py", true)]
    [InlineData("agent/python_tools/x.py", false)]
    [InlineData("agent/main.py", false)]
    [InlineData("data/agent/python/x.py", false)]
    public void ResourceUpdateProtectsOnlyTheBundledRuntime(string relativePath, bool expected) =>
        Assert.Equal(expected, MbccDesktopRuntime.IsBundledPythonPath(relativePath));

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("mbcc-desktop-tests-").FullName;
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
