# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.1.3] - 2026-12-22

### Fixed

- Formatting now merges `[Unreleased]` sections that appear more than once instead of writing them multiple times
- `Changelog.Create` now uses the line endings of the current platform for the default description

## [2.1.2] - 2026-12-12

### Changed

- Updated the package README

## [2.1.1] - 2026-11-19

### Fixed

- Formatting now merges categories that appear more than once in a release instead of writing them multiple times

## [2.1.0] - 2026-11-17

### Added

- Added `TrailingNewLine` property to `Changelog`

### Changed

- Formatting now keeps a trailing newline at the end of the changelog if there is one, but doesn't add one

## [2.0.0] - 2026-10-25

### Added

- Added `net8.0` and `net10.0` target frameworks
- Added `ToDateOnly` method to `ReleaseDate` (`net8.0` and above)
- Added `FromDateOnly` method to `ReleaseDate` (`net8.0` and above)
- Added `ChangelogParseException`
- Added `IsValid` method to `Changelog`
- Added `IsValidFile` method to `Changelog`
- Added `IsFormatted` method to `Changelog`
- Added `IsFormattedFile` method to `Changelog`
- Added `GetUnreleased` method to `Changelog`
- Added `GetLatestRelease` method to `Changelog`
- Added `Parse` overload accepting a string to `Changelog`
- Added `IComparable<Category>` implementation to `Category`

### Changed

- `Changelog.Parse` now throws `ChangelogParseException` for unknown category names instead of ignoring them or throwing `ArgumentOutOfRangeException`
- `Changelog.Parse` now throws `ChangelogParseException` for entries without a category heading instead of throwing `ArgumentOutOfRangeException`
- Renamed `Format` method on `Changelog` to `FormatFile`

### Fixed

- Fixed releases without categories swallowing the following release or version links when parsing
- Fixed version sorting to compare numbers numerically (e.g. `1.10.0` > `1.9.0`), using semantic versioning precedence for semantic versions

## [1.2.0] - 2025-12-04

### Added

- Added `FromDateTime` method to `ReleaseDate`
- Added `Format` method to `Changelog`

## [1.1.0] - 2025-09-14

### Added

- Added `ToDateTime` method for `ReleaseDate`

### Removed

- Removed `readonly` on the `Releases` property
- Removed `readonly` on the `VersionLinks` property

## [1.0.2] - 2025-09-13

### Changed

- Updated image URL in README

## [1.0.1] - 2025-09-13

### Changed

- Updated README

### Fixed

- Fixed README rendering on nuget.org

## [1.0.0] - 2025-09-13

### Added

- Initial release