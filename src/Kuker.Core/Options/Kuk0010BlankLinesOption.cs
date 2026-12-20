// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using Kuker.Core.Contants;

namespace Kuker.Core.Options
{
    /// <summary>
    /// Shared option metadata for <c>dotnet_diagnostic.KUK0010.*</c>.
    /// </summary>
    public static class Kuk0010BlankLinesOption
    {
        /// <summary>
        /// Value that disables enforcement for a context.
        /// </summary>
        public const int DISABLED = -1;

        /// <summary>
        /// Prefix for KUK0010 analyzer configuration keys.
        /// </summary>
        private const string KEY = "dotnet_diagnostic." + DiagnosticIdContant.KUK0010;

        /// <summary>
        /// Gets the display name for a blank-line context.
        /// </summary>
        /// <param name="context">The context.</param>
        /// <returns>The lowercase context name.</returns>
        public static string GetName(BlankLineContext context)
        {
            if (context == BlankLineContext.Global)
            {
                return "global";
            }
            else if (context == BlankLineContext.Namespace)
            {
                return "namespace";
            }
            else if (context == BlankLineContext.Type)
            {
                return "type";
            }
            else if (context == BlankLineContext.Member)
            {
                return "member";
            }

            throw new ArgumentOutOfRangeException(nameof(context), context, null);
        }

        /// <summary>
        /// Gets the analyzer configuration key for a blank-line context.
        /// </summary>
        /// <param name="context">The context.</param>
        /// <returns>The full analyzer configuration key.</returns>
        public static string GetKey(BlankLineContext context)
        {
            return $"{KEY}.{GetName(context)}";
        }

        /// <summary>
        /// Try to parse option value.
        /// </summary>
        /// <param name="value">Raw config value.</param>
        /// <param name="limit">Parsed limit; <see cref="DISABLED"/> or a non-negative number.</param>
        /// <returns>True when value is valid; otherwise false (missing, not a number or less than -1).</returns>
        public static bool TryParse(string value, out int limit)
        {
            if (value != null
                && int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out limit)
                && limit >= DISABLED)
            {
                return true;
            }

            limit = DISABLED;
            return false;
        }
    }
}
