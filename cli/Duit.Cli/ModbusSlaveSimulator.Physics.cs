using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

public sealed partial class ModbusSlaveSimulator
{
    private bool _vahActive;

    private async Task PhysicsLoop(CancellationToken ct)
    {
        int addrU = GetAddr("Voltage", 0x1000), addrI = GetAddr("Current", 0x1002);
        int addrPhi = GetAddr("PhaseAngle", 0x1004), addrFreq = GetAddr("Frequency", 0x1006);
        int addrTime = GetAddr("RelayTimeMs", 0x1008), addrTripV = GetAddr("TripValue", 0x100A);
        int addrResetV = GetAddr("ResetValue", 0x100C), addrKneeU = GetAddr("VahKneeVoltage", 0x100E);
        int addrKneeI = GetAddr("VahKneeCurrent", 0x1010), addrUSet = GetAddr("PsuVoltageSet", 0x2000);
        int addrILim = GetAddr("PsuCurrentLimit", 0x2002), addrRampEnd = GetAddr("RampEnd", 0x2004);
        int addrRampStep = GetAddr("RampStep", 0x2006), addrPsuEn = GetAddr("PsuEnabled", 0x0001);
        int addrRampEn = GetAddr("RampEnable", 0x0005), addrVahEn = GetAddr("VahEnable", 0x0006);
        int addrContact = GetAddr("RelayContactState", 0x0101);

        while (!ct.IsCancellationRequested)
        {
            _phase += 0.12;
            bool rampEn = _coils.GetValueOrDefault(addrRampEn);
            bool vahEn = _coils.GetValueOrDefault(addrVahEn);

            if (vahEn && !_vahActive)
            {
                _vahActive = true;
                _coils[addrPsuEn] = true;
                SetFloat(_holding, addrUSet, 0f);
                SetFloat(_input, addrKneeU, 0f);
                SetFloat(_input, addrKneeI, 0f);
                _rampAccumMs = 0;
                Console.WriteLine("[VAH] Старт снятия ВАХ ТТ...");
            }
            else if (!vahEn && _vahActive)
            {
                _vahActive = false;
            }

            if (rampEn && _rampStage == 0)
            {
                _coils[addrPsuEn] = true;
                SetFloat(_holding, addrUSet, 0f);
                SetFloat(_input, addrTripV, 0f);
                SetFloat(_input, addrResetV, 0f);
                _rampAccumMs = 0;
                _rampStage = 1;
                Console.WriteLine("[RAMP] Старт поиска срабатывания (вверх)...");
            }
            else if (!rampEn && _rampStage != 0) _rampStage = 0;

            bool enabled = _coils.GetValueOrDefault(addrPsuEn);
            if (!enabled)
            {
                _rampStage = 0; _vahActive = false;
                _coils[addrRampEn] = false; _coils[addrVahEn] = false;
                _tripLatched = false;
                SetFloat(_input, addrU, 0f); SetFloat(_input, addrI, 0f); SetFloat(_input, addrPhi, 0f);
                _discrete[addrContact] = false;
                try { await Task.Delay(50, ct); } catch { break; }
                continue;
            }

            float uSet = GetFloat(_holding, addrUSet);
            if (_rampStage != 0 || _vahActive)
            {
                _rampAccumMs += 50;
                if (_rampAccumMs >= 130)
                {
                    _rampAccumMs = 0;
                    float step = Math.Max(0.2f, GetFloat(_holding, addrRampStep));
                    float endU = Math.Max(5.0f, GetFloat(_holding, addrRampEnd));
                    if (_vahActive)
                    {
                        uSet += step * 1.5f;
                        if (uSet >= 28.0f)
                        {
                            SetFloat(_input, addrKneeU, 18.2f);
                            SetFloat(_input, addrKneeI, 0.21f);
                            Console.WriteLine("[VAH] Снятие ВАХ завершено: Uпер = 18.2 В, Iпер = 0.210 А");
                            _vahActive = false; _coils[addrVahEn] = false; _coils[addrPsuEn] = false; uSet = 0;
                        }
                    }
                    else if (_rampStage == 1)
                    {
                        uSet += step;
                        if (uSet >= endU) { uSet = 0; _rampStage = 0; _coils[addrRampEn] = false; _coils[addrPsuEn] = false; }
                    }
                    else if (_rampStage == 2)
                    {
                        uSet = Math.Max(0f, uSet - step);
                        if (uSet <= 0f) { _rampStage = 0; _coils[addrRampEn] = false; _coils[addrPsuEn] = false; }
                    }
                    SetFloat(_holding, addrUSet, uSet);
                }
            }

            float iOut, uOut;
            if (_vahActive)
            {
                // Нелинейная кривая намагничивания ТТ (насыщение после 18 В)
                uOut = uSet;
                double ratio = uOut / 18.2;
                iOut = (float)(uOut / 110.0 + 0.16 * Math.Pow(ratio, 5.2));
            }
            else
            {
                float iLim = GetFloat(_holding, addrILim);
                float iRaw = (float)Math.Max(0, (uSet / _loadOhm) + 0.02 * Math.Cos(_phase));
                iOut = (iLim > 0.01f && iRaw > iLim) ? iLim : iRaw;
                uOut = (float)(iOut * _loadOhm + 0.05 * Math.Sin(_phase));
            }

            bool tripped = !_vahActive && (_forcedTrip || iOut >= _tripThresholdA);
            if (!_tripLatched && tripped)
            {
                _tripLatched = true;
                SetFloat(_input, addrTime, _simTripTimeMs);
                if (_rampStage == 1) { SetFloat(_input, addrTripV, iOut); _rampStage = 2; Console.WriteLine($"[RAMP] Срабатывание: Iсраб = {iOut:F3} А -> поиск возврата..."); }
            }
            else if (_tripLatched && iOut < _tripThresholdA * 0.90f && !_forcedTrip)
            {
                _tripLatched = false;
                if (_rampStage == 2)
                {
                    SetFloat(_input, addrResetV, iOut);
                    float iTrip = GetFloat(_input, addrTripV);
                    Console.WriteLine($"[RAMP] Возврат: Iвозвр = {iOut:F3} А | Kв = {(iTrip > 0 ? iOut / iTrip : 0):F3} -> СТОП.");
                    _rampStage = 0; _coils[addrRampEn] = false; _coils[addrPsuEn] = false;
                }
            }

            SetFloat(_input, addrU, uOut);
            SetFloat(_input, addrI, iOut);
            SetFloat(_input, addrPhi, (float)(-28.5 + 0.8 * Math.Sin(_phase * 0.5)));
            SetFloat(_input, addrFreq, (float)(50.0 + 0.02 * Math.Cos(_phase)));
            _discrete[addrContact] = _tripLatched;

            try { await Task.Delay(50, ct); } catch { break; }
        }
    }
}
