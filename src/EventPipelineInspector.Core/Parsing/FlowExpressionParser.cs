using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>
    /// Converts Power Automate conditions into <see cref="ConditionNode"/>:
    /// the JSON form of an If action ({"and":[{"greater":["@triggerOutputs()?['body/revenue']", 5]}]})
    /// and the string form of expressions and trigger conditions (@not(equals(triggerBody()?['name'], 'Test'))).
    /// Only comparisons between a column of the triggering row and a literal are understood; the rest is Unknown.
    /// </summary>
    public static class FlowExpressionParser
    {
        private static readonly Regex ColumnRegex = new Regex(
            @"^(?:triggerOutputs\(\)\??\[\s*'body/([^']+)'\s*\]|triggerOutputs\(\)\??\[\s*'body'\s*\]\??\[\s*'([^']+)'\s*\]|triggerBody\(\)\??\[\s*'([^']+)'\s*\])$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private class Operand
        {
            public string Column;
            public string Literal;
            public bool IsLiteral;
            public bool IsNull;
            public ConditionNode Condition;
            public bool Known => Column != null || IsLiteral || IsNull || Condition != null;
        }

        /// <summary>JSON condition of an If action.</summary>
        public static ConditionNode FromJson(JToken expression)
        {
            if (expression == null) return null;
            if (expression.Type == JTokenType.String) return FromString(expression.ToString());
            if (!(expression is JObject obj) || obj.Count != 1) return ConditionNode.Unknown(expression.ToString(Newtonsoft.Json.Formatting.None));
            var prop = obj.Properties().First();
            var name = prop.Name;
            var args = prop.Value is JArray array ? array.ToList() : new List<JToken> { prop.Value };
            switch (name.ToLowerInvariant())
            {
                case "and": return ConditionNode.And(args.Select(FromJson)) ?? ConditionNode.Unknown("and()");
                case "or": return ConditionNode.Or(args.Select(FromJson)) ?? ConditionNode.Unknown("or()");
                case "not": return ConditionNode.Not(FromJson(args.FirstOrDefault()));
                default: return Build(name, args.Select(JsonOperand).ToList(), prop.ToString(Newtonsoft.Json.Formatting.None));
            }
        }

        /// <summary>String expression ("@equals(...)", "@{...}" or a bare function call).</summary>
        public static ConditionNode FromString(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression)) return null;
            var text = expression.Trim();
            if (text.StartsWith("@{", StringComparison.Ordinal) && text.EndsWith("}", StringComparison.Ordinal)) text = text.Substring(2, text.Length - 3);
            else if (text.StartsWith("@", StringComparison.Ordinal)) text = text.Substring(1);
            try
            {
                var pos = 0;
                var operand = ParseExpression(text, ref pos);
                SkipSpaces(text, ref pos);
                if (pos != text.Length) return ConditionNode.Unknown(expression);
                return operand.Condition ?? ConditionNode.Unknown(expression);
            }
            catch (FormatException)
            {
                return ConditionNode.Unknown(expression);
            }
        }

        /// <summary>Column read by a Switch expression ("@triggerOutputs()?['body/statuscode']"), or null.</summary>
        public static string ColumnOf(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression)) return null;
            var text = expression.Trim();
            if (text.StartsWith("@{", StringComparison.Ordinal) && text.EndsWith("}", StringComparison.Ordinal)) text = text.Substring(2, text.Length - 3);
            else if (text.StartsWith("@", StringComparison.Ordinal)) text = text.Substring(1);
            return Column(text.Trim());
        }

        private static Operand JsonOperand(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Null: return new Operand { IsNull = true };
                case JTokenType.Integer:
                case JTokenType.Float: return new Operand { IsLiteral = true, Literal = Convert.ToString(((JValue)token).Value, CultureInfo.InvariantCulture) };
                case JTokenType.Boolean: return new Operand { IsLiteral = true, Literal = token.ToString().ToLowerInvariant() };
                case JTokenType.String:
                {
                    var s = token.ToString();
                    if (!s.StartsWith("@", StringComparison.Ordinal)) return new Operand { IsLiteral = true, Literal = s };
                    var text = s.StartsWith("@{", StringComparison.Ordinal) && s.EndsWith("}", StringComparison.Ordinal) ? s.Substring(2, s.Length - 3) : s.Substring(1);
                    try
                    {
                        var pos = 0;
                        var operand = ParseExpression(text, ref pos);
                        SkipSpaces(text, ref pos);
                        return pos == text.Length ? operand : new Operand();
                    }
                    catch (FormatException)
                    {
                        return new Operand();
                    }
                }
                case JTokenType.Object: return new Operand { Condition = FromJson(token) };
                default: return new Operand();
            }
        }

        private static Operand ParseExpression(string text, ref int pos)
        {
            SkipSpaces(text, ref pos);
            if (pos >= text.Length) throw new FormatException("end");
            var c = text[pos];
            if (c == '\'')
            {
                var sb = new StringBuilder();
                pos++;
                while (pos < text.Length)
                {
                    if (text[pos] == '\'' && pos + 1 < text.Length && text[pos + 1] == '\'') { sb.Append('\''); pos += 2; continue; }
                    if (text[pos] == '\'') break;
                    sb.Append(text[pos++]);
                }
                if (pos >= text.Length) throw new FormatException("quote");
                pos++;
                return new Operand { IsLiteral = true, Literal = sb.ToString() };
            }
            if (char.IsDigit(c) || c == '-')
            {
                var start = pos++;
                while (pos < text.Length && (char.IsDigit(text[pos]) || text[pos] == '.')) pos++;
                return new Operand { IsLiteral = true, Literal = text.Substring(start, pos - start) };
            }

            // Identifier, function call and accessors ?['x'] / ['x'].
            var begin = pos;
            while (pos < text.Length && (char.IsLetterOrDigit(text[pos]) || text[pos] == '_')) pos++;
            var name = text.Substring(begin, pos - begin);
            if (name.Length == 0) throw new FormatException("token");
            if (pos >= text.Length || text[pos] != '(')
            {
                switch (name.ToLowerInvariant())
                {
                    case "true": case "false": return new Operand { IsLiteral = true, Literal = name.ToLowerInvariant() };
                    case "null": return new Operand { IsNull = true };
                    default: throw new FormatException(name);
                }
            }

            pos++; // (
            var args = new List<Operand>();
            SkipSpaces(text, ref pos);
            if (pos < text.Length && text[pos] == ')') pos++;
            else
            {
                while (true)
                {
                    args.Add(ParseExpression(text, ref pos));
                    SkipSpaces(text, ref pos);
                    if (pos >= text.Length) throw new FormatException("args");
                    if (text[pos] == ',') { pos++; continue; }
                    if (text[pos] == ')') { pos++; break; }
                    throw new FormatException("args");
                }
            }

            // Accessors: triggerOutputs()?['body/revenue'], triggerBody()?['revenue']
            var accessorStart = pos;
            while (pos < text.Length && (text[pos] == '?' || text[pos] == '['))
            {
                if (text[pos] == '?') pos++;
                if (pos >= text.Length || text[pos] != '[') break;
                var close = text.IndexOf(']', pos);
                if (close < 0) throw new FormatException("accessor");
                pos = close + 1;
            }
            var call = text.Substring(begin, pos - begin);
            if (pos > accessorStart)
            {
                var column = Column(call);
                return column != null ? new Operand { Column = column } : new Operand();
            }

            return new Operand { Condition = Build(name, args, call) };
        }

        private static ConditionNode Build(string function, List<Operand> args, string text)
        {
            switch (function.ToLowerInvariant())
            {
                case "and": return ConditionNode.And(args.Select(a => a.Condition ?? ConditionNode.Unknown(text))) ?? ConditionNode.Unknown(text);
                case "or": return ConditionNode.Or(args.Select(a => a.Condition ?? ConditionNode.Unknown(text))) ?? ConditionNode.Unknown(text);
                case "not": return ConditionNode.Not(args.FirstOrDefault()?.Condition ?? ConditionNode.Unknown(text));
                case "empty":
                    return args.Count == 1 && args[0].Column != null ? ConditionNode.Compare(args[0].Column, "Null") : ConditionNode.Unknown(text);
                case "equals": return Comparison(args, "Equal", "Equal", text);
                case "greater": return Comparison(args, "GreaterThan", "LessThan", text);
                case "greaterorequals": return Comparison(args, "GreaterEqual", "LessEqual", text);
                case "less": return Comparison(args, "LessThan", "GreaterThan", text);
                case "lessorequals": return Comparison(args, "LessEqual", "GreaterEqual", text);
                case "contains": return args.Count == 2 && args[0].Column != null && args[1].IsLiteral ? ConditionNode.Compare(args[0].Column, "Contains", args[1].Literal) : ConditionNode.Unknown(text);
                case "startswith": return args.Count == 2 && args[0].Column != null && args[1].IsLiteral ? ConditionNode.Compare(args[0].Column, "BeginsWith", args[1].Literal) : ConditionNode.Unknown(text);
                case "endswith": return args.Count == 2 && args[0].Column != null && args[1].IsLiteral ? ConditionNode.Compare(args[0].Column, "EndsWith", args[1].Literal) : ConditionNode.Unknown(text);
                default: return ConditionNode.Unknown(text);
            }
        }

        private static ConditionNode Comparison(List<Operand> args, string op, string swapped, string text)
        {
            if (args.Count != 2) return ConditionNode.Unknown(text);
            var (a, b) = (args[0], args[1]);
            if (a.Column != null && b.IsNull) return ConditionNode.Compare(a.Column, op == "Equal" ? "Null" : "NotNull");
            if (b.Column != null && a.IsNull) return ConditionNode.Compare(b.Column, op == "Equal" ? "Null" : "NotNull");
            if (a.Column != null && b.IsLiteral) return ConditionNode.Compare(a.Column, op, b.Literal);
            if (b.Column != null && a.IsLiteral) return ConditionNode.Compare(b.Column, swapped, a.Literal);
            // equals(<condition>, true/false)
            if (op == "Equal" && a.Condition != null && b.IsLiteral && (b.Literal == "true" || b.Literal == "false"))
                return b.Literal == "true" ? a.Condition : ConditionNode.Not(a.Condition);
            return ConditionNode.Unknown(text);
        }

        private static string Column(string accessor)
        {
            var m = ColumnRegex.Match(accessor.Replace(" ", ""));
            if (!m.Success) return null;
            var column = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
            return FlowClientDataParser.NormalizeColumn(column);
        }

        private static void SkipSpaces(string text, ref int pos)
        {
            while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
        }
    }
}
