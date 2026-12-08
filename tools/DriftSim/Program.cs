using DualWave.Core.Sync;

var controller = new DriftController(40); var fillMs = 40.0; var random = new Random(731); var min = double.MaxValue; var max = double.MinValue; var underruns = 0; var resyncs = 0;
for (var tick = 0; tick < 180_000; tick++)
{
    fillMs += (300 / 1_000_000.0 - controller.Adjustment) * 20;
    fillMs += (random.NextDouble() * 16 - 8) * .02;
    if (fillMs <= 0) underruns++;
    min = Math.Min(min, fillMs); max = Math.Max(max, fillMs);
    controller.Update(fillMs);
    if (controller.NeedsResync) { resyncs++; fillMs = 40; controller.Reset(); }
}
Console.WriteLine($"1 simulated hour at +300 ppm: FIFO {fillMs:F2} ms, observed range {min:F2}–{max:F2} ms, underruns {underruns}, resyncs {resyncs}");
return underruns == 0 && resyncs == 0 && Math.Abs(fillMs - 40) <= 3 ? 0 : 1;
