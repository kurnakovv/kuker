// Copyright (c) 2026 kurnakovv
// This file is licensed under the MIT License.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kuker.Analyzers.Rules;
using Kuker.Core.Contants;
using Kuker.Core.Options;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;

namespace Kuker.Analyzers.Tests.Rules;

public class Kuk0010BlankLineLimitAnalyzerTests
{
    [Fact]
    public void TryParseUsesInvariantCulture()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo customCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        customCulture.NumberFormat = (NumberFormatInfo)customCulture.NumberFormat.Clone();
        customCulture.NumberFormat.NegativeSign = "~";

        try
        {
            CultureInfo.CurrentCulture = customCulture;

            Assert.True(Kuk0010BlankLinesOption.TryParse("-1", out int limit));
            Assert.Equal(Kuk0010BlankLinesOption.DISABLED, limit);
            Assert.False(Kuk0010BlankLinesOption.TryParse("~1", out _));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    // ---------- General ----------

    [Fact]
    public async Task NoReportWhenAllLimitsAreDefaultAsync()
    {
        string testCode = """
            using System;



            using System.Linq;



            namespace Demo
            {
                class Test
                {
                    public void Method0()
                    {



                        var a = 1;



                        var b = 2;
                    }



                    public void Method1()
                    {
                    }
                }
            }
            """;

        await RunAsync(testCode);
    }

    [Fact]
    public async Task NoReportWhenThereAreNoBlankLinesAndLimitIsZeroAsync()
    {
        string testCode = """
            using System;
            using System.Linq;
            namespace Demo
            {
                class Test
                {
                    public void Method0()
                    {
                        var a = 1;
                        var b = 2;
                    }
                    public void Method1()
                    {
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0);
    }

    [Fact]
    public async Task NoReportWhenBlankLinesEqualLimitAsync()
    {
        string testCode = """
            using System;

            using System.Linq;
            """;

        await RunAsync(testCode, global: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitByOneAsync()
    {
        string testCode = """
            using System;


            {|#0:using|} System.Linq;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task DiagnosticHighlightsOnlyBlankLinesBeyondTheLimitAsync()
    {
        string testCode = "using System;\n\n\nusing System.Linq;";

        CSharpAnalyzerTest<Kuk0010BlankLineLimitAnalyzer, DefaultVerifier> test = new()
        {
            TestCode = testCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        test.TestState.AnalyzerConfigFiles.Add((
            "/.editorconfig",
            $"root = true\n\n[*.cs]\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} = 1"
        ));
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning)
                .WithSpan(3, 1, 4, 1)
                .WithArguments(2, 1, "global")
        );

        await test.RunAsync();
    }

    public static TheoryData<string, string, string?, string> EffectiveOptionTestCases()
    {
        return new TheoryData<string, string, string?, string>
        {
            { Kuk0010BlankLinesOption.GetKey(BlankLineContext.Namespace), "namespace Demo;\n\nclass Test { }", "0", "namespace" },
            { Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type), "class Test {\n\nint value;\n}", "0", "type" },
            { Kuk0010BlankLinesOption.GetKey(BlankLineContext.Member), "class Test { void Method() {\n\nint value = 0;\n} }", "0", "member" },
            { Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type), "class Test {\n\nint value;\n}", null, "global" },
            { Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type), "class Test {\n\nint value;\n}", "abc", "global" },
            { Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type), "class Test {\n\nint value;\n}", "-2", "global" },
        };
    }

    [Theory]
    [MemberData(nameof(EffectiveOptionTestCases))]
    public async Task DiagnosticMessageIdentifiesTheEffectiveOptionAsync(string optionKey, string source, string? value, string expectedKey)
    {
        CSharpAnalyzerTest<Kuk0010BlankLineLimitAnalyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        string config = $"root = true\n\n[*.cs]\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} = 0";
        if (value != null)
        {
            config += $"\n{optionKey} = {value}";
        }

        test.TestState.AnalyzerConfigFiles.Add(("/.editorconfig", config));
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning)
                .WithSpan(2, 1, 3, 1)
                .WithArguments(1, 0, expectedKey)
        );

        await test.RunAsync();
    }

    [Fact]
    public async Task DiagnosticHighlightsWhitespaceOnlyBlankLineAsync()
    {
        string testCode = "using System;\n \t\nusing System.Linq;";

        CSharpAnalyzerTest<Kuk0010BlankLineLimitAnalyzer, DefaultVerifier> test = new()
        {
            TestCode = testCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        test.TestState.AnalyzerConfigFiles.Add((
            "/.editorconfig",
            $"root = true\n\n[*.cs]\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} = 0"
        ));
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning)
                .WithSpan(2, 1, 3, 1)
                .WithArguments(1, 0, "global")
        );

        await test.RunAsync();
    }

    [Fact]
    public async Task ReportWhenBlankLinesContainOnlyWhitespaceAsync()
    {
        string testCode =
            "using System;\n" +
            "    \n" +
            "\t\n" +
            "{|#0:using|} System.Linq;";

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenWhitespaceOnlyLinesEqualLimitAsync()
    {
        string testCode =
            "using System;\n" +
            "    \n" +
            "using System.Linq;";

        await RunAsync(testCode, global: 1);
    }

    [Fact]
    public async Task NoReportWhenLimitIsExplicitlyDisabledAsync()
    {
        string testCode = """
            using System;



            using System.Linq;
            """;

        await RunAsync(testCode, global: -1);
    }

    [Fact]
    public async Task ReportWhenLineEndingIsLineFeedAsync()
    {
        string testCode = "using System;\n\n\n{|#0:using|} System.Linq;";

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenLineEndingIsCarriageReturnLineFeedAsync()
    {
        string testCode = "using System;\r\n\r\n\r\n{|#0:using|} System.Linq;";

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreBeforeCommentAsync()
    {
        string testCode = """
            using System;


            {|#0:// Comment|}
            using System.Linq;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenCommentSeparatesBlankLinesAsync()
    {
        string testCode = """
            using System;

            // Comment

            using System.Linq;
            """;

        await RunAsync(testCode, global: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreBeforePreprocessorDirectiveAsync()
    {
        string testCode = """
            using System;


            {|#0:#nullable enable|}
            using System.Linq;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportOnceWhenBlankLineGapIsLongAsync()
    {
        string testCode = """
            using System;





            {|#0:using|} System.Linq;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1, messageArguments: [5, 1, "global"]);
    }

    [Fact]
    public async Task ReportEachGapThatExceedsLimitAsync()
    {
        string testCode = """
            using System;


            {|#0:using|} System.Linq;

            using System.Text;


            {|#1:using|} System.IO;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 2);
    }

    // ---------- Global ----------

    [Fact]
    public async Task ReportWhenGlobalLimitIsZeroAndBlankLineIsBetweenUsingsAsync()
    {
        string testCode = """
            using System;

            {|#0:using|} System.Linq;
            """;

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenGlobalLimitIsZeroAndBlankLineIsBetweenUsingAndNamespaceAsync()
    {
        string testCode = """
            using System;

            {|#0:namespace|} Demo
            {
            }
            """;

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreBetweenUsingAndFileScopedNamespaceAsync()
    {
        string testCode = """
            using System;


            {|#0:namespace|} Demo;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreAtStartOfFileAsync()
    {
        string testCode = """


            {|#0:using|} System;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreBetweenTopLevelStatementsAsync()
    {
        string testCode = """
            var a = 1;


            {|#0:var|} b = 2;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1, compilerDiagnostics: CompilerDiagnostics.None);
    }

    // ---------- Namespace ----------

    [Fact]
    public async Task ReportWhenBlankLinesExceedNamespaceLimitBetweenTypesAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                {|#0:class|} Test1
                {
                }
            }
            """;

        await RunAsync(testCode, nameSpace: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLinesEqualNamespaceLimitBetweenTypesAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }

                class Test1
                {
                }
            }
            """;

        await RunAsync(testCode, nameSpace: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenUsingInsideNamespaceAndTypeAsync()
    {
        string testCode = """
            namespace Demo
            {
                using System;

                {|#0:class|} Test
                {
                }
            }
            """;

        await RunAsync(testCode, nameSpace: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedNamespaceLimitInFileScopedNamespaceAsync()
    {
        string testCode = """
            namespace Demo;

            class Test0
            {
            }


            {|#0:class|} Test1
            {
            }
            """;

        await RunAsync(testCode, nameSpace: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenNestedNamespaceUsesNamespaceLimitInsteadOfGlobalAsync()
    {
        string testCode = """
            namespace Outer
            {
                namespace Inner
                {
                    class Test0
                    {
                    }

                    class Test1
                    {
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenNamespaceOpeningBraceAndFirstTypeAsync()
    {
        string testCode = """
            namespace Demo
            {

                {|#0:class|} Test
                {
                }
            }
            """;

        await RunAsync(testCode, nameSpace: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportGlobalLimitWhenBlankLineIsBeforeNamespaceOpeningBraceAsync()
    {
        string testCode = """
            namespace Demo

            {|#0:{|}
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: -1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLineIsBeforeNamespaceOpeningBraceAndOnlyNamespaceIsSetAsync()
    {
        string testCode = """
            namespace Demo

            {
            }
            """;

        await RunAsync(testCode, global: -1, nameSpace: 0);
    }

    [Fact]
    public async Task ReportGlobalLimitWhenBlankLineIsBeforeTypeOpeningBraceAsync()
    {
        string testCode = """
            class Test

            {|#0:{|}
            }
            """;

        await RunAsync(testCode, global: 0, type: -1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLineIsBeforeTypeOpeningBraceAndOnlyTypeIsSetAsync()
    {
        string testCode = """
            class Test

            {
            }
            """;

        await RunAsync(testCode, global: -1, type: 0);
    }

    [Fact]
    public async Task ReportNamespaceLimitWhenBlankLineIsBeforeTypeOpeningBraceInsideNamespaceAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test

                {|#0:{|}
                }
            }
            """;

        await RunAsync(testCode, global: -1, nameSpace: 0, type: -1, expectedCount: 1);
    }

    // ---------- File-scoped namespace ----------

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenUsingAndTypeInFileScopedNamespaceAsync()
    {
        string testCode = """
            namespace Demo;

            {|#0:using|} System;

            {|#1:class|} Test
            {
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 0, expectedCount: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenFileScopedNamespaceAndFirstTypeAsync()
    {
        string testCode = """
            namespace Demo;

            {|#0:class|} Test
            {
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenFileScopedNamespaceUsesNamespaceLimitInsteadOfGlobalAsync()
    {
        string testCode = """
            namespace Demo;

            class Test0
            {
            }


            class Test1
            {
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 2);
    }

    [Fact]
    public async Task ReportWhenFileScopedNamespaceLimitIsExceededAndGlobalLimitIsHigherAsync()
    {
        string testCode = """
            namespace Demo;

            class Test0
            {
            }


            {|#0:class|} Test1
            {
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenFileScopedNamespaceLimitIsDisabledAndGlobalLimitIsZeroAsync()
    {
        string testCode = """
            namespace Demo;

            class Test0
            {
            }


            class Test1
            {
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: -1);
    }

    [Fact]
    public async Task NoReportWhenFileScopedNamespaceMembersUseTypeLimitInsteadOfNamespaceAsync()
    {
        string testCode = """
            namespace Demo;
            class Test
            {
                private int _a = 1;


                private int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedMemberLimitInsideFileScopedNamespaceAsync()
    {
        string testCode = """
            namespace Demo;

            class Test
            {
                public void Method()
                {
                    var a = 1;


                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 5, type: 5, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenUsingAndFileScopedNamespaceDeclarationAsync()
    {
        string testCode = """
            using System;

            {|#0:namespace|} Demo;

            class Test
            {
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 5, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenOnlyGlobalLimitIsSetAndBlankLineIsAfterFileScopedNamespaceAsync()
    {
        string testCode = """
            namespace Demo;

            {|#0:class|} Test
            {
            }
            """;

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenGlobalLimitIsSetAndNamespaceLimitIsExplicitlyDisabledAndBlankLineIsAfterFileScopedNamespaceAsync()
    {
        string testCode = """
            namespace Demo;

            class Test
            {
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: -1);
    }

    // ---------- Type ----------

    [Fact]
    public async Task ReportWhenBlankLinesExceedTypeLimitBetweenMembersAsync()
    {
        string testCode = """
            class Test
            {
                public void Method0()
                {
                }


                {|#0:public|} void Method1()
                {
                }
            }
            """;

        await RunAsync(testCode, type: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLinesEqualTypeLimitBetweenMembersAsync()
    {
        string testCode = """
            class Test
            {
                public void Method0()
                {
                }

                public void Method1()
                {
                }
            }
            """;

        await RunAsync(testCode, type: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenTypeOpeningBraceAndFirstMemberAsync()
    {
        string testCode = """
            class Test
            {

                {|#0:private|} int _value;
            }
            """;

        await RunAsync(testCode, type: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenLastMemberAndTypeClosingBraceAsync()
    {
        string testCode = """
            class Test
            {
                private int _value;

            {|#0:}|}
            """;

        await RunAsync(testCode, type: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenNestedTypeUsesTypeLimitInsteadOfNamespaceAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Outer
                {
                    class Inner
                    {
                        private int _value0;

                        private int _value1;
                    }
                }
            }
            """;

        await RunAsync(testCode, nameSpace: 0, type: 1);
    }

    [Fact]
    public async Task NoReportWhenOnlyNamespaceLimitIsSetAndMembersHaveBlankLinesAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test
                {
                    private int _value0;



                    private int _value1;
                }
            }
            """;

        await RunAsync(testCode, nameSpace: 0);
    }

    [Theory]
    [InlineData("class")]
    [InlineData("struct")]
    [InlineData("interface")]
    [InlineData("record")]
    [InlineData("record struct")]
    public async Task ReportWhenBlankLinesExceedTypeLimitInEveryTypeKindAsync(string typeKeyword)
    {
        string testCode = $$"""
            {{typeKeyword}} Test
            {
                int Value0 { get; }


                {|#0:int|} Value1 { get; }
            }
            """;

        await RunAsync(testCode, type: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedTypeLimitBetweenEnumMembersAsync()
    {
        string testCode = """
            enum Test
            {
                A,


                {|#0:B|},
            }
            """;

        await RunAsync(testCode, type: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInFieldInitializerAsync()
    {
        string testCode = """
            class Test
            {
                private int _value = Sum(
                    1,


                    {|#0:2|}
                );

                private static int Sum(int a, int b) => a + b;
            }
            """;

        await RunAsync(testCode, type: 1, member: -1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLinesAreInFieldInitializerAndOnlyMemberIsSetAsync()
    {
        string testCode = """
            class Test
            {
                private int _value = Sum(
                    1,


                    2
                );

                private static int Sum(int a, int b) => a + b;
            }
            """;

        await RunAsync(testCode, member: 0);
    }

    // ---------- Member ----------

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenStatementsAndMemberLimitIsZeroAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;

                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenInterpolationOpeningBraceSharesLineWithCodeAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var value = 1;
                    var text = $@"{
                        value
                    }";
                }
            }
            """;

        await RunAsync(testCode, member: 0);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedMemberLimitAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;


                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLinesEqualMemberLimitAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;

                    var b = 2;
                }
            }
            """;

        await RunAsync(testCode, member: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenMethodOpeningBraceAndFirstStatementAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {

                    {|#0:var|} a = 1;
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportTypeLimitWhenBlankLineIsBeforeMethodOpeningBraceAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()

                {|#0:{|}
                }
            }
            """;

        await RunAsync(testCode, type: 0, member: -1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLineIsBeforeMethodOpeningBraceAndOnlyMemberIsSetAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()

                {
                }
            }
            """;

        await RunAsync(testCode, type: -1, member: 0);
    }

    [Fact]
    public async Task DiagnosticUsesMemberLimitForBlankLineBeforeExpressionBodiedMemberSemicolonAsync()
    {
        string testCode = "class C\n{\n    int M() => 1\n\n    ;\n}";

        CSharpAnalyzerTest<Kuk0010BlankLineLimitAnalyzer, DefaultVerifier> test = new()
        {
            TestCode = testCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        test.TestState.AnalyzerConfigFiles.Add((
            "/.editorconfig",
            $"root = true\n\n[*.cs]\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Member)} = 0\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type)} = -1"
        ));
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning)
                .WithSpan(4, 1, 5, 1)
                .WithArguments(1, 0, "member")
        );

        await test.RunAsync();
    }

    [Fact]
    public async Task NoReportWhenBlankLineIsBeforeExpressionBodiedMemberSemicolonAndOnlyTypeIsSetAsync()
    {
        string testCode = """
            class C
            {
                int M() => 1

                ;
            }
            """;

        await RunAsync(testCode, type: 0, member: -1);
    }

    [Theory]
    [InlineData("int Property => 1\n\n    ;")]
    [InlineData("int this[int i] => i\n\n    ;")]
    [InlineData("C() => System.Console.WriteLine()\n\n    ;")]
    [InlineData("int Property { get => 1\n\n    ; }")]
    [InlineData("void Method() { int Local() => 1\n\n    ; }")]
    public async Task ReportMemberLimitWhenBlankLineIsBeforeExpressionBodySemicolonAsync(string member)
    {
        string testCode = $"class C\n{{\n    {member}\n}}";

        CSharpAnalyzerTest<Kuk0010BlankLineLimitAnalyzer, DefaultVerifier> test = new()
        {
            TestCode = testCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        test.TestState.AnalyzerConfigFiles.Add((
            "/.editorconfig",
            $"root = true\n\n[*.cs]\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Member)} = 0\n{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type)} = -1"
        ));
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning)
                .WithSpan(4, 1, 5, 1)
                .WithArguments(1, 0, "member")
        );

        await test.RunAsync();
    }

    [Fact]
    public async Task ReportTypeLimitWhenBlankLineIsBeforeExpressionBodyArrowAsync()
    {
        string testCode = """
            class Test
            {
                public int Method()

                    {|#0:=>|} 1;
            }
            """;

        await RunAsync(testCode, type: 0, member: -1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLineIsBeforeExpressionBodyArrowAndOnlyMemberIsSetAsync()
    {
        string testCode = """
            class Test
            {
                public int Method()

                    => 1;
            }
            """;

        await RunAsync(testCode, type: -1, member: 0);
    }

    [Fact]
    public async Task ReportWhenBlankLineIsBetweenLastStatementAndMethodClosingBraceAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;

                {|#0:}|}
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInConstructorBodyAsync()
    {
        string testCode = """
            class Test
            {
                public Test()
                {
                    var a = 1;

                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInDestructorBodyAsync()
    {
        string testCode = """
            class Test
            {
                ~Test()
                {
                    var a = 1;

                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInPropertyAccessorBodyAsync()
    {
        string testCode = """
            class Test
            {
                public int Value
                {
                    get
                    {
                        var a = 1;

                        {|#0:return|} a;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInIndexerAccessorBodyAsync()
    {
        string testCode = """
            class Test
            {
                public int this[int index]
                {
                    get
                    {
                        var a = index;

                        {|#0:return|} a;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInOperatorBodyAsync()
    {
        string testCode = """
            class Test
            {
                public static Test operator +(Test left, Test right)
                {
                    var a = left;

                    {|#0:return|} a;
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInLocalFunctionBodyAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    void Local()
                    {
                        var a = 1;

                        {|#0:var|} b = 2;
                    }

                    {|#1:Local|}();
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInLambdaBodyAsync()
    {
        string testCode = """
            using System;

            class Test
            {
                public void Method()
                {
                    Action action = () =>
                    {
                        var a = 1;

                        {|#0:var|} b = 2;
                    };
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInNestedBlocksOfMemberAsync()
    {
        string testCode = """
            class Test
            {
                public void Method(bool flag)
                {
                    if (flag)
                    {
                        try
                        {
                            var a = 1;

                            {|#0:var|} b = 2;
                        }
                        catch
                        {
                        }
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInObjectInitializerInsideMemberAsync()
    {
        string testCode = """
            class Test
            {
                public object Method()
                {
                    return new
                    {
                        A = 1,

                        {|#0:B|} = 2,
                    };
                }
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInExpressionBodiedMemberAsync()
    {
        string testCode = """
            class Test
            {
                public int Method() =>
                    Sum(
                        1,

                        {|#0:2|}
                    );

                private static int Sum(int a, int b) => a + b;
            }
            """;

        await RunAsync(testCode, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesAreInLambdaInsideFieldInitializerAsync()
    {
        string testCode = """
            using System;

            class Test
            {
                private Func<int> _factory = () =>
                {
                    var a = 1;

                    {|#0:return|} a;
                };
            }
            """;

        await RunAsync(testCode, type: 5, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenBlankLinesAreInLambdaInsideFieldInitializerAndMemberIsDisabledAsync()
    {
        string testCode = """
            using System;

            class Test
            {
                private Func<int> _factory = () =>
                {
                    var a = 1;

                    return a;
                };
            }
            """;

        await RunAsync(testCode, type: 0, member: -1);
    }

    // ---------- Precedence and independence ----------

    [Fact]
    public async Task ReportOnlyInsideMemberWhenTypeIsDisabledAsync()
    {
        string testCode = """
            class Test
            {
                public void Method0()
                {
                    var a = 1;

                    {|#0:var|} b = 2;
                }



                public void Method1()
                {
                }
            }
            """;

        await RunAsync(testCode, type: -1, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportOnlyBetweenMembersWhenMemberIsDisabledAsync()
    {
        string testCode = """
            class Test
            {
                public void Method0()
                {
                    var a = 1;



                    var b = 2;
                }

                {|#0:public|} void Method1()
                {
                }
            }
            """;

        await RunAsync(testCode, type: 0, member: -1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportOnlyOnGlobalWhenNamespaceIsDisabledAsync()
    {
        string testCode = """
            using System;

            {|#0:using|} System.Linq;

            {|#1:namespace|} Demo
            {
                class Test0
                {
                }



                class Test1
                {
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: -1, expectedCount: 2);
    }

    [Fact]
    public async Task UseMostSpecificContextWhenAllLimitsAreSetAsync()
    {
        string testCode = """
            using System;

            namespace Demo
            {
                class Test
                {
                    public void Method0()
                    {
                        var a = 1;


                        {|#0:var|} b = 2;
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 5, type: 5, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportDocumentExampleWhenConfiguredAsync()
    {
        string testCode = """
            using System;


            {|#0:using|} System.Linq;

            namespace Demo
            {
                interface IFormatter
                {
                    string Format(string text);
                }


                {|#1:class|} Formatter : IFormatter
                {
                    public string Format(string text)
                    {
                        return text.Trim();
                    }


                    {|#2:public|} string FormatUpper(string text)
                    {
                        // To upper

                        {|#3:return|} text.ToUpperInvariant();
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 1, nameSpace: 1, type: 1, member: 0, expectedCount: 4);
    }

    [Fact]
    public async Task NoReportForDocumentExampleWhenCodeIsWrittenCorrectlyAsync()
    {
        string testCode = """
            using System;

            using System.Linq;

            namespace Demo
            {
                interface IFormatter
                {
                    string Format(string text);
                }

                class Formatter : IFormatter
                {
                    public string Format(string text)
                    {
                        return text.Trim();
                    }

                    public string FormatUpper(string text)
                    {
                        // To upper
                        return text.ToUpperInvariant();
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 1, nameSpace: 1, type: 1, member: 0);
    }

    [Fact]
    public async Task NoReportForDocumentExampleWhenAllLimitsAreDisabledAsync()
    {
        string testCode = """
            using System;


            using System.Linq;

            namespace Demo
            {
                interface IFormatter
                {
                    string Format(string text);
                }


                class Formatter : IFormatter
                {
                    public string Format(string text)
                    {
                        return text.Trim();
                    }


                    public string FormatUpper(string text)
                    {
                        return text.ToUpperInvariant();
                    }
                }
            }
            """;

        await RunAsync(testCode, global: -1, nameSpace: -1, type: -1, member: -1);
    }

    // ---------- Context priority inside nested constructs ----------

    [Fact]
    public async Task NoReportWhenMemberLimitIsUsedInsideNestedBlocksAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    if (true)
                    {


                        var value = 1;
                    }
                }
            }
            """;

        await RunAsync(testCode, type: 0, member: 2);
    }

    [Fact]
    public async Task NoReportWhenMemberLimitIsUsedInsideLambdaAsync()
    {
        string testCode = """
            using System;

            class Test
            {
                public void Method()
                {
                    Action action = () =>
                    {
                        var a = 1;


                        var b = 2;
                    };
                }
            }
            """;

        await RunAsync(testCode, type: 0, member: 2);
    }

    [Fact]
    public async Task ReportWhenNestedTypeContainsTooManyBlankLinesAsync()
    {
        string testCode = """
            class Outer
            {
                class Inner
                {
                    private int _a = 1;


                    {|#0:private|} int _b = 2;
                }
            }
            """;

        await RunAsync(testCode, type: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenNamespaceLimitIsUsedInsideNestedNamespaceAsync()
    {
        string testCode = """
            namespace Outer
            {
                namespace Inner
                {
                    class Test0
                    {
                    }


                    class Test1
                    {
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 2);
    }

    // ---------- Disabling with -1 ----------

    [Fact]
    public async Task NoReportWhenMemberLimitIsDisabledInsideNestedBlocksAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    if (true)
                    {
                        var a = 1;



                        var b = 2;
                    }
                }
            }
            """;

        await RunAsync(testCode, type: 0, member: -1);
    }

    [Fact]
    public async Task ReportWhenGlobalLimitIsExceededAndTypeLimitIsDisabledAsync()
    {
        string testCode = """
            using System;


            {|#0:using|} System.Linq;

            class Test
            {
            }
            """;

        await RunAsync(testCode, global: 1, type: -1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenNamespaceLimitIsDisabledAndGlobalLimitIsZeroAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                class Test1
                {
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: -1);
    }

    // ---------- Context boundaries ----------

    [Fact]
    public async Task ReportWhenNamespaceLimitIsExceededBeforeFirstTypeAsync()
    {
        string testCode = """
            namespace Demo
            {


                {|#0:class|} Test
                {
                }
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenNamespaceLimitIsExceededAfterLastTypeAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test
                {
                }


            {|#0:}|}
            """;

        await RunAsync(testCode, global: 5, nameSpace: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenMemberLimitIsExceededBeforeNestedBlockClosingBraceAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    if (true)
                    {
                        var a = 1;


                    {|#0:}|}
                }
            }
            """;

        await RunAsync(testCode, type: 0, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenNamespaceLimitIsExceededBetweenTypesAndOtherLimitsAreHigherAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                {|#0:class|} Test1
                {
                }
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 1, type: 5, expectedCount: 1);
    }

    // ---------- Statement constructs ----------

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitBetweenSwitchSectionsAsync()
    {
        string testCode = """
            class Test
            {
                public void Method(int value)
                {
                    switch (value)
                    {
                        case 0:
                            break;


                        {|#0:case|} 1:
                            break;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitBetweenStatementsInsideSwitchSectionAsync()
    {
        string testCode = """
            class Test
            {
                public void Method(int value)
                {
                    switch (value)
                    {
                        case 0:
                            value++;


                            {|#0:value|}--;
                            break;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitBetweenTryStatementsAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    try
                    {
                        DoSomething();


                        {|#0:DoSomethingElse|}();
                    }
                    catch
                    {
                    }
                }

                private void DoSomething()
                {
                }

                private void DoSomethingElse()
                {
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideCatchAndFinallyBlocksAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    try
                    {
                    }
                    catch
                    {
                        var a = 1;


                        {|#0:var|} b = 2;
                    }
                    finally
                    {
                        var c = 1;


                        {|#1:var|} d = 2;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideLoopsAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    while (true)
                    {
                        var a = 1;


                        {|#0:var|} b = 2;
                    }

                    for (int i = 0; i < 1; i++)
                    {
                        var c = 1;


                        {|#1:var|} d = 2;
                    }

                    do
                    {
                        var e = 1;


                        {|#2:var|} f = 2;
                    }
                    while (true);
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 3);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideUsingAndLockStatementsAsync()
    {
        string testCode = """
            using System.IO;

            class Test
            {
                public void Method()
                {
                    using (var stream = new MemoryStream())
                    {
                        var a = 1;


                        {|#0:var|} b = 2;
                    }

                    lock (new object())
                    {
                        var c = 1;


                        {|#1:var|} d = 2;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideCheckedAndUncheckedBlocksAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    checked
                    {
                        var a = 1;


                        {|#0:var|} b = 2;
                    }

                    unchecked
                    {
                        var c = 1;


                        {|#1:var|} d = 2;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideSetAndInitAccessorsAsync()
    {
        string testCode = """
            class Test
            {
                private int _value;

                public int Value
                {
                    set
                    {
                        var a = 1;


                        {|#0:_value|} = a;
                    }
                }

                public int Other
                {
                    init
                    {
                        var b = 1;


                        {|#1:_value|} = b;
                    }
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 2);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideAsyncLambdaAsync()
    {
        string testCode = """
            using System;
            using System.Threading.Tasks;

            class Test
            {
                public void Method()
                {
                    Func<Task> action = async () =>
                    {
                        var a = 1;


                        {|#0:await|} Task.Delay(a);
                    };
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitInsideAnonymousMethodAsync()
    {
        string testCode = """
            using System;

            class Test
            {
                public void Method()
                {
                    Action action = delegate
                    {
                        var a = 1;


                        {|#0:var|} b = 2;
                    };
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    // ---------- Comments and directives ----------

    [Fact]
    public async Task NoReportWhenDocumentationCommentSeparatesBlankLinesAsync()
    {
        string testCode = """
            class Test
            {
                public void Method0()
                {
                }

                /// <summary>
                /// Documentation
                /// </summary>

                public void Method1()
                {
                }
            }
            """;

        await RunAsync(testCode, type: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLinesExceedLimitBeforeIfDirectiveInsideMemberAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;


                    {|#0:#if DEBUG|}
                    var b = 2;
                    #endif
                }
            }
            """;

        await RunAsync(testCode, member: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenCommentSeparatesBlankLinesInsideMemberAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;

                    // Explanation

                    var b = 2;
                }
            }
            """;

        await RunAsync(testCode, member: 1);
    }

    // ---------- End of file ----------

    [Fact]
    public async Task NoReportWhenOnlyLastContentLineTerminatorIsAtEndOfFileAsync()
    {
        string testCode = "using System;\n";

        await RunAsync(testCode, global: 0);
    }

    [Fact]
    public async Task ReportWhenSingleBlankLineIsAtEndOfFileAsync()
    {
        string testCode = "using System;\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenTwoBlankLinesAreAtEndOfFileAndLimitIsZeroAsync()
    {
        string testCode = "using System;\n\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenManyBlankLinesAreAtEndOfFileAsync()
    {
        string testCode = "using System;\n\n\n\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenSingleBlankLineIsAtEndOfFileAndLimitIsOneAsync()
    {
        string testCode = "using System;\n\n";

        await RunAsync(testCode, global: 1);
    }

    [Fact]
    public async Task ReportWhenThreeBlankLinesAreAtEndOfFileAndLimitIsOneAsync()
    {
        string testCode = "using System;\n\n\n\n{|#0:|}";

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenManyBlankLinesAreAtEndOfFileAndLimitIsDisabledAsync()
    {
        string testCode = "using System;\n\n\n\n\n";

        await RunAsync(testCode, global: -1);
    }

    [Fact]
    public async Task ReportWhenSingleBlankLineIsAtEndOfFileAfterNamespaceAsync()
    {
        string testCode =
            "namespace Demo\n" +
            "{\n" +
            "    class Test\n" +
            "    {\n" +
            "    }\n" +
            "}\n" +
            "\n" +
            "{|#0:|}";

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenManyBlankLinesAreAtEndOfFileAfterNamespaceAsync()
    {
        string testCode =
            "namespace Demo\n" +
            "{\n" +
            "    class Test\n" +
            "    {\n" +
            "    }\n" +
            "}\n" +
            "\n" +
            "\n" +
            "\n" +
            "{|#0:|}";

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenSingleBlankLineIsAtEndOfFileAfterFileScopedNamespaceAsync()
    {
        string testCode =
            "namespace Demo;\n" +
            "class Test\n" +
            "{\n" +
            "}\n" +
            "\n" +
            "{|#0:|}";

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenManyBlankLinesAreAtEndOfFileAfterFileScopedNamespaceAsync()
    {
        string testCode =
            "namespace Demo;\n" +
            "class Test\n" +
            "{\n" +
            "}\n" +
            "\n" +
            "\n" +
            "{|#0:|}";

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenSingleBlankLineIsAtEndOfFileAfterTopLevelStatementsAsync()
    {
        string testCode = "var a = 1;\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1, compilerDiagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    public async Task ReportWhenManyBlankLinesAreAtEndOfFileAfterTopLevelStatementsAsync()
    {
        string testCode = "var a = 1;\n\n\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1, compilerDiagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    public async Task ReportWhenSingleWhitespaceOnlyLineIsAtEndOfFileAsync()
    {
        string testCode = "using System;\n    \n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Theory]
    [InlineData("    ")]
    [InlineData("\t")]
    [InlineData(" \t ")]
    public async Task ReportWhenFileContainsOnlyUnterminatedWhitespaceLineAsync(string whitespace)
    {
        string testCode = whitespace + "{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1, compilerDiagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    public async Task NoReportWhenFileContainsOnlyUnterminatedWhitespaceLineAndLimitIsOneAsync()
    {
        await RunAsync("    ", global: 1, compilerDiagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    public async Task NoReportWhenTrailingWhitespaceIsInsideUnterminatedBlockCommentAsync()
    {
        string testCode = "using System;\n/* open\n    ";

        await RunAsync(testCode, global: 0, compilerDiagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    public async Task NoReportWhenTrailingWhitespaceIsInsideDisabledTextAsync()
    {
        string testCode = "#if DEBUG\ncode\n    ";

        await RunAsync(testCode, global: 0, compilerDiagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    public async Task ReportWhenUnterminatedWhitespaceOnlyLineIsAtEndOfFileAsync()
    {
        string testCode = "using System;\n \t{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenBlankLineAndUnterminatedWhitespaceOnlyLineAreAtEndOfFileAsync()
    {
        string testCode = "using System;\n\n \t{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1, messageArguments: [2, 0, "global"]);
    }

    [Fact]
    public async Task NoReportWhenUnterminatedWhitespaceOnlyLineIsAtEndOfFileAndLimitIsOneAsync()
    {
        string testCode = "using System;\n \t";

        await RunAsync(testCode, global: 1);
    }

    [Fact]
    public async Task ReportWhenUnterminatedWhitespaceOnlyLineIsAtEndOfFileWithCarriageReturnLineFeedAsync()
    {
        string testCode = "using System;\r\n \t{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenWhitespaceFollowsCodeOnSameLineAtEndOfFileAsync()
    {
        string testCode = "using System; \t";

        await RunAsync(testCode, global: 0);
    }

    [Fact]
    public async Task ReportWhenManyWhitespaceOnlyLinesAreAtEndOfFileAsync()
    {
        string testCode = "using System;\n    \n\t\n    \n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenSingleBlankLineIsAtEndOfFileWithCarriageReturnLineFeedAsync()
    {
        string testCode = "using System;\r\n\r\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenManyBlankLinesAreAtEndOfFileWithCarriageReturnLineFeedAsync()
    {
        string testCode = "using System;\r\n\r\n\r\n\r\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenSingleBlankLineIsAtEndOfFileAfterCommentAsync()
    {
        string testCode = "using System;\n// Comment\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenManyBlankLinesAreAtEndOfFileAfterCommentAsync()
    {
        string testCode = "using System;\n// Comment\n\n\n\n{|#0:|}";

        await RunAsync(testCode, global: 0, expectedCount: 1);
    }

    [Fact]
    public async Task ReportInsideFileAndAtEndOfFileAsync()
    {
        string testCode =
            "using System;\n" +
            "\n" +
            "\n" +
            "{|#0:using|} System.Linq;\n" +
            "\n" +
            "\n" +
            "\n" +
            "{|#1:|}";

        await RunAsync(testCode, global: 1, expectedCount: 2);
    }

    [Fact]
    public async Task ReportOnlyInsideFileWhenEndOfFileHasSingleBlankLineAsync()
    {
        string testCode =
            "using System;\n" +
            "\n" +
            "\n" +
            "{|#0:using|} System.Linq;\n" +
            "\n";

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    // ---------- Message ----------

    [Fact]
    public async Task ReportMessageContainsActualBlankLinesAndLimitAsync()
    {
        string testCode = """
            using System;



            {|#0:using|} System.Linq;
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1, messageArguments: [3, 1, "global"]);
    }

    // ---------- Inheritance from global ----------

    [Fact]
    public async Task ReportWhenNamespaceLimitIsNotSetAndInheritsGlobalLimitAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                {|#0:class|} Test1
                {
                }
            }
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenTypeLimitIsNotSetAndInheritsGlobalLimitAsync()
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                {|#0:private|} int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task ReportWhenMemberLimitIsNotSetAndInheritsGlobalLimitAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;


                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunAsync(testCode, global: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenNamespaceLimitIsExplicitlyDisabledAndGlobalLimitIsSetAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                class Test1
                {
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: -1);
    }

    [Fact]
    public async Task NoReportWhenTypeLimitIsExplicitlyDisabledAndGlobalLimitIsSetAsync()
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                private int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 0, type: -1);
    }

    [Fact]
    public async Task NoReportWhenMemberLimitIsExplicitlyDisabledAndGlobalLimitIsSetAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;


                    var b = 2;
                }
            }
            """;

        await RunAsync(testCode, global: 0, member: -1);
    }

    [Fact]
    public async Task NoReportWhenTypeLimitDoesNotInheritNamespaceLimitAsync()
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                private int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 5, nameSpace: 0);
    }

    [Fact]
    public async Task NoReportWhenMemberLimitDoesNotInheritTypeLimitAsync()
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;


                    var b = 2;
                }
            }
            """;

        await RunAsync(testCode, global: 5, type: 0);
    }

    [Fact]
    public async Task NoReportWhenTypeLimitDoesNotInheritMemberLimitAsync()
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                private int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 5, member: 0);
    }

    [Fact]
    public async Task NoReportWhenNamespaceLimitDoesNotInheritTypeLimitAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                class Test1
                {
                }
            }
            """;

        await RunAsync(testCode, global: 5, type: 0);
    }

    [Fact]
    public async Task NoReportWhenExplicitTypeLimitIsHigherThanGlobalLimitAsync()
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                private int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 0, type: 2);
    }

    [Fact]
    public async Task ReportWhenExplicitTypeLimitIsLowerThanGlobalLimitAsync()
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                {|#0:private|} int _b = 2;
            }
            """;

        await RunAsync(testCode, global: 5, type: 1, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenGlobalLimitIsNotSetAndContextKeyIsNotSetAsync()
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                    private int _a = 1;



                    private int _b = 2;

                    public void Method()
                    {
                        var a = 1;



                        var b = 2;
                    }
                }



                class Test1
                {
                }
            }
            """;

        await RunAsync(testCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-2")]
    [InlineData("")]
    [InlineData("1.5")]
    public async Task ReportWhenNamespaceLimitIsInvalidAndFallsBackToGlobalLimitAsync(string value)
    {
        string testCode = """
            namespace Demo
            {
                class Test0
                {
                }


                {|#0:class|} Test1
                {
                }
            }
            """;

        await RunWithConfigAsync(testCode, CreateConfig(1, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Namespace), value), expectedCount: 1);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-2")]
    [InlineData("")]
    [InlineData("1.5")]
    public async Task ReportWhenTypeLimitIsInvalidAndFallsBackToGlobalLimitAsync(string value)
    {
        string testCode = """
            class Test
            {
                private int _a = 1;


                {|#0:private|} int _b = 2;
            }
            """;

        await RunWithConfigAsync(testCode, CreateConfig(1, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type), value), expectedCount: 1);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-2")]
    [InlineData("")]
    [InlineData("1.5")]
    public async Task ReportWhenMemberLimitIsInvalidAndFallsBackToGlobalLimitAsync(string value)
    {
        string testCode = """
            class Test
            {
                public void Method()
                {
                    var a = 1;


                    {|#0:var|} b = 2;
                }
            }
            """;

        await RunWithConfigAsync(testCode, CreateConfig(1, Kuk0010BlankLinesOption.GetKey(BlankLineContext.Member), value), expectedCount: 1);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-2")]
    [InlineData("")]
    public async Task NoReportWhenContextLimitIsInvalidAndGlobalLimitIsNotSetAsync(string value)
    {
        string testCode = """
            class Test
            {
                private int _a = 1;



                private int _b = 2;
            }
            """;

        await RunWithConfigAsync(testCode, $"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type)} = {value}");
    }

    // ---------- Configuration ----------

    [Theory]
    [InlineData("abc")]
    [InlineData("-2")]
    [InlineData("")]
    [InlineData("1.5")]
    public async Task NoReportWhenConfiguredValueIsInvalidAsync(string value)
    {
        string testCode = """
            using System;



            using System.Linq;
            """;

        await RunWithConfigAsync(testCode, $"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} = {value}");
    }

    [Fact]
    public async Task ApplyDifferentLimitsForDifferentEditorConfigSectionsAsync()
    {
        string testCode = """
            using System;


            {|#0:using|} System.Linq;
            """;

        string config = $$"""
            {{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)}} = 3

            [Test0.cs]
            {{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)}} = 1
            """;

        await RunWithConfigAsync(testCode, config, expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenEditorConfigSectionDoesNotMatchFileAsync()
    {
        string testCode = """
            using System;



            using System.Linq;
            """;

        string config = $$"""
            [Other.cs]
            {{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)}} = 0
            """;

        await RunWithConfigAsync(testCode, config);
    }

    [Fact]
    public async Task NoReportWhenFileSpecificGlobalLimitDisablesGlobalLimitAsync()
    {
        string testCode = """
            using System;



            using System.Linq;
            """;

        string config = $$"""
            {{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)}} = 0

            [Test0.cs]
            {{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)}} = -1
            """;

        await RunWithConfigAsync(testCode, config);
    }

    [Fact]
    public async Task ReportWhenLimitIsZeroForEachKeyAsync()
    {
        string testCode = """
            using System;

            {|#0:using|} System.Linq;

            {|#1:namespace|} Demo
            {

                {|#2:class|} Test
                {

                    {|#3:public|} void Method()
                    {

                        {|#4:var|} a = 1;
                    }
                }
            }
            """;

        await RunAsync(testCode, global: 0, nameSpace: 0, type: 0, member: 0, expectedCount: 5);
    }

    [Fact]
    public async Task NoReportWhenOtherKeysAreMissingAsync()
    {
        string testCode = """
            using System;



            using System.Linq;

            class Test
            {
                public void Method()
                {
                    var a = 1;



                    var b = 2;
                }
            }
            """;

        await RunAsync(testCode, type: 0);
    }

    [Fact]
    public async Task ReportWhenConfiguredValueHasSurroundingWhitespaceAsync()
    {
        string testCode = """
            using System;


            {|#0:using|} System.Linq;
            """;

        await RunWithConfigAsync(testCode, $"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} =    1   ", expectedCount: 1);
    }

    [Fact]
    public async Task NoReportWhenConfiguredValueIsVeryLargeAsync()
    {
        string testCode = """
            using System;



            using System.Linq;
            """;

        await RunAsync(testCode, global: int.MaxValue);
    }

    private static string CreateConfig(int global, string key, string value)
    {
        return $"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} = {global}{Environment.NewLine}{key} = {value}";
    }

    private static async Task RunAsync(
        string testCode,
        int? global = null,
        int? nameSpace = null,
        int? type = null,
        int? member = null,
        int expectedCount = 0,
        object[]? messageArguments = null,
        CompilerDiagnostics? compilerDiagnostics = null
    )
    {
        List<string> lines = [];

        if (global.HasValue)
        {
            lines.Add($"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global)} = {global.Value}");
        }

        if (nameSpace.HasValue)
        {
            lines.Add($"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Namespace)} = {nameSpace.Value}");
        }

        if (type.HasValue)
        {
            lines.Add($"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type)} = {type.Value}");
        }

        if (member.HasValue)
        {
            lines.Add($"{Kuk0010BlankLinesOption.GetKey(BlankLineContext.Member)} = {member.Value}");
        }

        await RunWithConfigAsync(
            testCode,
            string.Join(Environment.NewLine, lines),
            expectedCount,
            messageArguments,
            compilerDiagnostics
        );
    }

    private static string MoveDiagnosticMarkupToBlankLines(string testCode, string configBody)
    {
        MatchCollection matches = Regex.Matches(
            testCode,
            @"\{\|#(?<id>\d+):(?<content>.*?)\|\}",
            RegexOptions.Singleline
        );
        StringBuilder sourceBuilder = new();
        List<(string Id, int Position)> markers = [];
        int previousEnd = 0;

        foreach (Match match in matches)
        {
            sourceBuilder.Append(testCode, previousEnd, match.Index - previousEnd);
            markers.Add((match.Groups["id"].Value, sourceBuilder.Length));
            sourceBuilder.Append(match.Groups["content"].Value);
            previousEnd = match.Index + match.Length;
        }

        sourceBuilder.Append(testCode, previousEnd, testCode.Length - previousEnd);
        string source = sourceBuilder.ToString();
        SourceText text = SourceText.From(source);
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source);
        SyntaxNode root = syntaxTree.GetRoot();
        List<(string Id, TextSpan Span)> spans = [];

        foreach ((string id, int position) in markers)
        {
            SyntaxToken token = root.FindToken(Math.Min(position, source.Length));
            int limit = GetLimit(configBody, GetContext(token));
            if (TryGetExcessBlankLinesSpan(text, position, limit, out TextSpan span))
            {
                spans.Add((id, span));
            }
        }

        foreach ((string id, TextSpan span) in spans.OrderByDescending(item => item.Span.Start))
        {
            source = source.Insert(span.End, "|}").Insert(span.Start, $"{{|#{id}:");
        }

        return source;
    }

    private static bool TryGetExcessBlankLinesSpan(
        SourceText text,
        int position,
        int limit,
        out TextSpan span
    )
    {
        span = default;
        int lineNumber = text.Lines.GetLineFromPosition(Math.Min(position, text.Length)).LineNumber;
        List<TextSpan> blankLines = [];
        TextLine currentLine = text.Lines[lineNumber];

        if (position == text.Length
            && currentLine.Span.Length > 0
            && string.IsNullOrWhiteSpace(text.ToString(currentLine.Span)))
        {
            blankLines.Add(TextSpan.FromBounds(currentLine.Start, currentLine.EndIncludingLineBreak));
        }

        while (lineNumber > 0)
        {
            TextLine line = text.Lines[lineNumber - 1];
            if (!string.IsNullOrWhiteSpace(text.ToString(line.Span)))
            {
                break;
            }

            blankLines.Insert(0, TextSpan.FromBounds(line.Start, line.EndIncludingLineBreak));
            lineNumber--;
        }

        if (limit < 0 || blankLines.Count <= limit)
        {
            return false;
        }

        span = TextSpan.FromBounds(blankLines[limit].Start, blankLines[^1].End);
        return true;
    }

    private static int GetLimit(string configBody, int context)
    {
        string key = context switch
        {
            1 => Kuk0010BlankLinesOption.GetKey(BlankLineContext.Namespace),
            2 => Kuk0010BlankLinesOption.GetKey(BlankLineContext.Type),
            3 => Kuk0010BlankLinesOption.GetKey(BlankLineContext.Member),
            _ => Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global),
        };
        int global = Kuk0010BlankLinesOption.DISABLED;
        int? specific = null;
        bool sectionMatches = true;

        foreach (string trimmedLine in Regex.Split(configBody, @"\r\n|\n|\r").Select(line => line.Trim()))
        {
            if (trimmedLine.StartsWith('[') && trimmedLine.EndsWith(']'))
            {
                string pattern = trimmedLine.Substring(1, trimmedLine.Length - 2);
                sectionMatches = pattern is "*.cs" or "Test0.cs";
                continue;
            }

            int separator = trimmedLine.IndexOf('=', StringComparison.Ordinal);
            if (separator < 0 || !sectionMatches)
            {
                continue;
            }

            string optionKey = trimmedLine.Substring(0, separator).Trim();
            string optionValue = trimmedLine.Substring(separator + 1).Trim();
            if (!Kuk0010BlankLinesOption.TryParse(optionValue, out int limit))
            {
                continue;
            }

            if (optionKey == Kuk0010BlankLinesOption.GetKey(BlankLineContext.Global))
            {
                global = limit;
            }
            else if (optionKey == key)
            {
                specific = limit;
            }
        }

        return specific ?? global;
    }

    private static int GetContext(SyntaxToken token)
    {
        if (token.IsKind(SyntaxKind.EndOfFileToken))
        {
            return token.Parent is CompilationUnitSyntax unit
                && unit.Members.Any(member => member is FileScopedNamespaceDeclarationSyntax)
                ? 1
                : 0;
        }

        SyntaxNode? child = null;
        SyntaxNode? node = token.Parent;
        while (node != null)
        {
            if ((node is ArrowExpressionClauseSyntax arrowClause && token != arrowClause.ArrowToken)
                || (child == null && IsExpressionBodyTerminator(token, node))
                || (child != null && IsMember(token, node, child)))
            {
                return 3;
            }

            if (node is BaseTypeDeclarationSyntax typeDeclaration
                && IsInsideBraces(token, typeDeclaration.OpenBraceToken, typeDeclaration.CloseBraceToken))
            {
                return 2;
            }

            if (node is NamespaceDeclarationSyntax namespaceDeclaration
                && IsInsideBraces(token, namespaceDeclaration.OpenBraceToken, namespaceDeclaration.CloseBraceToken))
            {
                return 1;
            }

            if (node is FileScopedNamespaceDeclarationSyntax fileScopedNamespace
                && token.SpanStart > fileScopedNamespace.SemicolonToken.SpanStart)
            {
                return 1;
            }

            child = node;
            node = node.Parent;
        }

        return 0;
    }

    private static bool IsExpressionBodyTerminator(SyntaxToken token, SyntaxNode node)
    {
        return node switch
        {
            BaseMethodDeclarationSyntax method => method.ExpressionBody != null && token == method.SemicolonToken,
            PropertyDeclarationSyntax property => property.ExpressionBody != null && token == property.SemicolonToken,
            IndexerDeclarationSyntax indexer => indexer.ExpressionBody != null && token == indexer.SemicolonToken,
            AccessorDeclarationSyntax accessor => accessor.ExpressionBody != null && token == accessor.SemicolonToken,
            LocalFunctionStatementSyntax localFunction => localFunction.ExpressionBody != null && token == localFunction.SemicolonToken,
            _ => false,
        };
    }

    private static bool IsMember(SyntaxToken token, SyntaxNode node, SyntaxNode child)
    {
        BlockSyntax? body = node switch
        {
            BaseMethodDeclarationSyntax method => method.Body,
            AccessorDeclarationSyntax accessor => accessor.Body,
            LocalFunctionStatementSyntax localFunction => localFunction.Body,
            _ => null,
        };

        if (node is AnonymousFunctionExpressionSyntax anonymousFunction)
        {
            if (child != anonymousFunction.Body)
            {
                return false;
            }

            body = child as BlockSyntax;
            return body == null || token != body.OpenBraceToken;
        }

        return body != null && child == body && token != body.OpenBraceToken;
    }

    private static bool IsInsideBraces(
        SyntaxToken token,
        SyntaxToken openBrace,
        SyntaxToken closeBrace
    )
    {
        return !openBrace.IsKind(SyntaxKind.None)
            && !closeBrace.IsKind(SyntaxKind.None)
            && token.SpanStart > openBrace.SpanStart
            && token.SpanStart <= closeBrace.SpanStart;
    }

    private static async Task RunWithConfigAsync(
        string testCode,
        string configBody,
        int expectedCount = 0,
        object[]? messageArguments = null,
        CompilerDiagnostics? compilerDiagnostics = null
    )
    {
        CSharpAnalyzerTest<Kuk0010BlankLineLimitAnalyzer, DefaultVerifier> test = new()
        {
            TestCode = MoveDiagnosticMarkupToBlankLines(testCode, configBody),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };

        if (compilerDiagnostics.HasValue)
        {
            test.CompilerDiagnostics = compilerDiagnostics.Value;
        }

        test.TestState.AnalyzerConfigFiles.Add((
            "/.editorconfig",
            $"root = true{Environment.NewLine}{Environment.NewLine}[*.cs]{Environment.NewLine}{configBody}"
        ));

        for (int i = 0; i < expectedCount; i++)
        {
            DiagnosticResult expected = new(DiagnosticIdContant.KUK0010, DiagnosticSeverity.Warning);
            expected = expected.WithLocation(i);

            if (messageArguments != null)
            {
                expected = expected.WithArguments(messageArguments);
            }

            test.ExpectedDiagnostics.Add(expected);
        }

        await test.RunAsync();
    }
}
