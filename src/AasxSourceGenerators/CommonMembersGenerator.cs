using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AasxSourceGenerators
{
    [Generator]
    public class CommonMembersGenerator : IIncrementalGenerator
    {
        private const string AttributeSource = """
            using System;

            namespace AdminShellNS
            {
                [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
                internal sealed class AddCommonMembersAttribute : Attribute {
                    public string Kind { get; set; }
                    public bool Meta { get; set; }
                    public bool Enhanced { get; set; }

                    public AddCommonMembersAttribute() { }
                    public AddCommonMembersAttribute(string kind, bool meta = false, bool enhanced = false) { Kind = kind; Meta = meta; Enhanced = enhanced; }
                }
            }
            """;

        private static Dictionary<string, string> KindTemplates = new()
        {
            {
                "IReferable",
                """
                    // Parent
                    [JsonIgnore]
                    public IClass? Parent { get; set; }

                    // Timestamping
                    [JsonIgnore] public DateTime TimeStampCreate { get; set; }
                    [JsonIgnore] public DateTime TimeStamp { get; set; }
                    [JsonIgnore] public DateTime TimeStampTree { get; set; }
                    [JsonIgnore] public DateTime TimeStampDelete { get; set; }
                """
            },
            {
                "Identifiable",
                """
                    // Parent
                    [JsonIgnore]
                    public IClass? Parent { get; set; }

                    // Timestamping
                    [JsonIgnore] public DateTime TimeStampCreate { get; set; }
                    [JsonIgnore] public DateTime TimeStamp { get; set; }
                    [JsonIgnore] public DateTime TimeStampTree { get; set; }
                    [JsonIgnore] public DateTime TimeStampDelete { get; set; }

                    // Diary data
                    [JsonIgnore]
                    private DiaryDataDef _diaryData = new DiaryDataDef();
                    [JsonIgnore]
                    public DiaryDataDef DiaryData { get { return _diaryData; } }
                    [JsonIgnore]
                    private TaintedDataDef _taintedData = new TaintedDataDef();
                    [JsonIgnore]
                    public TaintedDataDef TaintedData { get { return _taintedData; } }
                """
            },
            {
                "EnhancedIdentifiable",
                """
                    // Parent
                    [JsonIgnore]
                    public IClass? Parent { get; set; }

                    // Timestamping
                    public DateTime TimeStampCreate { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
                    public DateTime TimeStamp { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
                    public DateTime TimeStampTree { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
                    public DateTime TimeStampDelete { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

                    // Diary data
                    [JsonIgnore]
                    private DiaryDataDef _diaryData = new DiaryDataDef();
                    [JsonIgnore]
                    public DiaryDataDef DiaryData { get { return _diaryData; } }
                    [JsonIgnore]
                    private TaintedDataDef _taintedData = new TaintedDataDef();
                    [JsonIgnore]
                    public TaintedDataDef TaintedData { get { return _taintedData; } }
                """
            },
            {
                "SME",
                """
                    // Parent
                    [JsonIgnore]
                    public IClass? Parent { get; set; }

                    // Timestamping
                    [JsonIgnore] public DateTime TimeStampCreate { get; set; }
                    [JsonIgnore] public DateTime TimeStamp { get; set; }
                    [JsonIgnore] public DateTime TimeStampTree { get; set; }
                    [JsonIgnore] public DateTime TimeStampDelete { get; set; }

                    // Diary data
                    [JsonIgnore]
                    private DiaryDataDef _diaryData = new DiaryDataDef();
                    [JsonIgnore]
                    public DiaryDataDef DiaryData { get { return _diaryData; } }
                    [JsonIgnore]
                    private TaintedDataDef _taintedData = new TaintedDataDef();
                    [JsonIgnore]
                    public TaintedDataDef TaintedData { get { return _taintedData; } }
                """
            },
            {
                "EnhancedSME",
                """
                    // Parent
                    [JsonIgnore]
                    public IClass? Parent { get; set; }

                    // Timestamping
                    public DateTime TimeStampCreate { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
                    public DateTime TimeStamp { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
                    public DateTime TimeStampTree { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
                    public DateTime TimeStampDelete { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

                    // Diary data
                    [JsonIgnore]
                    private DiaryDataDef _diaryData = new DiaryDataDef();
                    [JsonIgnore]
                    public DiaryDataDef DiaryData { get { return _diaryData; } }
                    [JsonIgnore]
                    private TaintedDataDef _taintedData = new TaintedDataDef();
                    [JsonIgnore]
                    public TaintedDataDef TaintedData { get { return _taintedData; } }
                """
            },
            {
                "Environment",
                """
                    // Diary data
                    [JsonIgnore]
                    private DiaryDataDef _diaryData = new DiaryDataDef();
                    [JsonIgnore]
                    public DiaryDataDef DiaryData { get { return _diaryData; } }
                """
            },
            {
                "EnhancedEnvironment",
                """
                    // Diary data
                    [JsonIgnore]
                    private DiaryDataDef _diaryData = new DiaryDataDef();
                    [JsonIgnore]
                    public DiaryDataDef DiaryData { get { return _diaryData; } }
                """
            }
        };

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource("AddCommonMembersAttribute.g.cs", SourceText.From(AttributeSource, Encoding.UTF8)));

            var provider = context.SyntaxProvider.ForAttributeWithMetadataName(
                "AdminShellNS.AddCommonMembersAttribute",
                predicate: static (node, _) => node is ClassDeclarationSyntax or InterfaceDeclarationSyntax,
                transform: static (ctx, _) =>
                {
                    var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
                    var attr = ctx.Attributes[0];

                    // 1. Check positional constructor argument: [AddCommonMembers("Value")]
                    string kindValue = attr.ConstructorArguments.FirstOrDefault().Value as string;
                    bool enhancedValue = false;

                    // 2. Override if passed as a named argument: [AddCommonMembers(Kind = "Value")]
                    foreach (var namedArg in attr.NamedArguments)
                    {
                        if (namedArg.Key == "Kind")
                        {
                            kindValue = namedArg.Value.Value as string;
                        }

                        if (namedArg.Key == "Enhanced")
                        {
                            enhancedValue = (bool) namedArg.Value.Value ;
                        }
                    }

                    return (Symbol: symbol, Kind: kindValue ?? "Default", Enhanced: enhancedValue);
                });

            context.RegisterSourceOutput(provider, static (spc, item) =>
            {
                var (symbol, kindArg, enhancedArg) = item;
                var ns = symbol.ContainingNamespace.IsGlobalNamespace
                    ? null
                    : symbol.ContainingNamespace.ToDisplayString();

                var typeDecl = symbol.TypeKind == TypeKind.Interface ? "interface" : "class";
                var name = symbol.Name;

                // Build generic type parameter list, e.g. "<TEnhancement>"
                var typeParams = symbol.TypeParameters.Length > 0
                    ? $"<{string.Join(", ", symbol.TypeParameters.Select(tp => tp.Name))}>"
                    : string.Empty;

                var sb = new StringBuilder();
                if (ns != null)
                {
                    sb.AppendLine("using System;");
                    sb.AppendLine("using Newtonsoft.Json;");
                    sb.AppendLine("using AdminShellNS.DiaryData;");
                    sb.AppendLine($"namespace {ns}");
                    sb.AppendLine("{");
                }

                if (enhancedArg)
                {
                    sb.AppendLine($"    public static partial class Enhancing");
                    sb.AppendLine("    {");
                }

                sb.AppendLine($"    partial {typeDecl} {name}{typeParams}");
                sb.AppendLine("    {");

                foreach (var kt in KindTemplates)
                    if (kindArg == kt.Key)
                    {
                        var lines = kt.Value.Split(['\r', '\n'], System.StringSplitOptions.RemoveEmptyEntries);
                        foreach (var ln in lines)
                            sb.AppendLine($"    " + ln);
                    }

                sb.AppendLine("    }");

                if (enhancedArg)
                {
                    sb.AppendLine("    }");
                }

                if (ns != null)
                {
                    sb.AppendLine("}");
                }

                spc.AddSource($"{name}.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
            });
        }
    }
}
