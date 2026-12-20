// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

namespace Kuker.Core.Options
{
    /// <summary>
    /// Blank-line analysis context.
    /// </summary>
    public enum BlankLineContext
    {
        /// <summary>Global source context.</summary>
        Global,

        /// <summary>Namespace declaration context.</summary>
        Namespace,

        /// <summary>Type declaration context.</summary>
        Type,

        /// <summary>Member context.</summary>
        Member,
    }
}
