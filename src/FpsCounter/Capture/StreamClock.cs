using System.Diagnostics;

namespace FpsCounter.Capture;

/// <summary>
/// Relogio na escala de TimeStampRelativeMSec: o maior timestamp de evento ja visto, mais folga de
/// relogio de parede so quando o fluxo para. Escrito pela thread ETW, lido pela UI; sem alocacao.
/// </summary>
internal sealed class StreamClock
{
    private const double GraceMs = 1100;

    private long _latestBits;   // bits de double; 0 == 0.0 == "sem eventos"
    private long _arrivalTicks; // Stopwatch.GetTimestamp() da chegada do ultimo evento
    private int _hasEvent;

    public void OnEvent(double eventMs, long arrivalTicks)
    {
        if (Volatile.Read(ref _hasEvent) != 0
            && eventMs <= BitConverter.Int64BitsToDouble(Volatile.Read(ref _latestBits)))
        {
            Volatile.Write(ref _arrivalTicks, arrivalTicks);
            return;
        }
        Volatile.Write(ref _latestBits, BitConverter.DoubleToInt64Bits(eventMs));
        Volatile.Write(ref _arrivalTicks, arrivalTicks);
        Volatile.Write(ref _hasEvent, 1);
    }

    public double Now(long nowTicks)
    {
        if (Volatile.Read(ref _hasEvent) == 0) return 0;
        var latest = BitConverter.Int64BitsToDouble(Volatile.Read(ref _latestBits));
        var arrival = Volatile.Read(ref _arrivalTicks);
        var sinceMs = (nowTicks - arrival) * 1000.0 / Stopwatch.Frequency;
        return latest + Math.Max(0, sinceMs - GraceMs);
    }
}
