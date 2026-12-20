// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using Kuker.Analyzers.Rules;
using Kuker.CodeFixes.CodeFixProviders;
using Kuker.Core.Contants;
using Kuker.Core.Options;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;

namespace Kuker.CodeFixes.Tests.CodeFixProviders;

public class Kuk0010BlankLineLimitCodeFixProviderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CodeFixIsNotOfferedWhenLocationIsNotInSourceOrSpanIsEmptyAsync(bool isInSource)
    {
        using AdhocWorkspace workspace = new();
        Project project = workspace.AddProject("TestProject", LanguageNames.CSharp);
        Document document = workspace.AddDocument(project.Id, "Test.cs", SourceText.From("class Test { }"));
        SyntaxTree tree = (await document.GetSyntaxTreeAsync())!;
        Location location = isInSource
            ? Location.Create(tree, new TextSpan(0, 0))
            : Location.Create("Test.cs", new TextSpan(0, 1), new LinePositionSpan(new LinePosition(0, 0), new LinePosition(0, 1)));
        DiagnosticDescriptor descriptor = new(
            DiagnosticIdContant.KUK0010,
            "Too many consecutive blank lines",
            "Remove excess blank lines",
            "Test",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true
        );
        Diagnostic diagnostic = Diagnostic.Create(descriptor, location);
        List<CodeAction> actions = [];
        CodeFixContext context = new(
            document,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None
        );

        Assert.Equal(isInSource, location.IsInSource);
        Assert.Equal(isInSource, location.SourceSpan.IsEmpty);

        Kuk0010BlankLineLimitCodeFixProvider provider = new();
        await provider.RegisterCodeFixesAsync(context);

        Assert.Empty(actions);
    }

    [Fact]
    public async Task CodeFixIsNotOfferedWhenDiagnosticSpanExceedsUpdatedDocumentLengthAsync()
    {
        using AdhocWorkspace workspace = new();
        Project project = workspace.AddProject("TestProject", LanguageNames.CSharp);
        SourceText originalText = SourceText.From("class Test { }\n\n\n");
        Document originalDocument = workspace.AddDocument(project.Id, "Test.cs", originalText);
        SyntaxTree tree = (await originalDocument.GetSyntaxTreeAsync())!;
        Location location = Location.Create(tree, new TextSpan(originalText.Length - 1, 1));
        DiagnosticDescriptor descriptor = new(
            DiagnosticIdContant.KUK0010,
            "Too many consecutive blank lines",
            "Remove excess blank lines",
            "Test",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true
        );
        Diagnostic diagnostic = Diagnostic.Create(descriptor, location);
        SourceText updatedText = SourceText.From("class Test { }");
        Document updatedDocument = originalDocument.WithText(updatedText);
        List<CodeAction> actions = [];
        CodeFixContext context = new(
            updatedDocument,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None
        );

        Assert.True(location.IsInSource);
        Assert.False(location.SourceSpan.IsEmpty);
        Assert.True(location.SourceSpan.End > updatedText.Length);

        Kuk0010BlankLineLimitCodeFixProvider provider = new();
        await provider.RegisterCodeFixesAsync(context);

        Assert.Empty(actions);
        Assert.Equal(updatedText.ToString(), (await updatedDocument.GetTextAsync()).ToString());
    }

    [Fact]
    public async Task CodeFixRemovesOnlyBlankLinesBeyondTheGlobalLimitAsync()
    {
        string testCode = """
            using System;

            {|#0:
            |}using System.Linq;
            """;

        string fixedCode = """
            using System;

            using System.Linq;
            """;

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global), 1);
    }

    [Fact]
    public async Task CodeFixRemovesWhitespaceOnlyLinesWithinTypeAsync()
    {
        string testCode = "class Test\n{\n    int first;\n{|#0: \t\n    \n|}    int second;\n}";
        string fixedCode = "class Test\n{\n    int first;\n    int second;\n}";

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type), 0);
    }

    [Fact]
    public async Task CodeFixRemovesSingleBlankLineAtEndOfFileAsync()
    {
        string testCode = "using System;\n{|#0:\n|}";
        string fixedCode = "using System;\n";

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global), 0);
    }

    [Fact]
    public async Task CodeFixRemovesFileContainingOnlyUnterminatedWhitespaceLineAsync()
    {
        string testCode = "{|#0:  \t|}";
        string fixedCode = string.Empty;

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global), 0);
    }

    [Fact]
    public async Task CodeFixRemovesUnterminatedWhitespaceOnlyLineAtEndOfFileAsync()
    {
        string testCode = "using System;\n{|#0: \t|}";
        string fixedCode = "using System;\n";

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global), 0);
    }

    [Fact]
    public async Task CodeFixRemovesExcessBlankLinesAtEndOfFileAsync()
    {
        string testCode =
            "namespace Demo;\n" +
            "class Test\n" +
            "{\n" +
            "}\n" +
            "{|#0:\n\n|}";

        string fixedCode =
            "namespace Demo;\n" +
            "class Test\n" +
            "{\n" +
            "}\n";

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Namespace), 0);
    }

    [Fact]
    public async Task CodeFixFixAllRemovesExcessBlankLinesAtMultipleLocationsAsync()
    {
        string testCode = """
            using System;
            {|#0:
            |}using System.Linq;
            class Test
            {
                int first;
            {|#1:
            |}    int second;
            }
            """;

        string fixedCode = """
            using System;
            using System.Linq;
            class Test
            {
                int first;
                int second;
            }
            """;

        CSharpCodeFixTest<Kuk0010BlankLineLimitAnalyzer, Kuk0010BlankLineLimitCodeFixProvider, DefaultVerifier> test = new()
        {
            TestCode = testCode,
            FixedCode = fixedCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
            NumberOfFixAllIterations = 1,
        };

        AddAnalyzerConfig(test, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global), 0);
        AddExpectedDiagnostic(test, 0);
        AddExpectedDiagnostic(test, 1);

        await test.RunAsync();
    }

    private static async Task RunAsync(string testCode, string fixedCode, string optionKey, int limit)
    {
        CSharpCodeFixTest<Kuk0010BlankLineLimitAnalyzer, Kuk0010BlankLineLimitCodeFixProvider, DefaultVerifier> test = new()
        {
            TestCode = testCode,
            FixedCode = fixedCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        AddAnalyzerConfig(test, optionKey, limit);
        AddExpectedDiagnostic(test, 0);

        await test.RunAsync();
    }

    private static void AddAnalyzerConfig(
        CSharpCodeFixTest<Kuk0010BlankLineLimitAnalyzer, Kuk0010BlankLineLimitCodeFixProvider, DefaultVerifier> test,
        string optionKey,
        int limit
    )
    {
        test.TestState.AnalyzerConfigFiles.Add((
            "/.editorconfig",
            $"root = true\n\n[*.cs]\n{optionKey} = {limit}"
        ));
    }

    private static void AddExpectedDiagnostic(
        CSharpCodeFixTest<Kuk0010BlankLineLimitAnalyzer, Kuk0010BlankLineLimitCodeFixProvider, DefaultVerifier> test,
        int location
    )
    {
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning).WithLocation(location)
        );
    }
}
