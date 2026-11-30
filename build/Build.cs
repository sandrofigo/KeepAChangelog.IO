using NuGet.Versioning;
using Changelog = KeepAChangelog.IO.Changelog;

[Entry(nameof(Test))]
partial class Build
{
    [Parameter("Configuration to build")]
    Configuration Configuration = IsLocalBuild ? Configuration.Debug : Configuration.Release;

    [Parameter("NuGet API Key")]
    string? NuGetApiKey;

    [Parameter("Solution to build and test")]
    Solution Solution;

    [Parameter("Project to pack")]
    Project Project;

    static AbsolutePath PublishDirectory => RootDirectory / "publish";

    static AbsolutePath ChangelogFile => RootDirectory / "CHANGELOG.md";

    static SemanticVersion? VersionTag =>
        Git.GetCurrentTags()
            .Select(t => SemanticVersion.TryParse(t.TrimStart('v'), out SemanticVersion? v) ? v : null)
            .OfType<SemanticVersion>()
            .OrderByDescending(v => v)
            .FirstOrDefault();

    SemanticVersion Version = new(0, 0, 1, "prerelease");

    Step Clean => _ => _
        .Executes(ct =>
        {
            DotNet.Clean(s => s
                .Solution(Solution)
                .Configuration(Configuration), ct);

            PublishDirectory.CreateOrCleanDirectory();
        });

    Step Restore => _ => _
        .DependsOn(Clean)
        .Executes(ct => DotNet.Restore(s => s.Solution(Solution), ct));

    Step Compile => _ => _
        .DependsOn(Restore)
        .Executes(ct => DotNet.Build(s => s
            .Solution(Solution)
            .Configuration(Configuration)
            .NoRestore(), ct));

    Step ValidateChangelog => _ => _
        .Executes(() =>
        {
            Assert.True(Changelog.IsFormattedFile(ChangelogFile), "CHANGELOG.md is not valid or not formatted, run the FormatChangelog step to fix it");

            Log.Information("CHANGELOG.md is valid");
        });

    Step Test => _ => _
        .DependsOn(Compile, ValidateChangelog)
        .Executes(ct => DotNet.Test(s => s
            .Solution(Solution)
            .Configuration(Configuration)
            .NoBuild(), ct));

    Step Pack => _ => _
        .DependsOn(Compile, Test)
        .Executes(ct =>
        {
            if (VersionTag is { } tag)
                Version = tag;

            Log.Information("Version {Version}", Version);

            string fileVersion = $"{Version.Major}.{Version.Minor}.{Version.Patch}.0";
            Log.Information("File Version {FileVersion}", fileVersion);

            string assemblyVersion = $"{Version.Major}.0.0.0";
            Log.Information("Assembly Version {AssemblyVersion}", assemblyVersion);

            string informationalVersion = Version.ToFullString();
            Log.Information("Informational Version {InformationalVersion}", informationalVersion);

            DotNet.Pack(s => s
                .Project(Project)
                .Configuration(Configuration)
                .Output(PublishDirectory)
                .Version(Version.ToString())
                .FileVersion(fileVersion)
                .AssemblyVersion(assemblyVersion)
                .InformationalVersion(informationalVersion)
                .Deterministic(true)
                .ContinuousIntegrationBuild(true)
                .Copyright($"Copyright {DateTime.UtcNow.Year} © Sandro Figo")
                .NoRestore(), ct);
        });

    Step PublishPackageToNuGet => _ => _
        .DependsOn(Pack)
        .Requires(() => NuGetApiKey)
        .Executes(ct => PushPackages("https://api.nuget.org/v3/index.json", NuGetApiKey!, ct));

    Step PublishPackageToGithub => _ => _
        .DependsOn(Pack)
        .After(PublishPackageToNuGet)
        .Requires(() => GitHubActions.Token)
        .Executes(ct => PushPackages($"https://nuget.pkg.github.com/{GitHubActions.RepositoryOwner}/index.json", GitHubActions.Token!, ct));

    Step FormatChangelog => _ => _
        .Executes(() =>
        {
            Changelog.FormatFile(ChangelogFile);
            Log.Information("Successfully formatted CHANGELOG.md");
        });

    Step PublishGitHubRelease => _ => _
        .DependsOn(Pack, FormatChangelog)
        .After(PublishPackageToNuGet)
        .Requires(() => GitHubActions.Token)
        .Executes(() =>
        {
            SemanticVersion version = Assert.NotNull(VersionTag, "The current commit has no valid version tag");

            var release = new GitHubRelease
            {
                Tag = $"v{version}",
                Name = $"v{version}",
                Notes = GetReleaseNotes(version),
                Prerelease = version.IsPrerelease
            };

            release.AddAssets(PublishDirectory.GlobFiles("*.nupkg"));

            GitHubReleases.CreateOrUpdate(release);
        });

    Step Publish => _ => _
        .Requires(() => VersionTag)
        .DependsOn(PublishPackageToNuGet, PublishPackageToGithub, PublishGitHubRelease);

    // The categories and entries of the changelog release matching the version, without its heading
    static string GetReleaseNotes(SemanticVersion version)
    {
        var release = Assert.NotNull(
            Changelog.FromFile(ChangelogFile).Releases.FirstOrDefault(r => r.Version == version.ToString()),
            $"CHANGELOG.md has no release {version}");

        return string.Join(Environment.NewLine + Environment.NewLine, release.Categories.Order());
    }

    static void PushPackages(string source, string apiKey, CancellationToken cancellationToken)
    {
        foreach (AbsolutePath file in PublishDirectory.GlobFiles("*.nupkg"))
        {
            DotNet.NuGetPush(file, s => s
                .Source(source)
                .ApiKey(apiKey)
                .SkipDuplicate(), cancellationToken);
        }
    }
}
