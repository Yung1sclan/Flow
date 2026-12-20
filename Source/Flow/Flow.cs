using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Desk
{
    static readonly string[] flowTriggers = { "App opens", "App closes", "Daily", "New file", "Low space" };
    static readonly string[] flowActions = { "Show alert", "Open app", "Run SaveVault backup" };
    static readonly string[] flowApps = { "Mixdown", "DropZone", "Universal Converter", "SaveVault", "Relay", "Pinpoint", "Space", "Capture" };
    record FlowRule(int When, string Source, int Then, string Target, bool Enabled)
    {
        public string Trigger => When switch {
            0 => Source + " opens", 1 => Source + " closes", 2 => "Daily at " + Source,
            3 => "New file in " + Source, _ => "System drive below " + Source + " GB"
        };
        public string Outcome => Then switch { 0 => "Alert   ·   " + Target, 1 => "Open " + Target, _ => "Run SaveVault backup" };
    }
    sealed class FlowState
    {
        public bool? Active;
        public HashSet<string> Files;
        public DateTime LastDay;
        public DateTime LastRun;
        public string Error;
        public bool Poll(FlowRule rule, DateTime now)
        {
            switch (rule.When)
            {
                case 0: case 1:
                    var processes = Process.GetProcessesByName(rule.Source);
                    bool open = processes.Length > 0;
                    foreach (var process in processes) process.Dispose();
                    bool trigger = Active.HasValue && Active != open && open == (rule.When == 0);
                    Active = open;
                    return trigger;
                case 2:
                    if (now.ToString("HH:mm", CultureInfo.InvariantCulture) != rule.Source || now.Date == LastDay) return false;
                    LastDay = now.Date;
                    return true;
                case 3:
                    var files = Directory.EnumerateFiles(rule.Source).Take(20001).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (files.Count > 20000) throw new IOException("Choose a folder with at most 20,000 files.");
                    bool added = Files != null && files.Any(file => !Files.Contains(file));
                    Files = files;
                    return added;
                case 4:
                    var disk = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                    bool low = disk.AvailableFreeSpace < long.Parse(rule.Source) * 1_000_000_000L;
                    bool fire = low && Active != true;
                    Active = low;
                    return fire;
                default: throw new InvalidDataException("Unknown trigger.");
            }
        }
    }
    readonly Dictionary<FlowRule, FlowState> flowStates = new();
    List<FlowRule> flowRules = new();
    string flowDirectory;
    string FlowPath => Path.Combine(flowDirectory, "rules.json");
    bool flowPaused, flowPolling, flowClosed, flowInvalid;
    readonly StackPanel flowPage = new();
    readonly TextBlock flowSummary = Label("", 14, soft);
    readonly TextBlock flowTitle = Label("Automations", 28, white, true);
    Button flowPause, flowNew;
    ScrollViewer flowScroll;
    bool flowEditing;
    static void ValidateFlow(FlowRule rule)
    {
        if (rule == null || rule.When is < 0 or > 4 || rule.Then is < 0 or > 2 || rule.Source == null || rule.Target == null)
            throw new InvalidDataException("Invalid rule.");
        if (string.IsNullOrWhiteSpace(rule.Source)) throw new InvalidDataException("Choose a trigger value.");
        if (rule.When < 2 && (rule.Source.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || rule.Source.Length > 255))
            throw new InvalidDataException("Enter the process name without a path.");
        if (rule.When == 2 && !TimeOnly.TryParseExact(rule.Source, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new InvalidDataException("Enter a 24-hour time such as 18:30.");
        if (rule.When == 3 && (!Path.IsPathFullyQualified(rule.Source) || rule.Source.StartsWith(@"\") || rule.Source.StartsWith("/")))
            throw new InvalidDataException("Choose a local folder.");
        if (rule.When == 4 && (!int.TryParse(rule.Source, out int gb) || gb <= 0))
            throw new InvalidDataException("Enter a positive whole number of GB.");
        if (rule.Then == 0 && string.IsNullOrWhiteSpace(rule.Target)) throw new InvalidDataException("Enter an alert message.");
        if (rule.Then == 1 && !flowApps.Contains(rule.Target)) throw new InvalidDataException("Choose an app from the list.");
    }
    static List<FlowRule> ReadFlow(string path)
    {
        if (!File.Exists(path)) return new();
        var rules = JsonSerializer.Deserialize<List<FlowRule>>(File.ReadAllText(path)) ?? throw new InvalidDataException();
        foreach (var rule in rules) ValidateFlow(rule);
        return rules;
    }
    void StoreFlow(List<FlowRule> rules)
    {
        foreach (var rule in rules) ValidateFlow(rule);
        if (rules.Select(r => r with { Enabled = true }).Distinct().Count() != rules.Count)
            throw new InvalidDataException("That rule is already in your list.");
        Directory.CreateDirectory(flowDirectory);
        var temp = FlowPath + "." + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp, JsonSerializer.Serialize(rules));
            File.Move(temp, FlowPath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        flowRules = rules;
        foreach (var removed in flowStates.Keys.Where(k => !rules.Contains(k)).ToArray()) flowStates.Remove(removed);
    }
    void FlowStatus(string text, Brush color = null)
    {
        status.Text = text;
        status.ToolTip = text;
        status.Foreground = color ?? soft;
    }
    void FlowExecute(FlowRule rule)
    {
        ValidateFlow(rule);
        if (rule.Then == 0)
        {
            var message = Label(rule.Target, 16, white);
            message.TextWrapping = TextWrapping.Wrap;
            var popup = new Window { Title = "Flow", Width = 360, SizeToContent = SizeToContent.Height,
                MaxHeight = 210, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = true,
                ShowActivated = false, ShowInTaskbar = false, Background = bg, FontFamily = FontFamily, FontSize = 15 };
            var box = Box(Column(Pair(Label("Flow", 19, lime, true), Btn("Dismiss", popup.Close)), message), 18, lime);
            box.Margin = new Thickness(0);
            popup.Content = box;
            popup.Loaded += (_, _) => {
                popup.Left = SystemParameters.WorkArea.Right - popup.Width - 18;
                popup.Top = SystemParameters.WorkArea.Bottom - popup.ActualHeight - 18;
            };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
            timer.Tick += (_, _) => popup.Close();
            popup.Closed += (_, _) => timer.Stop();
            popup.Show();
            timer.Start();
            return;
        }
        var name = rule.Then == 2 ? "SaveVault" : rule.Target;
        var path = SuiteApp(name);
        if (!File.Exists(path)) throw new FileNotFoundException(name + " is missing from the Apps folder.");
        var start = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) };
        if (rule.Then == 2)
        {
            WatchFlowBackup(start);
            return;
        }
        using var process = Process.Start(start);
    }
    async void WatchFlowBackup(ProcessStartInfo start)
    {
        try {
            start.ArgumentList.Add("--backup");
            using var process = Process.Start(start);
            await process.WaitForExitAsync();
            var file = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Interrupted", "SaveVault"), "last-run.txt");
            if (!flowClosed) FlowStatus("SaveVault   ·   " + (File.Exists(file) ? File.ReadAllText(file) : "No report available"),
                process.ExitCode == 0 ? lime : red);
        }
        catch (Exception ex) { FlowStatus(ex.Message, red); }
    }
    async Task PollFlow(Action<FlowRule> execute)
    {
        if (flowPaused || flowPolling || flowClosed || flowInvalid) return;
        flowPolling = true;
        try {
            foreach (var rule in flowRules.Where(r => r.Enabled).ToArray())
            {
                if (flowPaused || flowClosed || !flowRules.Contains(rule)) continue;
                if (!flowStates.TryGetValue(rule, out var state)) flowStates[rule] = state = new FlowState();
                bool triggered;
                try {
                    triggered = await Task.Run(() => state.Poll(rule, DateTime.Now));
                    if (flowPaused || flowClosed || !flowStates.TryGetValue(rule, out var active) || active != state) continue;
                    if (state.Error != null) { state.Error = null; if (!flowEditing) DrawFlow(); }
                }
                catch (Exception ex) {
                    if (state.Error != ex.Message) {
                        state.Error = ex.Message;
                        if (!flowEditing) DrawFlow();
                        FlowStatus(ex.Message, red);
                    }
                    continue;
                }
                // Coalesce bursts and avoid opening repeated windows on noisy folders.
                if (!triggered || DateTime.UtcNow - state.LastRun < TimeSpan.FromSeconds(15)) continue;
                state.LastRun = DateTime.UtcNow;
                try {
                    execute(rule);
                    FlowStatus($"{DateTime.Now:t}   ·   {rule.Outcome}", lime);
                }
                catch (Exception ex) { FlowStatus(ex.Message, red); }
            }
        }
        finally { flowPolling = false; }
    }
}
