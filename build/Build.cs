using NuGet.Versioning;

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
        .Executes(() =>
        {
            DotNet.Clean(Solution)
                .Configuration(Configuration)
                .Run();

            PublishDirectory.CreateOrCleanDirectory();
        });

    Step Restore => _ => _
        .DependsOn(Clean)
        .Executes(() =>
        {
            DotNet.Restore(Solution).Run();
        });

    Step Compile => _ => _
        .DependsOn(Restore)
        .Executes(() =>
        {
            DotNet.Build(Solution)
                .Configuration(Configuration)
                .NoRestore()
                .Run();
        });

    Step ValidateChangelog => _ => _
        .Executes(() =>
        {
            Assert.True(Changelog.IsFormatted(ChangelogFile), "CHANGELOG.md is not valid or not formatted, run the FormatChangelog step to fix it");

            Log.Information("CHANGELOG.md is valid");
        });

    Step Test => _ => _
        .DependsOn(Compile, ValidateChangelog)
        .Executes(() =>
        {
            DotNet.Test()
                .Solution(Solution)
                .Configuration(Configuration)
                .NoBuild()
                .Run();
        });

    Step Pack => _ => _
        .DependsOn(Compile, Test)
        .Executes(() =>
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

            DotNet.Pack(Project)
                .Configuration(Configuration)
                .Output(PublishDirectory)
                .Version(Version.ToString())
                .FileVersion(fileVersion)
                .AssemblyVersion(assemblyVersion)
                .InformationalVersion(informationalVersion)
                .Deterministic()
                .ContinuousIntegrationBuild()
                .Copyright($"Copyright {DateTime.UtcNow.Year} © Sandro Figo")
                .NoRestore()
                .Run();
        });

    Step PublishPackageToNuGet => _ => _
        .DependsOn(Pack)
        .Requires(() => NuGetApiKey)
        .Executes(() =>
        {
            foreach (AbsolutePath file in PublishDirectory.GlobFiles("*.nupkg"))
            {
                DotNet.NuGetPush(file)
                    .Source("https://api.nuget.org/v3/index.json")
                    .ApiKey(NuGetApiKey!)
                    .SkipDuplicate()
                    .Run();
            }
        });

    Step PublishPackageToGithub => _ => _
        .DependsOn(Pack)
        .After(PublishPackageToNuGet)
        .Requires(() => GitHubActions.Token)
        .Executes(() =>
        {
            foreach (AbsolutePath file in PublishDirectory.GlobFiles("*.nupkg"))
            {
                DotNet.NuGetPush(file)
                    .Source($"https://nuget.pkg.github.com/{GitHubActions.RepositoryOwner}/index.json")
                    .ApiKey(GitHubActions.Token!)
                    .SkipDuplicate()
                    .Run();
            }
        });

    Step FormatChangelog => _ => _
        .Executes(() =>
        {
            Changelog.Format(ChangelogFile);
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
                Notes = Changelog.Read(ChangelogFile).GetReleaseNotes(version.ToString()),
                Prerelease = version.IsPrerelease
            };

            release.AddAssets(PublishDirectory.GlobFiles("*.nupkg"));

            GitHubReleases.CreateOrUpdate(release);
        });

    Step Publish => _ => _
        .Requires(() => VersionTag)
        .DependsOn(PublishPackageToNuGet, PublishPackageToGithub, PublishGitHubRelease);
}