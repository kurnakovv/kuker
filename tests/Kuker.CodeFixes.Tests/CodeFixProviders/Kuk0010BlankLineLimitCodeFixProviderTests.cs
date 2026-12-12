// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using Kuker.Analyzers.Rules;
using Kuker.CodeFixes.CodeFixProviders;
using Kuker.Core.Contants;
using Kuker.Core.Options;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Kuker.CodeFixes.Tests.CodeFixProviders;

public class Kuk0010BlankLineLimitCodeFixProviderTests
{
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

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.GLOBAL_KEY, 1);
    }

    [Fact]
    public async Task CodeFixRemovesWhitespaceOnlyLinesWithinTypeAsync()
    {
        string testCode = "class Test\n{\n    int first;\n{|#0: \t\n    \n|}    int second;\n}";
        string fixedCode = "class Test\n{\n    int first;\n    int second;\n}";

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.TYPE_KEY, 0);
    }

    [Fact]
    public async Task CodeFixRemovesExcessBlankLinesAtEndOfFileAsync()
    {
        string testCode =
            "namespace Demo;\n" +
            "class Test\n" +
            "{\n" +
            "}\n" +
            "{|#0:\n|}" +
            "\n";

        string fixedCode =
            "namespace Demo;\n" +
            "class Test\n" +
            "{\n" +
            "}\n" +
            "\n";

        await RunAsync(testCode, fixedCode, Kuk0010BlankLinesOption.NAMESPACE_KEY, 0);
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

        AddAnalyzerConfig(test, Kuk0010BlankLinesOption.GLOBAL_KEY, 0);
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
