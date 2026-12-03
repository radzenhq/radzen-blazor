using System;
using System.Diagnostics;

namespace Radzen.Blazor.Tests
{
    static class Timing
    {
        public static long Fastest(Action action, long limitMilliseconds, int attempts = 3)
        {
            var fastest = long.MaxValue;

            for (var attempt = 0; attempt < attempts && fastest >= limitMilliseconds; attempt++)
            {
                var stopwatch = Stopwatch.StartNew();
                action();
                fastest = Math.Min(fastest, stopwatch.ElapsedMilliseconds);
            }

            return fastest;
        }
    }
}
