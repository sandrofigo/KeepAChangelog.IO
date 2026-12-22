namespace KeepAChangelog.IO.Tests;

public class ChangelogTests
{
    static ChangelogTests()
    {
        UseSourceFileRelativeDirectory("Data");
    }

    [Fact]
    public void FromFile_ValidChangelog_NoErrors()
    {
        Changelog.FromFile("Data/valid_changelog.verified.txt");
    }

    [Fact]
    public Task ToString_ValidChangelog_IsSameAsOriginal()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog.verified.txt");
        return Verify(changelog.ToString()).UseFileName("valid_changelog");
    }

    [Fact]
    public Task ToString_ValidChangelogWithoutVersionLinks_IsSameAsOriginal()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog_without_version_links.verified.txt");
        return Verify(changelog.ToString()).UseFileName("valid_changelog_without_version_links");
    }

    [Fact]
    public Task ToString_EmptyDefaultChangelog_OutputIsCorrect()
    {
        var changelog = Changelog.Create();
        return Verify(changelog.ToString()).UseFileName("empty_changelog_from_code");
    }

    [Fact]
    public Task ToString_ChangelogWithRandomCategoryOrder_OutputIsOrdered()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog_with_random_category_order.txt");
        return Verify(changelog.ToString()).UseFileName("valid_changelog_with_random_category_order");
    }

    [Fact]
    public Task ToString_ChangelogWithRandomVersionOrder_OutputIsOrdered()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog_with_random_version_order.txt");
        return Verify(changelog.ToString()).UseFileName("valid_changelog_with_random_version_order");
    }

    [Fact]
    public Task ToString_ChangelogWithDuplicateCategories_CategoriesAreMerged()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog_with_duplicate_categories.txt");
        return Verify(changelog.ToString()).UseFileName("valid_changelog_with_duplicate_categories");
    }

    [Fact]
    public void Parse_ChangelogWithDuplicateCategories_AllEntriesAreParsed()
    {
        const string filePath = "Data/valid_changelog_with_duplicate_categories.txt";
        Changelog changelog = Changelog.FromFile(filePath);

        // Every entry line in the file must end up in the parsed changelog
        int entryLineCount = File.ReadAllLines(filePath).Count(line => line.StartsWith("- "));
        changelog.Releases.SelectMany(release => release.Categories).SelectMany(category => category.Entries).Count().ShouldBe(entryLineCount);

        Release unreleased = changelog.GetUnreleased().ShouldNotBeNull();
        unreleased.Categories.Count.ShouldBe(3);
        unreleased.Categories.Single(category => category.Type == CategoryType.Added).Entries.Select(entry => entry.Text).ShouldBe(["Added 1", "Added 2", "Added 3", "Added 4" + Environment.NewLine + "continued"]);
        unreleased.Categories.Single(category => category.Type == CategoryType.Removed).Entries.Select(entry => entry.Text).ShouldBe(["Removed 1"]);
        unreleased.Categories.Single(category => category.Type == CategoryType.Fixed).Entries.Select(entry => entry.Text).ShouldBe(["Fixed 1"]);

        Release release = changelog.GetLatestRelease().ShouldNotBeNull();
        release.Categories.ShouldHaveSingleItem().Entries.Select(entry => entry.Text).ShouldBe(["Fixed 2", "Fixed 3"]);
    }

    [Fact]
    public void ToString_ChangelogWithDuplicateUnreleasedSectionsAndCategories_AreMerged()
    {
        Changelog changelog = Changelog.Parse(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Added

            - Added 1

            ### Fixed

            - Fixed 1

            ### Added

            - Added 2

            ## [1.0.0] - 2025-01-01

            ### Added

            - Released

            ## [Unreleased]

            ### Added

            - Added 3

            ### Removed

            - Removed 1
            """);

        changelog.ToString().ReplaceLineEndings().ShouldBe(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Added

            - Added 1
            - Added 2
            - Added 3

            ### Removed

            - Removed 1

            ### Fixed

            - Fixed 1

            ## [1.0.0] - 2025-01-01

            ### Added

            - Released
            """.ReplaceLineEndings());
    }

    [Fact]
    public void Parse_VersionWithoutDate_IsNotMergedIntoUnreleased()
    {
        Changelog changelog = Changelog.Parse(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Added

            - A

            ## [1.2.0]

            ### Added

            - B
            """);

        changelog.Releases.Select(release => release.Version).ShouldBe(["Unreleased", "1.2.0"]);
    }

    [Fact]
    public void FormatFile_UnorderedFile_RewritesOrdered()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.Copy("Data/valid_changelog_with_random_version_order.txt", path, true);

            Changelog.FormatFile(path);

            string expected = File.ReadAllText("Data/valid_changelog_with_random_version_order.verified.txt");
            File.ReadAllText(path).ReplaceLineEndings().ShouldBe(expected.ReplaceLineEndings());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("Data/valid_changelog.verified.txt")]
    [InlineData("Data/valid_changelog_without_version_links.verified.txt")]
    [InlineData("Data/empty_changelog_from_code.verified.txt")]
    [InlineData("Data/valid_changelog_with_random_category_order.txt")]
    [InlineData("Data/valid_changelog_with_random_version_order.txt")]
    [InlineData("Data/valid_changelog_with_duplicate_categories.txt")]
    public void IsValidFile_ParsableChangelog_ReturnsTrue(string filePath)
    {
        Changelog.IsValidFile(filePath).ShouldBeTrue();
    }

    [Fact]
    public void IsValid_UnformattedLines_ReturnsTrue()
    {
        Changelog.IsValid(
            """
            # Changelog

            Description

            ## [Unreleased]


            ### Added

            - A
            """).ShouldBeTrue();
    }

    [Fact]
    public void IsValid_UnknownCategory_ReturnsFalse()
    {
        Changelog.IsValid(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Unknown

            - A
            """).ShouldBeFalse();
    }

    [Fact]
    public void IsValid_EntryWithoutCategory_ReturnsFalse()
    {
        Changelog.IsValid(
            """
            # Changelog

            Description

            ## [Unreleased]

            - A
            """).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Data/valid_changelog.verified.txt")]
    [InlineData("Data/valid_changelog_without_version_links.verified.txt")]
    [InlineData("Data/empty_changelog_from_code.verified.txt")]
    public void IsFormattedFile_FormattedChangelog_ReturnsTrue(string filePath)
    {
        Changelog.IsFormattedFile(filePath).ShouldBeTrue();
    }

    [Theory]
    [InlineData("Data/valid_changelog_with_random_category_order.txt")]
    [InlineData("Data/valid_changelog_with_random_version_order.txt")]
    [InlineData("Data/valid_changelog_with_duplicate_categories.txt")]
    public void IsFormattedFile_UnorderedChangelog_ReturnsFalse(string filePath)
    {
        Changelog.IsFormattedFile(filePath).ShouldBeFalse();
    }

    [Fact]
    public void IsFormattedFile_AfterFormat_ReturnsTrue()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.Copy("Data/valid_changelog_with_random_version_order.txt", path, true);

            Changelog.FormatFile(path);

            Changelog.IsFormattedFile(path).ShouldBeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void IsFormattedFile_AnyLineEnding_ReturnsTrue(string lineEnding)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Changelog.Create().ToString().ReplaceLineEndings(lineEnding));

            Changelog.IsFormattedFile(path).ShouldBeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void IsFormatted_CreatedChangelog_ReturnsTrue()
    {
        Changelog.IsFormatted(Changelog.Create().ToString()).ShouldBeTrue();
    }

    [Fact]
    public void IsFormatted_ExtraBlankLine_ReturnsFalse()
    {
        Changelog.IsFormatted(
            """
            # Changelog

            Description

            ## [Unreleased]


            ### Added

            - A
            """).ShouldBeFalse();
    }

    [Fact]
    public void IsFormatted_UnorderedReleases_ReturnsFalse()
    {
        Changelog.IsFormatted(
            """
            # Changelog

            Description

            ## [1.0.0] - 2025-01-01

            ### Added

            - A

            ## [1.1.0] - 2025-02-01

            ### Added

            - B
            """).ShouldBeFalse();
    }

    [Fact]
    public void IsFormatted_InvalidChangelog_ReturnsFalse()
    {
        Changelog.IsFormatted(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Unknown

            - A
            """).ShouldBeFalse();
    }

    [Fact]
    public void IsFormatted_FormattedContent_ReturnsTrue()
    {
        Changelog.IsFormatted(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Added

            - A
            """).ShouldBeTrue();
    }

    [Fact]
    public void IsFormatted_FormattedLines_ReturnsTrue()
    {
        Changelog.IsFormatted(
        [
            "# Changelog",
            "",
            "Description",
            "",
            "## [Unreleased]",
            "",
            "### Added",
            "",
            "- A"
        ]).ShouldBeTrue();
    }

    [Fact]
    public void Parse_String_ParsesReleases()
    {
        Changelog changelog = Changelog.Parse(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Added

            - A

            ## [1.0.0] - 2025-01-01

            ### Fixed

            - B
            """);

        changelog.Title.ShouldBe("Changelog");
        changelog.Releases.Select(release => release.Version).ShouldBe(["Unreleased", "1.0.0"]);
    }

    public static TheoryData<string[]> LineEndings =>
    [
        new[] { "\n" },
        new[] { "\r\n" },
        new[] { "\r" },
        new[] { "\n", "\r\n" },
        new[] { "\r\n", "\r" },
        new[] { "\n", "\r" },
        new[] { "\n", "\r\n", "\r" }
    ];

    [Theory]
    [MemberData(nameof(LineEndings))]
    public void Parse_StringWithLineEndings_IsSameAsParseLines(string[] lineEndings)
    {
        string[] lines =
        [
            "# Changelog",
            "",
            "Description",
            "",
            "## [Unreleased]",
            "",
            "### Added",
            "",
            "- A",
            "  continued",
            "- B",
            "",
            "## [1.0.0] - 2025-01-01",
            "",
            "### Fixed",
            "",
            "- C",
            "",
            "[unreleased]: https://example.com/compare/v1.0.0...HEAD"
        ];

        // Cycle through the line endings so mixed combinations alternate between lines
        string content = string.Concat(lines.Select((line, i) => i == 0 ? line : lineEndings[(i - 1) % lineEndings.Length] + line));

        Changelog changelog = Changelog.Parse(content);

        changelog.ToString().ShouldBe(Changelog.Parse(lines).ToString());
        changelog.Releases[0].Categories[0].Entries.Select(entry => entry.Text).ShouldBe(["A" + Environment.NewLine + "continued", "B"]);
    }

    [Fact]
    public void GetUnreleased_WithUnreleasedSection_ReturnsIt()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog_with_random_version_order.txt");

        changelog.GetUnreleased().ShouldNotBeNull().IsUnreleased.ShouldBeTrue();
    }

    [Fact]
    public void GetUnreleased_WithoutUnreleasedSection_ReturnsNull()
    {
        Changelog changelog = Changelog.Parse(
            """
            # Changelog

            Description

            ## [1.0.0] - 2025-01-01

            ### Added

            - A
            """);

        changelog.GetUnreleased().ShouldBeNull();
    }

    [Fact]
    public void GetLatestRelease_IgnoresUnreleased_ReturnsNewestReleased()
    {
        Changelog changelog = Changelog.Parse(
            """
            # Changelog

            Description

            ## [Unreleased]

            ### Added

            - B

            ## [1.0.0] - 2025-01-01

            ### Added

            - A
            """);

        changelog.GetLatestRelease().ShouldNotBeNull().Version.ShouldBe("1.0.0");
    }

    [Fact]
    public void GetLatestRelease_ReleasesOutOfOrder_ReturnsNewest()
    {
        Changelog changelog = Changelog.FromFile("Data/valid_changelog_with_random_version_order.txt");

        changelog.GetLatestRelease().ShouldNotBeNull().Version.ShouldBe("1.1.2");
    }

    [Fact]
    public void GetLatestRelease_OnlyUnreleased_ReturnsNull()
    {
        Changelog.Create().GetLatestRelease().ShouldBeNull();
    }

    [Fact]
    public void Create_DefaultDescription_UsesPlatformLineEndings()
    {
        string description = Changelog.Create().Description;

        description.ShouldBe(description.ReplaceLineEndings());
    }

    [Fact]
    public void ToFile_CreatedChangelog_RoundTrips()
    {
        string path = Path.GetTempFileName();
        try
        {
            Changelog.Create().ToFile(path);

            Changelog.FromFile(path).ToString().ShouldBe(Changelog.Create().ToString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FormatFile_TrailingNewLine_IsKeptAsIs(string ending)
    {
        string path = Path.GetTempFileName();
        try
        {
            string content = Changelog.Create().ToString() + ending;
            File.WriteAllText(path, content);

            Changelog.FormatFile(path);

            File.ReadAllText(path).ReplaceLineEndings().ShouldBe(content.ReplaceLineEndings());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Parse_TrailingNewLine_SetsTrailingNewLine()
    {
        Changelog.Parse(Changelog.Create().ToString()).TrailingNewLine.ShouldBeFalse();
        Changelog.Parse(Changelog.Create().ToString() + "\n").TrailingNewLine.ShouldBeTrue();
    }

    [Fact]
    public void IsFormatted_TrailingNewLine_ReturnsTrue()
    {
        Changelog.IsFormatted(Changelog.Create().ToString() + Environment.NewLine).ShouldBeTrue();
    }

    [Fact]
    public void IsFormatted_MultipleTrailingNewLines_ReturnsFalse()
    {
        Changelog.IsFormatted(Changelog.Create().ToString() + "\n\n").ShouldBeFalse();
    }

    [Fact]
    public void IsFormattedFile_MultipleTrailingNewLines_ReturnsFalse()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Changelog.Create().ToString() + "\n\n");

            Changelog.IsFormattedFile(path).ShouldBeFalse();
        }
        finally
        {
            File.Delete(path);
        }
    }
}