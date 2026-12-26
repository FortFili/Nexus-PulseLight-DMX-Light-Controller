using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Threading;

namespace PulseLight;

// One writer owns the serial port for the whole session.  Software pacing is
// deliberately conservative: FTDI VCP does not expose a wire-level DMX clock.
sealed class DmxOutput : IDisposable
{
    readonly SerialPort port;
    readonly Thread worker;
    readonly object gate = new();
    readonly double periodMs;
    byte[] frame, fallbackFrame, lastSent = new byte[513];
    long leaseStart;
    bool leased;
    bool stopRequested;
    int finalFrames;
    string? error;
    long sent;
    double actualHz, maxGap;
    public string? Error { get { lock (gate) return error; } }
    public bool IsAlive => worker.IsAlive;
    public string Statistics { get { lock (gate) return $"TX {actualHz:0.0} Hz / target {1000 / periodMs:0} Hz · {sent} frame · gap max {maxGap:0} ms"; } }
    double leaseMs=400;
    bool containsShutter;
    byte[]? lastShutter;
    public byte[]? LastShutter { get { lock (gate) return lastShutter==null?null:(byte[])lastShutter.Clone(); } }
    public byte[] LastSent { get { lock (gate) return (byte[])lastSent.Clone(); } }
    public DmxOutput(string name, byte[] initial, int hz = 15)
    {
        Validate(initial);
        if (hz is not (15 or 20 or 25)) throw new ArgumentOutOfRangeException(nameof(hz));
        periodMs = 1000.0 / hz;
        frame = (byte[])initial.Clone();
        fallbackFrame = frame;
        port = new SerialPort(name, 250000, Parity.None, 8, StopBits.Two)
        {
            Handshake = Handshake.None, WriteTimeout = 250, RtsEnable = false, DtrEnable = false
        };
        try { port.Open(); port.DiscardOutBuffer(); }
        catch { port.Dispose(); throw; }
        worker = new Thread(Run) { IsBackground = true, Name = "PulseLight DMX TX", Priority = ThreadPriority.AboveNormal };
        try { worker.Start(); } catch { port.Dispose(); throw; }
    }
    static void Validate(byte[] next)
    {
        if (next.Length != 513 || next[0] != 0) throw new ArgumentException("Frame DMX non valido");
    }
    public void Update(byte[] next, byte[]? fallback = null, bool shutter = false, double maximumLeaseMs = 400)
    {
        Validate(next);
        if (fallback != null) Validate(fallback);
        lock (gate)
        {
            if (stopRequested) return;
            if (!frame.AsSpan().SequenceEqual(next)) frame = (byte[])next.Clone();
            leased = fallback != null;
            containsShutter=shutter&&leased;
            leaseMs=double.IsFinite(maximumLeaseMs)?Math.Clamp(maximumLeaseMs,0,400):0;
            fallbackFrame = fallback == null ? frame : (byte[])fallback.Clone();
            leaseStart = Stopwatch.GetTimestamp();
        }
    }
    static double Elapsed(long start) => Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    static void WaitFrom(long start, double ms)
    {
        while (true)
        {
            var remaining = ms - Elapsed(start);
            if (remaining <= 0) return;
            if (remaining > 3) Thread.Sleep(1);
            else Thread.SpinWait(40);
        }
    }
    void Send(byte[] data)
    {
        // BREAK and mark-after-break are kept separate from the serial bytes.
        // Never start a new BREAK while a previous payload is still queued.
        port.BreakState = true;
        WaitFrom(Stopwatch.GetTimestamp(), 1.0);
        port.BreakState = false;
        WaitFrom(Stopwatch.GetTimestamp(), 0.5);
        var start = Stopwatch.GetTimestamp();
        port.Write(data, 0, data.Length);
        while (port.BytesToWrite > 0)
        {
            if (Elapsed(start) > 250) throw new IOException("Timeout svuotamento coda TX FTDI");
            Thread.Sleep(1);
        }
        // FTDI may report an empty driver queue before the UART has finished.
        // 513 slots * 11 bits / 250000 = 22.572 ms; keep a full extra wire window.
        WaitFrom(Stopwatch.GetTimestamp(), 24.0);
    }
    void Run()
    {
        long previous = 0;
        try
        {
            while (true)
            {
                byte[] data;
                bool final, sentShutter;
                lock (gate)
                {
                    if (stopRequested && finalFrames <= 0) break;
                    data = leased && Elapsed(leaseStart) >= leaseMs ? fallbackFrame : frame;
                    sentShutter = leased && containsShutter && ReferenceEquals(data,frame);
                    final = stopRequested;
                }
                long start = Stopwatch.GetTimestamp();
                Send(data);
                lock (gate)
                {
                    lastSent = data;
                    if(sentShutter)lastShutter=data;
                    sent++;
                    if (previous != 0)
                    {
                        var gap = Stopwatch.GetElapsedTime(previous, start).TotalMilliseconds;
                        maxGap = Math.Max(maxGap, gap);
                        actualHz = actualHz == 0 ? 1000 / Math.Max(1, gap) : .85 * actualHz + .15 * 1000 / Math.Max(1, gap);
                    }
                    if (final) finalFrames--;
                }
                previous = start;
                // No catch-up bursts after a slow USB transaction.
                WaitFrom(start, periodMs);
            }
        }
        catch (Exception e) { lock (gate) error = e.Message; }
        finally
        {
            try { port.BreakState = false; } catch { }
            try { port.Dispose(); } catch (Exception e) { lock (gate) error ??= e.Message; }
        }
    }
    public bool Stop(byte[] darkFrame)
    {
        Validate(darkFrame);
        lock (gate) { frame = (byte[])darkFrame.Clone(); leased = false; stopRequested = true; finalFrames = 3; }
        return worker.Join(1500) && Error == null;
    }
    public void Dispose()
    {
        lock (gate) { if (!stopRequested) { stopRequested = true; finalFrames = 0; } }
        worker.Join(1500);
    }
}
