// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Composition;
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
            Location location = diagnostic.Location;
            if (!location.IsInSource || location.SourceSpan.IsEmpty)
            {
                return;
            }

            SourceText text = await context.Document.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
            if (location.SourceSpan.End > text.Length)
            {
                return;
            }

            TextSpan removalSpan = location.SourceSpan;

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
    }
}
