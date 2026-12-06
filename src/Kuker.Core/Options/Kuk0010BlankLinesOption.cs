// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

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
        public const string MEMBER_BODY_KEY = "dotnet_diagnostic.KUK0010.member_body";

        /// <summary>
        /// Value that disables enforcement for a context.
        /// </summary>
        public const int DISABLED = -1;

        /// <summary>
        /// Parse option value.
        /// </summary>
        /// <param name="value">Raw config value.</param>
        /// <returns>Configured limit; <see cref="DISABLED"/> when missing or invalid.</returns>
        public static int Parse(string value)
        {
            if (value != null
                && int.TryParse(value.Trim(), out int limit)
                && limit >= 0)
            {
                return limit;
            }

            return DISABLED;
        }
    }
}
