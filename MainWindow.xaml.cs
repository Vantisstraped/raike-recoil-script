using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace RaikeRecoil;

public partial class MainWindow : Window
{
    private readonly Settings _s = Settings.Load();
    private readonly RecoilEngine _engine = new();
    private readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly uint _ownPid = (uint)Environment.ProcessId;
    private readonly Dictionary<uint, string> _procNames = [];
    private readonly Dictionary<string, (RadioButton Row, TextBlock Running)> _gameRows = [];

    private bool _loading = true;
    private bool _binding;
    private bool _pulling;
    private string? _detectedGame;   // listed game currently in front
    private string? _lastApp;        // last unlisted app in front, offered on the Games page
    private ReleaseInfo? _release;
    private bool _updating;
    private int _watchTicks;

    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SearchApp", "LockApp",
        "ApplicationFrameHost", "TextInputHost", "Taskmgr", "SystemSettings", "WindowsTerminal", "powershell",
        "pwsh", "cmd", "conhost", "chrome", "msedge", "firefox", "opera", "brave", "Discord", "Spotify", "steam",
        "steamwebhelper", "EpicGamesLauncher", "Battle.net", "Code", "devenv", "claude", "Claude", "obs64",
        "NVIDIA Overlay", "notepad", "RaikeRecoil",
    };

    private static readonly Brush Off = Frozen(0x6E, 0x6E, 0x76);
    private static readonly Brush Armed = Frozen(0xFF, 0x2A, 0x31);
    private static readonly Brush Pulling = Frozen(0xFF, 0xFF, 0xFF);

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    private static string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    public MainWindow()
    {
        Updater.CleanupOld();
        InitializeComponent();

        _engine.ToggleRequested += () => Dispatcher.BeginInvoke(() => MainSwitch.IsChecked = MainSwitch.IsChecked != true);
        _engine.PullingChanged += p => Dispatcher.BeginInvoke(() => { _pulling = p; UpdateStatus(); });

        RmbSwitch.IsChecked = _s.RequireRmb;
        VertSwitch.IsChecked = _s.VerticalOn;
        HorizSwitch.IsChecked = _s.HorizontalOn;
        BeepSwitch.IsChecked = _s.Beep;
        TopSwitch.IsChecked = _s.TopMost;
        OnlyGamesSwitch.IsChecked = _s.OnlyInGames;
        AutoSwitchSwitch.IsChecked = _s.AutoSwitch;
        Topmost = _s.TopMost;
        _engine.RequireRmb = _s.RequireRmb;
        _engine.ToggleVk = _s.ToggleVk;
        _engine.OnlyInGames = _s.OnlyInGames;
        RescanGames();
        SettingsPath.Text = Settings.FilePath;
        AboutVersion.Text = $"Version {Updater.CurrentText}";

        BuildGameList();
        ShowSelectedGame();
        UpdateKeyLabels();
        _loading = false;
        UpdateStatus();

        PreviewKeyDown += OnPreviewKeyDown;
        PreviewMouseDown += OnPreviewMouseDown;
        Closing += (_, _) => { _watch.Stop(); _s.Save(); _engine.Dispose(); };

        _watch.Tick += (_, _) => WatchForeground();
        _watch.Start();
        Loaded += async (_, _) => { await Task.Delay(1500); await CheckForUpdates(quiet: true); };
    }

    // ---------- navigation ----------

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageHome is null) return; // during InitializeComponent
        static Visibility V(RadioButton b) => b.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageHome.Visibility = V(NavHome);
        PageGames.Visibility = V(NavGames);
        PageSettings.Visibility = V(NavSettings);
        PageProfiles.Visibility = V(NavProfiles);
        PageAbout.Visibility = V(NavAbout);
    }

    // ---------- games ----------

    private void BuildGameList()
    {
        GameList.Children.Clear();
        _gameRows.Clear();
        foreach (var g in _s.Games)
        {
            var title = new TextBlock { Text = g.Name, Style = (Style)FindResource("H2") };
            var running = new TextBlock
            {
                Text = "In game",
                Margin = new Thickness(10, 1, 0, 0),
                FontFamily = (FontFamily)FindResource("UI"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("RedBright"),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
            };
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(title);
            line.Children.Add(running);

            var desc = new TextBlock
            {
                Text = g.IsAnyApp ? "Any app. Used when no listed game is open." : string.Join(", ", g.Processes.Select(p => p + ".exe")),
                Style = (Style)FindResource("Desc"),
                Margin = new Thickness(0, 1, 110, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
            };
            var content = new StackPanel();
            content.Children.Add(line);
            content.Children.Add(desc);

            var row = new RadioButton { Style = (Style)FindResource("GameRow"), Tag = g.Name, Content = content };
            row.Checked += GameRow_Checked;
            GameList.Children.Add(row);
            _gameRows[g.Name] = (row, running);
        }
    }

    private void GameRow_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name } && name != _s.SelectedGame) SelectGame(name);
    }

    private void SelectGame(string name)
    {
        _s.SelectedGame = name;
        ShowSelectedGame();
        UpdateStatus();
        if (!_loading) _s.Save();
    }

    /// <summary>Points every page at the selected game's profiles.</summary>
    private void ShowSelectedGame()
    {
        var was = _loading;
        _loading = true;
        var game = _s.Selected;
        if (_gameRows.TryGetValue(game.Name, out var r)) r.Row.IsChecked = true;
        ((RadioButton)FindName($"Profile{game.Slot}")).IsChecked = true;
        GameBadge.Text = game.Name;
        ProfilesDesc.Text = $"Profiles for {game.Name}. Changes on Home and Settings save to the active one.";
        _loading = was;
        LoadProfile();
    }

    private void WatchForeground()
    {
        uint pid = Native.ForegroundProcessId();
        if (pid == 0 || pid == _ownPid) return; // keep the last state while our window is in front

        if (!_procNames.TryGetValue(pid, out var proc))
        {
            try { proc = Process.GetProcessById((int)pid).ProcessName; }
            catch { proc = ""; }
            if (_procNames.Count > 256) _procNames.Clear();
            _procNames[pid] = proc;
        }

        var game = _s.Games.FirstOrDefault(g => !g.IsAnyApp && g.Matches(proc));
        string? detected = game?.Name;

        if (game is null && proc.Length > 0 && !NotGames.Contains(proc) && _lastApp != proc)
        {
            _lastApp = proc;
            UpdateAddGameRow();
        }

        if (game is not null) _engine.AddGamePid(pid);
        if (++_watchTicks % 8 == 0) RescanGames();

        if (detected != _detectedGame)
        {
            if (_detectedGame is not null && _gameRows.TryGetValue(_detectedGame, out var oldRow))
                oldRow.Running.Visibility = Visibility.Collapsed;
            if (detected is not null && _gameRows.TryGetValue(detected, out var newRow))
                newRow.Running.Visibility = Visibility.Visible;
            _detectedGame = detected;
        }

        if (game is not null && _s.AutoSwitch && game.Name != _s.SelectedGame) SelectGame(game.Name);
        UpdateStatus();
    }

    /// <summary>
    /// Finds the process IDs of every running listed game, off the UI thread. The engine checks the
    /// foreground window against this set on every loop pass, so switching into a game is instant.
    /// </summary>
    private void RescanGames()
    {
        var names = _s.Games.SelectMany(g => g.Processes).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Task.Run(() =>
        {
            var pids = new HashSet<uint>();
            foreach (var p in Process.GetProcesses())
            {
                try { if (names.Contains(p.ProcessName)) pids.Add((uint)p.Id); }
                catch { /* process exited mid-scan */ }
                finally { p.Dispose(); }
            }
            _engine.SetGamePids(pids);
        });
    }

    private void UpdateAddGameRow()
    {
        bool show = _lastApp is not null && !_s.Games.Any(g => g.Matches(_lastApp));
        AddGameRow.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show) return;
        AddGameNote.Text = $"Game not listed? The last app you used was {_lastApp}.exe.";
        AddGameButton.Content = $"Add {_lastApp}";
    }

    private void AddGame_Click(object sender, RoutedEventArgs e)
    {
        if (_lastApp is null || _s.Games.Any(g => g.Matches(_lastApp))) return;
        var name = _s.Games.Any(g => g.Name == _lastApp) ? _lastApp + ".exe" : _lastApp;
        _s.Games.Add(new Game { Name = name, Processes = [_lastApp], Custom = true, Profiles = Presets.Generic() });
        BuildGameList();
        SelectGame(name);
        UpdateAddGameRow();
        RescanGames();
    }

    // ---------- profile / sliders ----------

    private void PushToEngine()
    {
        var p = _s.Current;
        _engine.Apply(_s.VerticalOn ? p.Pull : 0, _s.HorizontalOn ? p.Horizontal : 0, p.IntervalMs, p.DelayMs);
    }

    private void LoadProfile()
    {
        var was = _loading;
        _loading = true;
        var p = _s.Current;
        PullSlider.Value = p.Pull;
        HorizSlider.Value = p.Horizontal;
        IntervalSlider.Value = p.IntervalMs;
        DelaySlider.Value = p.DelayMs;
        _loading = was;
        PushToEngine();
        UpdateValueLabels();
    }

    private void Profile_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || PullSlider is null || _s.Games.Count == 0) return;
        _s.Selected.Slot = int.Parse(tag, CultureInfo.InvariantCulture);
        LoadProfile();
        UpdateStatus();
        if (!_loading) _s.Save();
    }

    private void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || DelaySlider is null) return;
        var p = _s.Current;
        p.Pull = Math.Round(PullSlider.Value, 1);
        p.Horizontal = Math.Round(HorizSlider.Value, 1);
        p.IntervalMs = (int)IntervalSlider.Value;
        p.DelayMs = (int)DelaySlider.Value;
        PushToEngine();
        UpdateValueLabels();
        UpdateStatus();
    }

    private void UpdateValueLabels()
    {
        var p = _s.Current;
        PullValue.Text = $"{F1(p.Pull)} px";
        HorizValue.Text = p.Horizontal switch
        {
            0 => "0.0 px",
            > 0 => $"+{F1(p.Horizontal)} px",
            _ => $"{F1(p.Horizontal)} px",
        };
        IntervalValue.Text = $"{p.IntervalMs} ms";
        DelayValue.Text = $"{p.DelayMs} ms";

        var profiles = _s.Selected.Profiles;
        for (int i = 0; i < profiles.Length; i++)
        {
            var q = profiles[i];
            var side = q.Horizontal == 0 ? "no side pull" : $"{F1(Math.Abs(q.Horizontal))} px {(q.Horizontal > 0 ? "right" : "left")}";
            ((TextBlock)FindName($"ProfileName{i}")).Text = q.Name;
            ((TextBlock)FindName($"ProfileSummary{i}")).Text =
                $"{F1(q.Pull)} px down · {side} · every {q.IntervalMs} ms · {q.DelayMs} ms delay";
        }
    }

    // ---------- main toggle ----------

    private void MainSwitch_Changed(object sender, RoutedEventArgs e)
    {
        bool on = MainSwitch.IsChecked == true;
        _engine.Enabled = on;
        if (!on) _pulling = false;
        UpdateStatus();
        if (_s.Beep && !_loading)
            Task.Run(() => { try { Console.Beep(on ? 880 : 440, 70); } catch { } });
    }

    private void UpdateStatus()
    {
        if (StatusValue is null) return;
        bool on = MainSwitch.IsChecked == true;
        bool waiting = on && _s.OnlyInGames && _detectedGame is null;

        if (!on) Set(Off, "Off");
        else if (waiting) Set(Off, "Waiting for game");
        else if (_pulling) Set(Pulling, "Pulling");
        else Set(Armed, "Ready");

        var p = _s.Current;
        GameBadge.Text = $"{_s.Selected.Name} · {p.Name}";

        var key = _s.ToggleVk == 0 ? "" : $" Press {KeyName(_s.ToggleVk)} to toggle.";
        HomeHint.Text = !on ? "Pulls your aim down while you hold fire." + key
            : waiting ? "Waiting for a game from the Games list." + key
            : (_s.RequireRmb ? "Hold right and left mouse to pull." : "Hold left mouse in game to pull.") + key;

        void Set(Brush b, string text)
        {
            StatusDot.Fill = b;
            StatusValue.Foreground = b;
            StatusValue.Text = text;
        }
    }

    // ---------- switches ----------

    private void Option_Click(object sender, RoutedEventArgs e)
    {
        _s.RequireRmb = RmbSwitch.IsChecked == true;
        _s.VerticalOn = VertSwitch.IsChecked == true;
        _s.HorizontalOn = HorizSwitch.IsChecked == true;
        _s.Beep = BeepSwitch.IsChecked == true;
        _s.TopMost = TopSwitch.IsChecked == true;
        _s.OnlyInGames = OnlyGamesSwitch.IsChecked == true;
        _s.AutoSwitch = AutoSwitchSwitch.IsChecked == true;
        _engine.RequireRmb = _s.RequireRmb;
        _engine.OnlyInGames = _s.OnlyInGames;
        Topmost = _s.TopMost;
        PushToEngine();
        UpdateStatus();
        _s.Save();
    }

    // ---------- updates ----------

    private async Task CheckForUpdates(bool quiet)
    {
        if (_updating) return;
        AboutUpdateButton.IsEnabled = false;
        if (!quiet) UpdateStatus_("Checking GitHub…");
        try
        {
            _release = await Updater.CheckAsync();
            if (_release is null)
            {
                UpdateStatus_($"You're on the latest version (v{Updater.CurrentText}).");
                AboutUpdateButton.Content = "Check again";
                SideUpdateButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                var v = $"v{_release.Version.Major}.{_release.Version.Minor}.{_release.Version.Build}";
                UpdateStatus_($"{v} is available. You have v{Updater.CurrentText}.");
                AboutUpdateButton.Content = "Update now";
                SideUpdateButton.Content = $"Update to {v}";
                SideUpdateButton.Visibility = Visibility.Visible;
            }
        }
        catch
        {
            if (!quiet) UpdateStatus_("Couldn't reach GitHub. Check your connection and try again.");
        }
        finally
        {
            AboutUpdateButton.IsEnabled = true;
        }
    }

    private void UpdateStatus_(string text) => UpdateStatusText.Text = text;

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        if (_release is null)
        {
            await CheckForUpdates(quiet: false);
            return;
        }

        _updating = true;
        AboutUpdateButton.IsEnabled = SideUpdateButton.IsEnabled = false;
        var progress = new Progress<int>(pct =>
        {
            SideUpdateButton.Content = $"Downloading {pct}%";
            UpdateStatus_($"Downloading update… {pct}%");
        });
        try
        {
            await Updater.InstallAsync(_release, progress);
            UpdateStatus_("Restarting…");
            MainSwitch.IsChecked = false;
            _s.Save();
            Updater.Restart();
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            _updating = false;
            AboutUpdateButton.IsEnabled = SideUpdateButton.IsEnabled = true;
            SideUpdateButton.Content = "Retry update";
            UpdateStatus_($"Update failed ({ex.Message}). You can also download it from the Releases page.");
        }
    }

    // ---------- hotkey binding ----------

    private void Bind_Click(object sender, RoutedEventArgs e)
    {
        if (_binding) { EndBind(null); return; }
        _binding = true;
        _engine.HotkeyPaused = true;
        BindText.Text = "Press a key…";
        BindNote.Text = "Esc cancels, Backspace clears.";
        e.Handled = true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_binding) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (key)
        {
            case Key.Escape: EndBind(null); return;
            case Key.Back or Key.Delete: EndBind(0); return;
            case Key.ImeProcessed or Key.None: return;
        }
        EndBind(KeyInterop.VirtualKeyFromKey(key));
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_binding) return;
        int vk = e.ChangedButton switch
        {
            MouseButton.XButton1 => Native.VK_XBUTTON1,
            MouseButton.XButton2 => Native.VK_XBUTTON2,
            MouseButton.Middle => 0x04,
            _ => -1,
        };
        if (vk < 0) return; // left click goes to the button, which cancels
        e.Handled = true;
        EndBind(vk);
    }

    private void EndBind(int? vk)
    {
        _binding = false;
        if (vk is int v)
        {
            _s.ToggleVk = v;
            _engine.ToggleVk = v;
            _s.Save();
        }
        BindNote.Text = "Click, then press a key or side mouse button.";
        UpdateKeyLabels();
        UpdateStatus();
        // Let the key that was just bound be released before the engine watches it again.
        Task.Delay(250).ContinueWith(_ => _engine.HotkeyPaused = false);
    }

    private void UpdateKeyLabels() => BindText.Text = KeyName(_s.ToggleVk);

    private static string KeyName(int vk) => vk switch
    {
        0 => "None",
        0x04 => "Mouse 3",
        0x05 => "Mouse 4",
        0x06 => "Mouse 5",
        _ => KeyInterop.KeyFromVirtualKey(vk) switch
        {
            >= Key.D0 and <= Key.D9 and var k => ((int)(k - Key.D0)).ToString(CultureInfo.InvariantCulture),
            >= Key.NumPad0 and <= Key.NumPad9 and var k => $"Num {(int)(k - Key.NumPad0)}",
            Key.Oem3 => "`",
            Key.Capital => "Caps Lock",
            Key.LeftAlt => "Left Alt",
            Key.RightAlt => "Right Alt",
            Key.LeftCtrl => "Left Ctrl",
            Key.RightCtrl => "Right Ctrl",
            Key.LeftShift => "Left Shift",
            Key.RightShift => "Right Shift",
            Key.Next => "Page Down",
            Key.Prior => "Page Up",
            var k => k.ToString(),
        },
    };

    // ---------- window ----------

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Settings.Dir);
        Process.Start(new ProcessStartInfo("explorer.exe", Settings.Dir) { UseShellExecute = true });
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
