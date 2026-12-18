using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>
    /// Evaluates the OData filter expression of a flow trigger against sample values.
    /// Supports and / or / not, parentheses, eq ne gt ge lt le, contains / startswith / endswith.
    /// Three-valued: returns null when a column used by the expression has no sample value or the syntax is not supported.
    /// </summary>
    public class ODataFilterEvaluator
    {
        private readonly List<string> tokens;
        private readonly IDictionary<string, object> values;
        private int pos;

        private ODataFilterEvaluator(string expression, IDictionary<string, object> values)
        {
            tokens = Tokenize(expression);
            this.values = values;
        }

        public static bool? Evaluate(string expression, IDictionary<string, object> values)
        {
            if (string.IsNullOrWhiteSpace(expression)) return true;
            try
            {
                var evaluator = new ODataFilterEvaluator(expression, values ?? new Dictionary<string, object>());
                var result = evaluator.ParseOr();
                return evaluator.pos == evaluator.tokens.Count ? result : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        /// <summary>Columns referenced by the expression (shown as "conditional on").</summary>
        public static List<string> Columns(string expression)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(expression)) return result;
            List<string> t;
            try { t = Tokenize(expression); }
            catch (FormatException) { return result; }
            for (var i = 0; i < t.Count; i++)
            {
                var tok = t[i];
                if (IsIdentifier(tok) && !IsKeyword(tok) && (i + 1 >= t.Count || t[i + 1] != "("))
                {
                    var name = tok.StartsWith("_") && tok.EndsWith("_value") ? tok.Substring(1, tok.Length - 7) : tok;
                    if (!result.Contains(name)) result.Add(name.ToLowerInvariant());
                }
            }
            return result;
        }

        private bool? ParseOr()
        {
            var left = ParseAnd();
            while (Peek("or"))
            {
                pos++;
                var right = ParseAnd();
                left = left == true || right == true ? true : (left == false && right == false ? false : (bool?)null);
            }
            return left;
        }

        private bool? ParseAnd()
        {
            var left = ParseUnary();
            while (Peek("and"))
            {
                pos++;
                var right = ParseUnary();
                left = left == false || right == false ? false : (left == true && right == true ? true : (bool?)null);
            }
            return left;
        }

        private bool? ParseUnary()
        {
            if (Peek("not"))
            {
                pos++;
                var v = ParseUnary();
                return v.HasValue ? !v.Value : (bool?)null;
            }
            if (Peek("("))
            {
                pos++;
                var v = ParseOr();
                Expect(")");
                return v;
            }
            return ParseComparison();
        }

        private bool? ParseComparison()
        {
            var first = Next();
            if (IsFunction(first) && Peek("("))
            {
                pos++;
                var field = Next();
                Expect(",");
                var literal = ParseLiteral(Next());
                Expect(")");
                var actual = Value(field, out var known);
                if (!known) return null;
                var a = Convert.ToString(actual, CultureInfo.InvariantCulture) ?? string.Empty;
                var b = Convert.ToString(literal, CultureInfo.InvariantCulture) ?? string.Empty;
                switch (first.ToLowerInvariant())
                {
                    case "contains": return a.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0;
                    case "startswith": return a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
                    case "endswith": return a.EndsWith(b, StringComparison.OrdinalIgnoreCase);
                }
                return null;
            }

            var op = Next().ToLowerInvariant();
            var right = ParseLiteral(Next());
            var left = Value(first, out var isKnown);
            if (!isKnown) return null;
            var cmp = Compare(left, right);
            switch (op)
            {
                case "eq": return cmp == 0;
                case "ne": return cmp != 0;
                case "gt": return cmp.HasValue ? cmp > 0 : (bool?)null;
                case "ge": return cmp.HasValue ? cmp >= 0 : (bool?)null;
                case "lt": return cmp.HasValue ? cmp < 0 : (bool?)null;
                case "le": return cmp.HasValue ? cmp <= 0 : (bool?)null;
                default: throw new FormatException(op);
            }
        }

        private object Value(string field, out bool known)
        {
            var name = field.StartsWith("_") && field.EndsWith("_value") ? field.Substring(1, field.Length - 7) : field;
            if (values.TryGetValue(name, out var v) || values.TryGetValue(field, out v))
            {
                known = true;
                return v;
            }
            known = false;
            return null;
        }

        private static int? Compare(object left, object right)
        {
            if (left == null || right == null) return left == null && right == null ? 0 : (int?)1;
            var ls = Convert.ToString(left, CultureInfo.InvariantCulture);
            var rs = Convert.ToString(right, CultureInfo.InvariantCulture);
            if (decimal.TryParse(ls, NumberStyles.Any, CultureInfo.InvariantCulture, out var ld) && decimal.TryParse(rs, NumberStyles.Any, CultureInfo.InvariantCulture, out var rd))
                return ld.CompareTo(rd);
            if (bool.TryParse(ls, out var lb) && bool.TryParse(rs, out var rb)) return lb.CompareTo(rb);
            if (Guid.TryParse(ls, out var lg) && Guid.TryParse(rs, out var rg)) return lg.CompareTo(rg);
            if (DateTime.TryParse(ls, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var ldt)
                && DateTime.TryParse(rs, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var rdt))
                return ldt.CompareTo(rdt);
            return string.Compare(ls, rs, StringComparison.OrdinalIgnoreCase);
        }

        private static object ParseLiteral(string token)
        {
            if (token.StartsWith("'")) return token.Substring(1, token.Length - 2).Replace("''", "'");
            if (token == "null") return null;
            if (token == "true") return true;
            if (token == "false") return false;
            return token;
        }

        private string Next()
        {
            if (pos >= tokens.Count) throw new FormatException("end");
            return tokens[pos++];
        }

        private bool Peek(string token) => pos < tokens.Count && string.Equals(tokens[pos], token, StringComparison.OrdinalIgnoreCase);

        private void Expect(string token)
        {
            if (!Peek(token)) throw new FormatException(token);
            pos++;
        }

        private static bool IsFunction(string t)
            => string.Equals(t, "contains", StringComparison.OrdinalIgnoreCase)
               || string.Equals(t, "startswith", StringComparison.OrdinalIgnoreCase)
               || string.Equals(t, "endswith", StringComparison.OrdinalIgnoreCase);

        private static bool IsKeyword(string t)
        {
            switch (t.ToLowerInvariant())
            {
                case "and": case "or": case "not": case "eq": case "ne": case "gt": case "ge": case "lt": case "le":
                case "null": case "true": case "false":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsIdentifier(string t) => t.Length > 0 && (char.IsLetter(t[0]) || t[0] == '_');

        private static List<string> Tokenize(string s)
        {
            var result = new List<string>();
            var i = 0;
            while (i < s.Length)
            {
                var c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '(' || c == ')' || c == ',') { result.Add(c.ToString()); i++; continue; }
                if (c == '\'')
                {
                    var sb = new StringBuilder("'");
                    i++;
                    while (i < s.Length)
                    {
                        if (s[i] == '\'' && i + 1 < s.Length && s[i + 1] == '\'') { sb.Append("''"); i += 2; continue; }
                        if (s[i] == '\'') break;
                        sb.Append(s[i++]);
                    }
                    if (i >= s.Length) throw new FormatException("quote");
                    i++;
                    result.Add(sb.Append('\'').ToString());
                    continue;
                }
                var start = i;
                while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '(' && s[i] != ')' && s[i] != ',') i++;
                result.Add(s.Substring(start, i - start));
            }
            return result;
        }
    }
}
