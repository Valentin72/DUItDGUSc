using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Duit
{
    public static class ConditionEvaluator
    {
        private static readonly Regex OpRegex = new(@"^(.+?)(==|!=|>=|<=|>|<)(.+)$", RegexOptions.Compiled);

        public static bool Evaluate(string? expr, InstrumentState state, string currentNodeId = "", BareMetalTelemetry tel = default)
        {
            if (string.IsNullOrWhiteSpace(expr)) return false;
            var m = OpRegex.Match(expr.Trim());
            if (!m.Success) return false;

            string lhs = m.Groups[1].Value.Trim();
            string op = m.Groups[2].Value;
            string rhs = m.Groups[3].Value.Trim();

            if (lhs.Equals("Node", StringComparison.OrdinalIgnoreCase))
            {
                bool eq = currentNodeId.Equals(rhs, StringComparison.OrdinalIgnoreCase);
                return op == "==" ? eq : (op == "!=" && !eq);
            }

            if (lhs.Equals("Mode", StringComparison.OrdinalIgnoreCase) || lhs.Equals("Detector", StringComparison.OrdinalIgnoreCase))
            {
                string det = state.Detector.ToString();
                if (!double.TryParse(rhs, out _))
                {
                    bool eq = det.Contains(rhs, StringComparison.OrdinalIgnoreCase);
                    return op == "==" ? eq : (op == "!=" && !eq);
                }
            }

            double leftVal = state.GetTag(lhs, 0.0, tel);
            double rightVal = ParseRhs(rhs);

            return op switch
            {
                "==" => Math.Abs(leftVal - rightVal) < 0.0005,
                "!=" => Math.Abs(leftVal - rightVal) >= 0.0005,
                ">" => leftVal > rightVal,
                "<" => leftVal < rightVal,
                ">=" => leftVal >= rightVal - 0.0005,
                "<=" => leftVal <= rightVal + 0.0005,
                _ => false
            };
        }

        private static double ParseRhs(string rhs)
        {
            if (rhs.Equals("true", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (rhs.Equals("false", StringComparison.OrdinalIgnoreCase)) return 0.0;
            return double.TryParse(rhs, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0.0;
        }
    }
}
