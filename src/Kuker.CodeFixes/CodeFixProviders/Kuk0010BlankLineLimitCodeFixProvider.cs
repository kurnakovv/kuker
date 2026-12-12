// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Kuker.Core.Contants;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;

namespace Kuker.CodeFixes.CodeFixProviders
{
    /// <summary>
    /// Code fix for KUK0010 rule.
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(Kuk0010BlankLineLimitCodeFixProvider)), Shared]
    public class Kuk0010BlankLineLimitCodeFixProvider : CodeFixProvider
    {
        private const string TITLE = "Remove excess blank lines";
        private const string BLANK_LINE_COUNT_PROPERTY = "BlankLineCount";
        private const string LIMIT_PROPERTY = "Limit";

        /// <summary>
        /// FixableDiagnosticIds.
        /// </summary>
        public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(DiagnosticIdContant.KUK0010);

        /// <summary>
        /// GetFixAllProvider.
        /// </summary>
        /// <returns>A <see cref="FixAllProvider"/> that can fix all occurrences of a diagnostic.</returns>
        public sealed override FixAllProvider GetFixAllProvider()
        {
            return WellKnownFixAllProviders.BatchFixer;
        }

        /// <summary>
        /// Register code fixes.
        /// </summary>
        /// <param name="context">The context in which the code fix is being registered.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            Diagnostic diagnostic = context.Diagnostics.First();
            if (!TryGetRemovalCount(diagnostic, out int removalCount))
            {
                return;
            }

            SourceText text = await context.Document.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
            if (!TryGetRemovalSpan(text, diagnostic.Location, removalCount, out TextSpan removalSpan))
            {
                return;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    title: TITLE,
                    createChangedDocument: _ => Task.FromResult(
                        context.Document.WithText(
                            text.WithChanges(new TextChange(removalSpan, string.Empty))
                        )
                    ),
                    equivalenceKey: TITLE
                ),
                diagnostic
            );
        }

        private static bool TryGetRemovalCount(Diagnostic diagnostic, out int removalCount)
        {
            removalCount = 0;

            if (!diagnostic.Properties.TryGetValue(BLANK_LINE_COUNT_PROPERTY, out string blankLineCountValue)
                || !int.TryParse(blankLineCountValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int blankLineCount)
                || !diagnostic.Properties.TryGetValue(LIMIT_PROPERTY, out string limitValue)
                || !int.TryParse(limitValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int limit)
                || limit < 0
                || blankLineCount <= limit)
            {
                return false;
            }

            removalCount = blankLineCount - limit;
            return true;
        }

        private static bool TryGetRemovalSpan(SourceText text, Location location, int removalCount, out TextSpan removalSpan)
        {
            removalSpan = default;

            if (location == Location.None || location.SourceSpan.Start > text.Length)
            {
                return false;
            }

            int lineNumber = text.Lines.GetLineFromPosition(location.SourceSpan.Start).LineNumber;
            int firstBlankLineNumber = lineNumber;

            while (firstBlankLineNumber > 0)
            {
                TextLine line = text.Lines[firstBlankLineNumber - 1];
                if (!string.IsNullOrWhiteSpace(text.ToString(line.Span)))
                {
                    break;
                }

                firstBlankLineNumber--;
            }

            if (lineNumber - firstBlankLineNumber < removalCount)
            {
                return false;
            }

            TextLine firstLineToRemove = text.Lines[firstBlankLineNumber];
            TextLine lastLineToRemove = text.Lines[firstBlankLineNumber + removalCount - 1];
            if (lastLineToRemove.EndIncludingLineBreak == lastLineToRemove.End)
            {
                return false;
            }

            removalSpan = TextSpan.FromBounds(firstLineToRemove.Start, lastLineToRemove.EndIncludingLineBreak);
            return true;
        }
    }
}
