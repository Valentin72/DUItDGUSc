using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Duit
{
    public record CommandDescriptor(string Id, string Description, Action<string?> Execute);

    public class CommandRegistry
    {
        private readonly Dictionary<string, CommandDescriptor> _commands = new();
        public IEnumerable<CommandDescriptor> AllCommands => _commands.Values;

        public CommandRegistry(InstrumentState state)
        {
            Register("SetTerminal", "Выбрать клемму (0:U, 1:I, 2:Унив, 3:Роговск.)", p =>
            {
                if (int.TryParse(p, out int id)) { state.Terminal = (TerminalType)id; state.RangeIdx = 0; state.SyncHardware(); }
            });
            Register("CycleRange", "Переключить поддиапазон", _ =>
            {
                state.RangeIdx = (state.RangeIdx + 1) % InstrumentRanges.All[state.Terminal].Count;
                state.SyncHardware();
            });
            Register("CycleDetector", "Метод детектора (СКЗ / H1 / Средн.)", _ =>
            {
                state.Detector = (DetectorMode)(((int)state.Detector + 1) % 3);
                state.SyncHardware();
            });
            Register("CyclePhasePair", "Опора фазы (U-I / I-Ext / U-Ext)", _ =>
            {
                state.PhasePair = (PhasePairMode)(((int)state.PhasePair + 1) % 3);
                state.SyncHardware();
            });
            Register("SetTag", "Записать динамический тег (Имя=Значение)", p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                var kv = p.Split('=', 2);
                if (kv.Length == 2 && double.TryParse(kv.Last().Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                    state.SetTag(kv.First().Trim(), v);
            });
            Register("ToggleTag", "Переключить тег 0/1 (Имя)", p =>
            {
                if (!string.IsNullOrWhiteSpace(p)) state.SetTag(p.Trim(), state.GetTag(p.Trim()) == 0 ? 1 : 0);
            });

            /*Register("CycleTag", "Циклически переключить тег 0..N-1 (Имя:Колво)", p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                var kv = p.Split(':', 2);
                if (kv.Length == 2 && int.TryParse(kv.Last().Trim(), out int count) && count > 1)
                {
                    string tag = kv.First().Trim();
                    int cur = (int)Math.Round(state.GetTag(tag, 0));
                    state.SetTag(tag, (cur + 1) % count);
                }
            });*/
			Register("CycleTag", "Циклически переключить тег 0..N-1 (Имя:Колво)", p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                var kv = p.Split(':', 2);
                if (kv.Length == 2 && int.TryParse(kv.Last().Trim(), out int count) && count > 1)
                {
                    string tag = kv.First().Trim();
                    int next = ((int)Math.Round(state.GetTag(tag, 0)) + 1) % count;
                    state.SetTag(tag, next);

                    if (tag.Equals("OutWaveMode", StringComparison.OrdinalIgnoreCase))
                    {
                        bool isDc = next >= 1;
                        state.SetTag("IsDc", isDc ? 1 : 0);
                        state.SetTag("CapFilter", next == 2 ? 1 : 0);
                        state.SetTag("OutputType", isDc ? 3 : 2);
                        state.Detector = isDc ? DetectorMode.MeanRectified : DetectorMode.TrueRMS;
                        state.SyncHardware();
                    }
					if (tag.Equals("OutRangeIdx", StringComparison.OrdinalIgnoreCase))
                    {
                        state.SetTag("WindingIdx", next);
                    }

                }
            });


            Register("LogProtocol", "Записать замер в протокол", _ =>
            {
                // protocol capture disabled
            });
            Register("ToggleHold", "Удержание показаний (HOLD)", _ =>
            {
                state.IsHold = !state.IsHold;
                state.SyncHardware();
            });
            Register("TogglePsu", "БП: Включить / Выключить выход", _ =>
            {
                if (state.IsDischarging) return;
                bool wasOn = state.PsuEnabled;
                state.PsuEnabled = !wasOn;
                if (wasOn && !state.PsuEnabled)
                    state.TriggerFilterDischargeIfNeeded();
                state.SyncHardware();
            });
            Register("AdjustPsuU", "БП: Изменить напряжение Uвых (В)", p =>
            {
                if (float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float delta))
                {
                    state.PsuTargetVoltage = Math.Clamp(state.PsuTargetVoltage + delta, 0f, 60f);
                    state.SyncHardware();
                }
            });
            Register("AdjustPsuI", "БП: Изменить ограничение тока Iогр (А)", p =>
            {
                if (float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float delta))
                {
                    state.PsuTargetCurrent = Math.Clamp(state.PsuTargetCurrent + delta, 0.05f, 10f);
                    state.SyncHardware();
                }
            });
            Register("RelayStartTrip", "Реле: Запуск теста срабатывания", _ =>
            {
                state.RelayTestMode = (byte)(state.RelayTestMode == 1 ? 0 : 1);
                state.SyncHardware();
            });
            Register("CycleSlots", "Переключить набор 4 слотов (φ/P <-> Z/R/X)", _ => state.CycleSlotGroup());
            Register("SelectSlot", "Выбрать слот мультиметра (0..3)", p =>
            {
                if (int.TryParse(p, out int idx) && idx is >= 0 and < 4) { state.SelectedSlotIndex = idx; state.SyncHardware(); }
            });
        }

        public void Register(string id, string description, Action<string?> execute) =>
            _commands[id] = new CommandDescriptor(id, description, execute);

        public void Invoke(string? id, string? param)
        {
            if (!string.IsNullOrWhiteSpace(id) && _commands.TryGetValue(id, out var cmd))
                cmd.Execute(param);
        }
    }
}
