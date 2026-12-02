using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using LeanStudio.App;
using LeanStudio.App.Services;
using LeanStudio.App.ViewModels;
using LeanStudio.App.Views;
using LeanStudio.Core.Proofs;

// Usage: LeanStudio.Snapshot <repo root> <output dir>
// Opens the Proofs sample in a real (headless) Lean Studio window with a real Lean server, walks through the main
// features, and saves a screenshot after each. Exits non-zero if an expectation fails.

string repo = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
string outDir = Path.GetFullPath(args.Length > 1 ? args[1] : "snapshots");
Directory.CreateDirectory(outDir);
string settingsDir = Path.Combine(Path.GetTempPath(), "leanstudio-snapshot-" + Environment.ProcessId);
Environment.SetEnvironmentVariable("LEANSTUDIO_SETTINGS_DIR", settingsDir);
// Its own bridge pipe, so a Lean Studio the person has open is left alone.
Environment.SetEnvironmentVariable("LEANSTUDIO_PIPE", "leanstudio-snapshot-" + Environment.ProcessId);
// The tutorial and playground go in a temporary folder, not the person's Documents.
Environment.SetEnvironmentVariable("LEANSTUDIO_HOME", Path.Combine(settingsDir, "home"));

if (args.Length > 0 && args[0] == "--native-proof-states")
{
    return NativeProofStates.Run(args.Length > 1 ? Path.GetFullPath(args[1]) : Path.GetFullPath("."), args.Length > 2 ? Path.GetFullPath(args[2]) : Path.GetFullPath("snapshots"));
}

if (args.Length > 0 && args[0] == "--native-infoview")
{
    // Not headless: the real window, with the platform's web view, to see the infoview render a widget in it.
    return NativeInfoview.Run(args.Length > 1 ? Path.GetFullPath(args[1]) : Path.GetFullPath("."), args.Length > 2 ? Path.GetFullPath(args[2]) : Path.GetFullPath("snapshots"));
}

if (args.Length > 3 && args[0] == "--native-recharts")
{
    // Not headless: a ProofWidgets Recharts plot in the Infoview tab, in the real window.
    return NativeRecharts.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture));
}

// Headless: there is no native window to put a web view in, so the Infoview tab shows its fallback.
InfoviewPane.NativeWebViewAllowed = false;

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

int failures = 0;
var done = new CancellationTokenSource();
Dispatcher.UIThread.Post(async () =>
{
    try
    {
        failures = args.Length > 0 && args[0] == "--typeset"
            ? await LeanStudio.Snapshot.TypesetChecks.RunAsync(args.Length > 1 ? Path.GetFullPath(args[1]) : Path.GetFullPath("snapshots"))
            : args.Length > 2 && args[0] == "--validate"
            ? await Validate.RunAsync(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args[3..])
            : args.Length > 0 && args[0] == "--commands"
            ? await LeanStudio.Snapshot.CommandChecks.RunAsync()
            : args.Length > 1 && args[0] == "--leak"
            ? await LeanStudio.Snapshot.Leak.RunAsync(Path.GetFullPath(args[1]))
            : args.Length > 3 && args[0] == "--scale-profiler"
            ? await LeanStudio.Snapshot.ProfilerScale.RunAsync(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), Path.GetFullPath(args[3]))
            : args.Length > 3 && args[0] == "--scale"
            ? await Validate.ScaleAsync(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), Path.GetFullPath(args[3]))
            : await Scenario.RunAsync(repo, outDir);
    }
    catch (Exception e)
    {
        Console.Error.WriteLine(e);
        failures = 99;
    }
    finally
    {
        done.Cancel();
    }
});
Dispatcher.UIThread.MainLoop(done.Token);
try
{
    Directory.Delete(settingsDir, true);
}
catch (IOException)
{
}
Console.WriteLine(failures == 0 ? "all checks passed" : $"{failures} check(s) failed");
return failures == 0 ? 0 : 1;

internal static class Scenario
{
    private static int _failures;

    /// <summary>
    /// Proofs that share states: the first two are written differently but start and split the same way; the last
    /// two differ in their numbers only, so they meet when states are compared by shape.
    /// </summary>
    internal const string SharedStatesSource = """
        theorem shared_a (p q : Prop) (hp : p) (hq : q) : p ∧ q := by
          constructor
          · exact hp
          · exact hq

        theorem shared_b (a b : Prop) (ha : a) (hb : b) : a ∧ b := by
          refine ⟨?_, ?_⟩
          · exact ha
          · exact hb

        theorem shape_a (n : Nat) (h : n + 2 ≤ n * 5) : n + 2 ≤ n * 5 := by
          exact h

        theorem shape_b (k : Nat) (h : k + 3 ≤ k * 7) : k + 3 ≤ k * 7 := by
          exact h

        """;

    /// <summary>A Lean file with a user widget (core Lean, no ProofWidgets), and the 0-based line of its #widget.</summary>
    internal const string WidgetSource = """
        import Lean
        open Lean Widget

        @[widget_module]
        def helloWidget : Widget.Module where
          javascript := "
            import * as React from 'react';
            export default function(props) {
              return React.createElement('div', {id: 'lean-studio-widget', style: {padding: '8px', border: '2px solid orange', borderRadius: '6px'}},
                'Hello ' + props.name + ' from a Lean widget, in Lean Studio')
            }"

        #widget helloWidget with Json.mkObj [("name", Json.str "Lean Studio")]

        theorem demo (p q : Prop) (hp : p) (hq : q) : p ∧ q := by
          constructor
          · exact hp
          · exact hq
        """;

    internal const int WidgetLine = 12;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
        if (!ok)
        {
            _failures++;
        }
    }

    private static async Task<bool> WaitFor(Func<bool> condition, double seconds)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.Elapsed.TotalSeconds > seconds)
            {
                return false;
            }
            await Task.Delay(100);
        }
        return true;
    }

    private static void Snap(Window w, string dir, string name)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var frame = w.CaptureRenderedFrame();
        string path = Path.Combine(dir, name + ".png");
#pragma warning disable CS0618 // the replacement overload needs encoder options this tool has no use for
        frame?.Save(path);
#pragma warning restore CS0618
        Console.WriteLine("  saved " + path);
    }

    public static async Task<int> RunAsync(string repo, string outDir)
    {
        var settings = new Settings();
        var window = new MainWindow(settings) { Width = 1440, Height = 900 };
        window.Taskbar.UseNative = false; // headless: the snapshot reads what the icon would show
        window.OpenOnStartup = Path.Combine(repo, "samples", "Proofs");
        window.Show();
        MainViewModel vm = window.ViewModel;

        Console.WriteLine("open project");
        Check(await WaitFor(() => vm.Project is not null && vm.ServerStatus == "Lean: ready", 60), "the project opens and Lean starts");
        Button? credit = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "XLink");
        Check(credit?.Content as string == "@keithadler on X" && credit.IsEffectivelyVisible, "the welcome screen credits @keithadler on X");
        Check(Credits.XUrl == "https://x.com/keithadler" && Credits.Author == "Keith Adler", "the About box credits Keith Adler and links x.com/keithadler");
        Snap(window, outDir, "01-welcome");

        Console.WriteLine("open a file");
        DocumentViewModel? doc = await vm.OpenFileAsync(Path.Combine(repo, "samples", "Proofs", "Proofs", "Basic.lean"));
        Check(doc is not null, "Basic.lean opens");
        Check(await WaitFor(() => doc!.Diagnostics.Count > 0 && !doc.IsProcessing, 90), "Lean elaborates it and reports diagnostics");
        Check(doc!.Diagnostics.Any(d => d.Message.Contains("sorry", StringComparison.Ordinal)), "the sorry is reported");

        Console.WriteLine("goals at the cursor");
        doc.Reveal(16, 14); // on `exact` in `| inl hp => exact hp`
        Check(await WaitFor(() => vm.Info.HasGoals, 30), "the tactic state shows goals");
        Check(vm.Info.Goals.Any(g => g.Hypotheses.Any(h => h.Names == "hp")), "hypothesis hp is listed");
        Check(await WaitFor(() => vm.Info.HasSteps && vm.Info.Steps.All(s => s.GoalsAfter >= 0), 30), "every proof step has a state");
        Snap(window, outDir, "02-goals");

        Console.WriteLine("an AI assistant asks the window what the person is looking at");
        System.Text.Json.Nodes.JsonObject? context = await LeanStudio.Core.Agents.StudioBridge.RequestAsync(new System.Text.Json.Nodes.JsonObject { ["method"] = "context" });
        Check(context?["file"]?.GetValue<string>() == doc.Path, "the bridge reports the open file");
        Check(context?["line"]?.GetValue<int>() == 17, "and the cursor line (1-based)");
        Check(context?["goals"]?.GetValue<string>().Contains("hp : p", StringComparison.Ordinal) == true, "and the goals at the cursor");
        System.Text.Json.Nodes.JsonObject? shown = await LeanStudio.Core.Agents.StudioBridge.RequestAsync(new System.Text.Json.Nodes.JsonObject
        {
            ["method"] = "show", ["path"] = doc.Path, ["line"] = 5, ["column"] = 3,
        });
        Check(shown?["ok"]?.GetValue<bool>() == true && await WaitFor(() => doc.CaretLine == 4, 5), "an assistant can move the person's cursor to a line");
        {
            // The same through the MCP tools an assistant calls (studio_context, studio_show).
            await using var bench = new LeanStudio.Core.Agents.Workbench(vm.Project!.Root);
            LeanStudio.Mcp.McpServer mcp = LeanStudio.Mcp.LeanTools.Create(bench, "snapshot");
            async Task<string> Tool(string name, System.Text.Json.Nodes.JsonObject args)
            {
                var r = await mcp.HandleAsync(new System.Text.Json.Nodes.JsonObject
                {
                    ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call",
                    ["params"] = new System.Text.Json.Nodes.JsonObject { ["name"] = name, ["arguments"] = args },
                }, CancellationToken.None);
                return r?["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? "";
            }
            doc.Reveal(16, 14);
            await WaitFor(() => doc.CaretLine == 16 && vm.Info.Goals.Any(g => g.Hypotheses.Any(h => h.Names == "hp")), 30);
            string ctx = await Tool("studio_context", []);
            Check(ctx.Contains("file: " + doc.Path, StringComparison.Ordinal) && ctx.Contains("cursor: line 17", StringComparison.Ordinal) && ctx.Contains("hp : p", StringComparison.Ordinal),
                "the studio_context tool tells an assistant the file, the line and the goals" + (ctx.Contains("hp : p", StringComparison.Ordinal) ? "" : ": " + ctx.Replace("\n", " | ", StringComparison.Ordinal)));
            await Tool("studio_show", new System.Text.Json.Nodes.JsonObject { ["path"] = doc.Path, ["line"] = 8 });
            Check(await WaitFor(() => doc.CaretLine == 7, 5), "and studio_show moves the person's cursor");
        }

        Console.WriteLine("a file changed on disk by an assistant reloads");
        string original = doc.SavedText;
        await File.WriteAllTextAsync(doc.Path, original + "\n-- added by an assistant\n");
        Check(await WaitFor(() => doc.Document.Text.Contains("added by an assistant", StringComparison.Ordinal), 10), "the open editor picks up the change");
        await File.WriteAllTextAsync(doc.Path, original);
        Check(await WaitFor(() => doc.Document.Text == original, 10), "and the change back");
        doc.Reveal(16, 14);

        Console.WriteLine("build and verify with Tenet");
        // Make the build compile Proofs.Basic, not replay it, so it has a time to report.
        foreach (string built in Directory.EnumerateFiles(Path.Combine(repo, "samples", "Proofs", ".lake", "build", "lib", "lean", "Proofs"), "Basic.*"))
        {
            File.Delete(built);
        }
        await vm.BuildCommand.ExecuteAsync(null);
        Check(await WaitFor(() => vm.Verification.Report is not null && !vm.Verification.IsRunning, 120), "Tenet produces a report");
        Check(vm.Verification.Report?.Verified >= 3, "at least three declarations verified");
        Check(vm.Verification.Report?.Conditional == 3, "em', not_not_elim and unfinished rest on an assumption");
        Check(doc.Verdicts.ContainsKey(2) && doc.Verdicts.ContainsKey(13), "badges sit on the declaration line, not its doc comment");
        Check(doc.Verdicts.Count >= 5, "the gutter has a verdict for each declaration");
        Snap(window, outDir, "03-tenet");
        Check(vm.BuildMarkOf(doc.Path) == "◐" && vm.Files.First(n => n.IsDirectory && n.Name == "Proofs").BuildMark == "◐",
            "the file tree marks the file whose proof uses sorry, and its folder");
        Check(vm.ModuleTimings.Any(m => m.Name == "Proofs.Basic"), "the Timing panel lists the modules the build compiled, with their times");

        Console.WriteLine("declaration navigator");
        vm.SidebarTab = MainViewModel.LibraryTab;
        vm.Navigator.Query = "not_not_elim";
        Check(await WaitFor(() => vm.Navigator.Results.Count > 0, 20), "search finds not_not_elim");
        vm.Navigator.Selected = vm.Navigator.Results[0];
        Check(await WaitFor(() => vm.Navigator.AxiomSummary.Length > 0, 20), "its axioms are computed");
        Check(vm.Navigator.Axioms.Contains("em'"), "and include em'");
        Snap(window, outDir, "04-navigator");

        Console.WriteLine("unicode input");
        TextEditor editor = window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!.TextEditor;
        editor.CaretOffset = editor.Document.TextLength;
        foreach (char c in "\n-- \\alpha \\to \\N")
        {
            editor.TextArea.PerformTextInput(c.ToString());
        }
        editor.TextArea.PerformTextInput(" ");
        string tail = editor.Document.Text[^12..];
        Check(tail.Contains("α → ℕ", StringComparison.Ordinal), $"\\alpha \\to \\N became α → ℕ (got '{tail.Trim()}')");
        doc.ReplaceAll(doc.SavedText);

        Console.WriteLine("editing: brackets and indentation");
        editor.CaretOffset = editor.Document.TextLength;
        foreach (char c in "\nexample : True ∧ True := by")
        {
            editor.TextArea.PerformTextInput(c.ToString());
        }
        editor.TextArea.PerformTextInput("\n");
        string afterBy = editor.Document.GetText(editor.Document.GetLineByNumber(editor.Document.LineCount));
        Check(afterBy == "  ", $"Enter after `:= by` indents two spaces (got '{afterBy}')");
        foreach (char c in "exact \\<")
        {
            editor.TextArea.PerformTextInput(c.ToString());
        }
        editor.TextArea.PerformTextInput(" ");
        string lastLine = editor.Document.GetText(editor.Document.GetLineByNumber(editor.Document.LineCount));
        Check(lastLine.Contains("⟨⟩", StringComparison.Ordinal), $"\\< becomes ⟨ and closes itself (got '{lastLine.Trim()}')");
        editor.TextArea.PerformTextInput("(");
        lastLine = editor.Document.GetText(editor.Document.GetLineByNumber(editor.Document.LineCount));
        Check(lastLine.Contains("⟨()⟩", StringComparison.Ordinal), $"( closes itself inside ⟨⟩ (got '{lastLine.Trim()}')");
        editor.TextArea.PerformTextInput(")");
        lastLine = editor.Document.GetText(editor.Document.GetLineByNumber(editor.Document.LineCount));
        Check(lastLine.Contains("⟨()⟩", StringComparison.Ordinal) && !lastLine.Contains("))", StringComparison.Ordinal), "typing ) steps over the closer instead of doubling it");
        string LastLine() => editor.Document.GetText(editor.Document.GetLineByNumber(editor.Document.LineCount));
        void RealKey(Avalonia.Input.Key key)
        {
            editor.TextArea.Focus();
            window.KeyPress(key, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.None, null);
            window.KeyRelease(key, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
        }
        editor.CaretOffset = editor.Document.TextLength;
        editor.TextArea.PerformTextInput(" ");
        editor.TextArea.PerformTextInput("⦃");
        bool strict = LastLine().EndsWith("⦃⦄", StringComparison.Ordinal);
        RealKey(Avalonia.Input.Key.Back);
        bool bothGone = !LastLine().Contains('⦃', StringComparison.Ordinal) && !LastLine().Contains('⦄', StringComparison.Ordinal);
        editor.TextArea.PerformTextInput("⟦");
        Check(strict && bothGone && LastLine().EndsWith("⟦⟧", StringComparison.Ordinal), $"⦃ and ⟦ close themselves, and Backspace in an empty pair removes both (got '{LastLine().Trim()}')");
        editor.CaretOffset = editor.Document.TextLength;
        foreach (char c in " \\to") // could still become \\top: it waits, and Tab converts it now
        {
            editor.TextArea.PerformTextInput(c.ToString());
        }
        bool waiting = LastLine().EndsWith("\\to", StringComparison.Ordinal);
        RealKey(Avalonia.Input.Key.Tab);
        Check(waiting && LastLine().EndsWith(" →", StringComparison.Ordinal), $"Tab converts an abbreviation at once (got '{LastLine().Replace(" ", "·", StringComparison.Ordinal)}')");
        doc.ReplaceAll(doc.SavedText);

        Console.WriteLine("outline, references, find in files");
        vm.SidebarTab = MainViewModel.OutlineTab;
        Check(await WaitFor(() => vm.Outline.Any(o => o.Name == "not_not_elim"), 20), "the outline lists the file's declarations");
        Check(vm.Outline.Any(o => o.Name == "em'" && o.Kind == "axiom"), "and knows an axiom from a theorem");
        doc.Reveal(1, 5); // on `double` in its definition
        await Task.Delay(300);
        await vm.FindReferencesCommand.ExecuteAsync(null);
        Check(vm.References.Count >= 2, $"references to double are found ({vm.References.Count})");
        vm.SearchQuery = "and_swap";
        await vm.SearchInFilesCommand.ExecuteAsync(null);
        Check(vm.SearchResults.Any(r => r.File == "Basic.lean"), "find in files finds and_swap");
        Snap(window, outDir, "06-outline");

        Console.WriteLine("Try this: apply Lean's suggestion");
        string tryFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "TryThis.lean");
        await File.WriteAllTextAsync(tryFile, "theorem two : 1 + 1 = 2 := by\n  exact?\n");
        try
        {
            DocumentViewModel? t = await vm.OpenFileAsync(tryFile);
            Check(await WaitFor(() => t!.Diagnostics.Any(d => d.Message.Contains("Try this", StringComparison.Ordinal)), 90), "exact? offers a suggestion");
            t!.Reveal(1, 4);
            bool offered = await WaitFor(() => vm.Info.Messages.Any(m => m.HasSuggestions), 30);
            Check(offered, "the tactic state shows it as a button");
            await Task.Delay(300);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            string buttonText = window.GetVisualDescendants().OfType<Button>()
                .Select(b => (b.Content as TextBlock)?.Text ?? "").FirstOrDefault(x => x.StartsWith("Try this", StringComparison.Ordinal)) ?? "";
            Check(buttonText.Contains('_', StringComparison.Ordinal), $"the button shows the name with its underscore ({buttonText})");
            Snap(window, outDir, "07-try-this");
            MessageView m = vm.Info.Messages.First(m => m.HasSuggestions);
            vm.Info.ApplySuggestionCommand.Execute(m.Suggestions[0]);
            Check(await WaitFor(() => !t.Document.Text.Contains("exact?", StringComparison.Ordinal), 10), "clicking it replaces exact? with the proof");
            Check(await WaitFor(() => t.Diagnostics.Count == 0 && !t.IsProcessing, 60), "and Lean accepts the result");
            await t.SaveAsync(); // closing unsaved work would (rightly) ask first, and nobody is here to answer
            await vm.CloseDocumentCommand.ExecuteAsync(t);
        }
        finally
        {
            File.Delete(tryFile);
        }

        Console.WriteLine("git");
        vm.ActiveDocument = doc;
        doc.Reveal(0, 0);
        Check(await WaitFor(() => !vm.Info.HasSteps, 10), "outside a proof, no proof steps are shown");
        vm.SidebarTab = MainViewModel.GitTab;
        await vm.SourceControl.RefreshAsync();
        Check(vm.SourceControl.IsRepository && vm.SourceControl.Branch.Length > 0, $"source control finds the repository and branch ({vm.SourceControl.Branch})");
        Check(vm.BranchLabel.StartsWith("⎇", StringComparison.Ordinal), "the status bar shows the branch");
        if (vm.SourceControl.Branches.Contains(vm.SourceControl.Branch))
        {
            // As after creating a branch: the current branch is one the drop-down's list did not have yet.
            vm.SourceControl.Branches.Reset([]);
            vm.SourceControl.Branch = "";
            await vm.SourceControl.RefreshAsync();
            window.UpdateLayout();
            ComboBox branchBox = window.GetVisualDescendants().OfType<ComboBox>().First(c => c.Name == "BranchBox");
            Check(Equals(branchBox.SelectedItem, vm.SourceControl.Branch),
                $"the branch drop-down shows the current branch after a refresh ({branchBox.SelectedItem ?? "blank"})");
        }
        Check(vm.SourceControl.GitHubRepository == "keithadler/leanstudio" || vm.SourceControl.GitHubRepository is null, "and recognises a GitHub remote when there is one");
        Snap(window, outDir, "08-git");

        Console.WriteLine("day-to-day workbench");
        await vm.RefreshMarkersCommand.ExecuteAsync(null);
        MarkerItem? unfinished = vm.Markers.FirstOrDefault(m => m.Declaration == "unfinished");
        Check(unfinished is not null && vm.MarkersTitle.StartsWith("Sorries 1", StringComparison.Ordinal), $"the Sorries panel finds the sorry in unfinished ({vm.MarkersTitle})");
        vm.BottomTab = MainViewModel.MarkersPanel;
        await vm.OpenMarkerCommand.ExecuteAsync(unfinished);
        Check(await WaitFor(() => vm.Info.Goals.Any(g => g.Target.Contains("a * b = b * a", StringComparison.Ordinal)), 20), "clicking it shows the goal left at that sorry");
        vm.Info.PinCommand.Execute(null);
        Check(vm.Info.HasPinned && vm.Info.Pinned[0].Text.Contains("a * b = b * a", StringComparison.Ordinal), "the goal can be pinned");
        bool blamed = await WaitFor(() => vm.BlameText.Length > 0, 10);
        Check(blamed, $"the status bar says who last changed the line ({vm.BlameText})");
        Snap(window, outDir, "11-workbench");
        vm.Info.UnpinCommand.Execute(vm.Info.Pinned[0]);

        string savedBasic = doc.SavedText;
        vm.Settings.AutoSave = true;
        doc.Document.Insert(doc.Document.TextLength, "-- autosaved\n");
        bool autosaved = await WaitFor(() => !doc.IsDirty && File.ReadAllText(doc.Path).Contains("-- autosaved", StringComparison.Ordinal), 10);
        Check(autosaved, "auto-save writes the file a moment after typing stops");
        doc.Document.Text = savedBasic;
        Check(await WaitFor(() => !doc.IsDirty && File.ReadAllText(doc.Path) == savedBasic, 10), "and again after the change is undone");
        vm.Settings.AutoSave = false;
        var versions = vm.VersionsOfActive();
        Check(versions.Count >= 2 && File.ReadAllText(versions[1].SnapshotFile).Contains("-- autosaved", StringComparison.Ordinal), $"local history kept both versions ({versions.Count})");
        vm.RestoreVersion(versions[1]);
        Check(doc.Document.Text.Contains("-- autosaved", StringComparison.Ordinal) && doc.IsDirty, "an earlier version can be brought back");
        window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!.TextEditor.Undo();
        Check(doc.Document.Text == savedBasic && !doc.IsDirty, "and the restore undone with ⌘Z");
        doc.Document.Text = savedBasic;
        await doc.SaveAsync();

        window.ToggleSidebar();
        window.TogglePanel();
        Check(window.FindControl<Grid>("MainGrid")!.ColumnDefinitions[0].Width.Value == 0 && window.FindControl<Grid>("CenterGrid")!.RowDefinitions[3].Height.Value == 0, "the sidebar and the bottom panel can be hidden");
        Snap(window, outDir, "12-zen");
        window.ToggleSidebar();
        window.TogglePanel();
        Check(window.FindControl<Grid>("MainGrid")!.ColumnDefinitions[0].Width.Value > 0, "and brought back");

        doc.Reveal(14, 7);
        await Task.Delay(200);
        await vm.CloseDocumentCommand.ExecuteAsync(doc);
        doc = (await vm.OpenFileAsync(Path.Combine(repo, "samples", "Proofs", "Proofs", "Basic.lean")))!;
        bool restored = await WaitFor(() => doc.CaretLine == 14 && doc.CaretColumn == 7, 5);
        Check(restored, "a reopened file puts the cursor back where it was");
        DocumentViewModel other = (await vm.OpenFileAsync(Path.Combine(repo, "samples", "Proofs", "Proofs.lean")))!;
        vm.ActiveDocument = doc;
        Check(await WaitFor(() => doc.CaretLine == 14 && doc.CaretColumn == 7, 5), "switching tabs keeps each file's cursor");
        await vm.CloseDocumentCommand.ExecuteAsync(other);

        Check(vm.Tasks().Any(t => t.Title == "lake build") && vm.Tasks().Any(t => t.Title == "lake test"), "the project's tasks are offered");
        await vm.RunTaskAsync(LeanStudio.Core.Workflow.ProjectTasks.Shell("echo workbench-task-ran"));
        Check(vm.Output.Text.Contains("workbench-task-ran", StringComparison.Ordinal), "a shell command runs in the project, output in Output");

        Console.WriteLine("power tools");
        vm.ActiveDocument = doc;
        vm.RightTab = MainViewModel.CodeTab;
        doc.Reveal(1, 5); // on `def double`
        Check(await WaitFor(() => vm.CCode.Contains("l_double", StringComparison.Ordinal), 60), $"the Compiled C tab shows double's C function ({vm.CStatus})");
        Snap(window, outDir, "13-compiled-c");
        doc.Reveal(3, 10); // a theorem
        Check(await WaitFor(() => vm.CStatus.Contains("proofs are erased", StringComparison.Ordinal), 10), "and says a theorem has no code");
        vm.RightTab = MainViewModel.GoalsTab;

        doc.Reveal(16, 14);
        Check(await WaitFor(() => vm.Info.Goals.Count > 0 && vm.Info.Goals[0].TargetTagged is not null, 20), "goals carry Lean's subterm structure");
        LeanStudio.Lsp.TaggedString target = vm.Info.Goals[0].TargetTagged!;
        LeanStudio.Lsp.TaggedSpan whole = target.Spans.MaxBy(sp => sp.Length)!;
        LeanStudio.Lsp.SubtermInfo? info = await vm.Info.InspectAsync(whole.Reference!);
        Check(info?.Type == "Prop", $"hovering a subterm of the goal gives its type ({info?.Type})");

        string proofs = Path.Combine(repo, "samples", "Proofs", "Proofs");
        string proofsDir = proofs;
        string fixes = Path.Combine(proofs, "Fixes.lean"), auto = Path.Combine(proofs, "AutoFix.lean");
        string rep1 = Path.Combine(proofs, "Rep1.lean"), rep2 = Path.Combine(proofs, "Rep2.lean");
        string modA = Path.Combine(proofs, "ModA.lean"), modB = Path.Combine(proofs, "ModB.lean"), modC = Path.Combine(proofs, "ModC.lean");
        try
        {
            await File.WriteAllTextAsync(fixes, "theorem f1 (xs : List Nat) : (xs ++ []).length = xs.length := by\n  simp?\n\ntheorem f2 (n : Nat) : n + 0 = n := by\n  simp?\n");
            DocumentViewModel f = (await vm.OpenFileAsync(fixes))!;
            Check(await WaitFor(() => f.Diagnostics.Count(d => d.Message.StartsWith("Try this", StringComparison.Ordinal)) == 2 && !f.IsProcessing, 90), "two simp? calls each offer a Try this");
            Check((await vm.CodeActionsAtLineAsync(1)).Count > 0, "the lightbulb line has fixes");
            Snap(window, outDir, "14-lightbulbs");
            await vm.FixAllInFileCommand.ExecuteAsync(null);
            Check(!f.Document.Text.Contains("simp?", StringComparison.Ordinal) && f.Document.Text.Split("simp only").Length == 3, "Fix All in File applies both");
            string fixedAll = f.Document.Text;
            f.Document.UndoStack.Undo();
            bool bothBack = f.Document.Text.Split("simp?").Length == 3;
            f.Document.UndoStack.Redo();
            Check(bothBack && f.Document.Text == fixedAll, "as a single edit: one undo takes both back");
            Check(await WaitFor(() => f.Diagnostics.Count == 0 && !f.IsProcessing, 60), "and Lean accepts the result");
            await f.SaveAsync();
            await vm.CloseDocumentCommand.ExecuteAsync(f);

            vm.Settings.AutoApplyFixes = true;
            await File.WriteAllTextAsync(auto, "theorem a1 (n : Nat) : 0 + n = n := by\n  simp?\n");
            DocumentViewModel af = (await vm.OpenFileAsync(auto))!;
            Check(await WaitFor(() => !af.Document.Text.Contains("simp?", StringComparison.Ordinal), 90), "with automatic fixes on, a lone Try this is applied by itself");
            vm.Settings.AutoApplyFixes = false;
            await af.SaveAsync();
            await vm.CloseDocumentCommand.ExecuteAsync(af);

            await File.WriteAllTextAsync(rep1, "def zzOld := 1\n#eval zzOld\n");
            await File.WriteAllTextAsync(rep2, "-- zzOld is referred to here\n");
            vm.SearchQuery = "zzOld";
            vm.ReplaceWith = "zzNew";
            var (matches, files) = await vm.ReplaceInFilesAsync((_, _) => Task.FromResult(true));
            Check(matches == 3 && files == 2 && File.ReadAllText(rep1).Contains("#eval zzNew", StringComparison.Ordinal), $"replace in files changes every match ({matches} in {files})");
            var kept = new LeanStudio.Core.Workflow.LocalHistory(Path.Combine(Settings.Directory, "history")).Versions(rep2);
            Check(kept.Any(v => File.ReadAllText(v.SnapshotFile).Contains("zzOld", StringComparison.Ordinal)), "and the files it changed keep their previous version in local history");

            await File.WriteAllTextAsync(modA, "def modA := 1\n");
            await File.WriteAllTextAsync(modB, "import Proofs.ModA\n#eval modA\n");
            await vm.OpenFileAsync(modA);
            string? problem = await vm.RenameModuleAsync("Proofs.ModC");
            Check(problem is null && File.Exists(modC) && !File.Exists(modA) && File.ReadAllText(modB).StartsWith("import Proofs.ModC", StringComparison.Ordinal),
                "renaming a module moves the file and rewrites its imports");
            Check(vm.ActiveDocument?.Path == modC, "and the renamed file stays open");
            await vm.CloseDocumentCommand.ExecuteAsync(vm.ActiveDocument);
        }
        finally
        {
            foreach (string temp in new[] { fixes, auto, rep1, rep2, modA, modB, modC })
            {
                File.Delete(temp);
            }
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("essentials");
        vm.ActiveDocument = doc;
        doc.Reveal(4, 10); // on `double` in `unfold double`
        await Task.Delay(300);
        await vm.GoToDefinitionCommand.ExecuteAsync(null);
        Check(await WaitFor(() => vm.ActiveDocument?.CaretLine == 1, 10), "go to definition lands on def double");
        await vm.GoBackCommand.ExecuteAsync(null);
        Check(await WaitFor(() => vm.ActiveDocument?.CaretLine == 4, 10), "Back returns to where the jump started");
        await vm.GoForwardCommand.ExecuteAsync(null);
        Check(await WaitFor(() => vm.ActiveDocument?.CaretLine == 1, 10), "and Forward goes to the definition again");
        doc.Reveal(0, 0);
        vm.NextProblemCommand.Execute(null);
        Check(await WaitFor(() => doc.CaretLine == 19, 5), "F8 moves to the next problem (the sorry)");

        string scratchA = Path.Combine(proofsDir, "Scratch1.lean"), scratchB = Path.Combine(proofsDir, "Scratch2.lean"), scratchDir = Path.Combine(proofsDir, "ScratchDir");
        string proofsRootFile = Path.Combine(repo, "samples", "Proofs", "Proofs.lean"), proofsRootText = await File.ReadAllTextAsync(proofsRootFile);
        string modX = Path.Combine(proofsDir, "ModX.lean"), modY = Path.Combine(proofsDir, "ModY.lean");
        try
        {
            Check(await vm.CreateFileAsync(proofsDir, "Scratch1") is null && File.Exists(scratchA) && vm.ActiveDocument?.Path == scratchA, "the file tree creates and opens a new Lean file");
            Check(await vm.RenamePathAsync(scratchA, "Scratch2.lean") is null && File.Exists(scratchB) && !File.Exists(scratchA) && vm.ActiveDocument?.Path == scratchB, "and renames it, keeping it open");
            Check(vm.CreateFolder(proofsDir, "ScratchDir") is null && Directory.Exists(scratchDir), "and creates folders");
            await vm.CloseDocumentCommand.ExecuteAsync(vm.ActiveDocument);

            await File.WriteAllTextAsync(modX, "def modX := 1\n");
            await File.WriteAllTextAsync(modY, "import Proofs.ModX\n#eval modX\n");
            DocumentViewModel x = (await vm.OpenFileAsync(modX))!;
            DocumentViewModel y = (await vm.OpenFileAsync(modY))!;
            Check(await WaitFor(() => y.Diagnostics.Any(d => d.Message.Trim() == "1"), 120), "a file importing another sees its value");
            vm.ActiveDocument = x;
            x.ReplaceAll("def modX := 2\n");
            await vm.SaveCommand.ExecuteAsync(null);
            vm.ActiveDocument = y;
            bool stale = await WaitFor(() => vm.ImportsStale, 60);
            if (!stale)
            {
                // On a slow runner Lean can miss the first save while it is still busy; save once more.
                vm.ActiveDocument = x;
                await vm.SaveCommand.ExecuteAsync(null);
                vm.ActiveDocument = y;
                stale = await WaitFor(() => vm.ImportsStale, 60);
            }
            Check(stale, "changing an imported file brings up the rebuild banner");
            Snap(window, outDir, "15-stale-imports");
            await vm.RestartFileCommand.ExecuteAsync(null);
            Check(await WaitFor(() => y.Diagnostics.Any(d => d.Message.Trim() == "2") && !vm.ImportsStale, 120), "rebuilding and rechecking picks up the change");
            await vm.CloseDocumentCommand.ExecuteAsync(y);
            await vm.CloseDocumentCommand.ExecuteAsync(x);
        }
        finally
        {
            foreach (string f in new[] { scratchA, scratchB, modX, modY })
            {
                File.Delete(f);
            }
            await File.WriteAllTextAsync(proofsRootFile, proofsRootText); // the new module joined the library root
            if (Directory.Exists(scratchDir))
            {
                Directory.Delete(scratchDir, true);
            }
            foreach (string built in Directory.Exists(Path.Combine(repo, "samples", "Proofs", ".lake", "build", "lib", "lean", "Proofs"))
                ? Directory.GetFiles(Path.Combine(repo, "samples", "Proofs", ".lake", "build", "lib", "lean", "Proofs"), "Mod*") : [])
            {
                File.Delete(built);
            }
        }
        vm.ActiveDocument = doc;
        Check(await WaitFor(() => !vm.SourceControl.Unstaged.Any(c => c.FileName is "ModX.lean" or "ModY.lean" or "Scratch2.lean"), 10),
            "the Git panel forgets files that were deleted");

        Console.WriteLine("sticky scroll, breadcrumbs, minimap, merge conflicts, Markdown preview");
        {
            LeanStudio.App.Editor.LeanEditor ed = window.GetVisualDescendants().OfType<LeanStudio.App.Editor.LeanEditor>().First(e => e.Name == "Editor");
            string scopesFile = Path.Combine(proofsDir, "Scopes.lean");
            string conflictFile = Path.Combine(proofsDir, "Conflict.lean");
            try
            {
                File.WriteAllText(scopesFile, "namespace Demo\nsection Long\n\ntheorem long_one (n : Nat) : n + 0 = n := by\n"
                    + string.Concat(Enumerable.Range(1, 80).Select(i => $"  -- step {i}\n")) + "  simp\n\nend Long\nend Demo\n");
                DocumentViewModel sc = (await vm.OpenFileAsync(scopesFile))!;
                window.UpdateLayout();
                sc.Reveal(45, 2); // scrolls the theorem's first lines out of view
                Check(await WaitFor(() => ed.Sticky.Shown.Select(x => x.Name).SequenceEqual(["Demo", "Long", "long_one"]) && ed.Sticky.IsVisible, 5),
                    $"sticky scroll pins the namespace, section and theorem while their lines are out of view ({string.Join(" › ", ed.Sticky.Shown.Select(x => x.Name))})");
                Check(await WaitFor(() => ed.Crumbs.Segments.SequenceEqual(["Proofs", "Scopes.lean", "Demo", "Long", "long_one"]), 5),
                    $"the breadcrumbs name the file and the scopes the cursor is in ({string.Join(" › ", ed.Crumbs.Segments)})");
                Check(ed.Minimap.IsEffectivelyVisible && ed.Minimap.Bounds.Width == LeanStudio.App.Editor.Minimap.MapWidth && ed.Minimap.Viewport().Top > 0,
                    $"the minimap is beside the text, its frame where the editor has scrolled to ({ed.Minimap.Viewport().Top:F0} px down)");
                Snap(window, outDir, "05b-sticky-breadcrumbs-minimap");
                // Each file keeps where it was scrolled to when another is shown and it comes back.
                double Shown() => ed.TextEditor.TextArea.TextView.ScrollOffset.Y;
                double scrolledTo = Shown();
                vm.ActiveDocument = doc;
                await WaitFor(() => ed.Document == doc, 5);
                vm.ActiveDocument = sc;
                Check(await WaitFor(() => Math.Abs(Shown() - scrolledTo) < 1, 5) && scrolledTo > 0,
                    $"switching away and back keeps the file's scroll position ({scrolledTo:F0} px, now {Shown():F0})");
                // A jump made just after switching back wins over the restore of where the file was, which waits for
                // the layout; it used to run afterwards and throw the view back, with the caret off screen.
                vm.ActiveDocument = doc;
                await WaitFor(() => ed.Document == doc, 5);
                vm.ActiveDocument = sc;
                sc.Reveal(2, 0);
                double jumped = Shown();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Check(Math.Abs(Shown() - jumped) < 1 && Shown() < scrolledTo,
                    $"a jump right after switching back is not undone by the queued restore ({jumped:F0} px, now {Shown():F0})");
                ed.Minimap.ScrollTo(0);
                Check(await WaitFor(() => Shown() == 0 && !ed.Sticky.IsVisible, 5),
                    $"clicking the top of the minimap scrolls to the top, and nothing is pinned there ({Shown():F0} px)");
                await vm.CloseDocumentCommand.ExecuteAsync(sc);

                File.WriteAllText(conflictFile, "theorem a : True := trivial\n<<<<<<< HEAD\ntheorem b : 1 = 1 := rfl\n=======\ntheorem b : 1 = 1 := by decide\n>>>>>>> feature\ntheorem c : True := trivial\n");
                DocumentViewModel cf = (await vm.OpenFileAsync(conflictFile))!;
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                bool OnScreen()
                {
                    window.UpdateLayout();
                    return ed.Conflicts.Children.Count == 1 && ed.Conflicts.Children[0] is Control bar && bar.IsEffectivelyVisible && bar.Bounds.Width > 100
                        && bar.TranslatePoint(new Point(0, 0), window) is Point p && p.X > 300 && p.X < window.Bounds.Width && p.Y > 60 && p.Y < 400
                        && window.GetVisualsAt(p + new Vector(bar.Bounds.Width / 6, bar.Bounds.Height / 2)).Any(v => v.FindAncestorOfType<Button>(true) is not null);
                }
                Check(ed.Conflicts.Blocks.Count == 1 && await WaitFor(OnScreen, 5),
                    "a merge conflict is found, with Keep mine, Take theirs and Keep both on its first line, on screen");
                Snap(window, outDir, "05c-merge-conflict");
                ed.Conflicts.Resolve(0, LeanStudio.Core.Editing.ConflictChoice.Theirs);
                Check(cf.Document.Text == "theorem a : True := trivial\ntheorem b : 1 = 1 := by decide\ntheorem c : True := trivial\n" && ed.Conflicts.Blocks.Count == 0,
                    "Take theirs settles it: their side stays, the markers go");
                cf.Document.UndoStack.Undo();
                Check(ed.Conflicts.Blocks.Count == 1 && cf.Document.Text.Contains("<<<<<<< HEAD", StringComparison.Ordinal), "and one undo brings the conflict back");
                await vm.CloseDocumentCommand.ExecuteAsync(cf);
            }
            finally
            {
                File.Delete(scopesFile);
                File.Delete(conflictFile);
            }

            DocumentViewModel readme = (await vm.OpenFileAsync(Path.Combine(vm.Project!.Root, "README.md")))!;
            vm.OpenMarkdownPreview();
            window.UpdateLayout();
            MarkdownView? preview = window.GetVisualDescendants().OfType<MarkdownView>().FirstOrDefault();
            Check(vm.RightTab == MainViewModel.PreviewTab && vm.MarkdownPreview.Count > 0 && preview is { ElementCount: > 0 } && vm.MarkdownTitle == "README.md",
                $"the Markdown preview draws the README ({vm.MarkdownPreview.Count} blocks)");
            int blocks = vm.MarkdownPreview.Count;
            readme.Document.Insert(readme.Document.TextLength, "\n\n## Added\n\nA new paragraph.\n");
            Check(await WaitFor(() => vm.MarkdownPreview.Count == blocks + 2, 5), "and follows its edits");
            Snap(window, outDir, "05d-markdown-preview");
            readme.Document.UndoStack.Undo();
            await vm.CloseDocumentCommand.ExecuteAsync(readme);
            vm.RightTab = MainViewModel.GoalsTab;
            vm.ActiveDocument = doc;

            // A side-by-side diff of the file against its last commit, after one edit.
            doc.Document.Insert(0, "-- a line added for the diff\n");
            await vm.DiffActiveWithHeadAsync();
            DiffWindow? diff = window.OwnedWindows.OfType<DiffWindow>().LastOrDefault();
            Check(diff is not null && diff.View.Changes.Count == 1 && diff.View.Summary.Contains("+1 −0", StringComparison.Ordinal)
                && diff.View.Request.LeftTitle.StartsWith("Basic.lean at HEAD (", StringComparison.Ordinal),
                $"Compare with the Last Commit opens a side-by-side diff with the one change ({diff?.View.Summary})");
            diff?.View.Step(1);
            Check(diff?.View.CurrentChange == 0 && diff.View.Rows[0] == new LeanStudio.Core.Editing.DiffRow(LeanStudio.Core.Editing.DiffKind.Added, null, 0)
                && diff.View.LeftEditor.Document.LineCount == diff.View.RightEditor.Document.LineCount,
                "the two sides stay level, the added line blank on the left, and Next change goes to it");
            if (diff is not null)
            {
                Snap(diff, outDir, "05e-side-by-side-diff");
                diff.Close();
            }
            doc.Document.UndoStack.Undo();

            // On a long file, the two sides scroll together.
            string longLeft = string.Concat(Enumerable.Range(1, 300).Select(i => $"theorem t{i} : True := trivial\n"));
            vm.ShowDiff(new DiffRequest("Long", "before", longLeft, "after", longLeft.Replace("theorem t250 ", "theorem t250' ", StringComparison.Ordinal), "Long.lean"));
            DiffWindow? longDiff = window.OwnedWindows.OfType<DiffWindow>().LastOrDefault();
            longDiff?.View.Step(1);
            double LeftAt() => longDiff!.View.LeftEditor.TextArea.TextView.ScrollOffset.Y;
            double RightAt() => longDiff!.View.RightEditor.TextArea.TextView.ScrollOffset.Y;
            Check(longDiff is not null && await WaitFor(() => RightAt() > 1000 && Math.Abs(RightAt() - LeftAt()) < 1, 5),
                $"on a long file, Next change scrolls both sides to it, together ({(longDiff is null ? 0 : LeftAt()):F0} and {(longDiff is null ? 0 : RightAt()):F0} px)");
            longDiff?.Close();

            // The integrated terminal: a real shell, started in the project's folder when the tab is first shown.
            vm.BottomTab = MainViewModel.TerminalPanel;
            Check(await WaitFor(() => vm.Terminal is not null, 20), $"showing the Terminal tab starts a shell ({vm.TerminalStatus})");
            if (vm.Terminal is LeanStudio.App.Services.TerminalSession shell)
            {
                shell.Run("echo leanstudio-$((6*7)) && lake --version");
                Check(await WaitFor(() => shell.ScreenText.Contains("leanstudio-42", StringComparison.Ordinal) && shell.ScreenText.Contains("Lake version", StringComparison.Ordinal), 30),
                    "it runs commands, with lake on its path");
                window.UpdateLayout();
                TerminalView? tv = window.GetVisualDescendants().OfType<TerminalView>().FirstOrDefault();
                Check(tv is { IsEffectivelyVisible: true } && shell.Term.Cols > 40 && shell.Term.Cols == tv.FitSize().Cols,
                    $"its screen fits the panel ({shell.Term.Cols}×{shell.Term.Rows})");
                Snap(window, outDir, "05f-terminal");
                int pid = shell.Pid;
                await vm.KillTerminalCommand.ExecuteAsync(null);
                static bool Alive(int id)
                {
                    try
                    {
                        using var p = System.Diagnostics.Process.GetProcessById(id);
                        return !p.HasExited;
                    }
                    catch (ArgumentException)
                    {
                        return false;
                    }
                }
                Check(vm.Terminal is null && await WaitFor(() => !Alive(pid), 5), "Stop ends the shell");
            }
            vm.BottomTab = MainViewModel.ProblemsPanel;

            // AI completion as you type, with a stand-in model: what Lean accepts is shown as grey text, Tab takes it.
            string inlineFile = Path.Combine(proofsDir, "Inline.lean");
            try
            {
                File.WriteAllText(inlineFile, "theorem comm_inline (a b : Nat) : a + b = b + a := by\n");
                DocumentViewModel il = (await vm.OpenFileAsync(inlineFile))!;
                await WaitFor(() => !il.IsProcessing, 60);
                var good = new LeanStudio.Snapshot.ScriptedModel("```lean\nomega\n```");
                vm.ModelOverride = good;
                vm.Settings.AiCompletions = true;
                ed.ApplySettings(vm.Settings);
                il.Document.Insert(il.Document.TextLength, "  ");
                ed.TextEditor.CaretOffset = il.Document.TextLength;
                Check(await WaitFor(() => ed.Suggestion is { Text: "omega", Checked: true }, 90),
                    $"after a pause, the model's suggestion is shown as grey text, once Lean has checked it ({good.Asked} asked)");
                Snap(window, outDir, "05g-ai-inline");
                Check(ed.AcceptSuggestion() && il.Document.Text.EndsWith("  omega", StringComparison.Ordinal) && ed.Suggestion is null,
                    "Tab takes it into the text");
                var bad = new LeanStudio.Snapshot.ScriptedModel("exact Nat.no_such_lemma");
                vm.ModelOverride = bad;
                il.Document.Insert(il.Document.TextLength, "\n  ");
                ed.TextEditor.CaretOffset = il.Document.TextLength;
                Check(await WaitFor(() => bad.Asked > 0, 30) && !await WaitFor(() => ed.Suggestion is not null, 8),
                    "a suggestion Lean rejects is never shown");
                il.Document.UndoStack.Undo();
                il.Document.UndoStack.Undo();
                il.Document.UndoStack.Undo();
                await vm.CloseDocumentCommand.ExecuteAsync(il);
            }
            finally
            {
                vm.ModelOverride = null;
                vm.Settings.AiCompletions = false;
                ed.ApplySettings(vm.Settings);
                File.Delete(inlineFile);
            }
            vm.ActiveDocument = doc;
        }

        Console.WriteLine("prove it, why not proved, timing, walkthrough");
        vm.ActiveDocument = doc;
        vm.SidebarTab = MainViewModel.FilesTab;
        doc.Reveal(20, 2); // the sorry in `unfinished` (a * b = b * a)
        await vm.ProveAsync(false);
        SearchResultView? found = vm.Info.Search.Results.FirstOrDefault();
        Check(found?.Result.Best is not null, $"Prove It finds a tactic that proves a * b = b * a ({vm.Info.Search.Status})");
        Console.WriteLine("    closes it: " + string.Join(", ", found?.Result.Successes.Select(t => t.Replacement) ?? []));
        Snap(window, outDir, "16-prove-it");
        if (found?.Shown.FirstOrDefault(t => t.Closes) is TrialView use)
        {
            vm.Info.Search.UseCommand.Execute(use);
            Check(found.IsApplied && !doc.Document.Text.Contains("  sorry", StringComparison.Ordinal), $"using it replaces the sorry with {use.Trial.Replacement}");
            Check(await WaitFor(() => !doc.IsProcessing && !doc.Diagnostics.Any(d => d.Message.Contains("sorry", StringComparison.Ordinal)), 60), "and Lean accepts the proof");
            doc.Document.UndoStack.Undo();
            Check(doc.Document.Text == doc.SavedText, "one undo brings the sorry back");
        }
        vm.Info.Search.CloseCommand.Execute(null);

        await vm.WhyNotProvedAsync("unfinished");
        Check(vm.Verification.Trails.Count == 1 && vm.Verification.TrailTitle.Contains("unfinished uses sorry", StringComparison.Ordinal),
            $"Tenet explains why unfinished is not fully proved ({vm.Verification.TrailTitle})");
        await vm.WhyNotProvedAsync("not_not_elim");
        Check(vm.Verification.Trails.FirstOrDefault()?.Links.Select(l => l.Name).SequenceEqual(["not_not_elim", "em'"]) == true
            && vm.Verification.Trails[0].Links[0].Where == "Basic.lean:15", "and traces not_not_elim to the axiom em' it uses, with where each is written");
        Snap(window, outDir, "17-why-not-proved");
        vm.Verification.OpenLinkCommand.Execute(vm.Verification.Trails[0].Links[1]); // em'
        Check(await WaitFor(() => vm.ActiveDocument?.Path == doc.Path && doc.CaretLine == 12, 5), $"a link in the chain opens where it is written (line {doc.CaretLine + 1})");

        string slowFile = Path.Combine(proofsDir, "Slow.lean");
        string walkFile = Path.Combine(Path.GetTempPath(), $"leanstudio-walk-{Environment.ProcessId}.html");
        try
        {
            await File.WriteAllTextAsync(slowFile, "theorem slow (x y z w : Int) (h1 : 3*x + 5*y - 7*z + 11*w = 13) (h2 : 2*x - 9*y + 4*z - w = 8)\n"
                + "    (h3 : x + y + z + w = 1) (h4 : 6*x - 2*y + 3*z - 5*w = 21) : 17*x + 3*y - 2*z + w ≠ 1000 := by\n  omega\n\n"
                + "theorem quick (a b : Nat) : a + b = b + a := by\n  omega\n");
            DocumentViewModel sd = (await vm.OpenFileAsync(slowFile))!;
            await vm.ProfileFileAsync();
            Check(vm.TimingItems.FirstOrDefault()?.Declaration.StartsWith("theorem slow", StringComparison.Ordinal) == true && sd.Timings.Count > 0,
                $"profiling finds the slow theorem ({vm.TimingStatus})");
            // omega's proof is checked by the kernel in a task of its own, and on a loaded CI runner that task's time
            // includes waiting for a thread, so it can outweigh omega itself: either is the right answer here.
            static bool OmegasCost(string? what) => what is not null
                && (what.Contains("omega", StringComparison.Ordinal) || what.Contains("typechecking declarations [slow", StringComparison.Ordinal));
            Check(OmegasCost(vm.TimingItems.FirstOrDefault()?.HotSpot), $"and that omega is where its time goes ({vm.TimingItems.FirstOrDefault()?.HotSpot})");
            Check(vm.FlameRoot?.Children.Any(c => c.Text == "slow") == true && vm.ProfileDetailTitle == "The whole file",
                "the flame graph starts on the whole file, a box per declaration");
            Check(vm.ProfileCategories.Any(c => c.Name == "tactic execution") && vm.ProfileLines.Any(l => l.Name == "tactic execution of omega"),
                "Lean's own profiler gives its categories and names the tactic");
            Check(vm.ProfileCounterBars.Count > 0, $"the counters say what the file made Lean do ({vm.ProfileCounterBars.FirstOrDefault()?.Name})");
            Check(window.FindControl<Grid>("CenterGrid")?.RowDefinitions[3].Height.Value >= 340, "the bottom panel grows to make room for the profile");
            vm.SelectedTiming = vm.TimingItems[0];
            Check(vm.FlameRoot?.Text == "slow" && vm.ProfileDetailTitle.StartsWith("slow (line 1)", StringComparison.Ordinal), "picking a declaration shows its own trace");
            Check(vm.LineCosts.FirstOrDefault() is { Line: 2, Code: "omega" } && vm.HotSteps.Take(2).Any(h => h.Name == "omega") && OmegasCost(vm.HotSteps.FirstOrDefault()?.Name),
                $"its cost is put on the omega line, and omega leads the bottom-up list ({vm.LineCosts.FirstOrDefault()?.Code}; {string.Join(", ", vm.HotSteps.Take(3).Select(h => h.Name))})");
            Check(sd.Timings[0].LineCosts.ContainsKey(2), "and the editor marks the omega line with its time");
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            FlameGraph? flame = window.GetVisualDescendants().OfType<FlameGraph>().FirstOrDefault();
            Check(flame is { IsEffectivelyVisible: true, Bounds.Height: > 40, Bounds.Width: > 100 } && flame.Root?.Text == "slow",
                $"the flame graph is drawn in the Profiler panel ({(flame is null ? "not found" : $"{flame.Bounds.Width:F0}×{flame.Bounds.Height:F0}, visible {flame.IsEffectivelyVisible}, root {flame.Root?.Text}")})");
            Snap(window, outDir, "18-timing");
            if (flame?.Root?.DescendantsAndSelf().FirstOrDefault(n => n.Text == "omega") is ProfileNode omega)
            {
                flame.ZoomTo(omega);
                Check(flame.Focused == omega, "and zooms in on a step");
            }

            vm.SetProfileBaselineCommand.Execute(null);
            sd.Document.Replace(sd.Document.Text.IndexOf("  omega", StringComparison.Ordinal), "  omega".Length, "  sorry");
            await vm.ProfileFileAsync();
            TimingItem? after = vm.TimingItems.FirstOrDefault(t => t.Timing.Name == "slow");
            Check(vm.TimingStatus.Contains("Against the profile of ", StringComparison.Ordinal)
                && (after?.IsFaster == true || vm.TimingStatus.Contains("No longer measurable: slow", StringComparison.Ordinal)),
                $"with a baseline, a profile after an edit says what changed ({after?.Change}; {vm.TimingStatus})");
            sd.Document.UndoStack.Undo();
            vm.ClearProfileBaselineCommand.Execute(null);

            vm.ProfileHeartbeats = true;
            sd.Reveal(2, 2);
            await vm.ProfileDeclarationAsync();
            Check(vm.TimingItems.Count == 1 && vm.TimingItems[0].Time.EndsWith(" hb", StringComparison.Ordinal) && vm.TimingItems[0].OfLimit.Length > 0
                && vm.Profile?.OnlyLine == 0, $"one declaration, in heartbeats, with its share of maxHeartbeats ({vm.TimingItems.FirstOrDefault()?.Time}, {vm.TimingItems.FirstOrDefault()?.OfLimit})");
            vm.ProfileHeartbeats = false;
            Snap(window, outDir, "18b-profiler-heartbeats");
            Check(await WaitFor(() => !sd.IsProcessing, 60) && await vm.WriteWalkthroughAsync(walkFile)
                && File.ReadAllText(walkFile).Contains("<h2>quick", StringComparison.Ordinal), "the proofs are written out as a walkthrough web page");
            Check(LeanStudio.Core.Proofs.Walkthrough.MissingOnWeb(sd.Document.Text).Count == 0, "and the file can be shared to the web editor as it is");
            await vm.ProfileProjectAsync();
            Check(vm.ProfiledFiles.Any(f => f.Name == "Slow.lean" && !f.Failed) && vm.TimingItems.FirstOrDefault()?.Where == "Slow.lean:1",
                $"profiling the project lists its files and the costliest declaration of all ({vm.TimingStatus})");
            vm.ShowProfiledFileCommand.Execute(vm.ProfiledFiles.First(f => f.Name == "Basic.lean"));
            Check(vm.Profile?.Path.EndsWith("Basic.lean", StringComparison.Ordinal) == true, "and one file of it can be looked at alone");

            // Profiling as you edit, from the running server.
            vm.ActiveDocument = sd;
            vm.ProfileLive = true;
            Check(await WaitFor(() => vm.Profile is { Live: true } p && p.Declarations.Any(x => x.Name == "slow" && x.Value > 0.1), 90) && sd.Timings.Any(t => t.Name == "slow"),
                $"live profiling shows the slow theorem, in the panel and the editor ({vm.TimingStatus})");
            int omegaAt = sd.Document.Text.IndexOf("  omega", StringComparison.Ordinal);
            sd.Document.Replace(omegaAt, "  omega".Length, "  sorry");
            Check(await WaitFor(() => vm.Profile is { Live: true } p && !p.Declarations.Any(x => x.Name == "slow" && x.Value > 0.1), 60),
                $"and follows an edit that makes it cheap ({vm.TimingStatus})");
            sd.Document.UndoStack.Undo();
            string liveUri = Scratch.UriFor(sd.Path, "Live");
            vm.ProfileLive = false;
            Check(await WaitFor(() => vm.Server?.IsOpen(liveUri) == false, 10), "turning it off closes Lean's copy of the file");

            CheckReport? check = await vm.CheckRegressionsAsync("HEAD");
            Check(check is { Passed: true } && check.Files.Any(f => f.Path == slowFile) && vm.TimingItems.Any(t => t.Timing.Name == "slow" && t.Change == "new"),
                $"the regression check profiles the files changed since HEAD, now and then ({vm.TimingStatus})");
            await vm.CloseDocumentCommand.ExecuteAsync(sd);
        }
        finally
        {
            File.Delete(slowFile);
            File.Delete(walkFile);
        }
        vm.ActiveDocument = doc;

        await vm.CompareWithRevisionAsync("HEAD");
        Check(vm.BaselineLabel.StartsWith("HEAD (", StringComparison.Ordinal) && vm.TimingStatus.Contains("Against HEAD (", StringComparison.Ordinal),
            $"a file can be compared with its last commit ({vm.TimingStatus})");
        Check(await WaitFor(() => vm.SavedProfiles().Count > 0, 10), $"profiles are saved, to compare with later ({vm.SavedProfiles().FirstOrDefault()?.Describe()})");
        vm.ClearProfileBaselineCommand.Execute(null);

        Console.WriteLine("counterexamples, extract as lemma, the REPL, the project map");
        string falseFile = Path.Combine(proofsDir, "Falsehood.lean");
        try
        {
            await File.WriteAllTextAsync(falseFile,
                "theorem squares (n : Nat) (h : n > 2) : n * n < 10 := by\n  sorry\n\n"
                + "theorem big (a b c : Nat) (h1 : a > 2) (h2 : b = a + 1) : a + b + c > 4 := by\n  have key : a + b > 4 := by sorry\n  omega\n");
            DocumentViewModel fd = (await vm.OpenFileAsync(falseFile))!;
            Check(await WaitFor(() => !fd.IsProcessing && fd.Diagnostics.Count > 0, 90), "a file with a false theorem opens");
            fd.Reveal(1, 3);
            await vm.ProveAsync(false);
            SearchResultView? refuted = vm.Info.Search.Results.FirstOrDefault();
            Check(refuted?.Counterexample == "✗ False when n = 4", $"Prove It says the goal is false, with a counterexample ({refuted?.Counterexample})");
            Snap(window, outDir, "20-counterexample");
            vm.Info.Search.CloseCommand.Execute(null);

            fd.Reveal(5, 30);
            string? problem = await vm.ExtractLemmaAtAsync("key_step");
            Check(problem is null && fd.Document.Text.StartsWith("theorem squares", StringComparison.Ordinal)
                && fd.Document.Text.Contains("theorem key_step {a b : Nat} (h1 : a > 2) (h2 : b = a + 1) : a + b > 4 := by", StringComparison.Ordinal)
                && fd.Document.Text.Contains("have key : a + b > 4 := by exact key_step (by assumption) (by assumption)", StringComparison.Ordinal),
                $"a goal is extracted as a lemma with just the hypotheses it needs ({problem})");
            Check(await WaitFor(() => !fd.IsProcessing && fd.Diagnostics.Count(d => d.Message.Contains("sorry", StringComparison.Ordinal)) == 2
                && !fd.Diagnostics.Any(d => d.Severity == LeanStudio.Lsp.DiagnosticSeverity.Error), 60), "and Lean accepts the file, with the sorry now in the new lemma");
            fd.Document.UndoStack.Undo();
            Check(fd.Document.Text == fd.SavedText, "one undo takes the extraction back");
            await vm.CloseDocumentCommand.ExecuteAsync(fd);
        }
        finally
        {
            File.Delete(falseFile);
        }

        vm.ActiveDocument = doc;
        doc.Reveal(20, 2);
        vm.BottomTab = MainViewModel.ReplPanel;
        vm.ReplInput = "double 21";
        await vm.RunReplCommand.ExecuteAsync(null);
        vm.ReplInput = "#check and_swap";
        await vm.RunReplCommand.ExecuteAsync(null);
        Check(vm.ReplEntries.Count == 2 && vm.ReplEntries[0].Output == "42" && vm.ReplEntries[1].Output.Contains("and_swap", StringComparison.Ordinal),
            $"the REPL evaluates in the file's context ({string.Join(" | ", vm.ReplEntries.Select(e => e.Output))})");
        Snap(window, outDir, "21-repl");

        LeanStudio.Core.Verification.ProjectMap? map = await vm.ShowProjectMapAsync();
        Check(map is not null && map.Nodes.Any(n => n.Name == "unfinished" && n.IsSource) && map.Nodes.Any(n => n.Name == "not_not_elim" && n.Status == LeanStudio.Core.Verification.MapStatus.RestsOnAxiom),
            "the project map shows each declaration and what it rests on");
        Check(await WaitFor(() => window.MapWindow is not null, 5), "in a window of its own");
        if (window.MapWindow is { } mw)
        {
            await Task.Delay(500);
            Snap(mw, outDir, "22-project-map");
            mw.View.Select("not_not_elim");
            Snap(mw, outDir, "23-project-map-selected");
            mw.Close();
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("proof-state map");
        string statesFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "SharedStates.lean");
        await File.WriteAllTextAsync(statesFile, SharedStatesSource);
        try
        {
            DocumentViewModel sd2 = (await vm.OpenFileAsync(statesFile))!;
            Check(await WaitFor(() => !sd2.IsProcessing, 90), "a file of proofs that share states elaborates");
            ProofStatesResult? states = await vm.CollectProofStatesAsync(wholeProject: false);
            Check(states is not null && states.Steps.Count == 8, $"the map reads every tactic step ({states?.Steps.Count} of 8)");
            Check(await WaitFor(() => window.StatesWindow is not null, 5), "in a window of its own");
            if (window.StatesWindow is { } sw)
            {
                Check(sw.Listed.Count > 0 && sw.Listed.All(n => n.Declarations.All(d => d.Contains("shared_", StringComparison.Ordinal))),
                    "compared exactly, the states listed are the ones shared_a and shared_b both reach");
                Check(sw.WebView is null, "with no web view here, the 3D view offers the browser instead");
                await Task.Delay(300);
                Snap(sw, outDir, "23b-proof-states");
                sw.ShowLevel(LeanStudio.Core.Proofs.StateMatch.Shape);
                Check(sw.Listed.Any(n => n.Declarations.Any(d => d.EndsWith("shape_a", StringComparison.Ordinal)) && n.Declarations.Any(d => d.EndsWith("shape_b", StringComparison.Ordinal))),
                    "compared by shape, shape_a and shape_b meet too");
                Snap(sw, outDir, "23c-proof-states-shape");
                sw.Close();
            }
            await vm.CloseDocumentAsync(sd2);
        }
        finally
        {
            File.Delete(statesFile);
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("for newcomers");
        vm.ActiveDocument = doc;
        Check(await WaitFor(() => vm.Outline.Any(o => o.Name == "and_swap" && o.Status == "✓") && vm.Outline.Any(o => o.Name == "unfinished" && o.Status == "◐"), 20),
            "the outline marks proved theorems ✓ and unfinished ones ◐");
        doc.Reveal(8, 2); // inside and_swap
        Check(await WaitFor(() => vm.Info.Goals.Any(g => g.English.StartsWith("In words:", StringComparison.Ordinal)), 20), "goals are read in plain English");
        Console.WriteLine("    " + vm.Info.Goals.First().English);

        vm.SidebarTab = MainViewModel.LearnTab;
        await vm.Learn.StartTutorialCommand.ExecuteAsync(null);
        DocumentViewModel? lesson = vm.ActiveDocument;
        Check(lesson?.Path.EndsWith("01_Hello.lean", StringComparison.Ordinal) == true, "the tutorial opens lesson 1");
        Check(await WaitFor(() => lesson!.Diagnostics.Any(d => d.Message.Contains("sorry", StringComparison.Ordinal)) && !lesson.IsProcessing, 90), "the lesson's exercises show as unfinished");
        Check(lesson!.Diagnostics.Any(d => d.Severity == LeanStudio.Lsp.DiagnosticSeverity.Information && d.Message.Trim() == "4"), "#eval 2 + 2 gives 4 (shown at the end of its line)");
        MessageView? explained = null;
        lesson.Reveal(lesson.Document.Text.Split('\n').ToList().FindIndex(l => l.StartsWith("def addOne", StringComparison.Ordinal)), 5);
        Check(await WaitFor(() => (explained = vm.Info.Messages.FirstOrDefault(m => m.HasExplanation)) is not null, 20), "the sorry warning is explained in plain words");
        Snap(window, outDir, "09-tutorial");
        lesson.Document.Text = LeanStudio.Core.Learn.Tutorial.Solved(LeanStudio.Core.Learn.Tutorial.Lessons[0]);
        Check(await WaitFor(() => vm.Learn.Lessons[0].Done, 90), "solving it ticks lesson 1 off");
        Check(vm.Learn.Progress.StartsWith("1 of 10", StringComparison.Ordinal), $"and the progress says so ({vm.Learn.Progress})");
        await lesson.SaveAsync();

        await vm.Learn.OpenPlaygroundCommand.ExecuteAsync(null);
        DocumentViewModel? play = vm.ActiveDocument;
        Check(play?.Path.EndsWith("Playground.lean", StringComparison.Ordinal) == true, "the playground opens");
        vm.Learn.InsertSymbolCommand.Execute(vm.Learn.SymbolGroups[0].Symbols[0]);
        Check(play!.Document.Text.Contains('∀', StringComparison.Ordinal), "a click in the symbol palette inserts ∀");
        play.Document.Text = play.Document.Text.Replace("∀", "", StringComparison.Ordinal);
        window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!.InsertSnippet(LeanStudio.Core.Learn.Snippets.All.Single(s => s.Name == "Program with main"));
        await play.SaveAsync();
        Check(await WaitFor(() => vm.CanRun, 10), "a file with main gets a Run button");
        await vm.RunProgramCommand.ExecuteAsync(null);
        Check(vm.Output.Text.Contains("Hello from Lean!", StringComparison.Ordinal), "▶ Run shows the program's output");
        vm.Learn.SelectedTheorem = vm.Learn.Theorems.First(t => t.LeanName == "Nat.add_comm");
        await vm.Learn.TryTheoremCommand.ExecuteAsync(null);
        Check(play.Document.Text.Contains("#print axioms Nat.add_comm", StringComparison.Ordinal), "a famous theorem lands in the open playground");
        Check(await WaitFor(() => play.Diagnostics.Any(d => d.Message.Contains("'Nat.add_comm' depends on axioms", StringComparison.Ordinal)
            || d.Message.Contains("'Nat.add_comm' does not depend on any axioms", StringComparison.Ordinal)), 60), "and Lean shows its statement and what it rests on");
        vm.BottomTab = MainViewModel.OutputPanel;
        await Task.Delay(300);
        Check(((TextEditor)window.FindControl<LeanStudio.App.Editor.OutputView>("OutputView")!.Content!).TextArea.TextView.VisualLines.Count > 3, "the Output panel shows its latest lines");
        Snap(window, outDir, "10-playground");

        Console.WriteLine("light theme");
        vm.ActiveDocument = doc;
        vm.SidebarTab = MainViewModel.FilesTab;
        vm.BottomTab = MainViewModel.ProblemsPanel;
        doc.Reveal(16, 14);
        window.SetTheme("Light");
        await Task.Delay(500);
        Check(Application.Current!.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light, "the light theme applies");
        Snap(window, outDir, "19-light");
        window.SetTheme("Dark");
        await Task.Delay(300);

        Console.WriteLine("editor intelligence: semantic colours, inlay hints, occurrences, callers, traces");
        string smartFile = Path.Combine(proofsDir, "Smart.lean");
        try
        {
            await File.WriteAllTextAsync(smartFile,
                "def lengthOf (xs : List α) : Nat := xs.length\n\n"
                + "def square (n : Nat) : Nat := n * n\n\n"
                + "def usesSquare := square 3 + square 4\n\n"
                + "example : Inhabited (Nat × Bool) := by\n"
                + "  set_option trace.Meta.synthInstance true in\n"
                + "  exact inferInstance\n");
            DocumentViewModel sm = (await vm.OpenFileAsync(smartFile))!;
            var smartEditor = window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!;
            Check(await WaitFor(() => !sm.IsProcessing && smartEditor.SemanticTokenCount > 0, 90), $"Lean's semantic tokens colour the variables ({smartEditor.SemanticTokenCount})");
            Check(await WaitFor(() => smartEditor.InlayHintLabels.Any(l => l.Contains('α', StringComparison.Ordinal)), 30),
                $"an inlay hint shows the implicit α Lean binds ({string.Join(", ", smartEditor.InlayHintLabels)})");
            sm.Reveal(4, 20);
            Check(await WaitFor(() => smartEditor.HasOccurrences, 15), "every use of the name at the cursor is highlighted");
            sm.Reveal(2, 5);
            await vm.ShowCallersCommand.ExecuteAsync(null);
            Check(vm.References.Count == 2 && vm.References.All(r => r.Text.StartsWith("usesSquare", StringComparison.Ordinal)) && vm.ReferencesTitle == "Used by (1)",
                $"Who Uses This lists where square is used ({vm.ReferencesTitle})");
            sm.Reveal(8, 4);
            Check(await WaitFor(() => vm.Info.Messages.Any(m => m.HasTraces), 30), "a trace shows as a tree in the Tactic State");
            TraceNodeView? root = vm.Info.Messages.SelectMany(m => m.Traces).FirstOrDefault();
            Check(root?.Class == "[Meta.synthInstance]" && root.Text.Contains("Inhabited (Nat × Bool)", StringComparison.Ordinal), $"its root is the instance search ({root?.Class} {root?.Text})");
            if (root is not null)
            {
                root.IsExpanded = true;
                Check(await WaitFor(() => root.Children.Count > 0 && root.Children[0].Class.Length > 0, 15), "expanding it fetches its steps from Lean");
            }
            vm.BottomTab = MainViewModel.ReferencesPanel;
            await Task.Delay(300);
            Snap(window, outDir, "28-editor-intelligence");
            await vm.CloseDocumentCommand.ExecuteAsync(sm);
        }
        finally
        {
            File.Delete(smartFile);
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("Vim mode");
        string vimFile = Path.Combine(proofsDir, "VimCheck.lean");
        try
        {
            await File.WriteAllTextAsync(vimFile, "theorem t : True := by\n  skip\n  trivial\n");
            DocumentViewModel vd = (await vm.OpenFileAsync(vimFile))!;
            var vimEditor = window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!;
            vm.Settings.VimMode = true;
            vimEditor.ApplySettings(vm.Settings);
            vimEditor.TextEditor.CaretOffset = 0;
            var area = vimEditor.TextEditor.TextArea;
            area.PerformTextInput("jdd");
            Check(vd.Document.Text == "theorem t : True := by\n  trivial\n" && vm.VimStatus == "-- NORMAL --",
                $"Vim mode: typed keys are commands (jdd deletes a line) and the status bar shows the mode ({vm.VimStatus})");
            area.PerformTextInput("u");
            Check(vd.Document.Text == "theorem t : True := by\n  skip\n  trivial\n", "u undoes it through the editor's own undo");
            area.PerformTextInput("GkA");
            area.PerformTextInput(" -- done");
            Check(vm.VimStatus == "-- INSERT --" && vd.Document.Text.Contains("trivial -- done", StringComparison.Ordinal), "in insert mode typing is text again");
            vimEditor.Vim.Key("<Esc>");
            area.PerformTextInput("^ciwexact");
            vimEditor.Vim.Key("<Esc>");
            Check(vd.Document.Text.Contains("  exact -- done", StringComparison.Ordinal) && vm.VimStatus == "-- NORMAL --", $"operators with text objects work in the editor (ciw) [{vd.Document.Text.Replace("\n", "⏎")}] [{vm.VimStatus}]");
            Snap(window, outDir, "29-vim");
            // Unicode input in insert mode, and ⌘ shortcuts still the app's in normal mode.
            area.PerformTextInput("o");
            foreach (char c in "-- \\alpha ")
            {
                area.PerformTextInput(c.ToString());
            }
            vimEditor.Vim.Key("<Esc>");
            bool unicode = vd.Document.Text.Contains("-- α", StringComparison.Ordinal);
            string? vimOpened = null;
            void VimGrab(Window w)
            {
                vimOpened = w.Title;
                Dispatcher.UIThread.Post(w.Close);
            }
            DialogHooks.Opened += VimGrab;
            area.Focus();
            window.KeyPress(Avalonia.Input.Key.P, (OperatingSystem.IsMacOS() ? Avalonia.Input.RawInputModifiers.Meta : Avalonia.Input.RawInputModifiers.Control) | Avalonia.Input.RawInputModifiers.Shift, Avalonia.Input.PhysicalKey.None, null);
            await WaitFor(() => vimOpened is not null, 5);
            DialogHooks.Opened -= VimGrab;
            Check(unicode && vimOpened == "Type a command" && vm.VimStatus == "-- NORMAL --",
                $"in Vim mode \\alpha still types α in insert mode, and ⌘⇧P is still the app's ({vimOpened})");
            vm.Settings.VimMode = false;
            vimEditor.ApplySettings(vm.Settings);
            Check(vm.VimStatus == "", "and turning it off leaves ordinary editing");
            await vd.SaveAsync();
            await vm.CloseDocumentCommand.ExecuteAsync(vd);
        }
        finally
        {
            File.Delete(vimFile);
            vm.Settings.VimMode = false;
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("Lean's own infoview, for widgets");
        Uri infoviewPage = vm.StartInfoview();
        using (var http = new HttpClient())
        {
            string html = await http.GetStringAsync(infoviewPage);
            var js = await http.GetAsync(new Uri(infoviewPage, "iv/index.production.min.js"));
            var css = await http.GetAsync(new Uri(infoviewPage, "iv/index.css"));
            var noToken = await http.GetAsync(new Uri(infoviewPage.GetLeftPart(UriPartial.Path)));
            Check(html.Contains("loadRenderInfoview", StringComparison.Ordinal) && js.IsSuccessStatusCode && css.IsSuccessStatusCode
                && noToken.StatusCode == System.Net.HttpStatusCode.Forbidden,
                "the app serves Lean's infoview (with its widgets' runtime) to the browser, only with its token");
        }
        string widgetFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "WidgetDemo.lean");
        try
        {
            await File.WriteAllTextAsync(widgetFile, WidgetSource);
            DocumentViewModel wd = (await vm.OpenFileAsync(widgetFile))!;
            Check(await WaitFor(() => !wd.IsProcessing && wd.Diagnostics.All(d => d.Severity != LeanStudio.Lsp.DiagnosticSeverity.Error), 120), "a file with a user widget elaborates");
            wd.Reveal(WidgetLine, 3);
            Check(await WaitFor(() => vm.Info.HasWidgets, 30) && vm.Info.WidgetsLabel == "Widget", "the Tactic State says there is a widget at the cursor");
            vm.Info.OpenWidgetsCommand.Execute(null);
            Check(vm.RightTab == MainViewModel.InfoviewTab, "and its Widget chip opens the Infoview tab");
            InfoviewPane pane = window.Infoview;
            Border slot = window.FindControl<Border>("InfoviewSlot")!;
            Check(await WaitFor(() => pane.IsVisible && pane.UnavailableReason is not null, 10)
                && Math.Abs(pane.Bounds.Width - slot.Bounds.Width) < 1 && Math.Abs(pane.Bounds.Height - slot.Bounds.Height) < 1,
                "the infoview pane covers the tab (here, headless, it offers the browser instead of a web view)");
            Snap(window, outDir, "27-infoview-tab");
            vm.RightTab = MainViewModel.GoalsTab;
            Check(await WaitFor(() => !pane.IsVisible, 5), "and goes away with the tab");
            wd.Reveal(WidgetLine + 2, 3);
            Check(await WaitFor(() => !vm.Info.HasWidgets, 30), "off the widget, the chip goes too");
            await vm.CloseDocumentCommand.ExecuteAsync(wd);
        }
        finally
        {
            File.Delete(widgetFile);
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("C and the FFI");
        string nativeLean = Path.Combine(proofsDir, "Native.lean");
        string cDir = Path.Combine(repo, "samples", "Proofs", "c");
        string nativeC = Path.Combine(cDir, "native.c");
        try
        {
            Directory.CreateDirectory(cDir);
            await File.WriteAllTextAsync(nativeC, "#include <lean/lean.h>\n\nLEAN_EXPORT uint32_t proofs_add(uint32_t a, uint32_t b) {\n    return a + b;\n}\n");
            await File.WriteAllTextAsync(nativeLean, "/-- Adds in C. -/\n@[extern \"proofs_add\"]\nopaque add (a b : UInt32) : UInt32\n\n@[extern \"proofs_twice\"]\nopaque twice (s : @& String) : IO UInt64\n");
            DocumentViewModel nl = (await vm.OpenFileAsync(nativeLean))!;
            IReadOnlyList<LeanStudio.Core.Workflow.FfiProblem> ffi = await vm.CheckFfiNowAsync();
            Check(ffi.Count == 1 && ffi[0].Message.Contains("No C function proofs_twice", StringComparison.Ordinal)
                && vm.Problems.Any(p => p.Diagnostic.Source == "ffi"), "an @[extern] without its C function shows in Problems");
            nl.Reveal(2, 8);
            await vm.GoToDefinitionCommand.ExecuteAsync(null);
            Check(await WaitFor(() => vm.ActiveDocument?.Path == nativeC && vm.ActiveDocument.CaretLine == 2, 10), "go to definition on an @[extern] opens its C function");
            DocumentViewModel nc = vm.ActiveDocument!;
            if (LeanStudio.Lsp.CLanguageServer.Find() is not null)
            {
                Check(await WaitFor(() => vm.CServer?.IsRunning == true, 30), "clangd serves the C file, with Lean's headers");
                nc.Document.Insert(nc.Document.TextLength, "\nint broken(void) { return nope; }\n");
                Check(await WaitFor(() => nc.Diagnostics.Any(d => d.Message.Contains("nope", StringComparison.Ordinal)), 30)
                    && !nc.Diagnostics.Any(d => d.Message.Contains("lean.h", StringComparison.Ordinal)), "and reports C errors (and finds lean.h)");
                Snap(window, outDir, "27-ffi-c");
                nc.Document.UndoStack.Undo();
            }
            nc.Reveal(2, 25);
            await vm.GoToDefinitionCommand.ExecuteAsync(null);
            Check(await WaitFor(() => vm.ActiveDocument?.Path == nativeLean && vm.ActiveDocument.CaretLine == 1, 10), "and from the C function back to the Lean declaration");
            nl.Reveal(5, 8);
            await vm.WriteCStubCommand.ExecuteAsync(null);
            Check(await WaitFor(() => File.ReadAllText(nativeC).Contains("LEAN_EXPORT lean_obj_res proofs_twice(b_lean_obj_arg s, lean_obj_arg world)", StringComparison.Ordinal), 10),
                "Write C Stub writes the function with the signature Lean expects");
            Check((await vm.CheckFfiNowAsync()).Count == 0, "and then every binding has its C function");

            // New C Binding: a name and a type, and both sides are written.
            int prompts = 0;
            void AnswerBinding(Window w) => Dispatcher.UIThread.Post(async () =>
            {
                Button? ok = null;
                await WaitFor(() => (ok = w.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsDefault)) is not null, 10);
                if (prompts++ == 0 && w.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is TextBox box)
                {
                    box.Text = "addU64 (a b : UInt64) : UInt64"; // the second prompt, the C name, keeps its suggestion
                }
                ok?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            });
            vm.ActiveDocument = nl;
            nl.Reveal(nl.Document.LineCount - 1, 0);
            DialogHooks.Opened += AnswerBinding;
            await vm.NewFfiBindingCommand.ExecuteAsync(null);
            DialogHooks.Opened -= AnswerBinding;
            Check(nl.Document.Text.Contains("@[extern \"proofs_addu64\"]", StringComparison.Ordinal) && nl.Document.Text.Contains("opaque addU64 (a b : UInt64) : UInt64", StringComparison.Ordinal)
                && File.ReadAllText(nativeC).Contains("proofs_addu64(uint64_t a, uint64_t b)", StringComparison.Ordinal),
                "New C Binding writes the Lean declaration and its C function from a name and a type");
            await nl.SaveAsync();
            Check((await vm.CheckFfiNowAsync()).Count == 0, "and the two agree");
            foreach (DocumentViewModel d in vm.Documents.Where(d => d.Path == nativeC || d.Path == nativeLean).ToList())
            {
                await d.SaveAsync();
                await vm.CloseDocumentCommand.ExecuteAsync(d);
            }
        }
        finally
        {
            File.Delete(nativeLean);
            if (Directory.Exists(cDir))
            {
                Directory.Delete(cDir, true);
            }
            await vm.CheckFfiNowAsync();
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("for people who write a lot of Lean");
        string proofsRoot = Path.Combine(repo, "samples", "Proofs", "Proofs.lean");
        string rootText = await File.ReadAllTextAsync(proofsRoot);
        string tidyFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "Tidy.lean");
        // Answer the rename prompt and the alias confirmation as a person would.
        void Answer(Window w) => Dispatcher.UIThread.Post(async () =>
        {
            // Wait for the dialog's controls to be laid out, then type the new name (the prompt) and press OK.
            Button? ok = null;
            await WaitFor(() => (ok = w.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsDefault)) is not null, 10);
            if (w.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is TextBox box)
            {
                box.Text = "doubleIt";
            }
            ok?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        });
        try
        {
            Check(await vm.CreateFileAsync(Path.GetDirectoryName(tidyFile)!, "Tidy") is null
                && (await File.ReadAllTextAsync(proofsRoot)).Contains("import Proofs.Tidy", StringComparison.Ordinal),
                "a new module is imported by the library root, which imports every module");
            DocumentViewModel td = vm.ActiveDocument!;
            td.Document.Text = "import Proofs.Basic\n\n/-- Twice `n`. -/\ndef twiceIt (n : Nat) : Nat := 2 * n\n\ntheorem twiceIt_zero : twiceIt 0 = 0 := rfl\n\ndef undocumented : Nat := twiceIt 1\n";
            await td.SaveAsync();
            Check(await WaitFor(() => !td.IsProcessing, 60), "it elaborates");
            LeanStudio.Core.Workflow.ImportReport? imports = await vm.RemoveUnusedImportsAsync();
            Check(imports?.Removable.Select(r => r.Module).SequenceEqual(["Proofs.Basic"]) == true && !td.Document.Text.Contains("import Proofs.Basic", StringComparison.Ordinal),
                "Remove Unused Imports takes out the import nothing uses, as one edit");
            string tidied = td.Document.Text;
            td.Document.UndoStack.Undo();
            bool importBack = td.Document.Text.StartsWith("import Proofs.Basic", StringComparison.Ordinal);
            td.Document.UndoStack.Redo();
            Check(importBack && td.Document.Text == tidied, "and one undo brings it back");
            IReadOnlyList<LeanStudio.Core.Workflow.LintFinding> lint = await vm.LintFileAsync();
            Check(lint.Any(f => f.Linter == "linter.missingDocs" && f.Line == 6) && vm.Problems.Any(p => p.Diagnostic.Source == "lint"),
                "Lint File runs the linters CI runs and lists what they find in Problems");
            Snap(window, outDir, "28-lint");
            Check(await WaitFor(() => !td.IsProcessing, 60), "Lean has the saved file");
            td.Reveal(2, 6); // on twiceIt, where it is declared
            DialogHooks.Opened += Answer;
            await vm.RenameSymbolCommand.ExecuteAsync(null);
            DialogHooks.Opened -= Answer;
            Check(td.Document.Text.Contains("def doubleIt", StringComparison.Ordinal)
                && td.Document.Text.Contains("@[deprecated doubleIt (since := ", StringComparison.Ordinal)
                && td.Document.Text.Contains("def twiceIt : type_of% @doubleIt := @doubleIt", StringComparison.Ordinal),
                "renaming a declaration keeps the old name as a deprecated alias");
            await Task.Delay(500);
            Check(await WaitFor(() => !td.IsProcessing, 60) && td.Diagnostics.All(x => x.Severity != LeanStudio.Lsp.DiagnosticSeverity.Error), "and Lean accepts it");
            Snap(window, outDir, "29-rename-alias");
            await td.SaveAsync();
            await vm.CloseDocumentCommand.ExecuteAsync(td);
        }
        finally
        {
            DialogHooks.Opened -= Answer;
            File.Delete(tidyFile);
            await File.WriteAllTextAsync(proofsRoot, rootText);
            string built = Path.Combine(repo, "samples", "Proofs", ".lake", "build");
            foreach (string f in Directory.Exists(built) ? Directory.GetFiles(built, "Tidy.*", SearchOption.AllDirectories) : [])
            {
                File.Delete(f); // Lint File built it
            }
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("split editor");
        vm.ActiveDocument = doc;
        vm.SplitEditorCommand.Execute(null);
        Check(vm.IsSplit && vm.SplitDocument == doc && window.SplitEditorControl.Document == doc, "Split Editor shows the file on both sides");
        DocumentViewModel second = vm.Documents.First(d => d != doc && d.IsLean);
        vm.SplitDocument = second;
        vm.EditorFocused(split: true);
        Check(vm.ActiveDocument == second && vm.PrimaryDocument == doc && window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!.Document == doc,
            "focusing the right side makes its file the active one, and the left side keeps its own");
        await Task.Delay(300);
        Check(window.SplitEditorControl.Bounds.Width > 300 && window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!.Bounds.Width > 300, "the two sides share the width");
        Snap(window, outDir, "30-split-editor");
        vm.EditorFocused(split: false);
        Check(vm.ActiveDocument == doc, "and focusing the left side makes its file the active one again");
        vm.EditorFocused(split: true);
        vm.CloseSplitCommand.Execute(null);
        Check(!vm.IsSplit && vm.ActiveDocument == doc, "closing the split goes back to the left side's file");

        Console.WriteLine("several cursors");
        string multiFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "Cursors.lean");
        try
        {
            await File.WriteAllTextAsync(multiFile, "example (a b : Nat) (h1 : a = b) (h2 : b = a) : True := by\n  have k1 := h1\n  have k2 := h2\n  trivial\n");
            DocumentViewModel md = (await vm.OpenFileAsync(multiFile))!;
            var ed = window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!;
            AvaloniaEdit.Editing.TextArea area = ed.TextEditor.TextArea;
            void Press(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods = Avalonia.Input.KeyModifiers.None) =>
                area.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = key, KeyModifiers = mods, Source = area });
            var cmd = OperatingSystem.IsMacOS() ? Avalonia.Input.KeyModifiers.Meta : Avalonia.Input.KeyModifiers.Control;
            string before = md.Document.Text;
            area.Caret.Offset = md.Document.Text.IndexOf("k1", StringComparison.Ordinal);
            Press(Avalonia.Input.Key.D, cmd); // selects k1
            area.Selection = AvaloniaEdit.Editing.Selection.Create(area, area.Selection.SurroundingSegment.Offset, area.Selection.SurroundingSegment.Offset + 1); // just "k"
            Press(Avalonia.Input.Key.D, cmd); // and the next k
            Check(ed.MultiCursor.Cursors.Count == 2, "⌘D adds the next occurrence of the selection");
            area.PerformTextInput("hyp");
            Check(md.Document.Text.Contains("have hyp1 := h1\n  have hyp2 := h2", StringComparison.Ordinal), "typing goes in at every cursor");
            Press(Avalonia.Input.Key.Back);
            Check(md.Document.Text.Contains("have hy1 := h1\n  have hy2 := h2", StringComparison.Ordinal), "and so does Backspace");
            Snap(window, outDir, "31-cursors");
            ed.TextEditor.Undo();
            ed.TextEditor.Undo();
            Check(md.Document.Text == before && !ed.MultiCursor.IsActive, "each edit at every cursor is one undo step, and undo goes back to one cursor");
            area.ClearSelection();
            area.Caret.Offset = md.Document.Text.IndexOf("have k1", StringComparison.Ordinal);
            Press(Avalonia.Input.Key.Down, cmd | Avalonia.Input.KeyModifiers.Alt);
            Press(Avalonia.Input.Key.Down, cmd | Avalonia.Input.KeyModifiers.Alt);
            Check(ed.MultiCursor.Cursors.Count == 3, "⌘⌥↓ adds a cursor on each line below");
            area.PerformTextInput("-- ");
            Check(md.Document.Text.Contains("  -- have k1 := h1\n  -- have k2 := h2\n  -- trivial", StringComparison.Ordinal), "so three lines are commented at once: " + md.Document.Text.Replace("\n", "⏎"));
            Press(Avalonia.Input.Key.Escape);
            Check(!ed.MultiCursor.IsActive, "Escape goes back to one cursor");
            ed.TextEditor.Undo();
            // A column selection (⌥-drag): typing replaces the column on every line.
            area.Selection = new AvaloniaEdit.Editing.RectangleSelection(area,
                new AvaloniaEdit.TextViewPosition(2, 8), new AvaloniaEdit.TextViewPosition(3, 9)); // the k of k1 and k2 (columns count from 1)
            area.PerformTextInput("g");
            Check(md.Document.Text.Contains("have g1 := h1\n  have g2 := h2", StringComparison.Ordinal), "a column selection replaces the same columns on every line: " + md.Document.Text.Replace("\n", "⏎"));
            md.ReplaceAll(before);
            await md.SaveAsync();
            await vm.CloseDocumentCommand.ExecuteAsync(md);
        }
        finally
        {
            File.Delete(multiFile);
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("keyboard: your own shortcuts, and Emacs's keys");
        string keysFile = MainWindow.KeybindingsPath;
        string emacsFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "Keys.lean");
        try
        {
            File.Delete(keysFile);
            await window.EditKeybindingsAsync();
            Check(File.Exists(keysFile) && vm.ActiveDocument?.Path == keysFile && vm.ActiveDocument.Document.Text.Contains("//   Lean: Prove It", StringComparison.Ordinal),
                "keybindings.json opens, listing every command to bind");
            await vm.CloseDocumentCommand.ExecuteAsync(vm.ActiveDocument);
            await File.WriteAllTextAsync(keysFile, "[ { \"key\": \"Cmd+Alt+J\", \"command\": \"View: Split Editor\" } ]");
            Check(window.LoadUserKeys() == 1, "a shortcut of one's own is read");
            vm.ActiveDocument = doc;
            var cmdKey = OperatingSystem.IsMacOS() ? Avalonia.Input.KeyModifiers.Meta : Avalonia.Input.KeyModifiers.Control;
            window.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.J, KeyModifiers = cmdKey | Avalonia.Input.KeyModifiers.Alt, Source = window });
            Check(vm.IsSplit, "and runs its command");
            vm.CloseSplitCommand.Execute(null);

            await File.WriteAllTextAsync(emacsFile, "theorem t : True := by\n  trivial\n");
            DocumentViewModel ed = (await vm.OpenFileAsync(emacsFile))!;
            vm.Settings.EmacsMode = true;
            var emacsEditor = window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!;
            AvaloniaEdit.Editing.TextArea emacsArea = emacsEditor.TextEditor.TextArea;
            void Emacs(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods) =>
                emacsArea.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = key, KeyModifiers = mods, Source = emacsArea });
            var C = Avalonia.Input.KeyModifiers.Control;
            emacsArea.ClearSelection();
            emacsArea.Caret.Offset = 0;
            Emacs(Avalonia.Input.Key.E, C);
            Check(emacsArea.Caret.Offset == 22, "Emacs keys: C-e goes to the end of the line");
            Emacs(Avalonia.Input.Key.N, C);
            Emacs(Avalonia.Input.Key.A, C);
            Emacs(Avalonia.Input.Key.K, C);
            Check(ed.Document.Text == "theorem t : True := by\n\n", "C-k kills the rest of the line");
            Emacs(Avalonia.Input.Key.Y, C);
            Check(ed.Document.Text == "theorem t : True := by\n  trivial\n", "and C-y yanks it back");
            Emacs(Avalonia.Input.Key.X, C);
            Check(vm.VimStatus == "C-x-", "the status bar shows a pending C-x");
            Emacs(Avalonia.Input.Key.S, C);
            Check(!ed.IsDirty && vm.VimStatus == "", "and C-x C-s saves");
            Snap(window, outDir, "32-emacs");

            vm.Settings.EmacsMode = false;
            await File.WriteAllTextAsync(MainWindow.AbbreviationsPath, "{ \"zeta5\": \"ζ(5)\" }");
            Check(window.LoadAbbreviations() == 1, "an abbreviation of one's own is read from abbreviations.json");
            emacsArea.ClearSelection();
            emacsArea.Caret.Offset = ed.Document.TextLength;
            foreach (char ch in "\\zeta5 ")
            {
                emacsArea.PerformTextInput(ch.ToString());
            }
            Check(ed.Document.Text.EndsWith("ζ(5) ", StringComparison.Ordinal), "and typing \\zeta5 gives ζ(5)");
        }
        finally
        {
            File.Delete(MainWindow.AbbreviationsPath);
            window.LoadAbbreviations();
            vm.Settings.EmacsMode = false;
            File.Delete(keysFile);
            window.LoadUserKeys();
            if (vm.Documents.FirstOrDefault(d => d.Path == emacsFile) is DocumentViewModel open)
            {
                await open.SaveAsync(); // closing an unsaved file asks, and nobody answers here
                await vm.CloseDocumentCommand.ExecuteAsync(open);
            }
            File.Delete(emacsFile);
        }
        vm.ActiveDocument = doc;

        Console.WriteLine("screen readers");
        {
            // What a screen reader announces for each control (Avalonia's automation peers: UI Automation on
            // Windows, the accessibility API on macOS).
            var unnamed = window.GetVisualDescendants().OfType<Control>()
                .Where(c => c is Button or ComboBox or TextBox or Avalonia.Controls.Primitives.ToggleButton && c.IsEffectivelyVisible)
                .Select(c => (Control: c, Name: Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(c).GetName()))
                .Where(x => string.IsNullOrWhiteSpace(x.Name) || !x.Name.Any(char.IsLetter)) // "×" says nothing useful
                .Select(x => $"{x.Control.GetType().Name}{(x.Control.Name is { } n ? " " + n : "")} '{x.Name}' in {x.Control.GetVisualParent()?.GetType().Name}")
                .ToList();
            Check(unnamed.Count == 0, "every button, box and list has a name a screen reader can say" + (unnamed.Count == 0 ? "" : ": missing on " + string.Join("; ", unnamed.Take(12))));
            var editorPeer = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(window.FindControl<LeanStudio.App.Editor.LeanEditor>("Editor")!);
            Check(editorPeer.GetAutomationControlType() == Avalonia.Automation.Peers.AutomationControlType.Edit
                && editorPeer.GetName().StartsWith("Editor, Basic.lean, line", StringComparison.Ordinal)
                && (editorPeer.GetProvider<Avalonia.Automation.Provider.IValueProvider>()?.Value ?? "").Contains("theorem", StringComparison.Ordinal),
                $"the editor is an edit field named after its file, whose text a screen reader can read ({editorPeer.GetName()})");
        }

        Console.WriteLine("the Tactic State as VS Code's infoview has it, and proof marks");
        vm.ActiveDocument = doc;
        Check(await WaitFor(() => doc.ProofMarks.Any(m => m.Done), 30), "finished proofs are marked where they end");
        doc.Reveal(16, 14); // in not_not_elim: p : Prop, h : ¬¬p, hp : p
        Check(await WaitFor(() => vm.Info.Goals.Count > 0, 30), "goals at the cursor");
        int hypsBefore = vm.Info.Goals[0].Hypotheses.Count;
        vm.Info.HideTypes = true;
        Check(vm.Info.Goals[0].Hypotheses.Count == hypsBefore - 1 && vm.Info.Goals[0].Hypotheses.All(h => h.Names != "p"), "Hide Type Assumptions leaves out p : Prop");
        vm.Info.TargetFirst = true;
        Check(vm.Info.Goals[0].TargetFirst && vm.Info.Goals[0].TargetRow == 0, "Goal Before Assumptions puts the target first");
        Snap(window, outDir, "33-tactic-state-options");
        vm.Info.HideTypes = false;
        vm.Info.TargetFirst = false;
        // Taking the snapshot runs the dispatcher, so a refresh that was waiting on Lean can land here and leave the
        // goals empty for a moment: wait for them rather than index into an empty list.
        Check(vm.Settings.HideTypeAssumptions == false
            && await WaitFor(() => vm.Info.Goals.Count > 0 && vm.Info.Goals[0].Hypotheses.Count == hypsBefore, 30),
            "and they come back, and are remembered in Settings");
        string at = vm.Info.Position;
        vm.Info.Paused = true;
        doc.Reveal(5, 2);
        await Task.Delay(1200);
        Check(vm.Info.Position == at, "Pause keeps the state shown while the cursor moves");
        vm.Info.Paused = false;
        Check(await WaitFor(() => vm.Info.Position != at, 10), "and resuming follows the cursor again");
        doc.Reveal(16, 14);
        Check(await WaitFor(() => vm.Info.Goals.Count > 0 && vm.Info.PlainGoals.Contains("hp : p", StringComparison.Ordinal), 20), "back in the proof");
        string beforeComment = doc.Document.Text;
        vm.GoalsToComment();
        Check(doc.Document.Text.Contains("\n  /- ", StringComparison.Ordinal) && doc.Document.Text.Contains("hp : p", StringComparison.Ordinal)
            && doc.Document.Text.Contains(" -/\n  | inl hp", StringComparison.Ordinal),
            "Goals as a Comment puts them above the cursor, indented like its line");
        doc.Document.UndoStack.Undo();
        Check(doc.Document.Text == beforeComment, "and undo takes it out");
        doc.Reveal(20, 3); // the sorry in `unfinished`
        Check(await WaitFor(() => vm.Info.HasSteps && vm.Info.Steps.Any(s => s.ClosedBySorry), 30)
            && vm.Info.Steps.All(s => !s.ClosesAll) && vm.Info.Steps.First(s => s.ClosedBySorry).Summary == "put off with sorry",
            "a step that closes the goal with sorry says so, and isn't counted as done");

        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("progress of a long task");
            // What a big build prints, a line a second: the status bar and the banner read it as it comes.
            var fake = new LeanStudio.Core.Workflow.ProjectTask("Build (fake)", "", "/bin/sh",
                ["-c", "echo '✔ [8700/8712] Replayed Mathlib'; for i in 1 2 3 4 5 6; do sleep 1; echo \"✔ [$((8700+i))/8712] Built Apery.M$i ($((i*20))s)\"; done; echo 'warning: Challenge.lean:33:8: declaration uses sorry'; sleep 8"]);
            Task running = vm.RunTaskAsync(fake);
            Check(await WaitFor(() => vm.HasBusyFraction && vm.BusyDetail.Contains("8,705 / 8,712", StringComparison.Ordinal), 20),
                $"the status bar shows how far a build has got, from Lake's own counts ({vm.BusyDetail})");
            Check(vm.BusyDetail.Contains("5 built, 1 from cache", StringComparison.Ordinal) && vm.BusySlowest.StartsWith("Slowest: Apery.M5 (2 min), Apery.M4 (80 s)", StringComparison.Ordinal),
                "and what came from the cache, and the slowest modules");
            Check(vm.BusyPercent == "99%" && vm.BusyShort == "8,705 / 8,712", $"the percentage rounds down, so a build isn't called done early ({vm.BusyPercent}, {vm.BusyShort})");
            Snap(window, outDir, "34-build-progress");
            Check(window.Taskbar.Shown == "99%", $"the Dock or taskbar icon shows it too ({window.Taskbar.Shown})");
            Check(vm.ShowProgressBanner && !vm.ShowDashboard, "with a file open, a slim banner shows it");
            vm.ToggleDashboardCommand.Execute(null);
            Check(vm.ShowDashboard && !vm.ShowProgressBanner && vm.IsStageBuild, "Details opens the dashboard, at the build stage");
            Check(await WaitFor(() => vm.RecentMessages.Any(m => m.Contains("declaration uses sorry", StringComparison.Ordinal)), 10)
                && vm.SlowestSoFar.Count == 5 && vm.SlowestSoFar[0].Name == "Apery.M6" && vm.MessageCounts == "0 errors, 1 warning so far",
                $"the dashboard lists the slowest modules and the warnings as they come ({vm.MessageCounts})");
            await WaitFor(() => false, 0.5);
            Snap(window, outDir, "37-dashboard");
            vm.ToggleDashboardCommand.Execute(null);
            await running;
            Check(!vm.HasBusyFraction && !vm.IsBusy && !vm.ShowDashboard, "the banner goes when the task ends");
            Check(window.Taskbar.Shown.Length == 0, "and so does the icon's progress");
            if (OperatingSystem.IsMacOS())
            {
                TaskbarProgress.MacDock.SetBadge("42%");
                string? badge = TaskbarProgress.MacDock.Badge();
                TaskbarProgress.MacDock.SetBadge(null);
                Check(badge == "42%" && TaskbarProgress.MacDock.Badge() is null, $"on a Mac the badge really reaches the Dock tile ({badge})");
            }
        }

        Console.WriteLine("repeated problems, grouped");
        {
            string grouped = Path.Combine(repo, "samples", "Proofs", "Proofs", "Grouped.lean");
            await File.WriteAllTextAsync(grouped, "theorem g1 : 1 = 1 := by sorry\ntheorem g2 : 2 = 2 := by sorry\ntheorem g3 : 3 = 3 := by sorry\ntheorem g4 : 4 = 4 := by sorry\n");
            try
            {
                DocumentViewModel? g = await vm.OpenFileAsync(grouped);
                Check(await WaitFor(() => vm.ProblemRows.Any(r => r.IsGroup && r.Count >= 4 && r.Message.Contains("sorry", StringComparison.Ordinal)), 60),
                    "four problems with the same message are one row in Problems");
                ProblemRow group = vm.ProblemRows.First(r => r.IsGroup && r.Message.Contains("sorry", StringComparison.Ordinal));
                int before = vm.ProblemRows.Count;
                vm.ToggleProblemGroup(group);
                Check(vm.ProblemRows.Count == before + group.Count && vm.ProblemRows.Count(r => r.InGroup) == group.Count, "which opens to list them");
                vm.BottomTab = 0;
                await WaitFor(() => false, 0.5);
                Snap(window, outDir, "38-problems-grouped");
                vm.ToggleProblemGroup(group);
                Check(vm.ProblemRows.Count == before, "and folds again");
                await vm.CloseDocumentCommand.ExecuteAsync(g);
            }
            finally
            {
                File.Delete(grouped);
            }
            vm.ActiveDocument = doc;
        }

        Console.WriteLine("a compiled plugin");
        {
            // Build the example plugin into the plugins folder, as its README says, and load it.
            string pluginDir = Path.Combine(LeanStudio.App.Services.PluginHost.Folder, "HelloLean");
            LeanStudio.Core.Processes.ProcessResult built = await LeanStudio.Core.Processes.ProcessRunner.RunAsync("dotnet", ["build", Path.Combine(repo, "samples", "Plugins", "HelloLean"), "-c", "Release", "-o", pluginDir, "--nologo", "-v", "q"]);
            Check(built.Success && File.Exists(Path.Combine(pluginDir, "HelloLean.dll")), "the example plugin builds into the plugins folder" + (built.Success ? "" : ": " + built.Output));
            vm.PluginHost.Load();
            Check(vm.Output.Text.Contains("Plugin: Hello Lean (HelloLean.dll)", StringComparison.Ordinal), "Lean Studio loads it and says so");
            Check(vm.PluginHost.Commands.Any(c => c.Title == "Hello Lean: Sorries in This File"), "its commands join the command palette");
            vm.ActiveDocument = doc;
            await vm.PluginHost.Commands.Single(c => c.Title == "Hello Lean: Sorries in This File").Run();
            Check(await WaitFor(() => vm.Output.Text.Contains("in Basic.lean", StringComparison.Ordinal) && doc.Document.Text.Split('\n')[doc.CaretLine].Contains("sorry", StringComparison.Ordinal), 5),
                "a plugin command reads the file and moves the caret to its first sorry");
            LeanStudio.Plugins.PluginProcessResult check = await vm.PluginHost.CheckLeanAsync("#check Nat.add_comm");
            Check(check.Success && check.Output.Contains("Nat.add_comm", StringComparison.Ordinal), "a plugin can check Lean with the project's Lean");
            await vm.SaveCommand.ExecuteAsync(null);
            Check(vm.Output.Text.Contains("Hello Lean: Basic.lean saved", StringComparison.Ordinal), "and hear when a file is saved");
            vm.BottomTab = MainViewModel.OutputPanel;
            await WaitFor(() => false, 0.5);
            Snap(window, outDir, "35-plugin");
        }

        Console.WriteLine("the project's own commands");
        string commandsFile = Path.Combine(repo, "samples", "Proofs", LeanStudio.Core.Workflow.ProjectCommands.RelativePath);
        try
        {
            await vm.EditProjectCommandsAsync();
            Check(File.Exists(commandsFile) && vm.ProjectCommandList().Any(c => c.Title == "Build this module"), "commands.json starts from a template, and its commands are read");
            await vm.CloseDocumentCommand.ExecuteAsync(vm.ActiveDocument);
            await File.WriteAllTextAsync(commandsFile, "[ { \"title\": \"Say where\", \"program\": \"/bin/echo\", \"args\": [\"module=${module}\", \"line=${line}\"] } ]");
            vm.ActiveDocument = doc;
            doc.Reveal(4, 2);
            if (!OperatingSystem.IsWindows())
            {
                await vm.RunProjectCommandAsync(vm.ProjectCommandList().Single());
                Check(vm.Output.Text.Contains("module=Proofs.Basic line=5", StringComparison.Ordinal), "a project command runs with its variables filled in from where you are");
            }
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(commandsFile)!, true);
        }

        Console.WriteLine("heartbeats");
        vm.ActiveDocument = doc;
        IReadOnlyList<LeanStudio.Core.Proofs.DeclarationHeartbeats> beats = await vm.CountHeartbeatsAsync();
        Check(beats.Count >= 5 && vm.ReferencesTitle == "Heartbeats in Basic.lean" && vm.References.Count == beats.Count,
            $"Count Heartbeats lists each declaration's heartbeats ({string.Join(", ", beats.Take(3).Select(b => $"line {b.Line + 1}: {b.Heartbeats}"))})");

        Console.WriteLine("imports graph, and Lean's processes");
        vm.ActiveDocument = doc;
        await vm.ShowImportGraphAsync();
        Check(vm.References.Any(r => r.Text == "Proofs imports Proofs.Basic") && vm.ReferencesTitle.StartsWith("Proofs.Basic: imports", StringComparison.Ordinal),
            $"Imports and Imported By lists who imports the file ({vm.ReferencesTitle})");
        if (!OperatingSystem.IsWindows())
        {
            IReadOnlyList<LeanStudio.Core.Toolchains.LeanWorker> workers = await LeanStudio.Core.Toolchains.LeanProcesses.ListAsync(Path.Combine(repo, "samples", "Proofs"));
            Check(workers.Any(w => w.File == doc.Path && w.MemoryBytes > 0),
                $"Lean's processes shows the worker for each open file, with its memory ({string.Join(", ", workers.Select(w => Path.GetFileName(w.File) + " " + w.Memory))})");
        }

        Console.WriteLine("every shortcut does its job");
        {
            vm.ActiveDocument = doc;
            await WaitFor(() => false, 0.3);
            var cmdKey = OperatingSystem.IsMacOS() ? Avalonia.Input.KeyModifiers.Meta : Avalonia.Input.KeyModifiers.Control;
            const Avalonia.Input.KeyModifiers Shift = Avalonia.Input.KeyModifiers.Shift, Alt = Avalonia.Input.KeyModifiers.Alt, None = Avalonia.Input.KeyModifiers.None;
            string? opened = null;
            void Grab(Window d)
            {
                opened = d.Title;
                Dispatcher.UIThread.Post(d.Close);
            }
            DialogHooks.Opened += Grab;
            var textArea = window.MainEditorControl.TextEditor.TextArea;
            // Real key presses, through the platform's input, with the editor focused, as when someone types them.
            void Key(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods, bool inEditor = false)
            {
                textArea.Focus();
                var raw = Avalonia.Input.RawInputModifiers.None;
                raw |= mods.HasFlag(Avalonia.Input.KeyModifiers.Meta) ? Avalonia.Input.RawInputModifiers.Meta : 0;
                raw |= mods.HasFlag(Avalonia.Input.KeyModifiers.Control) ? Avalonia.Input.RawInputModifiers.Control : 0;
                raw |= mods.HasFlag(Avalonia.Input.KeyModifiers.Shift) ? Avalonia.Input.RawInputModifiers.Shift : 0;
                raw |= mods.HasFlag(Avalonia.Input.KeyModifiers.Alt) ? Avalonia.Input.RawInputModifiers.Alt : 0;
                window.KeyPress(key, raw, Avalonia.Input.PhysicalKey.None, null);
                window.KeyRelease(key, raw, Avalonia.Input.PhysicalKey.None, null);
                Dispatcher.UIThread.RunJobs();
            }
            async Task Opens(string what, Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods, Func<string?, bool> title)
            {
                opened = null;
                Key(key, mods);
                Check(await WaitFor(() => opened is not null, 5) && title(opened), $"{what} opens ({opened ?? "nothing"})");
                await WaitFor(() => false, 0.3);
            }
            await Opens("⌘⇧P, the command palette,", Avalonia.Input.Key.P, cmdKey | Shift, t => t == "Type a command");
            await Opens("⌘P, Go to File,", Avalonia.Input.Key.P, cmdKey, t => t == "Go to file");
            await Opens("⌘T, Go to Symbol,", Avalonia.Input.Key.T, cmdKey, t => t?.StartsWith("Go to symbol", StringComparison.Ordinal) == true);
            await Opens(OperatingSystem.IsMacOS() ? "⌘L, Go to Line," : "Ctrl+G, Go to Line,", OperatingSystem.IsMacOS() ? Avalonia.Input.Key.L : Avalonia.Input.Key.G, cmdKey, t => t == "Go to line");
            doc.Reveal(1, 5); // on `double`
            await WaitFor(() => false, 0.3);
            await Opens("F2, Rename,", Avalonia.Input.Key.F2, None, t => t?.Contains("Rename", StringComparison.OrdinalIgnoreCase) == true);
            await Opens("⌘, (Preferences)", Avalonia.Input.Key.OemComma, cmdKey, t => t?.Contains("Preferences", StringComparison.Ordinal) == true);

            Key(Avalonia.Input.Key.F, cmdKey | Shift);
            Check(vm.BottomTab == MainViewModel.SearchPanel, "⌘⇧F opens Find in Files");

            // Layout: each toggle hides its part, and the same key brings it back.
            var mainGrid = window.FindControl<Grid>("MainGrid")!;
            var centerGrid = window.FindControl<Grid>("CenterGrid")!;
            bool Hidden(GridLength g) => g.IsAbsolute && g.Value < 1;
            foreach ((string what, Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods, Func<bool> hidden) in new (string, Avalonia.Input.Key, Avalonia.Input.KeyModifiers, Func<bool>)[]
            {
                ("⌘J hides the bottom panel", Avalonia.Input.Key.J, cmdKey, () => Hidden(centerGrid.RowDefinitions[3].Height)),
                ("⌘⌥B hides the sidebar", Avalonia.Input.Key.B, cmdKey | Alt, () => Hidden(mainGrid.ColumnDefinitions[0].Width)),
                ("⌘⌥I hides the goals", Avalonia.Input.Key.I, cmdKey | Alt, () => Hidden(mainGrid.ColumnDefinitions[4].Width)),
                ("⌘⌥Z, zen mode, hides the sidebar and the panel", Avalonia.Input.Key.Z, cmdKey | Alt, () => Hidden(mainGrid.ColumnDefinitions[0].Width) && Hidden(centerGrid.RowDefinitions[3].Height)),
            })
            {
                Key(key, mods);
                bool gone = hidden();
                Key(key, mods);
                Check(gone && !hidden(), what + ", and shows it again");
            }
            bool wrap = vm.Settings.WordWrap;
            Key(Avalonia.Input.Key.Z, Alt);
            Check(vm.Settings.WordWrap != wrap && window.MainEditorControl.TextEditor.WordWrap == !wrap, "⌥Z turns word wrap " + (wrap ? "off" : "on"));
            Key(Avalonia.Input.Key.Z, Alt);

            // ⌘⇧D: the name at the cursor in the Library.
            doc.Reveal(1, 5);
            await WaitFor(() => false, 0.3);
            Key(Avalonia.Input.Key.D, cmdKey | Shift);
            Check(await WaitFor(() => vm.SidebarTab == MainViewModel.LibraryTab && vm.Navigator.Details?.Name == "double", 10),
                $"⌘⇧D shows the declaration at the cursor in the Library ({vm.Navigator.Details?.Name})");
            vm.SidebarTab = 0;

            // F8: the next problem.
            doc.Reveal(0, 0);
            int problemLine = doc.Diagnostics.Where(d => d.Severity <= LeanStudio.Lsp.DiagnosticSeverity.Warning).Min(d => d.Range.Start.Line);
            Key(Avalonia.Input.Key.F8, None);
            Check(await WaitFor(() => doc.CaretLine == problemLine, 5), $"F8 goes to the next problem (line {problemLine + 1}, caret on {doc.CaretLine + 1})");

            // In the editor: ⌘/ comments a line and uncomments it; ⌘F opens find; Ctrl+Space completes.
            doc.Reveal(1, 0);
            await WaitFor(() => false, 0.3);
            string uncommented = doc.Document.Text;
            Key(Avalonia.Input.Key.OemQuestion, cmdKey, inEditor: true);
            bool commented = doc.Document.GetText(doc.Document.GetLineByNumber(2)).StartsWith("--", StringComparison.Ordinal);
            Key(Avalonia.Input.Key.OemQuestion, cmdKey, inEditor: true);
            Check(commented && doc.Document.Text == uncommented, "⌘/ comments the line out, and back in");
            Key(Avalonia.Input.Key.F, cmdKey, inEditor: true);
            Check(window.MainEditorControl.TextEditor.SearchPanel.IsOpened, "⌘F opens find and replace in the file");
            window.MainEditorControl.TextEditor.SearchPanel.Close();
            int end = doc.Document.TextLength;
            doc.Document.Insert(end, "\n#check Nat.add_c");
            window.MainEditorControl.TextEditor.CaretOffset = doc.Document.TextLength;
            Key(Avalonia.Input.Key.Space, Avalonia.Input.KeyModifiers.Control, inEditor: true);
            Check(await WaitFor(() => window.MainEditorControl.CompletionCount > 0, 30), $"Ctrl+Space lists Lean's completions ({window.MainEditorControl.CompletionCount})");
            Key(Avalonia.Input.Key.Escape, None, inEditor: true);
            doc.Document.Remove(end, doc.Document.TextLength - end);
            await vm.SaveCommand.ExecuteAsync(null);

            // ⌘⇧R restarts Lean, and ⌘B builds.
            int? pid = vm.ServerProcessId;
            Key(Avalonia.Input.Key.R, cmdKey | Shift);
            Check(await WaitFor(() => vm.ServerProcessId is int p && p != pid && vm.ServerStatus == "Lean: ready", 60), "⌘⇧R restarts Lean");
            bool couldBuild = vm.BuildCommand.CanExecute(null), wasBusy = vm.IsBusy;
            int outputBefore = vm.Output.TextLength;
            Key(Avalonia.Input.Key.B, cmdKey);
            Check(await WaitFor(() => vm.Output.TextLength > outputBefore && vm.Output.Text[outputBefore..].Contains("Building…", StringComparison.Ordinal), 10)
                && await WaitFor(() => !vm.IsBusy && !vm.Verification.IsRunning, 180),
                $"⌘B builds (Build could run: {couldBuild}, busy before: {wasBusy})");
            DialogHooks.Opened -= Grab;
        }

        Console.WriteLine("the things only the app does");
        {
            // Lean crashing is noticed, and it is started again.
            int? pid = vm.ServerProcessId;
            System.Diagnostics.Process.GetProcessById(pid!.Value).Kill(entireProcessTree: true);
            Check(await WaitFor(() => vm.ServerProcessId is int p && p != pid && vm.ServerStatus == "Lean: ready", 60) && vm.Output.Text.Contains("Lean stopped unexpectedly; starting it again.", StringComparison.Ordinal),
                "when Lean crashes, it is started again");

            // A change on disk to a file with unsaved edits leaves the edits alone.
            vm.ActiveDocument = doc;
            string onDisk = await File.ReadAllTextAsync(doc.Path);
            doc.Document.Insert(0, "-- mine, unsaved\n");
            await File.WriteAllTextAsync(doc.Path, "-- someone else's\n" + onDisk);
            await WaitFor(() => false, 3);
            Check(doc.Document.Text.StartsWith("-- mine, unsaved\n", StringComparison.Ordinal) && doc.IsDirty, "an outside change doesn't overwrite unsaved edits");
            doc.Document.Remove(0, "-- mine, unsaved\n".Length);
            await File.WriteAllTextAsync(doc.Path, onDisk);
            await WaitFor(() => doc.Document.Text == onDisk, 10);
            await vm.SaveCommand.ExecuteAsync(null);

            // Uses of a deprecated name are struck through.
            string deprecatedFile = Path.Combine(repo, "samples", "Proofs", "Proofs", "Old.lean");
            await File.WriteAllTextAsync(deprecatedFile, "@[deprecated Nat.add_comm (since := \"2026-01-01\")] theorem old_comm (a b : Nat) : a + b = b + a := Nat.add_comm a b\n\nexample : 1 + 2 = 2 + 1 := old_comm 1 2\n");
            try
            {
                DocumentViewModel? old = await vm.OpenFileAsync(deprecatedFile);
                Check(await WaitFor(() => window.MainEditorControl.StruckThroughCount == 1, 60), $"a use of a deprecated name is struck through ({window.MainEditorControl.StruckThroughCount})");
                await vm.CloseDocumentCommand.ExecuteAsync(old);
            }
            finally
            {
                File.Delete(deprecatedFile);
            }
            vm.ActiveDocument = doc;

            // A long task can be cancelled; one that runs 30 s or more ends with a note, and a nudge if the app is behind.
            var slow = new LeanStudio.Core.Workflow.ProjectTask("Long task", "", "/bin/sh", ["-c", "echo '✔ [1/2] Built A (1s)'; sleep 60"]);
            Task cancelled = vm.RunTaskAsync(slow);
            await WaitFor(() => vm.IsBusy, 5);
            vm.CancelTaskCommand.Execute(null);
            Check(await WaitFor(() => cancelled.IsCompleted && !vm.IsBusy, 10) && vm.Output.Text.Contains("■ Stopped.", StringComparison.Ordinal), "Cancel stops a running task");
            int nudges = window.Taskbar.AttentionRequests;
            await vm.RunTaskAsync(new LeanStudio.Core.Workflow.ProjectTask("Thirty seconds", "", "/bin/sh", ["-c", "echo '✔ [1/2] Built A (1s)'; sleep 31; echo 'warning: A.lean:1:1: declaration uses sorry'"]));
            Check(vm.DoneNotice.StartsWith("✓ Thirty seconds took 3", StringComparison.Ordinal) && vm.DoneNotice.EndsWith(": 1 warning", StringComparison.Ordinal),
                $"a long task ends with a note of how long it took and what it found ({vm.DoneNotice})");
            Check(window.Taskbar.AttentionRequests == nudges + 1, "and asks for attention on the Dock or taskbar");
        }

        Console.WriteLine("the rest of the app");
        {
            string sourceDir = Path.Combine(repo, "samples", "Proofs", "Proofs");
            vm.ActiveDocument = doc;

            // The Tactic State as the plain text Lean prints, with the Plain toggle.
            doc.Reveal(16, 14);
            await WaitFor(() => vm.Info.HasGoals, 30);
            vm.Info.PlainText = true;
            Check(await WaitFor(() => vm.Info.PlainGoals.Contains("⊢ p", StringComparison.Ordinal), 10), "Plain shows the goals as the text Lean prints");
            vm.Info.PlainText = false;

            // Proof Steps: a step that fails is marked, and a click on a step goes to it.
            string stepsFile = Path.Combine(sourceDir, "Steps.lean");
            await File.WriteAllTextAsync(stepsFile, "theorem steps (n : Nat) : n + 0 = n := by\n  simp\n  exact foo\n");
            try
            {
                DocumentViewModel? steps = await vm.OpenFileAsync(stepsFile);
                steps!.Reveal(1, 2);
                Check(await WaitFor(() => vm.Info.Steps.Count == 2 && vm.Info.Steps[1].HasError && !vm.Info.Steps[0].HasError, 60),
                    "Proof Steps marks the step that fails, and only it");
                vm.Info.GoToStepCommand.Execute(vm.Info.Steps[1]);
                Check(await WaitFor(() => steps.CaretLine == 2, 5), "and a click on a step goes to it");
                await vm.CloseDocumentCommand.ExecuteAsync(steps);
            }
            finally
            {
                File.Delete(stepsFile);
            }
            vm.ActiveDocument = doc;

            // Folding: Lean's declarations and namespaces, and the comments Lean doesn't fold.
            string foldFile = Path.Combine(sourceDir, "Folds.lean");
            await File.WriteAllTextAsync(foldFile, "/-\n  A comment\n  over lines.\n-/\nnamespace Folds\n\ntheorem t (n : Nat) : n + 0 = n := by\n  simp\n\nend Folds\n");
            try
            {
                DocumentViewModel? folds = await vm.OpenFileAsync(foldFile);
                Check(await WaitFor(() => window.MainEditorControl.FoldStartLines is var l && l.Contains(0) && l.Contains(4) && l.Contains(6), 30),
                    $"the editor folds the comment, the namespace and the declaration (at lines {string.Join(", ", window.MainEditorControl.FoldStartLines.Select(x => x + 1))})");
                await vm.CloseDocumentCommand.ExecuteAsync(folds);
            }
            finally
            {
                File.Delete(foldFile);
            }
            vm.ActiveDocument = doc;

            // While elan downloads the project's Lean, the status bar says so (from what Lean's server start prints).
            typeof(MainViewModel).GetMethod("ServerLogLine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(vm, ["info: downloading https://github.com/leanprover/lean4/releases/download/v4.35.0/lean-4.35.0-darwin_aarch64.tar.zst"]);
            Check(await WaitFor(() => vm.ServerStatus.StartsWith("Lean: downloading Lean 4.35.0", StringComparison.Ordinal), 5), $"the status bar says when Lean is being downloaded ({vm.ServerStatus})");
            vm.ServerStatus = "Lean: ready";

            // The REPL remembers what was typed: ↑ and ↓ go through it.
            doc.Reveal(1, 0);
            vm.ReplInput = "double 2";
            await vm.RunReplAsync();
            vm.ReplInput = "double 5";
            await vm.RunReplAsync();
            Check(vm.ReplEntries.Count >= 2 && vm.ReplEntries[^1].Output == "10" && vm.ReplEntries[^2].Output == "4", $"the REPL evaluates in the file ({vm.ReplEntries[^1].Output})");
            vm.ReplHistory(-1);
            string up1 = vm.ReplInput;
            vm.ReplHistory(-1);
            string up2 = vm.ReplInput;
            vm.ReplHistory(+1);
            Check(up1 == "double 5" && up2 == "double 2" && vm.ReplInput == "double 5", "↑ and ↓ bring back earlier inputs");
            vm.ReplInput = "";

            // Auto-save: with it on, leaving the window saves what is unsaved.
            vm.Settings.AutoSave = true;
            string saved = await File.ReadAllTextAsync(doc.Path);
            doc.Document.Insert(doc.Document.TextLength, "\n-- auto\n");
            await vm.SaveAllIfAutoSaveAsync();
            Check(!doc.IsDirty && (await File.ReadAllTextAsync(doc.Path)).EndsWith("-- auto\n", StringComparison.Ordinal), "with auto-save on, unsaved files are saved when the window loses focus");
            doc.Document.Remove(doc.Document.TextLength - "\n-- auto\n".Length, "\n-- auto\n".Length);
            await vm.SaveCommand.ExecuteAsync(null);
            vm.Settings.AutoSave = false;
            Check((await File.ReadAllTextAsync(doc.Path)) == saved, "(and put back)");
            Check(!new Settings().AutoApplyFixes, "automatic fixes are off unless turned on");

            // Move to the trash: the file goes, and so does its tab.
            if (!OperatingSystem.IsLinux() || LeanStudio.Core.Toolchains.Elan.FindExecutable("gio") is not null)
            {
                string trashName = $"TrashMe{Environment.ProcessId}";
                string trashFile = Path.Combine(sourceDir, trashName + ".lean");
                string rootFile = Path.Combine(repo, "samples", "Proofs", "Proofs.lean");
                Check(await vm.CreateFileAsync(sourceDir, trashName) is null && File.ReadAllText(rootFile).Contains("import Proofs." + trashName, StringComparison.Ordinal),
                    "(a new module joins the library root)");
                DocumentViewModel? trash = vm.Documents.FirstOrDefault(d => d.Path == trashFile) ?? await vm.OpenFileAsync(trashFile);
                string? problem = await vm.TrashAsync(trashFile);
                Check(problem is null && !File.Exists(trashFile) && !vm.Documents.Contains(trash!), "Move to Trash takes the file away, and closes its tab" + (problem is null ? "" : ": " + problem));
                Check(!File.ReadAllText(rootFile).Contains(trashName, StringComparison.Ordinal), "and a deleted module is taken out of the library root");
                string inTrash = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".Trash", Path.GetFileName(trashFile));
                if (OperatingSystem.IsMacOS() && File.Exists(inTrash))
                {
                    File.Delete(inTrash); // only the check's own file
                }
                vm.ActiveDocument = doc;
            }

            // The command palette runs what is chosen: type part of a name, press Enter.
            void Choose(Window w) => Dispatcher.UIThread.Post(async () =>
            {
                if (w.Title != "Type a command")
                {
                    return;
                }
                TextBox? box = null;
                await WaitFor(() => (box = w.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()) is not null, 5);
                box!.Text = "list loaded plugins";
                await WaitFor(() => false, 0.5);
                w.KeyPress(Avalonia.Input.Key.Enter, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.None, null);
            });
            DialogHooks.Opened += Choose;
            window.MainEditorControl.TextEditor.TextArea.Focus();
            window.KeyPress(Avalonia.Input.Key.P, (OperatingSystem.IsMacOS() ? Avalonia.Input.RawInputModifiers.Meta : Avalonia.Input.RawInputModifiers.Control) | Avalonia.Input.RawInputModifiers.Shift, Avalonia.Input.PhysicalKey.None, null);
            Check(await WaitFor(() => vm.Output.Text.Contains("Plugin: Hello Lean (" + Path.Combine(PluginHost.Folder, "HelloLean", "HelloLean.dll") + ")", StringComparison.Ordinal), 10),
                "the command palette runs the command chosen in it (Plugins: List Loaded Plugins)");
            DialogHooks.Opened -= Choose;

            // Preferences turn the proof-end marks off, and on again.
            async Task SetMarks(bool on)
            {
                void Toggle(Window w) => Dispatcher.UIThread.Post(async () =>
                {
                    Button? ok = null;
                    await WaitFor(() => (ok = w.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsDefault)) is not null, 10);
                    if (w.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault(c => (c.Content as string)?.StartsWith("Mark the end of each proof", StringComparison.Ordinal) == true) is CheckBox box)
                    {
                        box.IsChecked = on;
                    }
                    ok?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                });
                DialogHooks.Opened += Toggle;
                await window.ShowPreferencesAsync();
                DialogHooks.Opened -= Toggle;
            }
            await SetMarks(false);
            bool off = !vm.Settings.ShowProofMarks && !window.MainEditorControl.ProofMarksShown;
            await SetMarks(true);
            Check(off && vm.Settings.ShowProofMarks && window.MainEditorControl.ProofMarksShown, "Preferences turn the proof-end marks off, and on again");

            // Drop a file on the window, and it opens.
            string dropped = Path.Combine(sourceDir, "Dropped.lean");
            await File.WriteAllTextAsync(dropped, "-- dropped here\n");
            try
            {
                Avalonia.Platform.Storage.IStorageFile? item = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(dropped));
                if (item is null)
                {
                    Console.WriteLine("  skip dropping a file: the headless platform has no file items");
                }
                else
                {
                    var data = new Avalonia.Input.DataTransfer();
                    data.Add(Avalonia.Input.DataTransferItem.CreateFile(item));
                    var dropAt = new Point(600, 400);
                    window.DragDrop(dropAt, Avalonia.Input.Raw.RawDragEventType.DragEnter, data, Avalonia.Input.DragDropEffects.Copy);
                    window.DragDrop(dropAt, Avalonia.Input.Raw.RawDragEventType.DragOver, data, Avalonia.Input.DragDropEffects.Copy);
                    window.DragDrop(dropAt, Avalonia.Input.Raw.RawDragEventType.Drop, data, Avalonia.Input.DragDropEffects.Copy);
                    Check(await WaitFor(() => vm.ActiveDocument?.Path == dropped, 10), "a file dropped on the window opens");
                    if (vm.ActiveDocument?.Path == dropped)
                    {
                        await vm.CloseDocumentCommand.ExecuteAsync(vm.ActiveDocument);
                    }
                }
            }
            finally
            {
                File.Delete(dropped);
            }
            vm.ActiveDocument = doc;

            // Session restore: a new window starts where this one is, with the same files open.
            string? active = vm.ActiveDocument?.Path;
            var openFiles = vm.Documents.Where(d => !d.IsVirtual).Select(d => d.Path).ToHashSet();
            var again = new MainWindow(Settings.Load()) { Width = 1200, Height = 800 };
            again.Taskbar.UseNative = false;
            again.Show();
            MainViewModel vm2 = again.ViewModel;
            Check(await WaitFor(() => vm2.Project?.Root == vm.Project?.Root && vm2.ActiveDocument?.Path == active, 60)
                && vm2.Documents.Select(d => d.Path).ToHashSet().SetEquals(openFiles),
                $"starting again reopens the project, its files, and the one you were on ({Path.GetFileName(vm2.ActiveDocument?.Path)}, {vm2.Documents.Count} files)");
            await vm2.DisposeAsync();
            again.Close();
            vm.ActiveDocument = doc;
        }

        Console.WriteLine("lists you pick from, and the build's marks");
        {
            vm.ActiveDocument = doc;
            // Pick from a list the way a person does: type part of it, press Enter. Each answer is used once.
            void PickIn(string titlePart, string query)
            {
                void Once(Window w)
                {
                    if (w.Title?.Contains(titlePart, StringComparison.Ordinal) != true)
                    {
                        return;
                    }
                    DialogHooks.Opened -= Once;
                    Dispatcher.UIThread.Post(async () =>
                    {
                        TextBox? box = null;
                        await WaitFor(() => (box = w.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()) is not null, 5);
                        box!.Text = query;
                        await WaitFor(() => false, 0.5);
                        Button? ok = w.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsDefault);
                        if (ok is not null)
                        {
                            ok.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); // a prompt
                        }
                        else
                        {
                            w.KeyPress(Avalonia.Input.Key.Enter, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.None, null); // a picker
                        }
                    });
                }
                DialogHooks.Opened += Once;
            }

            // Lean's Processes: pick a file's worker to stop it; the open file is checked again by a new one.
            var before = await LeanStudio.Core.Toolchains.LeanProcesses.ListAsync(vm.Project!.Root);
            int? oldWorker = before.FirstOrDefault(w => w.File == doc.Path)?.Pid;
            PickIn("Lean's file workers", "Basic.lean");
            await window.LeanProcessesAsync();
            Check(await WaitFor(() => vm.Output.Text.Contains("Stopped Lean's worker for Basic.lean", StringComparison.Ordinal), 10)
                && await WaitFor(() => LeanStudio.Core.Toolchains.LeanProcesses.ListAsync(vm.Project!.Root).Result.Any(w => w.File == doc.Path && w.Pid != oldWorker), 60)
                && await WaitFor(() => !doc.IsProcessing && doc.Diagnostics.Any(d => d.Message.Contains("sorry", StringComparison.Ordinal)), 60),
                "Lean's Processes stops the worker picked, and the file is checked again by a new one");

            // Instances of a class: pick one to see it in the Library.
            PickIn("Instances of a class", "Inhabited");
            PickIn("instances of Inhabited", "instInhabitedNat");
            await window.InstancesOfClassAsync();
            Check(await WaitFor(() => vm.SidebarTab == MainViewModel.LibraryTab && vm.Navigator.Details?.Name == "instInhabitedNat", 30),
                $"Instances of Class lists Lean's instances, and picking one shows it in the Library ({vm.Navigator.Details?.Name})");
            vm.SidebarTab = 0;

            // The project map: a click on a node opens the declaration.
            LeanStudio.Core.Verification.ProjectMap? projectMap = await vm.ShowProjectMapAsync();
            window.MapWindow?.Close();
            vm.OpenMapNode(projectMap!.Nodes.First(n => n.Name == "unfinished"));
            Check(await WaitFor(() => vm.ActiveDocument?.Path == doc.Path && doc.CaretLine == 19, 5), $"a node of the project map opens its declaration (line {doc.CaretLine + 1})");

            // ⌘⇧L: a cursor at every occurrence of the word.
            var ed = window.MainEditorControl;
            doc.Reveal(1, 5); // double
            await WaitFor(() => false, 0.3);
            ed.TextEditor.Select(ed.TextEditor.Document.GetOffset(2, 5), "double".Length);
            ed.TextEditor.TextArea.Focus();
            window.KeyPress(Avalonia.Input.Key.L, (OperatingSystem.IsMacOS() ? Avalonia.Input.RawInputModifiers.Meta : Avalonia.Input.RawInputModifiers.Control) | Avalonia.Input.RawInputModifiers.Shift, Avalonia.Input.PhysicalKey.None, null);
            int doubles = System.Text.RegularExpressions.Regex.Count(doc.Document.Text, "double"); // the selection, wherever it is (as in VS Code)
            Check(ed.MultiCursor.Cursors.Count == doubles, $"⌘⇧L puts a cursor on every occurrence ({ed.MultiCursor.Cursors.Count} of {doubles})");
            ed.MultiCursor.Clear();

            // Copy Goals puts the goals on the clipboard as text: the ones at the cursor, once Lean has them.
            doc.Reveal(16, 14);
            await WaitFor(() => vm.Info.PlainGoals.Contains("⊢ p", StringComparison.Ordinal), 30);
            await vm.CopyGoalsAsync();
            string? copied = window.Clipboard is { } clip ? await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(clip) : null;
            Check(copied?.Contains("⊢ p", StringComparison.Ordinal) == true, $"Copy Goals puts the goals on the clipboard ({copied?.Split('\n').LastOrDefault()})");

            // The file tree after a build that fails: ✗ on the broken module and its folder, ✓ on the ones built.
            string proofsRoot2 = Path.Combine(repo, "samples", "Proofs", "Proofs.lean");
            string rootBefore = await File.ReadAllTextAsync(proofsRoot2);
            string broken = Path.Combine(repo, "samples", "Proofs", "Proofs", "Broken.lean");
            string fine = Path.Combine(repo, "samples", "Proofs", "Proofs", "Fine.lean");
            await File.WriteAllTextAsync(broken, "theorem broken : 1 = 2 := rfl\n");
            await File.WriteAllTextAsync(fine, $"theorem fine : {Environment.ProcessId} = {Environment.ProcessId} := rfl\n"); // new each run, so it is built
            await File.WriteAllTextAsync(proofsRoot2, rootBefore.TrimEnd() + "\nimport Proofs.Broken\nimport Proofs.Fine\n");
            bool verifyAfter = vm.Settings.VerifyAfterBuild;
            vm.Settings.VerifyAfterBuild = false;
            try
            {
                await vm.BuildCommand.ExecuteAsync(null);
                Check(vm.BuildMarkOf(broken) == "✗" && vm.BuildMarkOf(Path.GetDirectoryName(broken)!) == "✗" && vm.BuildMarkOf(fine) == "✓",
                    $"the file tree marks what failed ✗ (and its folder) and what was built ✓ ({vm.BuildMarkOf(broken)} {vm.BuildMarkOf(fine)})");
            }
            finally
            {
                File.Delete(broken);
                File.Delete(fine);
                await File.WriteAllTextAsync(proofsRoot2, rootBefore);
                await vm.BuildCommand.ExecuteAsync(null);
                vm.Settings.VerifyAfterBuild = verifyAfter;
            }
            vm.ActiveDocument = doc;
        }

        Console.WriteLine("under duress");
        {
            string sourceDir = Path.Combine(repo, "samples", "Proofs", "Proofs");
            // Typing faster than Lean can keep up: a whole file, one character at a time, without pausing.
            string fast = Path.Combine(sourceDir, "Fast.lean");
            await File.WriteAllTextAsync(fast, "");
            var many = Enumerable.Range(0, 25).Select(i => Path.Combine(sourceDir, $"Many{i}.lean")).ToList();
            try
            {
                DocumentViewModel typed = (await vm.OpenFileAsync(fast))!;
                var area = window.MainEditorControl.TextEditor.TextArea;
                const string text = "theorem one : 1 + 1 = 2 := by decide\n\ntheorem two (n : Nat) : n + 0 = n := by\n  simp\n\ntheorem three : 2 + 2 = 5 := by decide\n";
                foreach (char ch in text)
                {
                    area.PerformTextInput(ch.ToString());
                }
                Check(await WaitFor(() => !typed.IsProcessing && typed.Diagnostics.Count(d => d.Severity == LeanStudio.Lsp.DiagnosticSeverity.Error) == 1
                    && typed.Diagnostics.Single(d => d.Severity == LeanStudio.Lsp.DiagnosticSeverity.Error).Range.Start.Line == 5, 90),
                    $"typing a whole file without a pause ends with Lean's messages for the final text ({typed.Diagnostics.Count} messages)");

                // Switching tabs as fast as possible: the goals shown are the last file's.
                await vm.SaveAllCommand.ExecuteAsync(null);
                for (int i = 0; i < 200; i++)
                {
                    vm.ActiveDocument = i % 2 == 0 ? doc : typed;
                }
                vm.ActiveDocument = doc;
                doc.Reveal(16, 14);
                Check(await WaitFor(() => vm.Info.Goals.Any(g => g.Hypotheses.Any(h => h.Names == "hp")), 30), "after 200 quick tab switches the Tactic State shows the file you ended on");

                // Opening and closing 25 files as fast as possible.
                foreach (string f in many)
                {
                    await File.WriteAllTextAsync(f, $"theorem m{Path.GetFileNameWithoutExtension(f)} : True := trivial\n");
                }
                foreach (string f in many)
                {
                    await vm.OpenFileAsync(f);
                }
                foreach (DocumentViewModel d in vm.Documents.Where(d => many.Contains(d.Path)).ToList())
                {
                    await vm.CloseDocumentCommand.ExecuteAsync(d);
                }
                Check(!vm.Documents.Any(d => many.Contains(d.Path)) && vm.ServerStatus == "Lean: ready", "opening and closing 25 files at once leaves nothing behind, and Lean ready");
                Check(await WaitFor(() => LeanStudio.Core.Toolchains.LeanProcesses.ListAsync(vm.Project!.Root).Result.All(w => !many.Contains(w.File)), 30),
                    "and Lean stops the workers of the files closed");

                // Restarting Lean while it is checking a file: the file is checked again by the new one.
                vm.ActiveDocument = typed;
                typed.Document.Insert(0, "theorem again : 3 + 3 = 6 := by decide\n");
                await vm.RestartServerCommand.ExecuteAsync(null);
                Check(await WaitFor(() => vm.ServerStatus == "Lean: ready" && !typed.IsProcessing
                    && typed.Diagnostics.Count(d => d.Severity == LeanStudio.Lsp.DiagnosticSeverity.Error) == 1
                    && typed.Diagnostics.Single(d => d.Severity == LeanStudio.Lsp.DiagnosticSeverity.Error).Range.Start.Line == 6, 90),
                    "restarting Lean in the middle of a check ends with the file checked again, as it is now");
                await vm.SaveCommand.ExecuteAsync(null);

                // Open and close a file 40 times: the closed documents are freed, and memory doesn't grow with them.
                string leakFile = Path.Combine(sourceDir, "Leak.lean");
                await File.WriteAllTextAsync(leakFile, "theorem leak : True := trivial\n" + string.Concat(Enumerable.Repeat("-- padding to make a leak visible\n", 2000)));
                var closedDocs = new List<WeakReference>();
                static long Managed()
                {
                    for (int i = 0; i < 3; i++)
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                    }
                    return GC.GetTotalMemory(forceFullCollection: true);
                }
                async Task Cycle()
                {
                    DocumentViewModel? d = await vm.OpenFileAsync(leakFile);
                    await WaitFor(() => false, 0.1);
                    closedDocs.Add(new WeakReference(d));
                    await vm.CloseDocumentCommand.ExecuteAsync(d);
                }
                for (int i = 0; i < 5; i++)
                {
                    await Cycle(); // warm up: caches, the first layout
                }
                vm.ActiveDocument = doc;
                await WaitFor(() => false, 1);
                long memoryBefore = Managed();
                for (int i = 0; i < 40; i++)
                {
                    await Cycle();
                }
                vm.ActiveDocument = doc;
                await WaitFor(() => false, 1);
                long memoryAfter = Managed();
                int alive = closedDocs.Count(w => w.IsAlive);
                Check(alive <= 1, $"closed files are freed ({alive} of {closedDocs.Count} closed documents still held)");
                Check(memoryAfter - memoryBefore < 40L * 1024 * 1024, $"and 40 open-and-close cycles don't grow memory ({(memoryAfter - memoryBefore) / 1024 / 1024} MB)");
                File.Delete(leakFile);

                // A build cancelled the moment it starts, then a build that finishes.
                bool verifyAfter = vm.Settings.VerifyAfterBuild;
                vm.Settings.VerifyAfterBuild = false;
                Task building = vm.BuildCommand.ExecuteAsync(null);
                vm.CancelTaskCommand.Execute(null);
                await building.WaitAsync(TimeSpan.FromSeconds(60));
                Check(!vm.IsBusy, "a build cancelled as it starts stops");
                await vm.BuildCommand.ExecuteAsync(null);
                Check(!vm.IsBusy && vm.Output.Text.Contains("Build succeeded.", StringComparison.Ordinal) || vm.Output.Text.Contains("Build failed", StringComparison.Ordinal),
                    "and the next build runs to the end");
                vm.Settings.VerifyAfterBuild = verifyAfter;
                await vm.CloseDocumentCommand.ExecuteAsync(typed);
            }
            finally
            {
                File.Delete(fast);
                many.ForEach(File.Delete);
            }
            vm.ActiveDocument = doc;
        }

        Console.WriteLine("dialogs");
        string? dialogName = null;
        var unnamedInDialogs = new List<string>();
        void OnDialog(Window d) => Dispatcher.UIThread.Post(async () =>
        {
            await Task.Delay(400);
            unnamedInDialogs.AddRange(d.GetVisualDescendants().OfType<Control>()
                .Where(c => c is Button or ComboBox or TextBox or Avalonia.Controls.Primitives.ToggleButton && c.IsEffectivelyVisible)
                .Select(c => (Control: c, Name: Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(c).GetName()))
                .Where(x => string.IsNullOrWhiteSpace(x.Name) || !x.Name.Any(char.IsLetter))
                .Select(x => $"{dialogName}: {x.Control.GetType().Name} '{x.Name}'"));
            Snap(d, outDir, dialogName!);
            d.Close();
        });
        DialogHooks.Opened += OnDialog;
        dialogName = "24-about";
        await window.ShowAboutAsync();
        dialogName = "25-preferences";
        await window.ShowPreferencesAsync();
        dialogName = "26-connect-assistant";
        await window.ShowConnectAssistantAsync();
        DialogHooks.Opened -= OnDialog;
        Check(File.Exists(Path.Combine(outDir, "24-about.png")) && File.Exists(Path.Combine(outDir, "26-connect-assistant.png")), "the About, Preferences and Connect dialogs open and close");
        Check(unnamedInDialogs.Count == 0, "and everything in them has a name a screen reader can say" + (unnamedInDialogs.Count == 0 ? "" : ": " + string.Join("; ", unnamedInDialogs.Take(12))));

        vm.SidebarTab = MainViewModel.ToolchainsTab;
        await vm.Toolchains.RefreshAsync();
        Check(vm.Toolchains.Installed.Count > 0, "installed toolchains are listed");
        {
            // Use for Project pins the toolchain in lean-toolchain and restarts Lean on it.
            var pinned = vm.Project!;
            string pinFile = pinned.ToolchainPath, pinBefore = await File.ReadAllTextAsync(pinFile);
            var otherToolchain = vm.Toolchains.Installed.FirstOrDefault(t => t.Name != pinned.Toolchain) ?? vm.Toolchains.Installed[0];
            int? pinPid = vm.ServerProcessId;
            vm.Toolchains.Selected = otherToolchain;
            await vm.Toolchains.UseForProjectCommand.ExecuteAsync(null);
            Check((await File.ReadAllTextAsync(pinFile)).Trim() == otherToolchain.Name && await WaitFor(() => vm.ServerProcessId is int p && p != pinPid, 60),
                $"Use for Project pins {otherToolchain.Name} in lean-toolchain and restarts Lean");
            await File.WriteAllTextAsync(pinFile, pinBefore);
            await vm.RestartServerCommand.ExecuteAsync(null);
            await WaitFor(() => vm.ServerStatus == "Lean: ready", 60);
            await vm.Toolchains.RefreshAsync(); // or the panel keeps naming the toolchain just put back
        }
        {
            // A newer stable Lean is offered to a project that depends on nothing, and to no other. The release feed
            // is faked, so this depends neither on the network nor on what Lean ships next.
            string solo = Directory.CreateTempSubdirectory("leanstudio-solo").FullName;
            string withDeps = Directory.CreateTempSubdirectory("leanstudio-deps").FullName;
            try
            {
                foreach (string d in new[] { solo, withDeps })
                {
                    await File.WriteAllTextAsync(Path.Combine(d, "lean-toolchain"), "leanprover/lean4:v4.34.0\n");
                    await File.WriteAllTextAsync(Path.Combine(d, "lakefile.toml"), "name = \"P\"\n\n[[lean_lib]]\nname = \"P\"\n"
                        + (d == withDeps ? "\n[[require]]\nname = \"mathlib\"\n" : ""));
                }
                LeanStudio.Core.Projects.LeanProject? open = new(solo);
                var offer = new ToolchainsViewModel(() => open, _ => { }, () => Task.CompletedTask, _ => Task.FromResult<string?>("v4.34.1"));
                await offer.RefreshAsync();
                Check(offer.HasNewerLean && offer.NewerLeanText == "Lean v4.34.1 is out. This project uses v4.34.0."
                        && offer.UseNewerLeanCommand.CanExecute(null),
                    "a newer stable Lean is offered to a project that depends on nothing");
                open = new(withDeps);
                await offer.RefreshAsync();
                Check(!offer.HasNewerLean && !offer.UseNewerLeanCommand.CanExecute(null),
                    "but not to one whose toolchain has to follow its dependencies");
                var off = new ToolchainsViewModel(() => new LeanStudio.Core.Projects.LeanProject(solo), _ => { }, () => Task.CompletedTask,
                    _ => Task.FromResult<string?>(null));
                await off.RefreshAsync();
                Check(!off.HasNewerLean, "and nothing is offered with update checks turned off");
            }
            finally
            {
                Directory.Delete(solo, recursive: true);
                Directory.Delete(withDeps, recursive: true);
            }
        }
        Snap(window, outDir, "05-toolchains");

        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("a project on another machine");
            // A stand-in for ssh runs the command here, in the "remote" folder; the "mount" is a link to it, so
            // every path Lean sees differs from the editor's, as with a real sshfs mount.
            string scratch = LeanStudio.Core.Workflow.Lint.RealPath(Path.Combine(Path.GetTempPath(), "leanstudio-snapshot-remote-" + Environment.ProcessId));
            string remoteRoot = Path.Combine(scratch, "remote", "Proofs");
            Directory.CreateDirectory(Path.Combine(remoteRoot, "Proofs"));
            foreach (string f in new[] { "lakefile.toml", "lean-toolchain", "lake-manifest.json", "Proofs.lean", "Proofs/Basic.lean" })
            {
                File.Copy(Path.Combine(repo, "samples", "Proofs", f), Path.Combine(remoteRoot, f));
            }
            Directory.CreateDirectory(Path.Combine(scratch, "mnt"));
            string mounted = Path.Combine(scratch, "mnt", "Proofs");
            Directory.CreateSymbolicLink(mounted, remoteRoot);
            string fakeSsh = Path.Combine(scratch, "ssh");
            File.WriteAllText(fakeSsh, "#!/bin/sh\nwhile [ \"$1\" = \"-o\" ]; do shift 2; done\nshift\nexec sh -c \"$1\"\n");
            File.SetUnixFileMode(fakeSsh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            try
            {
                await vm.SaveAllCommand.ExecuteAsync(null);
                bool opened = await vm.OpenRemoteProjectAsync("me@box:" + remoteRoot, mounted, new LeanStudio.Lsp.RemoteTarget("", "", "") { Ssh = fakeSsh });
                Check(opened && vm.Project?.Root == mounted && vm.Output.Text.Contains("on me@box", StringComparison.Ordinal),
                    "a remote project opens once Lake answers over SSH");
                DocumentViewModel? remoteDoc = await vm.OpenFileAsync(Path.Combine(mounted, "Proofs", "Basic.lean"));
                Check(await WaitFor(() => remoteDoc!.Diagnostics.Any(x => x.Message.Contains("sorry", StringComparison.Ordinal)) && !vm.IsBusy, 180),
                    "Lean, running on the other machine, checks the mounted file and its messages land in the editor");
                Check(vm.ToolchainLabel.EndsWith("on me@box", StringComparison.Ordinal), "the status bar says where Lean runs");
                await vm.BuildCommand.ExecuteAsync(null); // Lake on the other machine; then Tenet, reading the build through the mount
                Check(File.Exists(Path.Combine(remoteRoot, ".lake", "build", "lib", "lean", "Proofs", "Basic.olean"))
                    && await WaitFor(() => vm.Verification.Report is { Verified: >= 3 } && !vm.Verification.IsRunning, 120),
                    $"a remote build is verified by Tenet through the mount ({vm.Verification.Report?.Verified} verified)");
                await WaitFor(() => false, 1);
                Snap(window, outDir, "36-remote");
                await vm.ForgetRemoteCommand.ExecuteAsync(null);
                Check(LeanStudio.Lsp.RemoteTargets.For(mounted) is null && vm.Settings.RemoteProjects.Count == 0, "and can be told to run Lean here again");
                await vm.SaveAllCommand.ExecuteAsync(null);
            }
            finally
            {
                LeanStudio.Lsp.RemoteTargets.Unregister(mounted);
                await vm.CloseAllAsync(force: true);
                try
                {
                    Directory.Delete(scratch, true);
                }
                catch (IOException)
                {
                }
            }
        }

        // Whatever went wrong behind the scenes (an exception the app caught and kept running after) is in the crash
        // log: after everything above, it must be empty.
        string crashes = File.Exists(App.CrashLog) ? await File.ReadAllTextAsync(App.CrashLog) : "";
        Check(crashes.Length == 0, "no error was caught and logged behind the scenes during the whole run" + (crashes.Length == 0 ? "" : ":\n" + crashes[..Math.Min(4000, crashes.Length)]));

        await vm.DisposeAsync();
        return _failures;
    }
}
