using System.Diagnostics;

namespace RaikeRecoil;

/// <summary>
/// Background loop: while enabled and the fire button is held, nudges the cursor down
/// (and sideways) by a fixed amount every interval. Fractional values accumulate,
/// so 0.5 px per tick works. Also watches the toggle hotkey.
/// </summary>
public sealed class RecoilEngine : IDisposable
{
    private readonly Thread _thread;
    private readonly uint _pid = (uint)Environment.ProcessId;
    private volatile bool _running = true;

    public volatile bool Enabled;
    public volatile bool RequireRmb;
    public volatile bool HotkeyPaused;
    /// <summary>When on, pull only while one of the game processes is the foreground window.</summary>
    public volatile bool OnlyInGames;
    /// <summary>True when the foreground window belongs to a known game process (last loop pass).</summary>
    public volatile bool InGame;
    public bool Allowed => !OnlyInGames || InGame;

    // Process IDs of running games. Replaced wholesale, never mutated, so the loop can read it lock-free.
    private volatile HashSet<uint> _gamePids = [];

    public void SetGamePids(HashSet<uint> pids) => _gamePids = pids;

    public void AddGamePid(uint pid)
    {
        var cur = _gamePids;
        if (cur.Contains(pid)) return;
        _gamePids = new HashSet<uint>(cur) { pid };
    }
    public volatile int ToggleVk = 0x75;

    private double _pull = 3, _horizontal;
    private int _intervalMs = 8, _delayMs;
    private readonly object _gate = new();

    /// <summary>Raised on the engine thread when the hotkey is pressed.</summary>
    public event Action? ToggleRequested;
    /// <summary>Raised on the engine thread when pulling starts or stops.</summary>
    public event Action<bool>? PullingChanged;

    public RecoilEngine()
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = "recoil", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Apply(double pull, double horizontal, int intervalMs, int delayMs)
    {
        lock (_gate)
        {
            _pull = pull;
            _horizontal = horizontal;
            _intervalMs = Math.Max(1, intervalMs);
            _delayMs = Math.Max(0, delayMs);
        }
    }

    private void Loop()
    {
        Native.timeBeginPeriod(1);
        try
        {
            var clock = Stopwatch.StartNew();
            double accX = 0, accY = 0, nextTick = 0;
            bool holding = false, pulling = false, hotkeyWasDown = false;

            // Diagnostics: RAIKE_BENCH=<file> logs how many loop passes run per second.
            string? bench = Environment.GetEnvironmentVariable("RAIKE_BENCH");
            long loops = 0;
            double benchMark = 0;
            uint benchFg = 0;
            bool benchAllowed = Allowed;
            void Log(string line) { try { System.IO.File.AppendAllText(bench!, line + "\n"); } catch { } }

            while (_running)
            {
                if (bench is not null)
                {
                    loops++;
                    double t = clock.Elapsed.TotalMilliseconds;
                    if (t - benchMark >= 2000)
                    {
                        Log($"{t:0}ms loops/s={loops * 1000 / (t - benchMark):0}");
                        loops = 0;
                        benchMark = t;
                    }
                    uint fgNow = Native.ForegroundProcessId();
                    if (fgNow != benchFg) { Log($"{t:0}ms foreground pid {fgNow}"); benchFg = fgNow; }
                    bool allowedNow = !OnlyInGames || _gamePids.Contains(fgNow);
                    if (allowedNow != benchAllowed) { Log($"{t:0}ms allowed={allowedNow}"); benchAllowed = allowedNow; }
                }

                // Hotkey, edge-triggered.
                int vk = ToggleVk;
                bool hk = vk != 0 && Native.IsDown(vk);
                if (hk && !hotkeyWasDown && !HotkeyPaused) ToggleRequested?.Invoke();
                hotkeyWasDown = hk;

                // Checked every pass so switching into a game is picked up within a couple of ms.
                uint fg = Native.ForegroundProcessId();
                bool inGame = _gamePids.Contains(fg);
                InGame = inGame;
                bool allowed = !OnlyInGames || inGame;

                bool want = Enabled && allowed
                    && fg != _pid // never drag our own sliders
                    && Native.IsDown(Native.VK_LBUTTON)
                    && (!RequireRmb || Native.IsDown(Native.VK_RBUTTON));

                double now = clock.Elapsed.TotalMilliseconds;
                double pull, horiz;
                int interval, delay;
                lock (_gate) { pull = _pull; horiz = _horizontal; interval = _intervalMs; delay = _delayMs; }

                if (want)
                {
                    if (!holding)
                    {
                        holding = true;
                        accX = accY = 0;
                        nextTick = now + delay;
                    }
                    if (now >= nextTick)
                    {
                        accX += horiz;
                        accY += pull;
                        int dx = (int)accX, dy = (int)accY;
                        accX -= dx;
                        accY -= dy;
                        if (dx != 0 || dy != 0) Native.MoveRelative(dx, dy);
                        nextTick += interval;
                        if (nextTick < now) nextTick = now + interval;
                        if (!pulling) { pulling = true; PullingChanged?.Invoke(true); }
                    }
                }
                else
                {
                    holding = false;
                    if (pulling) { pulling = false; PullingChanged?.Invoke(false); }
                }

                Thread.Sleep(1);
            }
        }
        finally
        {
            Native.timeEndPeriod(1);
        }
    }

    public void Dispose()
    {
        _running = false;
        _thread.Join(200);
    }
}
