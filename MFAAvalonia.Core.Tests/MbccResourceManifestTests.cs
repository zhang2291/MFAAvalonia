using System;
using System.IO;
using MFAAvalonia.Helper;
using Xunit;

namespace MFAAvalonia.Core.Tests;

public class MbccResourceManifestTests
{
    private const string Version = "20261126-032522";
    private const string Url = "https://github.com/zhang2291/MBCCtools/releases/download/resource-v20261126-032522/MBCCtools-resource.zip";
    private const string Digest = "479d92e81f9c916392feb59f85aa3676adbed27ca38119a76d5c6e11a38bf083";
    private const string Published = """{"version":"20261126-032522","tag":"resource-v20261126-032522","asset_url":"https://github.com/zhang2291/MBCCtools/releases/download/resource-v20261126-032522/MBCCtools-resource.zip","sha256":"479d92e81f9c916392feb59f85aa3676adbed27ca38119a76d5c6e11a38bf083"}""";

    [Fact]
    public void ParsesThePublishedFormatAndBindsTheAssetToItsRepositoryAndTag()
    {
        var manifest = MbccResourceManifest.Parse(Published, "zhang2291", "MBCCtools");
        Assert.Equal(new MbccResourceManifest(Version, Url, Digest), manifest);
        Assert.Equal("https://raw.githubusercontent.com/zhang2291/MBCCtools/resource-manifest/resource-update.json",
            MbccResourceManifest.BuildUri("zhang2291", "MBCCtools").AbsoluteUri);
        Assert.Throws<InvalidDataException>(() => MbccResourceManifest.BuildUri("..", "MBCCtools"));
        Assert.Throws<InvalidDataException>(() => MbccResourceManifest.Parse(Published, "other", "MBCCtools"));
        Assert.Throws<InvalidDataException>(() => MbccResourceManifest.Parse(Published.Replace("https:", "http:"), "zhang2291", "MBCCtools"));
        Assert.Throws<InvalidDataException>(() => MbccResourceManifest.Parse(Published.Replace(Digest, ""), "zhang2291", "MBCCtools"));
    }

    [Fact]
    public void RefusesOldVersionsAndMalformedInstalledMarkers()
    {
        Assert.True(MbccResourceManifest.IsNewer(Version, null));
        Assert.False(MbccResourceManifest.IsNewer(Version, Version));
        Assert.False(MbccResourceManifest.IsNewer(Version, "20261126-032523"));
        Assert.True(MbccResourceManifest.IsNewer(Version, "20261126-010001"));
        Assert.False(MbccResourceManifest.IsNewer("20260230-010001", null));
        Assert.False(MbccResourceManifest.IsNewer("v1.2.3", Version));
        MbccResourceManifest.RequireNotOlder(Version, Version);
        Assert.Throws<InvalidDataException>(() => MbccResourceManifest.RequireNotOlder(Version, "20261126-032523"));
        Assert.Throws<InvalidDataException>(() => MbccResourceManifest.RequireNotOlder(null, Version));
        var root = Directory.CreateTempSubdirectory("mbcc-resource-version-");
        try
        {
            var marker = Path.Combine(root.FullName, MbccResourceManifest.MarkerFile);
            Assert.Null(MbccResourceManifest.ReadInstalledVersion(root.FullName));
            File.WriteAllText(marker, Version + "\n");
            Assert.Equal(Version, MbccResourceManifest.ReadInstalledVersion(root.FullName));
            File.WriteAllText(marker, "invalid");
            Assert.Throws<InvalidDataException>(() => MbccResourceManifest.ReadInstalledVersion(root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("resource/base/pipeline/tasks.json", true)]
    [InlineData("agent\\main.py", true)]
    [InlineData("interface.json", true)]
    [InlineData(".resource-version", true)]
    [InlineData("data/record/gacha/archive.jsonl", false)]
    [InlineData("agent/../MFAAvalonia.exe", false)]
    [InlineData("MFAAvalonia.exe", false)]
    public void ManifestPayloadDoesNotReplaceProgramOrUserData(string path, bool expected) =>
        Assert.Equal(expected, MbccResourceManifest.IsResourcePayloadPath(path));

    [Fact]
    public void RevisionDetectsPipelineAndAgentEditsAndIgnoresBundledPythonAndUserData()
    {
        var root = Directory.CreateTempSubdirectory("mbcc-revision-");
        try
        {
            void Write(string relative, string contents)
            {
                var path = Path.Combine(root.FullName, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, contents);
            }
            Write("interface.json", "{}");
            Write("resource/base/pipeline/gacha.json", "{}");
            var original = MbccResourceRevision.Capture(root.FullName);
            Write("agent/python/Lib/module.py", "runtime");
            Write("data/record/gacha/archive.jsonl", "user data");
            Assert.Equal(original, MbccResourceRevision.Capture(root.FullName));
            Write("agent/custom/action.py", "agent action");
            var withAgent = MbccResourceRevision.Capture(root.FullName);
            Assert.NotEqual(original, withAgent);
            Write("resource/base/pipeline/gacha.json", """{"changed":true}""");
            var withPipeline = MbccResourceRevision.Capture(root.FullName);
            Assert.NotEqual(withAgent, withPipeline);
            Write(MbccResourceManifest.MarkerFile, Version);
            Assert.NotEqual(withPipeline, MbccResourceRevision.Capture(root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
