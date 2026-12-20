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
        Global = 0,

        /// <summary>Namespace declaration context.</summary>
        Namespace = 1,

        /// <summary>Type declaration context.</summary>
        Type = 2,

        /// <summary>Member context.</summary>
        Member = 3,
    }
}
