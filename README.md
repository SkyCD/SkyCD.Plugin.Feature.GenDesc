[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Feature.GenDesc?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Feature.GenDesc?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Feature.GenDesc/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Feature.GenDesc/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Feature.GenDesc/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Feature.GenDesc/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Feature.GenDesc/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# GenDesc

GenDesc writes the text you would otherwise type by hand: an `.nfo` info file, or the description you post
alongside a file. Select one file in your catalog and GenDesc fills a template with the details you already
store about it (title, year, genre, cast, plot) in the layout you chose. Templates come ready-made for
movies, TV shows, music, audiobooks, e-books, comics, software, games, images, fonts and courses, and you can
edit any of them or add your own.

![The GenDesc template editor in Options, with the template list on the left, the template text in the middle and a live preview below](.github/images/SkyCD.Plugin.Feature.GenDesc-options.png)

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "GenDesc" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download `SkyCD.Plugin.Feature.GenDesc.0.1.3.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Feature.GenDesc/releases).
2. A `.nupkg` file is a ZIP archive: extract it into a new folder under your SkyCD plugin folder
   (the folder is set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

1. Select a single local file in your catalog, for example `Example.Audiobook.m4b`.
2. Choose **File → Generate .nfo...**. The **Save .nfo file** dialog shows the generated text, suggests
   `Example.Audiobook.nfo` as the file name and writes it where you save.
3. Choose **File → Generate description...** for the same file to get a **Generated description** dialog with
   the post-ready text; **Copy** puts it on the clipboard.

Both commands stay greyed out unless exactly one local file is selected. The template picks itself from the
file type, so an `.m4b` uses the audiobook template and an `.mkv` the movie template. The same output is
available without the interface:

```
skycd gendesc nfo "Example.Audiobook.m4b"
skycd gendesc description "Example.Audiobook.m4b" --language lt
```

`gendesc nfo` writes next to the file unless you pass `--output <path>` (a single dash writes to stdout); `--template`,
`--language`, `--mime` and a repeatable `--fact key=value` override the template, its language, the file type
used for matching, and individual values.

## Configuration

Options → **GenDesc templates** holds three pages:

- **Info files**: templates for `.nfo` output. The tree groups templates by site, category and language
  (`default › Audiobook › English`). Select a template to edit its text and see a **Preview** of the rendered
  result; **New template** and **Import…** add your own, **Export template…**, **Duplicate template** and
  **Delete template…** are on the ⋯ button of each entry. Selecting a category instead of a template shows
  the **MIME types** it covers, so you can retune which file types land in that category.
- **Post descriptions**: the same editor for the description you post to a site.
- **Automatic translator**: chooses which configured translation service renders your text in another
  language. The default is **None**, which generates in the template's own language.

Template text is a plain document with `{{ ... }}` placeholders for the stored properties of the entry, such
as `{{ Title }}`, `{{ if Year }} ({{ Year }}){{ end }}` and `{{ join("Genre", ", ") }}`. An `.nfo` template can
start with `{{ extends }}` to inherit the shared **Site base template** and override only the blocks it
cares about.

## License

[LGPL-2.0-or-later](LICENSE). Bundled dependencies retain their own licenses:

- [Scriban](third-party-licenses/Scriban) (BSD-2-Clause)
- [AvaloniaEdit](third-party-licenses/AvaloniaEdit) (MIT)
- [AvaloniaEdit.TextMate](third-party-licenses/AvaloniaEdit.TextMate) (MIT)
- [TextMateSharp](third-party-licenses/TextMateSharp) (MIT)
- [TextMateSharp.Grammars](third-party-licenses/TextMateSharp.Grammars) (MIT)
- [Onigwrap](third-party-licenses/Onigwrap) (MIT)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Feature.GenDesc/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK; check out [SkyCD](https://github.com/SkyCD/SkyCD) at `main`
  under `.host/SkyCD` (or point the MSBuild property `SkyCDHostRoot` at that checkout);
  restore requires access to the SkyCD GitHub Packages feed.
- Build and test: `dotnet build SkyCD.slnx -c Release` and `dotnet test SkyCD.slnx -c Release --no-build`.

The GNU Library General Public License, version 2 or any later version, applies to this plugin. See
[third-party-licenses](third-party-licenses) for bundled dependency notices. The source corresponding to each
Marketplace package is available from the matching version tag in this repository.