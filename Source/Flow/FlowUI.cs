using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Desk
{
    void Flow()
    {
        flowDirectory = testing ? Path.Combine(Path.GetTempPath(), "Flow-" + Guid.NewGuid().ToString("N"))
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Interrupted", "Flow");
        try { flowRules = ReadFlow(FlowPath); }
        catch (Exception ex) { flowInvalid = true; FlowStatus(ex.Message, red); }
        flowPause = Btn("Pause all", () => {
            flowPaused = !flowPaused;
            flowStates.Clear();
            DrawFlow();
            FlowStatus(flowPaused ? "Paused until you resume or reopen Flow" : "Listening for triggers");
        });
        flowNew = Btn("+  New rule", () => EditFlow(new(0, "", 0, "", true)), true);
        AddTop(Pair(Column(flowTitle, flowSummary), Row(flowPause, flowNew)));
        Bottom(status);
        flowScroll = new ScrollViewer { Content = flowPage, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        body.Children.Add(flowScroll);
        DrawFlow();
        if (flowInvalid || testing) return;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += async (_, _) => await PollFlow(FlowExecute);
        Loaded += async (_, _) => { timer.Start(); await PollFlow(FlowExecute); };
        Closed += (_, _) => { flowClosed = true; timer.Stop(); };
    }
    void DrawFlow()
    {
        flowEditing = false;
        flowTitle.Text = "Automations";
        flowPage.Children.Clear();
        flowNew.Visibility = flowInvalid ? Visibility.Collapsed : Visibility.Visible;
        flowPause.Visibility = flowRules.Any(r => r.Enabled) ? Visibility.Visible : Visibility.Collapsed;
        flowPause.Content = flowPaused ? "Resume" : "Pause all";
        flowSummary.Text = flowPaused ? "All rules paused" : $"{flowRules.Count(r => r.Enabled)} enabled   ·   Runs while Flow is open or minimised";
        if (flowInvalid)
        {
            flowPage.Children.Add(Box(Label("Could not load rules. Your file was left untouched.", 16, red)));
            flowPage.Children.Add(Btn("Open rules folder", () => Open(flowDirectory)));
            return;
        }
        if (status.Text == "") FlowStatus("Checks every 3 seconds   ·   Repeated triggers grouped for 15 seconds");
        foreach (var item in flowRules)
        {
            flowStates.TryGetValue(item, out var state);
            bool enabled = item.Enabled && !flowPaused;
            var title = Label(item.Trigger, 17, white, true); title.ToolTip = item.Trigger;
            var outcome = Label("↳   " + item.Outcome, 15, soft); outcome.ToolTip = item.Outcome;
            var text = Column(title, outcome);
            if (state?.Error != null) {
                var reason = Label(state.Error, 14, red); reason.ToolTip = state.Error; text.Children.Add(reason);
            }
            var toggle = Btn(item.Enabled ? "Disable" : "Enable", () =>
            {
                try {
                    StoreFlow(flowRules.Select(r => r == item ? r with { Enabled = !r.Enabled } : r).ToList());
                    FlowStatus(item.Enabled ? "Rule disabled" : "Rule enabled");
                    DrawFlow();
                } catch (Exception ex) { FlowStatus(ex.Message, red); }
            });
            if (!item.Enabled) toggle.Foreground = lime;
            var dot = Label("●", 15, enabled ? state?.Error == null ? lime : red : soft);
            dot.Margin = new Thickness(0, 0, 10, 0);
            var content = new DockPanel();
            DockPanel.SetDock(dot, Dock.Left); content.Children.Add(dot); content.Children.Add(text);
            flowPage.Children.Add(Box(Pair(content, Row(Btn("Edit", () => EditFlow(item, item)), toggle))));
        }
        var intro = Label(flowRules.Count == 0 ? "Start with a template" : "Templates", 18, white, true);
        intro.Margin = new Thickness(0, 8, 0, 12);
        flowPage.Children.Add(intro);
        void Template(string title, string subtitle, FlowRule seed)
        {
            var action = Btn("Customise", () => EditFlow(seed));
            action.Foreground = lime;
            flowPage.Children.Add(Box(Pair(Column(Label(title, 17, white, true), Label(subtitle, 15, soft)), action), 16));
        }
        Template("Evening backup", "Run SaveVault every day at 8 pm", new(2, "20:00", 2, "", true));
        Template("Download alerts", "Show an alert when a new file appears in a folder", new(3, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), 0, "A file appeared in Downloads.", true));
        Template("Storage warning", "Get a reminder when the system drive drops below 50 GB", new(4, "50", 0, "Less than 50 GB free on your system drive.", true));
        Template("Game audio", "Launch Mixdown when a game opens", new(0, "", 1, "Mixdown", true));
    }
    void EditFlow(FlowRule seed, FlowRule original = null)
    {
        flowEditing = true;
        flowTitle.Text = original == null ? "New rule" : "Edit rule";
        flowSummary.Text = "Choose a trigger and the action it should run.";
        flowPause.Visibility = flowNew.Visibility = Visibility.Collapsed;
        flowScroll.ScrollToTop();
        int when = seed.When, then = seed.Then;
        string source = seed.Source, target = seed.Target;
        void Render()
        {
            flowPage.Children.Clear();
            FlowStatus("Rules run while Flow is open or minimised.");
            WrapPanel Options(string[] labels, int index, Action<int> pick)
            {
                var options = new WrapPanel { Margin = new Thickness(-5, 8, 0, 5) };
                for (int i = 0; i < labels.Length; i++) {
                    int choice = i;
                    var button = Btn(labels[i], () => pick(choice), i == index);
                    button.Padding = new Thickness(11, 6, 11, 6);
                    button.Margin = new Thickness(5, 0, 0, 5);
                    options.Children.Add(button);
                }
                return options;
            }
            TextBox Input(string value, Action<string> change)
            {
                var input = new TextBox { Background = bg, BorderBrush = edge, Foreground = white, CaretBrush = lime, Padding = new Thickness(10, 7, 10, 7), MaxLength = 300, Text = value };
                input.TextChanged += (_, _) => change(input.Text);
                return input;
            }
            var trigger = Column(Label("When", 18, white, true), Options(flowTriggers, when, choice =>
            {
                if (when == choice) return;
                source = choice switch { 2 => "20:00", 4 => "50", 0 or 1 => when < 2 ? source : "", _ => "" };
                when = choice; Render();
            }));
            var field = Input(source, text => source = text);
            trigger.Children.Add(Label(when switch {
                0 or 1 => "Process name or executable", 2 => "Local time (24-hour clock)", 3 => "Folder to watch   ·   Top level only", _ => "System drive free space below (GB)"
            }, 14, soft));
            if (when < 2 || when == 3)
                trigger.Children.Add(Pair(field, Btn("Browse", () => {
                    if (when == 3) {
                        var folder = new OpenFolderDialog();
                        if (folder.ShowDialog(this) == true) field.Text = folder.FolderName;
                    } else {
                        var exe = new OpenFileDialog { Filter = "Windows app|*.exe" };
                        if (exe.ShowDialog(this) == true) field.Text = Path.GetFileNameWithoutExtension(exe.FileName);
                    }
                })));
            else trigger.Children.Add(field);
            flowPage.Children.Add(Box(trigger));
            var effect = Column(Label("Then", 18, white, true), Options(flowActions, then, choice =>
            {
                if (then == choice) return;
                then = choice; target = choice == 1 ? flowApps[0] : ""; Render();
            }));
            if (then == 0) {
                effect.Children.Add(Label("Alert message", 14, soft));
                effect.Children.Add(Input(target, text => target = text));
            } else if (then == 1)
                effect.Children.Add(Options(flowApps, Array.IndexOf(flowApps, target), choice => { target = flowApps[choice]; Render(); }));
            else effect.Children.Add(Label("Set up your backup folders in SaveVault before enabling this rule.", 15, soft));
            flowPage.Children.Add(Box(effect));
            var left = Row();
            if (original != null) {
                var remove = Btn("Delete", () => {
                    if (MessageBox.Show(this, "Delete this rule?", "Flow", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    try { StoreFlow(flowRules.Where(r => r != original).ToList()); DrawFlow(); FlowStatus("Rule deleted"); }
                    catch (Exception ex) { FlowStatus(ex.Message, red); }
                });
                remove.Foreground = red;
                left.Children.Add(remove);
            }
            flowPage.Children.Add(Pair(left, Row(Btn("Cancel", DrawFlow), Btn(original == null ? "Save and enable" : "Save changes", () =>
            {
                try {
                    var value = source.Trim();
                    if (when < 2 && value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) value = value[..^4];
                    var rule = new FlowRule(when, value, then, target.Trim(), seed.Enabled);
                    ValidateFlow(rule);
                    if (when == 3 && !Directory.Exists(value)) throw new IOException("Choose an existing folder.");
                    var rules = flowRules.ToList();
                    if (original == null) rules.Add(rule); else rules[rules.IndexOf(original)] = rule;
                    StoreFlow(rules);
                    DrawFlow(); FlowStatus(flowPaused ? "Rule saved. Resume to run enabled rules." : "Rule saved");
                } catch (Exception ex) { FlowStatus(ex.Message, red); }
            }, true))));
        }
        Render();
    }
}

