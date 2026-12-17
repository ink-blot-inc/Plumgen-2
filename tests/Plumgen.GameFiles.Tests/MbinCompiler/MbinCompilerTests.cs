using System.Net;
using System.Security.Cryptography;
using System.Text;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Tests.MbinCompiler;

public class MbinCompilerUpdatesTests
{
    private static readonly byte[] Program = Encoding.UTF8.GetBytes("pretend MBINCompiler");

    private static string ReleaseJson(long size, string sha256) => $$"""
        {"tag_name": "v7.10.0", "name": "x", "assets": [
          {"name": "libMBIN.dll", "size": 5, "digest": null, "browser_download_url": "https://github.com/monkeyman192/MBINCompiler/releases/download/v7.10.0/libMBIN.dll"},
          {"name": "libMBIN-dotnet10.dll", "size": {{size}}, "digest": "sha256:{{sha256}}", "browser_download_url": "https://github.com/monkeyman192/MBINCompiler/releases/download/v7.10.0/libMBIN-dotnet10.dll"}]}
        """;

    private static MbinCompilerUpdates With(string json, out FakeWeb web)
    {
        web = new FakeWeb(json, Program);
        return new MbinCompilerUpdates(new HttpClient(web));
    }

    [Fact]
    public async Task Reads_the_latest_release_from_GitHub()
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(Program));
        MbinCompilerUpdates updates = With(ReleaseJson(Program.Length, hash.ToUpperInvariant()), out FakeWeb web);

        MbinCompilerRelease release = await updates.LatestAsync(TestContext.Current.CancellationToken);

        Assert.Equal("v7.10.0", release.Version);
        Assert.Equal(["libMBIN.dll", "libMBIN-dotnet10.dll"], release.Files.Select(f => f.Name));
        Assert.Equal(hash, release.Files[1].Sha256);
        Assert.Null(release.Files[0].Sha256);
        Assert.Equal(MbinCompilerUpdates.LatestRelease, web.Requests[0].RequestUri);
        Assert.NotEmpty(web.Requests[0].Headers.UserAgent);
    }

    [Fact]
    public async Task Downloads_the_program_after_checking_it()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "Tools", "libMBIN_v7.10.0.dll");
        MbinCompilerUpdates updates = With(ReleaseJson(Program.Length, Convert.ToHexStringLower(SHA256.HashData(Program))), out _);
        MbinCompilerRelease release = await updates.LatestAsync(TestContext.Current.CancellationToken);

        await updates.DownloadAsync(release, target, TestContext.Current.CancellationToken);

        Assert.Equal(Program, File.ReadAllBytes(target));
        Assert.False(File.Exists(target + ".download"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_download_that_isnt_the_listed_file_isnt_saved(bool wrongSize, bool wrongHash)
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "libMBIN_v7.10.0.dll");
        string hash = wrongHash ? new string('0', 64) : Convert.ToHexStringLower(SHA256.HashData(Program));
        MbinCompilerUpdates updates = With(ReleaseJson(wrongSize ? Program.Length + 1 : Program.Length, hash), out _);
        MbinCompilerRelease release = await updates.LatestAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => updates.DownloadAsync(release, target, TestContext.Current.CancellationToken));

        Assert.False(File.Exists(target));
        Assert.False(File.Exists(target + ".download"));
    }

    [Theory]
    [InlineData("v7.10.0/../../../evil")]
    [InlineData("..")]
    [InlineData("v7 10")]
    [InlineData("")]
    public async Task A_version_name_that_isnt_safe_in_a_file_name_is_refused(string tag)
    {
        // the version becomes part of the program's file name: mbincompiler_<version>.exe
        string json = ReleaseJson(1, "00").Replace("\"v7.10.0\", \"name\"", $"\"{tag}\", \"name\"", StringComparison.Ordinal);

        await Assert.ThrowsAsync<InvalidDataException>(() => With(json, out _).LatestAsync(TestContext.Current.CancellationToken));
        Assert.True(MbinCompilerUpdates.IsValidVersion("v7.04.1-pre3"));
        Assert.False(MbinCompilerUpdates.IsValidVersion(tag));
    }

    [Theory]
    [InlineData("https://github.com/example/other/releases/download/v7.10.0/libMBIN-dotnet10.dll")]
    [InlineData("https://github.com/monkeyman192/MBINCompiler/releases/download/v7.00/libMBIN-dotnet10.dll")]
    [InlineData("https://example.com/libMBIN-dotnet10.dll")]
    [InlineData("http://github.com/monkeyman192/MBINCompiler/releases/download/v7.10.0/libMBIN-dotnet10.dll")]
    public async Task Only_a_download_from_GitHub_over_HTTPS_is_made(string url)
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "libMBIN_v7.10.0.dll");
        string json = ReleaseJson(Program.Length, Convert.ToHexStringLower(SHA256.HashData(Program)))
            .Replace("https://github.com/monkeyman192/MBINCompiler/releases/download/v7.10.0/libMBIN-dotnet10.dll", url, StringComparison.Ordinal);
        MbinCompilerUpdates updates = With(json, out FakeWeb web);
        MbinCompilerRelease release = await updates.LatestAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => updates.DownloadAsync(release, target, TestContext.Current.CancellationToken));

        Assert.Single(web.Requests); // only the release's json: the program wasn't requested
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task Missing_digest_preserves_the_installed_compiler()
    {
        using var folder = new TemporaryFolder();
        string target = folder.File("compiler.exe");
        File.WriteAllText(target, "installed");
        MbinCompilerUpdates updates = With(ReleaseJson(Program.Length, ""), out FakeWeb web);
        MbinCompilerRelease release = await updates.LatestAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(() => updates.DownloadAsync(release, target, TestContext.Current.CancellationToken));
        Assert.Single(web.Requests);
        Assert.Equal("installed", File.ReadAllText(target));
    }

    [Fact]
    public async Task A_program_bigger_than_PLUMGEN_runs_isnt_downloaded()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "libMBIN_v7.10.0.dll");
        MbinCompilerUpdates updates = With(ReleaseJson(MbinCompilerUpdates.MaxSize + 1, new string('0', 64)), out FakeWeb web);
        MbinCompilerRelease release = await updates.LatestAsync(TestContext.Current.CancellationToken);

        InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(() => updates.DownloadAsync(release, target, TestContext.Current.CancellationToken));

        Assert.Contains("unexpected download size", error.Message, StringComparison.Ordinal);
        Assert.Single(web.Requests);
    }

    [Fact]
    public async Task An_unexpected_answer_from_GitHub_says_so()
    {
        MbinCompilerUpdates updates = With("""{"message": "rate limited"}""", out _);

        await Assert.ThrowsAsync<InvalidDataException>(() => updates.LatestAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>supplies release metadata and asset bytes without network access.</summary>
    private sealed class FakeWeb(string releaseJson, byte[] program) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            HttpContent content = request.RequestUri == MbinCompilerUpdates.LatestRelease
                ? new StringContent(releaseJson)
                : new ByteArrayContent(program);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}

/// <summary>checks runtime detection for the external compiler.</summary>
public class DotNetCheckTests
{
    // what .net writes when a program's version of it isn't installed (and exit code 0x80008096)
    private const string OldDotNetOnly = """
        You must install or update .NET to run this application.

        App: C:\PLUMGEN\Tools\MBINCompiler_v7.04.1.exe
        Architecture: x64
        Framework: 'Microsoft.NETCore.App', version '8.0.0' (x64)
        .NET location: C:\Program Files\dotnet\

        The following frameworks were found:
          6.0.36 at [C:\Program Files\dotnet\shared\Microsoft.NETCore.App]

        Learn more:
        https://aka.ms/dotnet/app-launch-failed

        To install missing framework, download:
        https://aka.ms/dotnet-core-applaunch?framework=Microsoft.NETCore.App&framework_version=8.0.0&arch=x64&rid=win-x64&os=win10
        """;

    // ...and when there's no .net at all (exit code 0x80008083): no version in the text or the link
    private const string NoDotNet = """
        You must install .NET to run this application.

        App: C:\PLUMGEN\Tools\MBINCompiler_v7.04.1.exe
        Architecture: x64
        .NET location: Not found

        Download the .NET runtime:
        https://aka.ms/dotnet-core-applaunch?missing_runtime=true&arch=x64&rid=win-x64&os=win10&apphost_version=8.0.11
        """;


    [Fact]
    public void A_missing_version_of_dotNET_gives_its_name_and_dotNETs_own_download_link()
    {
        DotNetCheck check = DotNetCheck.FromExit(unchecked((int)0x80008096), OldDotNetOnly, "none.exe");

        Assert.True(check.DotNetMissing);
        Assert.Equal(".NET 8 Runtime", check.RuntimeName);
        Assert.Equal("https://aka.ms/dotnet-core-applaunch?framework=Microsoft.NETCore.App&framework_version=8.0.0&arch=x64&rid=win-x64&os=win10", check.DownloadPage);
    }

    [Fact]
    public void Without_any_dotNET_the_version_is_read_from_MBINCompiler_and_its_page_is_used()
    {
        using var folder = new TemporaryFolder();
        string sample = folder.File("runtimeconfig.txt");
        File.WriteAllText(sample, """{"runtimeOptions":{"tfm":"net8.0"}}""");
        DotNetCheck check = DotNetCheck.FromExit(unchecked((int)0x80008083), NoDotNet, sample);

        Assert.True(check.DotNetMissing);
        Assert.Equal("8", check.NeededVersion); // mbincompiler 7.04 is made for .net 8
        Assert.Equal("https://dotnet.microsoft.com/download/dotnet/8.0", check.DownloadPage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void Other_exit_codes_mean_it_started(int exitCode)
    {
        Assert.False(DotNetCheck.FromExit(exitCode, OldDotNetOnly, "unused").DotNetMissing);
    }

    [Fact]
    public void Before_MBINCompiler_is_downloaded_the_NET_it_needs_is_looked_for_where_NET_is_installed()
    {
        using var folder = new TemporaryFolder();
        string dotnet = folder.File("dotnet");
        Directory.CreateDirectory(Path.Combine(dotnet, "shared", "Microsoft.NETCore.App", "10.0.1"));

        DotNetCheck onlyNewer = DotNetCheck.FindInstalled([dotnet, folder.File("not there")]);
        Directory.CreateDirectory(Path.Combine(dotnet, "shared", "Microsoft.NETCore.App", "8.0.21"));
        DotNetCheck withEight = DotNetCheck.FindInstalled([dotnet]);

        Assert.True(onlyNewer.DotNetMissing); // .net 10 doesn't run a .net 8 program
        Assert.Equal(".NET 8 Runtime", onlyNewer.RuntimeName);
        Assert.Equal("https://dotnet.microsoft.com/download/dotnet/8.0", onlyNewer.DownloadPage);
        Assert.False(withEight.DotNetMissing);
    }
}
