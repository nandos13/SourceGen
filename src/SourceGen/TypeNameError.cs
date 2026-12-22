#nullable enable

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Immutable;

namespace JakePerry.SourceGen
{
    /// <summary>
    /// Describes why <see cref="SourceGenUtil.BindTypeName"/> could not bind a type name.
    /// </summary>
    internal readonly struct TypeNameError
    {
        public enum Kind : byte
        {
            None,

            /// <summary>
            /// The text is not valid C# syntax for a type.
            /// </summary>
            InvalidSyntax,

            /// <summary>
            /// A named type string doesn't resolve to a type.
            /// </summary>
            NotFound,

            /// <summary>
            /// A type name matches more than one type.
            /// </summary>
            Ambiguous,

            /// <summary>
            /// A generic type is written with the wrong number of type arguments.
            /// </summary>
            WrongArity,

            /// <summary>
            /// A type is named that resolves to a type that isn't accessible at the position.
            /// </summary>
            Inaccessible,

            /// <summary>
            /// A type match was found, but it was disallowed by the <see cref="TypeNameBindFlags"/>
            /// passed into the method.
            /// </summary>
            Disallowed,
        }

        private readonly ImmutableArray<ISymbol> m_candidates;

        public Kind ErrorKind { get; }

        /// <summary>
        /// The part of the type name at fault, relative to the start of the type name text.
        /// </summary>
        public TextSpan Span { get; }

        /// <summary>
        /// When <see cref="ErrorKind"/> is <see cref="Kind.Ambiguous"/>,
        /// contains each match.
        /// <para/>
        /// When <see cref="ErrorKind"/> is <see cref="Kind.WrongArity"/>,
        /// contains the generic type(s).
        /// <para/>
        /// When <see cref="ErrorKind"/> is <see cref="Kind.Inaccessible"/>,
        /// contains the matching inaccessible type.
        /// <para/>
        /// Empty otherwise.
        /// </summary>
        public readonly ImmutableArray<ISymbol> Candidates
            => m_candidates.IsDefault ? ImmutableArray<ISymbol>.Empty : m_candidates;

        internal TypeNameError(Kind kind, TextSpan span, ImmutableArray<ISymbol>? candidates = null)
        {
            ErrorKind = kind;
            Span = span;
            m_candidates = candidates ?? ImmutableArray<ISymbol>.Empty;
        }
    }
}
