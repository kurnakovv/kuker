// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace Kuker.Core.Options
{
    /// <summary>
    /// Shared option metadata for <c>dotnet_diagnostic.KUK0010.*</c>.
    /// </summary>
    public static class Kuk0010BlankLinesOption
    {
        /// <summary>
        /// Maximum consecutive blank lines in the global context.
        /// </summary>
        public const string GLOBAL_KEY = "dotnet_diagnostic.KUK0010.global";

        /// <summary>
        /// Maximum consecutive blank lines in the namespace context.
        /// </summary>
        public const string NAMESPACE_KEY = "dotnet_diagnostic.KUK0010.namespace";

        /// <summary>
        /// Maximum consecutive blank lines in the type context.
        /// </summary>
        public const string TYPE_KEY = "dotnet_diagnostic.KUK0010.type";

        /// <summary>
        /// Maximum consecutive blank lines in the member body context.
        /// </summary>
        public const string MEMBER_KEY = "dotnet_diagnostic.KUK0010.member";

        /// <summary>
        /// Value that disables enforcement for a context.
        /// </summary>
        public const int DISABLED = -1;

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
