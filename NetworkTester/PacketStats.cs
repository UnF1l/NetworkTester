using System.Collections.Generic;

namespace NetworkTester;

internal sealed class PacketStats
{
    HashSet<long> Seen = [];
    long MaxCounter;
    long Bytes;

    long IntervalCount;
    double IntervalSum;
    double IntervalMin = double.MaxValue;
    double IntervalMax;

    public long Duplicates { get; private set; }
    public long Reordered { get; private set; }
    public long Received => Seen.Count;
    public long Lost => MaxCounter - Seen.Count;

    public void Add(long counter, int length)
    {
        Bytes += length;
        if (!Seen.Add(counter)) { Duplicates++; return; }
        if (counter < MaxCounter) Reordered++;
        else MaxCounter = counter;
    }

    public void AddInterval(double ms)
    {
        IntervalCount++;
        IntervalSum += ms;
        if (ms < IntervalMin) IntervalMin = ms;
        if (ms > IntervalMax) IntervalMax = ms;
    }

    public override string ToString()
    {
        double lossPct = MaxCounter == 0 ? 0 : 100.0 * Lost / MaxCounter;
        string interval = IntervalCount == 0
            ? "—"
            : $"мин {IntervalMin:F1} / ср {IntervalSum / IntervalCount:F1} / макс {IntervalMax:F1} мс";

        return $"Принято: {Received}   Потеряно: {Lost} ({lossPct:F1}%)   Дубликатов: {Duplicates}   " +
               $"Не по порядку: {Reordered}   Байт: {Bytes}\nИнтервал: {interval}";
    }
}
