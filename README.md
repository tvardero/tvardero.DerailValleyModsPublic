# tvardero.DerailValleyModsPublic

Repository for Derail Valley mods I made for public.

## Installation and usage

See wiki (tbd).

## Contributing

### Build

tbd

### SDK and language version

You can use latest available .NET SDK (.NET 11 for example) and latest available language version to build the mod. Building for `net48` /
`netstandard2.0` is possible using the newest SDK. Missing language features in .NET Framework 4.8 from newest language versions are polyfilled with
`PolySharp` package.

### Code style

Please reformat all your changes before creating a pull request. If you are using JetBrains Rider / ReSharper, use profile "Full without reorder" or
"Full with reorder". Its nearly the same as default "Built-in: Reformat Code", but with some minor adjustments.

If you are not JetBrains Rider IDE, nor do you have ReSharper plugin installed in your Visual Studio / VS Code, please do - they are FREE (for
non-commercial use). If you are still unable or unwilling to use JetBrains Rider / ReSharper - please notify repository maintainer (me), I'll format
your code for you in your pull request (expect new commits).

`.editorconfig` is not provided in this repository, auto-formatting is done using JetBrains products.

### JetBrains Annotations

Unity Editor ships its own older version of `JetBrains.Annotations` package inside their own assemblies. That package version is missing new
annotations and analyzers. Unfortunately referencing newer nuget package of `JetBrains.Annotations` does not help and results in namespace collision.

Newer version of `JetBrains.Annotations` package is available at `tvardero.JetBrains.Annotations` and should be used by default instead of
`JetBrains.Annotations`. DotSettings file is already configured to respect that, so nothing to be done from your end if you are using JetBrains
Rider / ReSharper.

### AI usage

I don't mind, but! Be really, REALLY careful using AI. [Learn how to prompt well and efficient](https://www.aicodex.to/learn/claude). Review results.
Review results again.

This repository is configured to be used with Claude Code (CLAUDE.md file, settings.json, mcp servers). Other AI agents - I personally have no
experience with, and right now I don't plan to learn them and configure for this repo.