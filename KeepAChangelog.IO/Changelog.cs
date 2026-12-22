using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace KeepAChangelog.IO;

internal enum ParsingContext
{
    Title,
    Description,
    ReleaseSection,
    EntryCategory,
    Entry,
    VersionLink
}

public class Changelog
{
    private const string TitleSymbol = "# ";

    private const string DefaultTitle = "Changelog";

    /// <summary>
    /// Description text from https://keepachangelog.com/
    /// <para/>
    /// https://github.com/olivierlacan/keep-a-changelog/blob/main/LICENSE
    /// <para/>
    /// The MIT License (MIT)
    /// <para/>
    /// Copyright (c) 2014 Olivier Lacan
    /// <para/>
    /// Permission is hereby granted, free of charge, to any person obtaining a copy
    /// of this software and associated documentation files (the "Software"), to deal
    /// in the Software without restriction, including without limitation the rights
    /// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    /// copies of the Software, and to permit persons to whom the Software is
    /// furnished to do so, subject to the following conditions:
    /// <para/>
    /// The above copyright notice and this permission notice shall be included in all
    /// copies or substantial portions of the Software.
    /// <para/>
    /// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    /// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    /// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    /// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    /// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    /// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
    /// SOFTWARE.
    /// </summary>
    private const string DefaultDescription = """
                                              All notable changes to this project will be documented in this file.

                                              The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
                                              and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
                                              """;

    /// <summary>
    /// The title of the changelog, which appears at the top of the file.
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// The description section of the changelog, which appears below the title and above the first release.
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// The list of releases in the changelog.
    /// </summary>
    public List<Release> Releases = [];

    /// <summary>
    /// The list of version links at the bottom of the changelog.
    /// </summary>
    public List<VersionLink> VersionLinks = [];

    /// <summary>
    /// Whether the changelog ends with a newline when written. Parsing sets it when the content ends with a newline,
    /// so formatting keeps a trailing newline if there is one, but doesn't add one.
    /// </summary>
    public bool TrailingNewLine { get; set; }

    private Changelog()
    {
    }

    /// <summary>
    /// Returns the unreleased release (the one without a release date), or null if there is none.
    /// </summary>
    public Release? GetUnreleased()
    {
        return Releases.FirstOrDefault(release => release.IsUnreleased);
    }

    /// <summary>
    /// Returns the most recent released release regardless of the order of <see cref="Releases"/>,
    /// or null if there are no released releases. Uses the same ordering as when writing the changelog
    /// (by release date, then by version).
    /// </summary>
    public Release? GetLatestRelease()
    {
        return Releases.Where(release => release.IsReleased).OrderByDescending(release => release).FirstOrDefault();
    }

    /// <summary>
    /// Creates an empty changelog with the default title and description and a single empty unreleased release.
    /// </summary>
    /// <returns></returns>
    public static Changelog Create()
    {
        var changelog = new Changelog
        {
            Title = DefaultTitle,
            Description = string.Join(Environment.NewLine, SplitLines(DefaultDescription))
        };
        changelog.Releases.Add(new Release());
        return changelog;
    }

    /// <summary>
    /// Parses a changelog from a file at the specified path.
    /// </summary>
    public static Changelog FromFile(string filePath)
    {
        return Parse(File.ReadAllText(filePath));
    }

    /// <summary>
    /// Reads a changelog from the specified path, formats it and writes it back to the same path.
    /// </summary>
    public static void FormatFile(string filePath)
    {
        Changelog changelog = FromFile(filePath);
        changelog.ToFile(filePath);
    }

    /// <summary>
    /// Checks whether the changelog file at the specified path can be parsed without errors.
    /// The file does not need to be formatted, see <see cref="IsFormattedFile"/>.
    /// </summary>
    public static bool IsValidFile(string filePath)
    {
        return IsValid(File.ReadAllText(filePath));
    }

    /// <summary>
    /// Checks whether the specified changelog lines can be parsed without errors.
    /// The lines do not need to be formatted, see <see cref="IsFormatted(IEnumerable{string})"/>.
    /// </summary>
    public static bool IsValid(IEnumerable<string> lines)
    {
        return TryParse(lines, out _);
    }

    /// <summary>
    /// Checks whether the specified changelog content can be parsed without errors.
    /// The content does not need to be formatted, see <see cref="IsFormatted(string)"/>.
    /// </summary>
    public static bool IsValid(string content)
    {
        return IsValid(SplitLines(content));
    }

    /// <summary>
    /// Checks whether the changelog file at the specified path is valid and already formatted,
    /// i.e. formatting it would not change its content. Line ending differences are ignored.
    /// </summary>
    public static bool IsFormattedFile(string filePath)
    {
        return IsFormatted(File.ReadAllText(filePath));
    }

    /// <summary>
    /// Checks whether the specified changelog lines are valid and already formatted,
    /// i.e. formatting them would produce the same lines.
    /// </summary>
    public static bool IsFormatted(IEnumerable<string> lines)
    {
        string[] originalLines = lines.ToArray();

        if (!TryParse(originalLines, out Changelog? changelog))
            return false;

        string[] formattedLines = SplitLines(changelog!.ToString());

        return originalLines.SequenceEqual(formattedLines);
    }

    /// <summary>
    /// Checks whether the specified changelog content is valid and already formatted,
    /// i.e. formatting it would not change its content. Line ending differences are ignored.
    /// </summary>
    public static bool IsFormatted(string content)
    {
        return IsFormatted(SplitLines(content));
    }

    private static bool TryParse(IEnumerable<string> lines, out Changelog? changelog)
    {
        try
        {
            changelog = Parse(lines);
            return true;
        }
        catch (ChangelogParseException)
        {
            changelog = null;
            return false;
        }
    }

    /// <summary>
    /// Parses a changelog from its full text content. "\n", "\r\n" and "\r" line endings are supported, also mixed.
    /// </summary>
    public static Changelog Parse(string content)
    {
        return Parse(SplitLines(content));
    }

    private static string[] SplitLines(string content)
    {
        return content.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
    }

    public static Changelog Parse(IEnumerable<string> lines)
    {
        var changelog = new Changelog();

        var context = ParsingContext.Title;

        var description = new StringBuilder();

        var lineNumber = 0;

        string? lastLine = null;

        foreach (string line in lines)
        {
            lineNumber++;
            lastLine = line;

            switch (context)
            {
                case ParsingContext.Description when IsReleaseSection(line):
                    changelog.Description = description.ToString().Trim();
                    context = ParsingContext.ReleaseSection;
                    break;
                case ParsingContext.EntryCategory when IsEntry(line):
                    context = ParsingContext.Entry;
                    break;
                case ParsingContext.EntryCategory when IsReleaseSection(line):
                    context = ParsingContext.ReleaseSection;
                    break;
                case ParsingContext.EntryCategory when IsVersionLink(line):
                    context = ParsingContext.VersionLink;
                    break;
                case ParsingContext.Entry when IsCategory(line):
                    context = ParsingContext.EntryCategory;
                    break;
                case ParsingContext.Entry when IsReleaseSection(line):
                    context = ParsingContext.ReleaseSection;
                    break;
                case ParsingContext.Entry when IsVersionLink(line):
                    context = ParsingContext.VersionLink;
                    break;
            }

            Release lastAddedRelease;
            switch (context)
            {
                case ParsingContext.Title:
                    if (IsTitle(line))
                    {
                        changelog.Title = line.Substring(TitleSymbol.Length, line.Length - TitleSymbol.Length).Trim();
                        context = ParsingContext.Description;
                    }

                    break;
                case ParsingContext.Description:
                    description.AppendLine(line);
                    break;
                case ParsingContext.ReleaseSection:
                    string version = Regex.Match(line, @"\[(.*?)\]").Groups[1].Value.Trim();
                    Match releaseDate = Regex.Match(line, @"(\d+)-(\d+)-(\d+)");
                    bool isYanked = line.Contains(Release.YankedSymbol);

                    var release = new Release
                    {
                        Version = version,
                        ReleaseDate = releaseDate.Success ? new ReleaseDate(int.Parse(releaseDate.Groups[1].Value.Trim()), int.Parse(releaseDate.Groups[2].Value.Trim()), int.Parse(releaseDate.Groups[3].Value.Trim())) : null,
                        IsYanked = isYanked
                    };

                    // An unreleased section that appears more than once is merged into the first one.
                    // It is moved to the end of the list because categories are added to the last release.
                    // The name is checked too, so versions that are only missing a date are not merged.
                    Release? existingUnreleased = null;
                    if (release.IsUnreleased && string.Equals(version, Release.UnreleasedVersionString, StringComparison.OrdinalIgnoreCase))
                        existingUnreleased = changelog.Releases.FirstOrDefault(other => other.IsUnreleased && string.Equals(other.Version, version, StringComparison.OrdinalIgnoreCase));

                    if (existingUnreleased is not null)
                    {
                        changelog.Releases.Remove(existingUnreleased);
                        existingUnreleased.IsYanked |= isYanked;
                    }

                    changelog.Releases.Add(existingUnreleased ?? release);

                    context = ParsingContext.EntryCategory;

                    break;
                case ParsingContext.EntryCategory:
                    lastAddedRelease = changelog.Releases[changelog.Releases.Count - 1];
                    if (IsCategory(line))
                    {
                        string categoryName = line.Substring(Category.Symbol.Length, line.Length - Category.Symbol.Length).Trim();

                        // Match names only, since Enum.TryParse also accepts numeric values like "123"
                        string? typeName = Enum.GetNames(typeof(CategoryType)).FirstOrDefault(name => string.Equals(name, categoryName, StringComparison.OrdinalIgnoreCase));
                        if (typeName is null)
                            throw new ChangelogParseException($"Unknown category '{categoryName}'. Valid categories are: {string.Join(", ", Enum.GetNames(typeof(CategoryType)))}.", lineNumber);

                        var categoryType = (CategoryType)Enum.Parse(typeof(CategoryType), typeName);

                        // A category that appears more than once in a release is merged into the first one.
                        // It is moved to the end of the list because entries are added to the last category.
                        Category? existingCategory = lastAddedRelease.Categories.FirstOrDefault(category => category.Type == categoryType);
                        if (existingCategory is not null)
                            lastAddedRelease.Categories.Remove(existingCategory);

                        lastAddedRelease.Categories.Add(existingCategory ?? new Category
                        {
                            Type = categoryType
                        });

                        context = ParsingContext.Entry;
                    }

                    break;
                case ParsingContext.Entry:
                    lastAddedRelease = changelog.Releases[changelog.Releases.Count - 1];
                    if (lastAddedRelease.Categories.Count == 0)
                        throw new ChangelogParseException($"Entry '{line.Trim()}' must be placed under a category heading (e.g. '{Category.Symbol}{CategoryType.Added}').", lineNumber);

                    Category lastAddedCategory = lastAddedRelease.Categories[lastAddedRelease.Categories.Count - 1];
                    if (IsEntry(line) && changelog.Releases.Count > 0 && lastAddedRelease.Categories.Count > 0)
                    {
                        string entryText = line.Substring(Entry.Symbol.Length, line.Length - Entry.Symbol.Length).Trim();

                        lastAddedCategory.Entries.Add(new Entry
                        {
                            Text = entryText
                        });
                    }
                    else if (lastAddedCategory.Entries.Count > 0)
                    {
                        string trimmedLine = line.Trim();
                        if (trimmedLine.Length > 0)
                        {
                            Entry lastAddedEntry = lastAddedCategory.Entries[lastAddedCategory.Entries.Count - 1];
                            lastAddedEntry.Text += Environment.NewLine + line.Trim();
                        }
                    }

                    break;
                case ParsingContext.VersionLink:
                    if (IsVersionLink(line))
                    {
                        Match match = Regex.Match(line, @"\[(.*?)\]:\s*(.*)");

                        if (match.Success)
                        {
                            string linkVersion = match.Groups[1].Value.Trim();
                            string url = match.Groups[2].Value.Trim();

                            changelog.VersionLinks.Add(new VersionLink
                            {
                                Version = linkVersion,
                                Url = url
                            });
                        }
                    }

                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        // Content that ends with a newline has an empty last line after splitting
        changelog.TrailingNewLine = lineNumber > 1 && lastLine?.Length == 0;

        return changelog;
    }

    private static bool IsTitle(string line)
    {
        return line.StartsWith(TitleSymbol);
    }

    private static bool IsReleaseSection(string line)
    {
        return line.StartsWith(Release.Symbol);
    }

    private static bool IsCategory(string line)
    {
        return line.StartsWith(Category.Symbol);
    }

    private static bool IsEntry(string line)
    {
        return line.StartsWith(Entry.Symbol);
    }

    private static bool IsVersionLink(string line)
    {
        return line.StartsWith(VersionLink.Symbol);
    }

    internal static readonly string DoubleNewLine = Environment.NewLine + Environment.NewLine;

    public override string ToString()
    {
        var stringBuilder = new StringBuilder();

        stringBuilder.AppendLine($"{TitleSymbol}{Title}");
        stringBuilder.AppendLine();
        stringBuilder.AppendLine(Description);
        stringBuilder.AppendLine();

        stringBuilder.Append(string.Join(DoubleNewLine, Releases.OrderByDescending(release => release)));

        if (VersionLinks.Count > 0)
            stringBuilder.Append(DoubleNewLine);

        stringBuilder.Append(string.Join(Environment.NewLine, VersionLinks.OrderByDescending(link => link)));

        if (TrailingNewLine && !stringBuilder.ToString().EndsWith(Environment.NewLine))
            stringBuilder.AppendLine();

        return stringBuilder.ToString();
    }
}