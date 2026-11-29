using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Duit
{
    /// <summary>
    /// Вычисляет состояния светодиодов по декларативным правилам LedRule
    /// и отправляет команды в IPanelDriver ТОЛЬКО при реальном изменении состояния.
    /// </summary>
    public sealed class LedRuleEvaluator
    {
        private readonly Dictionary<int, LedState> _lastSent = new();
        private bool _blinkPhase;
        private DateTime _lastBlinkToggle = DateTime.UtcNow;

        public void ResetCache() => _lastSent.Clear();

        public Dictionary<int, LedState> Evaluate(
            IEnumerable<LedRule> rules,
            Func<string, double> readTagValue)
        {
            if ((DateTime.UtcNow - _lastBlinkToggle).TotalMilliseconds >= 350)
            {
                _blinkPhase = !_blinkPhase;
                _lastBlinkToggle = DateTime.UtcNow;
            }

            var result = new Dictionary<int, LedState>();

            foreach (var rule in rules)
            {
                if (!rule.Enabled || string.IsNullOrWhiteSpace(rule.Tag))
                    continue;

                double actual = readTagValue(rule.Tag);
                if (!Matches(actual, rule.Operator, rule.Threshold))
                    continue;

                LedState desired = rule.Color;
                if (rule.Blink)
                {
                    if (!_blinkPhase)
                        desired = LedState.Off;
                    else if (desired == LedState.BlinkGreen)
                        desired = LedState.Green;
                    else if (desired == LedState.BlinkRed)
                        desired = LedState.Red;
                }

                // Приоритет: Red/Yellow перекрывают Green, если два правила сработали на один LED
                if (!result.TryGetValue(rule.LedIndex, out var existing) || Priority(desired) >= Priority(existing))
                {
                    result[rule.LedIndex] = desired;
                }
            }

            return result;
        }

        public async Task ApplyDiffAsync(
            IPanelDriver driver,
            int ledCount,
            IReadOnlyDictionary<int, LedState> targetStates)
        {
            if (!driver.IsConnected) return;

            for (int i = 0; i < ledCount; i++)
            {
                var desired = targetStates.TryGetValue(i, out var st) ? st : LedState.Off;
                if (_lastSent.TryGetValue(i, out var prev) && prev == desired)
                    continue;

                _lastSent[i] = desired;
                await driver.SetLedAsync(i, desired);
            }
        }

        private static bool Matches(double actual, LedRuleOperator op, double threshold) => op switch
        {
            LedRuleOperator.Equal => Math.Abs(actual - threshold) < 0.0005,
            LedRuleOperator.NotEqual => Math.Abs(actual - threshold) >= 0.0005,
            LedRuleOperator.Greater => actual > threshold,
            LedRuleOperator.GreaterOrEqual => actual >= threshold,
            LedRuleOperator.Less => actual < threshold,
            LedRuleOperator.LessOrEqual => actual <= threshold,
            _ => false
        };

        private static int Priority(LedState s) => s switch
        {
            LedState.Red or LedState.BlinkRed => 3,
            LedState.Yellow => 2,
            LedState.Green or LedState.BlinkGreen => 1,
            _ => 0
        };
    }
}
