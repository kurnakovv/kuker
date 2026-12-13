// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Kuker.Analyzers.Constants;
using Kuker.Core.Contants;
using Kuker.Core.Options;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Kuker.Analyzers.Rules
{
    /// <summary>
    /// KUK0010 rule - Limit the number of consecutive blank lines depending on the syntactic context.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class Kuk0010BlankLineLimitAnalyzer : DiagnosticAnalyzer
    {
        private static readonly LocalizableString s_title = "Too many consecutive blank lines";

        private static readonly LocalizableString s_messageFormat =
            "Remove blank lines: {0} consecutive blank lines found, maximum allowed is {1} (configured by {2})";

        private static readonly LocalizableString s_description =
            "The number of consecutive blank lines should not exceed the limit configured for the current syntactic context.";

        private static readonly DiagnosticDescriptor s_rule = new DiagnosticDescriptor(
            id: DiagnosticIdContant.KUK0010,
            title: s_title,
            messageFormat: s_messageFormat,
            category: CategoryConstant.ALL_RULES,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: s_description,
            helpLinkUri: "https://github.com/kurnakovv/kuker/wiki/KUK0010"
        );

        private enum BlankLineContext
        {
            Global = 0,
            Namespace = 1,
            Type = 2,
            MemberBody = 3,
        }

        /// <summary>
        /// SupportedDiagnostics.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(s_rule);

        /// <summary>
        /// Initialize.
        /// </summary>
        /// <param name="context">context.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterSyntaxTreeAction(AnalyzeSyntaxTree);
        }

        private static void AnalyzeSyntaxTree(SyntaxTreeAnalysisContext context)
        {
            AnalyzerConfigOptions options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Tree);

            (int Limit, string Key) globalLimit = ReadLimit(options, Kuk0010BlankLinesOption.GLOBAL_KEY, (Kuk0010BlankLinesOption.DISABLED, Kuk0010BlankLinesOption.GLOBAL_KEY));
            (int Limit, string Key) namespaceLimit = ReadLimit(options, Kuk0010BlankLinesOption.NAMESPACE_KEY, globalLimit);
            (int Limit, string Key) typeLimit = ReadLimit(options, Kuk0010BlankLinesOption.TYPE_KEY, globalLimit);
            (int Limit, string Key) memberBodyLimit = ReadLimit(options, Kuk0010BlankLinesOption.MEMBER_KEY, globalLimit);

            if (globalLimit.Limit < 0 && namespaceLimit.Limit < 0 && typeLimit.Limit < 0 && memberBodyLimit.Limit < 0)
            {
                return;
            }

            (int Limit, string Key)[] limits = new (int Limit, string Key)[4];
            limits[(int)BlankLineContext.Global] = globalLimit;
            limits[(int)BlankLineContext.Namespace] = namespaceLimit;
            limits[(int)BlankLineContext.Type] = typeLimit;
            limits[(int)BlankLineContext.MemberBody] = memberBodyLimit;

            SyntaxNode root = context.Tree.GetRoot(context.CancellationToken);

            foreach (SyntaxToken token in root.DescendantTokens().Where(token => token.HasLeadingTrivia))
            {
                AnalyzeLeadingTrivia(context, token, limits);
            }
        }

        private static (int Limit, string Key) ReadLimit(AnalyzerConfigOptions options, string key, (int Limit, string Key) fallback)
        {
            if (options.TryGetValue(key, out string value)
                && Kuk0010BlankLinesOption.TryParse(value, out int limit))
            {
                return (limit, key);
            }

            return fallback;
        }

        private static void AnalyzeLeadingTrivia(SyntaxTreeAnalysisContext context, SyntaxToken token, (int Limit, string Key)[] limits)
        {
            int blankLines = 0;
            bool lineHasContent = false;
            List<TextSpan> blankLineSpans = new List<TextSpan>();
            SourceText sourceText = context.Tree.GetText(context.CancellationToken);

            foreach (SyntaxTrivia trivia in token.LeadingTrivia)
            {
                if (trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                {
                    continue;
                }

                if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                {
                    if (lineHasContent)
                    {
                        lineHasContent = false;
                    }
                    else
                    {
                        blankLines++;
                        TextLine blankLine = sourceText.Lines.GetLineFromPosition(trivia.SpanStart);
                        blankLineSpans.Add(TextSpan.FromBounds(blankLine.Start, blankLine.EndIncludingLineBreak));
                    }

                    continue;
                }

                ReportIfExceeded(context, token, blankLines, blankLineSpans, limits);

                blankLines = 0;
                blankLineSpans.Clear();
                lineHasContent = !EndsWithNewLine(trivia);
            }

            if (token.IsKind(SyntaxKind.EndOfFileToken)
                && !lineHasContent
                && token.LeadingTrivia.Count > 0
                && token.LeadingTrivia.Last().IsKind(SyntaxKind.WhitespaceTrivia))
            {
                TextLine lastLine = sourceText.Lines.GetLineFromPosition(token.LeadingTrivia.Last().SpanStart);
                if (lastLine.Start > 0)
                {
                    blankLines++;
                    blankLineSpans.Add(TextSpan.FromBounds(lastLine.Start, lastLine.EndIncludingLineBreak));
                }
            }

            ReportIfExceeded(context, token, blankLines, blankLineSpans, limits);
        }

        private static bool EndsWithNewLine(SyntaxTrivia trivia)
        {
            string text = trivia.ToFullString();

            return text.EndsWith("\n", StringComparison.Ordinal)
                || text.EndsWith("\r", StringComparison.Ordinal);
        }

        private static void ReportIfExceeded(
            SyntaxTreeAnalysisContext context,
            SyntaxToken token,
            int blankLines,
            List<TextSpan> blankLineSpans,
            (int Limit, string Key)[] limits
        )
        {
            if (blankLines <= 0)
            {
                return;
            }

            (int limit, string key) = limits[(int)GetContext(token)];

            if (limit < 0 || blankLines <= limit)
            {
                return;
            }

            int firstExcessLine = Math.Min(limit, blankLineSpans.Count - 1);
            TextSpan firstExcessSpan = blankLineSpans[firstExcessLine];
            TextSpan lastExcessSpan = blankLineSpans[blankLines - 1];
            TextSpan diagnosticSpan = TextSpan.FromBounds(firstExcessSpan.Start, lastExcessSpan.End);

            context.ReportDiagnostic(
                Diagnostic.Create(
                    s_rule,
                    Location.Create(context.Tree, diagnosticSpan),
                    blankLines,
                    limit,
                    key.Substring(key.LastIndexOf('.') + 1)
                )
            );
        }

        private static BlankLineContext GetContext(SyntaxToken token)
        {
            if (token.IsKind(SyntaxKind.EndOfFileToken))
            {
                bool hasFileScopedNamespace = token.Parent is CompilationUnitSyntax unit
                    && unit.Members.Any(m => m is FileScopedNamespaceDeclarationSyntax);

                return hasFileScopedNamespace ? BlankLineContext.Namespace : BlankLineContext.Global;
            }

            SyntaxNode child = null;
            SyntaxNode node = token.Parent;

            while (node != null)
            {
                if (IsMemberBody(token, node, child))
                {
                    return BlankLineContext.MemberBody;
                }

                if (node is BaseTypeDeclarationSyntax typeDeclaration
                    && IsInsideBraces(token, typeDeclaration.OpenBraceToken, typeDeclaration.CloseBraceToken))
                {
                    return BlankLineContext.Type;
                }

                if (node is NamespaceDeclarationSyntax namespaceDeclaration
                    && IsInsideBraces(token, namespaceDeclaration.OpenBraceToken, namespaceDeclaration.CloseBraceToken))
                {
                    return BlankLineContext.Namespace;
                }

                if (node is FileScopedNamespaceDeclarationSyntax fileScopedNamespace
                    && token.SpanStart > fileScopedNamespace.SemicolonToken.SpanStart)
                {
                    return BlankLineContext.Namespace;
                }

                child = node;
                node = node.Parent;
            }

            return BlankLineContext.Global;
        }

        private static bool IsMemberBody(SyntaxToken token, SyntaxNode node, SyntaxNode child)
        {
            if (node is ArrowExpressionClauseSyntax arrowClause)
            {
                return token != arrowClause.ArrowToken;
            }

            if (child == null)
            {
                return IsExpressionBodyTerminator(token, node);
            }

            if (node is BaseMethodDeclarationSyntax method)
            {
                return IsInsideBlock(token, child, method.Body);
            }

            if (node is AccessorDeclarationSyntax accessor)
            {
                return IsInsideBlock(token, child, accessor.Body);
            }

            if (node is LocalFunctionStatementSyntax localFunction)
            {
                return IsInsideBlock(token, child, localFunction.Body);
            }

            if (node is AnonymousFunctionExpressionSyntax anonymousFunction)
            {
                return child == anonymousFunction.Body
                    && !(child is BlockSyntax block && token == block.OpenBraceToken);
            }

            return false;
        }

        private static bool IsExpressionBodyTerminator(SyntaxToken token, SyntaxNode node)
        {
            if (node is BaseMethodDeclarationSyntax method)
            {
                return method.ExpressionBody != null && token == method.SemicolonToken;
            }

            if (node is PropertyDeclarationSyntax property)
            {
                return property.ExpressionBody != null && token == property.SemicolonToken;
            }

            if (node is IndexerDeclarationSyntax indexer)
            {
                return indexer.ExpressionBody != null && token == indexer.SemicolonToken;
            }

            if (node is AccessorDeclarationSyntax accessor)
            {
                return accessor.ExpressionBody != null && token == accessor.SemicolonToken;
            }

            if (node is LocalFunctionStatementSyntax localFunction)
            {
                return localFunction.ExpressionBody != null && token == localFunction.SemicolonToken;
            }

            return false;
        }

        private static bool IsInsideBlock(SyntaxToken token, SyntaxNode child, BlockSyntax body)
        {
            return child == body && token != body.OpenBraceToken;
        }

        private static bool IsInsideBraces(SyntaxToken token, SyntaxToken openBrace, SyntaxToken closeBrace)
        {
            return !openBrace.IsKind(SyntaxKind.None)
                && !closeBrace.IsKind(SyntaxKind.None)
                && token.SpanStart > openBrace.SpanStart
                && token.SpanStart <= closeBrace.SpanStart;
        }
    }
}
