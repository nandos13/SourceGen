[![NuGet](https://img.shields.io/nuget/v/JakePerry.SourceGen)](https://www.nuget.org/packages/JakePerry.SourceGen)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/nandos13/SourceGen/blob/main/LICENSE)

# SourceGen
A library containing helpers for writing C# source generators with Roslyn. Includes helpers for code emission, type-name binding, attribute arguments and more. Ships as source, compiled into your generator as internal types. Targets netstandard2.0 and Roslyn 4.3+, so it works in Unity 6.0+ and current .NET SDKs.

## Installation

Run `dotnet add package JakePerry.SourceGen` within your Roslyn source generator project.

## Usage

Add `using JakePerry.SourceGen;` to your code files. This package's types are `internal` and are compiled directly into your project.
- TODO: Add a short CodeBuilder example and a brief list of some helpers this package offers...

## Requirements

Your source generator project must:
- Reference the `Microsoft.CodeAnalysis.CSharp` package at version `4.3` or later.
- Set `LangVersion` to `9.0` or later. This package will not compile under the `netstandard2.0` default `C# 7.3`.

## AI Declaration

This repository follows the [AI-DECLARATION.md](https://ai-declaration.md) convention. See [AI-DECLARATION.md](https://github.com/nandos13/SourceGen/blob/main/AI-DECLARATION.md) for the models used and how AI was involved.

The TL;DR: This package was hand written with the occasional guidance from Anthropic's Claude Code, particularly for the more complex features and some edge cases. Unit tests were written by AI.

## License

SourceGen is released under the [MIT License](https://github.com/nandos13/SourceGen/blob/main/LICENSE).
