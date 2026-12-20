using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
partial class Desk
{
    async Task TestFlow(Action<bool, string> check)
    {
        var watch = Path.Combine(flowDirectory, "watch");
        Directory.CreateDirectory(watch);
        try {
            var rule = new FlowRule(3, watch, 0, "File received", true);
            var hits = new List<FlowRule>();
            StoreFlow(new() { rule });
            check(ReadFlow(FlowPath)[0] == rule, "Rule persistence");
            DrawFlow();
            await PollFlow(hits.Add);
            File.WriteAllText(Path.Combine(watch, "sample.txt"), "Flow test");
            await PollFlow(hits.Add);
            await PollFlow(hits.Add);
            check(hits.Count == 1 && hits[0] == rule, "New file edge fires once");
            StoreFlow(new() { rule with { Enabled = false } });
            File.WriteAllText(Path.Combine(watch, "sample2.txt"), "Flow test");
            await PollFlow(hits.Add);
            check(hits.Count == 1, "Disabled rule suppressed");
            foreach(var app in new[]{"Capture","Space","Pinpoint"}){
                ValidateFlow(rule with { Then = 1, Target = app });
                check(Path.GetFileName(SuiteApp(app)) == app + ".exe", app + " launcher path");
            }
            var schedule = new FlowRule(2, "20:30", 2, "", true);
            var day = DateTime.Today.AddHours(20).AddMinutes(30);
            var state = new FlowState();
            check(!state.Poll(schedule, day.AddMinutes(-1)) && state.Poll(schedule, day) && !state.Poll(schedule, day) && state.Poll(schedule, day.AddDays(1)), "Daily trigger and duplicate suppression");
            var rejected = false;
            try { StoreFlow(new() { schedule with { Then = 1, Target = "unlisted.exe" } }); }
            catch (InvalidDataException) { rejected = true; }
            check(rejected && !ReadFlow(FlowPath)[0].Enabled, "Unlisted executable rejected without changing rules");
            EditFlow(schedule);
            check(flowEditing && flowPage.Children.Count >= 3, "Visual editor");
            StoreFlow(new());
            DrawFlow();
            FlowStatus("Checks every 3 seconds   ·   Repeated triggers grouped for 15 seconds");
        }
        finally { Directory.Delete(flowDirectory, true); }
    }
}
