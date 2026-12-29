[![NuGet](https://img.shields.io/nuget/v/JakePerry.SourceGen)](https://www.nuget.org/packages/JakePerry.SourceGen)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/nandos13/SourceGen/blob/main/LICENSE)

# SourceGen
A library containing helpers for writing C# source generators with Roslyn. Includes helpers for code emission, type-name binding, attribute arguments and more. Ships as source, compiled into your generator as internal types. Targets netstandard2.0 and Roslyn 4.3+, so it works in Unity 6.0+ and current .NET SDKs.

#### Note for Unity users:
This package does *not* go in your Unity project. Use it as a dependency within a source generator project, which you then set up as an analyzer `dll`. See Unity's [Create and use a source generator](https://docs.unity3d.com/Manual/create-source-generator.html) page for more info.

## Requirements

Your source generator project must:
- Reference the `Microsoft.CodeAnalysis.CSharp` package at version `4.3` or later.
- Set `LangVersion` to `9.0` or later. This package will not compile under the `netstandard2.0` default `C# 7.3`.

You can paste this into your `.csproj` file:
```xml
<PropertyGroup>
  <LangVersion>9.0</LangVersion>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.3.0" />
</ItemGroup>
```

## Installation

Run `dotnet add package JakePerry.SourceGen` within your Roslyn source generator project.

## Usage

Add `using JakePerry.SourceGen;` to your code files. This package's types are `internal` and are compiled directly into your project.

#### CodeBuilder

The `CodeBuilder` class is used in place of a `StringBuilder` when writing generated code to be emitted. Example:

```csharp
// Add a generated string property to a partial type
void AddGeneratedMembers(
    INamedTypeSymbol type,
    string propertyName,
    string propertyValue,
    SourceProductionContext context)
{
    CodeBuilder builder = new();

    // 'BeginPartialTypeDeclaration' appends the full chain for a partial type,
    // including namespace and any containing types. Disposing the scope ends the
    // open block scopes (with the '}' char).
    using (builder.BeginPartialTypeDeclaration(type))
    {
        builder.Append("public string ")
            // 'AppendIdentifier' appends the property name. If the value is a
            // C# keyword (eg. "class"), it appends the '@' verbatim char first.
            .AppendIdentifier(propertyName)
            .AppendLine(" => ")
            // 'AppendStringLiteral' appends a literal string value, including quote chars ("").
            // It handles escaping for specials chars like '\n', '\t', etc.
            .AppendStringLiteral(propertyValue.AsSpan())
            .AppendLine(';');
    }

    string hint = new TypeFullName(type).ToString() + ".g.cs";
    context.AddSource(hint, SourceText.From(builder.ToString(), Encoding.UTF8));
}
```

#### SourceGenUtil

The `SourceGenUtil` class provides several helpers that might be helpful for your source generator. Here are a few noteworthy mentions:

- `BindTypeName`: Bind a type from some C# syntax and a location. Types bind as they would at the exact location in the file, applying `using` statements, generic type parameters, etc. available there.
<details><summary>(BindTypeName) Code example</summary>

```csharp
// In source:
using System.Collections.Generic;

[Foo(parseThisString: "List<int>")]
public class Bar { }

// In generator:
// Get the attribute syntax & obtain the 'parseThisString' value.
AttributeSyntax aSyntax = ...;
string stringToParse = ...;

ITypeSymbol? parsedType = SourceGenUtil.BindTypeName(
    semantics, aSyntax.SpanStart, stringToParse, out TypeNameError typeError);

// Omitted: Check if 'parsedType' is null. 'typeError' gives you the info
// to report a diagnostic if so.

Console.Write(
    parsedType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
    // prints global::System.Collections.Generic.List<int>
```
</details>

- `FindNamedAttributeSyntax`: Find the syntax node for an attribute by name on a given type syntax node.
<details><summary>(FindNamedAttributeSyntax) Code example</summary>

```csharp
const string AttributeNamespace = "MyNamespace";
const string AttributeTypeName = "MyAttribute";

public void Initialize(IncrementalGeneratorInitializationContext context)
{
    // Finds types decorated with the [MyNamespace.MyAttribute] attribute
    // and gets a sequence of (AttributeSyntax, TypeDeclarationSyntax) pairs
    // for the generator to work with.
    IncrementalValuesProvider<Pair> t =
        context.SyntaxProvider
        .CreateSyntaxProvider(
            predicate: static (s, _) => CheckSyntaxNode(s),
            transform: static (c, _) => GetSemanticTarget(c))
        .Where(static a => a.Attribute is not null);
}

static bool CheckSyntaxNode(SyntaxNode s)
{
    return s is (ClassDeclarationSyntax or RecordDeclarationSyntax)
        and TypeDeclarationSyntax { AttributeLists: { Count: > 0 } };
}

static Pair GetSemanticTarget(GeneratorSyntaxContext context)
{
    if (context.Node is not TypeDeclarationSyntax t) return default;

    TypeFullName name = new(AttributeNamespace, AttributeTypeName);
    AttributeSyntax? attr = SourceGenUtil.FindNamedAttributeSyntax(
        context.SemanticModel, t, name);

    return new() { Attribute = attr, Type = t };
}

private struct Pair
{
    public AttributeSyntax? Attribute { get; set; }
    public TypeDeclarationSyntax? Type { get; set; }
}
```
</details>

- `IsValidIdentifier`: Check if a string or span of `char` is a lexically valid C# member name (eg. whether generated code can emit it directly as an identifier).
<details><summary>(IsValidIdentifier) Code example</summary>

```csharp
Console.Write(SourceGenUtil.IsValidIdentifier("foo")); // prints True
Console.Write(SourceGenUtil.IsValidIdentifier("f-oo")); // prints False
```
</details>

- `TryGetConstructorArgument`: Get the `TypedConstant` value that is passed through an attribute's constructor to a named parameter.
<details><summary>(TryGetConstructorArgument) Code example</summary>

```csharp
// For attribute [FooAttribute(bar: 123)]

// Get the attribute data.
AttributeData a = ...;
if (SourceGenUtil.TryGetConstructorArgument(a, "bar", out TypedConstant v, out _))
    Console.Write(v.Value); // prints 123
```
</details>

#### Other misc helpers

- `NamespaceEqualityComparer`: Compare two `INamespaceSymbol` objects by their namespace string. This compares equal for the same namespace declared in two different compilations (assemblies), whereas `SymbolEqualityComparer.Default` does not.
- `TypeAlias`: A basic representation of built-in C# type aliases, eg. `bool`, `int`, etc.
- `TypeDeclarationKind`: Similar to the `TypeKind` enum. Unlike `TypeKind`, it represents only kinds that a generator can emit a body for, and can also represent record types. `TypeDeclarationKind` can represent: `class`, `struct`, `record`, `record struct`, `interface`.
- `TypeFullName`: A representation of a type's full name. Construct a `TypeFullName` from `INamedTypeSymbol` once, then the `Match` method compares to any other `INamedTypeSymbol` without allocating.

## AI Declaration

This repository follows the [AI-DECLARATION.md](https://ai-declaration.md) convention. See [AI-DECLARATION.md](https://github.com/nandos13/SourceGen/blob/main/AI-DECLARATION.md) for the models used and how AI was involved.

The TL;DR: This package's code and documentation were hand-written with the occasional guidance from Anthropic's Claude Code, particularly for the more complex features and some edge cases. Unit tests were written by AI.

## License

SourceGen is released under the [MIT License](https://github.com/nandos13/SourceGen/blob/main/LICENSE).
