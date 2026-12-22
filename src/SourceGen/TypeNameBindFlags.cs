#nullable enable

using System;

namespace JakePerry.SourceGen
{
    /// <summary>
    /// Flags used by <see cref="SourceGenUtil.BindTypeName"/>.
    /// </summary>
    [Flags]
    internal enum TypeNameBindFlags
    {
        None = 0,

        /// <summary>
        /// Specifies whether by-ref types (eg. <c>ref int</c>) should bind.
        /// </summary>
        BindByRefTypes = 1 << 0,

        /// <summary>
        /// Specifies whether open generic types (eg. <c>List&lt;&gt;</c>) should bind.
        /// </summary>
        BindOpenGenericTypes = 1 << 1,

        /// <summary>
        /// Specifies whether pointer types (eg. <c>void*</c>) should bind.
        /// </summary>
        BindPointerTypes = 1 << 2,

        All = -1
    }
}
