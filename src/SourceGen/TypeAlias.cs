#nullable enable

using System;
using System.Collections.Immutable;

namespace JakePerry.SourceGen
{
    internal readonly struct TypeAlias
    {
        public string Name { get; }

        public readonly ReadOnlySpan<char> AsSpan() => Name.AsSpan();

        public readonly bool IsValid => Name is not null;

        private TypeAlias(string name) { Name = name; }

        public static TypeAlias Bool => new("bool");
        public static TypeAlias Byte => new("byte");
        public static TypeAlias Sbyte => new("sbyte");
        public static TypeAlias Char => new("char");
        public static TypeAlias Decimal => new("decimal");
        public static TypeAlias Double => new("double");
        public static TypeAlias Float => new("float");
        public static TypeAlias Int => new("int");
        public static TypeAlias Uint => new("uint");
        public static TypeAlias Nint => new("nint");
        public static TypeAlias Nuint => new("nuint");
        public static TypeAlias Long => new("long");
        public static TypeAlias Ulong => new("ulong");
        public static TypeAlias Short => new("short");
        public static TypeAlias Ushort => new("ushort");
        public static TypeAlias Object => new("object");
        public static TypeAlias String => new("string");

        public static ImmutableArray<TypeAlias> All => Table.Value;

        // Had a TypeLoadException which caused a load failure in Unity.
        // Looks like it was a circular reference problem:
        // TypeAlias -> ImmutableArray<TypeAlias> -> TypeAlias
        // Using a nested class seemingly fixes this problem (guessing it loads separately later,
        // after TypeAlias has finished loading).
        // Interesting note: VSCode was correctly reporting a diagnostic error, but Unity was not.
        // Maybe this was a problem in some older .net sdk version that Unity uses?
        private static class Table
        {
            public static ImmutableArray<TypeAlias> Value { get; } = Build();

            private static ImmutableArray<TypeAlias> Build()
            {
                TypeAlias[] array = new TypeAlias[]
                {
                    Bool,
                    Byte,
                    Sbyte,
                    Char,
                    Decimal,
                    Double,
                    Float,
                    Int,
                    Uint,
                    Nint,
                    Nuint,
                    Long,
                    Ulong,
                    Short,
                    Ushort,
                    Object,
                    String
                };

                ImmutableArray<TypeAlias>.Builder builder = ImmutableArray.CreateBuilder<TypeAlias>(array.Length);
                builder.AddRange(array);

                return builder.MoveToImmutable();
            }
        }

        public static bool Match(ReadOnlySpan<char> span, out TypeAlias alias)
        {
            foreach (TypeAlias alias2 in All)
                if (span.Equals(alias2.AsSpan(), StringComparison.Ordinal))
                {
                    alias = alias2;
                    return true;
                }

            alias = default;
            return false;
        }
    }
}
