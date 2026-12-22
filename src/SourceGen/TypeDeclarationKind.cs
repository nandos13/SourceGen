#nullable enable

using Microsoft.CodeAnalysis;
using System;

namespace JakePerry.SourceGen
{
    // TODO: Does this type also need to support things like 'ref struct' + 'readonly struct'?
    // Maybe rather than separate m_kind & m_isRecord it should just be a concrete set of
    // known declaration values just like an enum.

    // TODO: Improve documentation

    /// <summary>
    /// Describes a type declaration that a generator can emit a body for.
    /// <para/>
    /// Unlike <see cref="TypeKind"/>, this type only represents base type declarations
    /// which a generator can emit a body for. It can represent a <c>class</c>, <c>struct</c>,
    /// <c>record</c>, <c>record struct</c> or <c>interface</c>.
    /// </summary>
    /// <remarks>
    /// Note: <c>enum</c> &amp; <c>delegate</c> are deliberately excluded since neither
    /// can be declared as <see langword="partial"/> or has a body to emit code into.
    /// </remarks>
    internal readonly struct TypeDeclarationKind : IEquatable<TypeDeclarationKind>
    {
        private const int _Unknown = 0;
        private const int _Class = 1;
        private const int _Struct = 2;
        private const int _Interface = 3;

        private readonly byte m_kind;
        private readonly bool m_isRecord;

        public readonly TypeKind Kind => m_kind switch
        {
            _Class => TypeKind.Class,
            _Struct => TypeKind.Struct,
            _Interface => TypeKind.Interface,
            _ => TypeKind.Unknown
        };

        public readonly bool IsRecordType => m_isRecord;

        public readonly bool IsKnown => m_kind != _Unknown;

        /// <summary>
        /// Returns the keyword used to declare a type of this kind, ie. <c>"class"</c>.
        /// </summary>
        public readonly string DeclarationKeyword => m_kind switch
        {
            _Class => m_isRecord ? "record" : "class",
            _Struct => m_isRecord ? "record struct" : "struct",
            _Interface => "interface",
            _ => string.Empty
        };

        public static TypeDeclarationKind Unknown => new(_Unknown, false);

        public static TypeDeclarationKind Class => new(_Class, false);

        public static TypeDeclarationKind Struct => new(_Struct, false);

        public static TypeDeclarationKind Record => new(_Class, true);

        public static TypeDeclarationKind RecordStruct => new(_Struct, true);

        public static TypeDeclarationKind Interface => new(_Interface, false);

        private TypeDeclarationKind(int kind, bool isRecord)
        {
            m_kind = (byte)kind;
            m_isRecord = isRecord;
        }

        public readonly bool Equals(TypeDeclarationKind other)
            => m_kind == other.m_kind && m_isRecord == other.m_isRecord;

        public override bool Equals(object? obj)
            => obj is TypeDeclarationKind other && this.Equals(other);

        public override int GetHashCode()
            => (m_kind.GetHashCode() * 397) ^ m_isRecord.GetHashCode();

        public static bool operator ==(TypeDeclarationKind left, TypeDeclarationKind right)
            => left.Equals(right);

        public static bool operator !=(TypeDeclarationKind left, TypeDeclarationKind right)
            => !(left == right);

        public static TypeDeclarationKind GetTypeDeclarationKind(INamedTypeSymbol? type)
        {
            if (type is null) return Unknown;

            return type.TypeKind switch
            {
                TypeKind.Class => type.IsRecord ? Record : Class,
                TypeKind.Struct => type.IsRecord ? RecordStruct : Struct,
                TypeKind.Interface => Interface,
                _ => Unknown
            };
        }

        public static bool TryGetTypeDeclarationKind(INamedTypeSymbol? type, out TypeDeclarationKind kind)
        {
            kind = GetTypeDeclarationKind(type);
            return kind.IsKnown;
        }
    }
}
