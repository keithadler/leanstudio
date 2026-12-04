using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using LeanStudio.Core.Agents;
using LeanStudio.Core.Projects;
using LeanStudio.Core.Proofs;
using LeanStudio.Core.Toolchains;
using LeanStudio.Core.Verification;
using LeanStudio.Core.Workflow;
using LeanStudio.Lsp;

namespace LeanStudio.Mcp;

/// <summary>
/// The tools Lean Studio offers an AI assistant. Each takes plain arguments (paths, 1-based lines and columns,
/// declaration names) and answers in text written for a model to read: Lean's messages with locations, goals
/// with what the last tactic changed, Tenet's verdicts. Paths may be absolute or relative to the project the
/// server was started in.
/// </summary>
public static class LeanTools
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> ScratchGates = new(StringComparer.Ordinal);

    /// <summary>
    /// The guidance sent to clients in the <c>initialize</c> result: which tool to use when, and what counts as proved.
    /// Keep it in step with the tools in <see cref="Tools"/>.
    /// </summary>
    public const string Instructions = """
        Lean Studio gives you Lean 4 itself: Lean's language server and build tool, and Tenet, an independent
        checker of Lean's output. Use it to write and fix Lean with real feedback instead of guessing.

        How to work:
        - After you edit a .lean file, call check_file on it. It waits for Lean to finish and returns every error,
          warning and message with its line and column. Pass `content` to check text without saving it.
        - To see what a tactic proof needs, call goals at a line and column inside the proof, or proof_steps on
          any line of it for every step's resulting state. Lines and columns are 1-based.
        - Write `exact?`, `apply?`, `simp?` or `rw?` where you are stuck, then call suggestions on that line: Lean
          searches for a proof, and suggestions can apply the one you choose.
        - run_lean checks a snippet (#eval, #check, #print axioms, an example) inside the project, so its imports work.
        - A theorem is only proved when check_file shows no errors and no "declaration uses 'sorry'" warning.
          For a stronger answer, run build and then verify: Tenet re-checks every declaration with a second kernel
          and lists any that rest on sorry or on axioms the project introduces.
        - Stuck on a goal? Leave `sorry` there and call prove: it tries rfl, decide, simp, omega, norm_num, ring,
          linarith, aesop, grind, exact? and more on each sorry, and can write the first one that works.
        - search_declarations, declaration and axioms read the compiled library (Mathlib included once built).
          search_mathlib finds Mathlib results from a description in plain English when you do not know a name.
        - If verify says a theorem rests on sorry, why_not_proved shows the chain of lemmas down to the one to fix.
        - profile shows which declarations make a file slow to check, and the step inside each that costs most; profile_check says whether a change made any declaration costlier than at a revision.
        - For code that calls C (@[extern]), ffi_bindings checks each binding against the C files and writes stubs.
        - If the person has Lean Studio open, studio_context tells you which file, line and goal they are looking
          at, and studio_show opens a file at a line in their window so they can review your change.
        """;

    /// <summary>The Lean Studio MCP server, named <c>leanstudio</c>, with every tool in <see cref="Tools"/>.</summary>
    /// <param name="bench">The workbench the tools run Lean through; it owns the language servers and must outlive the server.</param>
    /// <param name="version">The version reported to clients.</param>
    public static McpServer Create(Workbench bench, string version) =>
        new("leanstudio", version, Instructions, Tools(bench));

    // ---- schema helpers ----

    /// <summary>
    /// The JSON Schema of a tool's arguments object. A property's type is a JSON Schema type, or <c>string[]</c> for an
    /// array of strings.
    /// </summary>
    private static JsonObject Schema(params (string Name, string Type, string Description, bool Required)[] props)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var (name, type, description, req) in props)
        {
            JsonObject p = type == "string[]"
                ? new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = description }
                : new JsonObject { ["type"] = type, ["description"] = description };
            properties[name] = p;
            if (req)
            {
                required.Add(name);
            }
        }
        return new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
    }

    private static string Str(JsonObject a, string name) =>
        a[name]?.GetValue<string>() is { Length: > 0 } s ? s : throw new ToolException($"missing required argument '{name}'");

    private static string? OptStr(JsonObject a, string name) => a[name] is JsonValue v && v.TryGetValue(out string? s) && s.Length > 0 ? s : null;

    /// <summary>A required integer argument; a number written as a string is accepted too, since some clients send them so.</summary>
    private static int Int(JsonObject a, string name)
    {
        JsonNode? n = a[name] ?? throw new ToolException($"missing required argument '{name}'");
        if (n is JsonValue v && v.TryGetValue(out int i))
        {
            return i;
        }
        if (n is JsonValue s && s.TryGetValue(out string? str) && int.TryParse(str, CultureInfo.InvariantCulture, out int j))
        {
            return j;
        }
        throw new ToolException($"'{name}' must be a number");
    }

    /// <summary>A Tenet query whose name several modules declare becomes a tool error that says which to pick.</summary>
    private static T Scoped<T>(Func<T> query)
    {
        try
        {
            return query();
        }
        catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException)
        {
            throw new ToolException(e.Message + " (pass module)");
        }
    }

    private static bool? OptBool(JsonObject a, string name) => a[name] is JsonValue v && v.TryGetValue(out bool b) ? b : null;

    private static int? OptInt(JsonObject a, string name) => a.ContainsKey(name) ? Int(a, name) : null;

    /// <summary>The resolved <c>path</c> argument; it must exist unless the call passes <c>content</c> to check instead.</summary>
    private static string LeanFile(Workbench bench, JsonObject a)
    {
        string path = bench.Resolve(Str(a, "path"));
        if (!File.Exists(path) && OptStr(a, "content") is null)
        {
            throw new ToolException($"no such file: {path}");
        }
        return path;
    }

    // ---- the tools ----

    /// <summary>
    /// Every tool, in the order clients list them. Arguments and results use 1-based lines and columns. Some tools have
    /// side effects: <c>build</c> runs <c>lake build</c> and <c>profile</c> runs Lean's profiler; <c>suggestions</c>
    /// (with <c>apply</c>), <c>prove</c> and <c>extract_lemma</c> can rewrite the file on disk; <c>run_lean</c> writes a
    /// scratch file under the project's <c>.lake/leanstudio</c>; <c>export_walkthrough</c> writes an HTML file;
    /// <c>search_mathlib</c> queries leansearch.net over the network; the <c>studio_</c> tools talk to a running Lean
    /// Studio window.
    /// </summary>
    /// <param name="bench">The workbench the tools run Lean through.</param>
    public static IReadOnlyList<McpTool> Tools(Workbench bench) =>
    [
        new("project_info",
            "Describe the Lean project: its root, Lean toolchain, whether it is a Lake project, whether it uses Mathlib, whether it has been built, and its source files.",
            Schema(("path", "string", "Any file or folder in the project; defaults to the project the server was started in.", false)),
            (a, ct) => Task.FromResult(ProjectInfo(bench.ProjectFor(OptStr(a, "path"))))),

        new("check_file",
            "Elaborate a Lean file and return every error, warning and message Lean reports, with 1-based line:column. Waits until Lean has finished. Pass `content` to check text without writing it to disk.",
            Schema(("path", "string", "The .lean file (absolute, or relative to the project).", true),
                   ("content", "string", "Optional full text to check instead of what is on disk.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                FileReport r = await bench.Session(path).CheckAsync(path, OptStr(a, "content"), ct);
                return FormatReport(r);
            }),

        new("goals",
            "The goals and hypotheses at a position in a Lean file: what remains to prove there. Marks hypotheses the tactic at that position adds (+) or removes (-). Lines and columns are 1-based.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "1-based line.", true),
                   ("column", "integer", "1-based column; put it on or just after a tactic.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                var pos = new Position(Int(a, "line") - 1, Math.Max(0, Int(a, "column") - 1));
                LeanServer server = await s.ServerAsync(ct);
                InteractiveGoals goals = await server.InteractiveGoalsAsync(r.Uri, pos, ct);
                var sb = new StringBuilder();
                sb.Append(FormatGoals(goals));
                InteractiveGoals term = await server.InteractiveTermGoalAsync(r.Uri, pos, ct);
                if (term.Goals.FirstOrDefault() is InteractiveGoal t)
                {
                    sb.Append("\n\nexpected type here: ").Append(t.Type.Text);
                }
                var here = r.Diagnostics.Where(d => d.Extent.Start.Line <= pos.Line && pos.Line <= d.Extent.End.Line).ToList();
                if (here.Count > 0)
                {
                    sb.Append("\n\nmessages on this line:\n").Append(string.Join('\n', here.Select(d => FormatDiagnostic(r.Path, d))));
                }
                return sb.ToString();
            }),

        new("proof_steps",
            "Every step of the tactic proof containing a line: each tactic, the state it leaves, and what it changed (hypotheses added/removed, goals opened or closed). Use it to see where a proof goes wrong.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "Any 1-based line inside the proof.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                string[] lines = r.Text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
                TacticProof proof = ProofSteps.Find(lines, Int(a, "line") - 1)
                    ?? throw new ToolException("that line is not inside a tactic proof (a declaration whose body starts with `by`)");
                LeanServer server = await s.ServerAsync(ct);
                var sb = new StringBuilder();
                sb.Append(CultureInfo.InvariantCulture, $"proof of {proof.Declaration} (line {proof.DeclarationLine + 1}), {proof.Steps.Count} steps\n");
                InteractiveGoals start = await server.InteractiveGoalsAsync(r.Uri, proof.Start, ct);
                sb.Append("\nstarting state:\n").Append(Indent(FormatGoals(start))).Append('\n');
                for (int i = 0; i < proof.Steps.Count; i++)
                {
                    ProofStep step = proof.Steps[i];
                    InteractiveGoals before = await server.InteractiveGoalsAsync(r.Uri, step.Before, ct);
                    InteractiveGoals after = await server.InteractiveGoalsAsync(r.Uri, step.After, ct);
                    StepChange change = StepChange.Between(before, after);
                    var errors = r.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && d.Extent.Start.Line <= step.Line && step.Line <= d.Extent.End.Line).ToList();
                    string summary = ProofSteps.ContinuesBelow(proof.Steps, i) && change.Summary == "no change"
                        ? "continues on the lines below"
                        : $"{change.Summary}; {after.Goals.Count} goal{(after.Goals.Count == 1 ? "" : "s")} left";
                    sb.Append(CultureInfo.InvariantCulture, $"\nline {step.Line + 1}: {step.Text}\n  → {summary}\n");
                    foreach (Diagnostic e in errors)
                    {
                        sb.Append("  error: ").Append(e.Message.Replace("\n", "\n    ", StringComparison.Ordinal)).Append('\n');
                    }
                    if (after.Goals.Count > 0 && (change.Added.Count > 0 || change.Changed.Count > 0 || change.TargetChanged || errors.Count > 0))
                    {
                        sb.Append(Indent(FormatGoals(after), "    ")).Append('\n');
                    }
                }
                return sb.ToString().TrimEnd();
            }),

        new("hover",
            "What Lean shows when hovering a position: the type and documentation of the name or term there. 1-based line and column.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "1-based line.", true),
                   ("column", "integer", "1-based column.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                Hover? h = await (await s.ServerAsync(ct)).HoverAsync(r.Uri, new Position(Int(a, "line") - 1, Math.Max(0, Int(a, "column") - 1)), ct);
                return h is null || h.Contents.Trim().Length == 0 ? "nothing to show at that position" : h.Contents.Trim();
            }),

        new("suggestions",
            "Lean's suggestions on a line: the \"Try this\" results of exact?, apply?, simp?, rw? and other tactics, and quick fixes. Put such a tactic in the proof, call this on its line, and pass `apply` (1-based) to write the chosen suggestion into the file.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "1-based line of the tactic or message.", true),
                   ("apply", "integer", "Optional: the number of the suggestion to apply (from a previous call); the file is edited on disk.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                int line = Int(a, "line") - 1;
                LeanServer server = await s.ServerAsync(ct);
                var here = r.Diagnostics.Where(d => d.Extent.Start.Line <= line && line <= d.Extent.End.Line).ToList();
                var actions = new List<CodeAction>();
                foreach (Diagnostic d in here)
                {
                    actions.AddRange(await server.CodeActionsAsync(r.Uri, d.Range, [d], ct));
                }
                if (here.Count == 0)
                {
                    actions.AddRange(await server.CodeActionsAsync(r.Uri, new Lsp.Range(new Position(line, 0), new Position(line, 0)), [], ct));
                }
                actions = actions.GroupBy(x => x.Title).Select(g => g.First()).ToList();
                if (actions.Count == 0)
                {
                    return "No suggestions on that line. Put `exact?`, `apply?`, `simp?` or `rw?` there, then ask again.";
                }
                if (OptInt(a, "apply") is int pick)
                {
                    if (pick < 1 || pick > actions.Count)
                    {
                        throw new ToolException($"apply must be between 1 and {actions.Count}");
                    }
                    CodeAction chosen = await server.ResolveAsync(actions[pick - 1], ct);
                    if (chosen.Edit is not WorkspaceEdit edit || !edit.Changes.TryGetValue(r.Uri, out IReadOnlyList<TextEdit>? edits))
                    {
                        throw new ToolException("that suggestion has no edit to this file");
                    }
                    string updated = WorkspaceEdit.Apply(r.Text, edits);
                    await File.WriteAllTextAsync(path, updated, ct);
                    FileReport after = await s.CheckAsync(path, null, ct);
                    return $"Applied \"{chosen.Title}\" and saved the file.\n\n" + FormatReport(after);
                }
                return string.Join('\n', actions.Select((x, i) => $"{i + 1}. {x.Title}")) + "\n\nCall again with apply=<number> to use one.";
            }),

        new("references",
            "Every place a name is used, across the project (1-based line and column of the name).",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "1-based line.", true),
                   ("column", "integer", "1-based column on the name.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                IReadOnlyList<Location> locs = await (await s.ServerAsync(ct)).ReferencesAsync(r.Uri, new Position(Int(a, "line") - 1, Math.Max(0, Int(a, "column") - 1)), ct: ct);
                if (locs.Count == 0)
                {
                    return "No references found (is the column on a name?).";
                }
                return string.Join('\n', locs.Select(l =>
                {
                    string file = LeanServer.PathOf(l.Uri);
                    string text = File.Exists(file) ? File.ReadLines(file).Skip(l.Range.Start.Line).FirstOrDefault()?.Trim() ?? "" : "";
                    return $"{Path.GetRelativePath(s.Project.Root, file)}:{l.Range.Start.Line + 1}:{l.Range.Start.Character + 1}  {text}";
                }));
            }),

        new("run_lean",
            "Check a Lean snippet inside the project (so its imports resolve) and return what Lean says: #eval output, #check types, #print axioms, errors. The snippet is a complete file: put `import` lines first.",
            Schema(("code", "string", "Lean source, e.g. \"import Mathlib\\n#eval 2 + 2\".", true),
                   ("project", "string", "Any path in the project to run it in; defaults to the server's project.", false)),
            async (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                string dir = Path.Combine(s.Project.Root, ".lake", "leanstudio");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "Scratch.lean");
                string code = Str(a, "code");
                // Snippets share one scratch file: write and check it one snippet at a time, or two writers collide
                // (Windows refuses the second) and a check could read another snippet's text.
                SemaphoreSlim gate = ScratchGates.GetOrAdd(file, _ => new SemaphoreSlim(1, 1));
                await gate.WaitAsync(ct);
                try
                {
                    await File.WriteAllTextAsync(file, code, ct);
                    FileReport r = await s.CheckAsync(file, code, ct);
                    return r.Diagnostics.Count == 0 ? "Lean accepted the snippet with no messages." : FormatDiagnostics(r, "snippet");
                }
                finally
                {
                    gate.Release();
                }
            }),

        new("build",
            "Build the project with `lake build` (or one target) and return the result with the end of Lake's output. Required before verify, and before other files can import a changed module.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("target", "string", "Optional Lake target or module, e.g. `Mathlib.Data.Nat.Basic`.", false)),
            async (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                if (!s.Project.IsLakeProject)
                {
                    throw new ToolException($"{s.Project.Root} is not a Lake project (no lakefile), so there is nothing to build");
                }
                var lines = new List<string>();
                var result = await Lake.BuildAsync(s.Project, OptStr(a, "target"), l => { lock (lines) { lines.Add(l); } }, ct);
                s.BuildChanged();
                string tail;
                lock (lines)
                {
                    tail = string.Join('\n', lines.TakeLast(80));
                }
                return (result.Success ? "Build succeeded." : $"Build FAILED (exit {result.ExitCode}).") + "\n\n" + tail;
            }),

        new("verify",
            "Re-check the project's built declarations with Tenet, an independent Lean kernel, and report which are verified, which rest on sorry or on axioms the project introduces, and which Tenet rejects. Run build first.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("modules", "string[]", "Optional module names to check, e.g. [\"MyProject.Basic\"]; default all of the project's own.", false),
                   ("fresh", "boolean", "Check everything again, ignoring what passed unchanged before (default false).", false)),
            async (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                TenetWorkspace ws = s.Tenet();
                if (ws.OwnModules.Count == 0)
                {
                    throw new ToolException("nothing built yet: call build first");
                }
                List<string>? modules = a["modules"] is JsonArray arr ? arr.Select(n => n!.GetValue<string>()).ToList() : null;
                VerificationReport r = await ws.VerifyAsync(modules, ct: ct, useCache: OptBool(a, "fresh") != true);
                return FormatVerification(r);
            }),

        new("try_upgrade",
            "Try a newer Lean (or newer dependencies, for a project that uses Mathlib) on a copy of the project, and report what broke: the build's errors by file and line, names the new version deprecates with Lean's replacement, and for each name it no longer has, the names it does have that it likely became (\"same statement\" marks a plain rename). The project is not changed unless adopt is true. Can take minutes; for Mathlib it fetches the new Mathlib.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("to", "string", "The Lean to try, e.g. v4.35.0. Default: what updating the dependencies brings, or the newest stable Lean for a project without dependencies.", false),
                   ("update_dependencies", "boolean", "Run lake update in the trial (default true).", false),
                   ("adopt", "boolean", "When the trial builds, move the project to it and rename deprecated names (default false). The old lean-toolchain and lake-manifest.json are kept in .lake/leanstudio-update-backup.", false)),
            async (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                LeanProject p = s.Project;
                using var http = new HttpClient();
                UpgradeReport r = await UpgradeTrial.RunAsync(p, new UpgradeOptions(OptStr(a, "to"), OptBool(a, "update_dependencies") ?? true),
                    c => LeanReleases.LatestStableTagAsync(http, c), ct: ct);
                string text = UpgradeTrial.ToMarkdown(r, p.Root, limit: 100).TrimEnd();
                if (OptBool(a, "adopt") == true && r.Problem is null)
                {
                    IReadOnlyList<string> renamed = await UpgradeTrial.AdoptAsync(p, r, renameDeprecated: true, ct);
                    text += $"\n\nAdopted {r.ToToolchain}" + (renamed.Count > 0 ? $"; renamed deprecated names in {renamed.Count} file(s)" : "") + ". Call build next.";
                }
                return text;
            }),

        new("assurance_report",
            "What the project's proofs can be relied on for, in one report: Tenet re-checks every declaration and the report says which are proved outright, which rest on sorry or on axioms the project introduces, which proofs trust compiled code (native_decide), which Tenet rejects, and every @[implemented_by], @[extern], unsafe, partial and opaque declaration (the trust surface). Run build first. The same report as `leanstudio --verify` in CI.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("format", "string", "markdown (default), json, sarif or html.", false),
                   ("fail_on", "string", "Comma-separated categories that fail the report: rejected, sorry, axiom, native, implemented_by, extern, unsafe, partial, opaque, all or none (default rejected,sorry).", false),
                   ("allow_axioms", "string[]", "Axioms the project documents and accepts; they do not count as failures.", false),
                   ("fresh", "boolean", "Check everything again, ignoring what passed unchanged before (default false).", false)),
            async (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                TenetWorkspace ws = s.Tenet();
                if (ws.OwnModules.Count == 0)
                {
                    throw new ToolException("nothing built yet: call build first");
                }
                AssurancePolicy policy;
                try
                {
                    policy = new AssurancePolicy(
                        OptStr(a, "fail_on") is string f ? AssurancePolicy.ParseCategories(f) : AssurancePolicy.Default.FailOn,
                        a["allow_axioms"] is JsonArray arr ? arr.Select(n => n!.GetValue<string>()).ToHashSet(StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal));
                }
                catch (FormatException e)
                {
                    throw new ToolException(e.Message);
                }
                AssuranceReport r = await Assurance.RunAsync(ws, policy, ct: ct, useCache: OptBool(a, "fresh") != true);
                return (OptStr(a, "format") ?? "markdown") switch
                {
                    "json" => Assurance.ToJson(r),
                    "sarif" => Assurance.ToSarif(r),
                    "html" => Assurance.ToHtml(r),
                    "markdown" or "md" => Assurance.ToMarkdown(r, limit: 200).TrimEnd(),
                    string other => throw new ToolException($"format '{other}' is not markdown, json, sarif or html"),
                };
            }),

        new("axioms",
            "Every axiom a declaration depends on, transitively, computed by Tenet from the compiled library (like #print axioms). sorryAx means it rests on sorry.",
            Schema(("name", "string", "Fully qualified declaration name, e.g. Nat.add_comm.", true),
                   ("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("module", "string", "The module to read it in, when several of the project's modules declare the name (a challenge statement and its solution, say).", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                string name = Str(a, "name");
                string? module = OptStr(a, "module");
                if (Scoped(() => ws.Details(name, module)) is null)
                {
                    throw new ToolException($"{name} is not in the compiled library (is the project built, and is the name fully qualified?)");
                }
                IReadOnlyList<string> axioms = Scoped(() => ws.AxiomsOf(name, module));
                return Task.FromResult(axioms.Count == 0 ? $"{name} depends on no axioms." : $"{name} depends on:\n" + string.Join('\n', axioms.Select(x => "  " + x)));
            }),

        new("proved_about",
            "What the project's theorems state about a declaration: each theorem whose statement (not proof) mentions it, with file and line and the statement read in plain English. Use it to check that what is proved about a function is what the function is meant to do; 'no theorem states anything' means nothing proved depends on it being right. Run build first.",
            Schema(("name", "string", "Fully qualified declaration name (the project's own or a library's).", true),
                   ("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                if (ws.OwnModules.Count == 0)
                {
                    throw new ToolException("nothing built yet: call build first");
                }
                string name = Str(a, "name");
                if (ws.ModulesDeclaring(name).Count == 0 && Scoped(() => ws.Details(name)) is null)
                {
                    throw new ToolException($"{name} is not in the compiled library (is the project built, and is the name fully qualified?)");
                }
                IReadOnlyList<DeclarationRef> theorems = ws.TheoremsAbout(name, ct);
                return Task.FromResult(SpecCoverage.ProvedAbout(name, theorems, ws.Project.Root,
                    through: theorems.Count == 0 ? ws.StatedThrough(name, ct) : null).TrimEnd());
            }),

        new("spec_coverage",
            "Which of the project's definitions some theorem's statement mentions, which it uses only through the definitions it names, and which none uses at all (code nothing proved depends on), with the theorems about each. Run build first.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                if (ws.OwnModules.Count == 0)
                {
                    throw new ToolException("nothing built yet: call build first");
                }
                return Task.FromResult(SpecCoverage.ToMarkdown(ws.Coverage(ct), ws.Project.Root, limit: 300).TrimEnd());
            }),

        new("explain_declaration",
            "The declaration at a line of a Lean file read aloud in plain English: what a def takes and gives back, what a theorem says (its assumptions and its conclusion), what a structure holds. Read from the text, so nothing has to be built.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "A 1-based line inside the declaration.", true)),
            async (a, ct) =>
            {
                string path = bench.Resolve(Str(a, "path"));
                if (!File.Exists(path))
                {
                    throw new ToolException($"no file {path}");
                }
                string text = await File.ReadAllTextAsync(path, ct);
                return Core.Learn.DeclExplain.ReadAt(text, Int(a, "line") - 1)
                    ?? throw new ToolException("that line is not inside a def, theorem, structure, inductive, class or instance");
            }),

        new("why_not_proved",
            "Why a declaration is not fully proved: for each sorry or project axiom it rests on, the shortest chain of declarations leading to it, with file and line of each. The last declaration before the sorry is the one to fix. Run build first.",
            Schema(("name", "string", "Fully qualified declaration name.", true),
                   ("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("module", "string", "The module to read it in, when several of the project's modules declare the name (a challenge statement and its solution, say).", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                string name = Str(a, "name");
                string? module = OptStr(a, "module");
                if (Scoped(() => ws.Details(name, module)) is null)
                {
                    throw new ToolException($"{name} is not in the compiled library (is the project built, and is the name fully qualified?)");
                }
                IReadOnlyList<AssumptionTrail> trails = Scoped(() => ws.WhyNotProved(name, ct, module));
                if (trails.Count == 0)
                {
                    return Task.FromResult($"{name} is fully proved: it rests on no sorry and no axiom beyond propext, Classical.choice and Quot.sound.");
                }
                var sb = new StringBuilder();
                foreach (AssumptionTrail t in trails)
                {
                    sb.Append(t.IsSorry ? "rests on sorry" : $"rests on the axiom {t.Assumption}").Append(":\n");
                    foreach (TrailLink l in t.Path)
                    {
                        sb.Append("  ").Append(l.Display);
                        if (l.SourceFile is not null && l.Line is int line)
                        {
                            sb.Append(CultureInfo.InvariantCulture, $"  ({l.SourceFile}:{line})");
                        }
                        sb.Append('\n');
                    }
                    if (t.Culprit is TrailLink c)
                    {
                        sb.Append("  → fix ").Append(c.Name).Append(t.IsSorry ? ", which uses sorry itself" : $", which uses {t.Assumption} directly").Append('\n');
                    }
                }
                return Task.FromResult(sb.ToString().TrimEnd());
            }),

        new("project_map",
            "An overview of the project's proof state from the last build: how many declarations are fully proved, rest on sorry, or rest on a project axiom, and the sorries and axioms that the most declarations depend on (fix those first), with file and line. Run build first.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                if (ws.OwnModules.Count == 0)
                {
                    throw new ToolException("nothing built yet: call build first");
                }
                ProjectMap map = ws.Map(ct);
                var sb = new StringBuilder(map.Nodes.Count.ToString(CultureInfo.InvariantCulture) + " declarations: ");
                sb.Append(CultureInfo.InvariantCulture, $"{map.Nodes.Count(n => n.Status == MapStatus.Proved)} fully proved, ")
                  .Append(CultureInfo.InvariantCulture, $"{map.Nodes.Count(n => n.Status == MapStatus.RestsOnSorry)} rest on sorry, ")
                  .Append(CultureInfo.InvariantCulture, $"{map.Nodes.Count(n => n.Status is MapStatus.RestsOnAxiom or MapStatus.Axiom)} are or rest on a project axiom.\n");
                var blockers = map.Blockers.Where(n => n.Status != MapStatus.Proved).ToList();
                if (blockers.Count == 0)
                {
                    sb.Append("Everything is fully proved.");
                }
                else
                {
                    sb.Append("\nFix these first (most depended on first):\n");
                    foreach (MapNode n in blockers.Take(30))
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"  {n.Name}  ({(n.Kind == "axiom" ? "axiom" : "uses sorry")}; {n.UsedBy} declaration(s) rest on it)");
                        if (n.SourceFile is not null && n.Line is int l)
                        {
                            sb.Append(CultureInfo.InvariantCulture, $"  {n.SourceFile}:{l}");
                        }
                        sb.Append('\n');
                    }
                }
                return Task.FromResult(sb.ToString().TrimEnd());
            }),

        new("prove",
            "Try a portfolio of tactics (rfl, decide, simp, omega, norm_num, ring, linarith, aesop, grind, exact? and more) on the goal at each sorry in a file, independently, and report which close it and how long each took. When none does, it searches for a counterexample (values that make the goal false). Pass `line` to try only the sorry on that line, and `apply` true to write the first working tactic in place of each sorry.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "Optional 1-based line: only the sorry on (or nearest) this line.", false),
                   ("apply", "boolean", "Write the first tactic that works in place of each sorry it proves.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                IReadOnlyList<SorrySite> sites = ProofSearch.Sites(r.Text);
                if (OptInt(a, "line") is int ln)
                {
                    sites = ProofSearch.At(sites, ln - 1, 0) is SorrySite one ? [one] : [];
                }
                if (sites.Count == 0)
                {
                    return "no sorry to prove there";
                }
                IReadOnlyList<SearchResult> results = await ProofSearch.RunAsync(await s.ServerAsync(ct), path, r.Text, sites, ct);
                var sb = new StringBuilder();
                foreach (SearchResult res in results)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"sorry at line {res.Site.Line + 1}, column {res.Site.Column + 1}")
                      .Append(res.Site.Declaration is string d ? $" in {d}" : "").Append(":\n");
                    if (!res.Reached)
                    {
                        sb.Append("  not reached (an error earlier in the file stops Lean before it)\n");
                        continue;
                    }
                    foreach (TacticTrial t in res.Trials.Where(t => t.Outcome is TrialOutcome.Closes or TrialOutcome.Fails))
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"  {(t.Closes ? "closes" : "fails ")}  {(t.Closes ? t.Replacement : t.Tactic)}  ({t.Time})\n");
                    }
                    sb.Append(res.Best is TacticTrial b ? $"  best: {res.Fill(b)}\n" : "  none of the tactics closes this goal\n");
                    if (res.Counterexample is string cex)
                    {
                        sb.Append("  FALSE as stated: counterexample ").Append(cex).Append(" (these values satisfy the hypotheses and make the goal false; fix the statement)\n");
                    }
                }
                bool apply = a["apply"] is JsonValue v && v.TryGetValue(out bool ap) && ap;
                if (apply && results.Any(x => x.Best is not null))
                {
                    string filled = ProofSearch.Apply(r.Text, results.Where(x => x.Best is not null).Select(x => (x, x.Best!)));
                    await File.WriteAllTextAsync(path, filled, ct);
                    sb.Append(CultureInfo.InvariantCulture, $"\nwrote {results.Count(x => x.Best is not null)} proof(s) into {path}; call check_file to confirm.");
                }
                return sb.ToString().TrimEnd();
            }),

        new("extract_lemma",
            "Turn the goal at a sorry into a lemma of its own: Lean writes `theorem name <the hypotheses it needs> : <goal> := by sorry` above the declaration, and the sorry becomes a use of it. Use it to split a long proof, or to set a hard step aside. Writes the file unless `apply` is false.",
            Schema(("path", "string", "The .lean file.", true),
                   ("line", "integer", "1-based line of the sorry (the nearest one is used).", true),
                   ("name", "string", "The new lemma's name.", true),
                   ("apply", "boolean", "Write the change into the file (default true).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string name = Str(a, "name");
                if (!ExtractLemma.IsValidName(name))
                {
                    throw new ToolException($"{name} is not a valid Lean name");
                }
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                SorrySite site = ProofSearch.At(ProofSearch.Sites(r.Text), Int(a, "line") - 1, 0)
                    ?? throw new ToolException("there is no sorry in this file");
                ExtractedLemma lemma = await ExtractLemma.RunAsync(await s.ServerAsync(ct), path, r.Text, site, name, ct)
                    ?? throw new ToolException($"Lean did not reach the sorry at line {site.Line + 1} (an earlier error stops it)");
                bool apply = a["apply"] is not JsonValue v || !v.TryGetValue(out bool ap) || ap;
                if (apply)
                {
                    await File.WriteAllTextAsync(path, ExtractLemma.Apply(r.Text, site, lemma), ct);
                }
                return (apply ? $"wrote into {path}:\n\n" : "would add:\n\n") + lemma.Text.TrimEnd()
                    + $"\n\nat line {lemma.InsertLine + 1}, and replace the sorry at line {site.Line + 1} with: {lemma.Call}";
            }),

        new("ffi_bindings",
            "Lean's C FFI in the project: every @[extern \"c_name\"] declaration and the C function that implements it (file and line), what does not agree (a missing C function, or a C function taking a different number of arguments than Lean passes), and a C stub with the exact signature Lean expects for each missing one.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                var (externs, functions, problems) = Core.Workflow.Ffi.Check(p.Root);
                if (externs.Count == 0)
                {
                    return Task.FromResult("No @[extern] declarations in the project.");
                }
                var sb = new StringBuilder();
                foreach (Core.Workflow.ExternBinding b in externs)
                {
                    Core.Workflow.CFunctionSite? site = functions.Where(f => f.Name == b.CName).OrderBy(f => f.IsDefinition ? 0 : 1).FirstOrDefault();
                    sb.Append(CultureInfo.InvariantCulture, $"{b.LeanName} {b.Signature}  ({b.Path}:{b.Line + 1})\n  → {b.CName}: ")
                      .Append(site is null ? (b.CName.StartsWith("lean_", StringComparison.Ordinal) ? "Lean runtime" : "MISSING") : $"{site.Path}:{site.Line + 1}, {site.Parameters} parameter(s)")
                      .Append('\n');
                }
                if (problems.Count > 0)
                {
                    sb.Append("\nProblems:\n");
                    foreach (Core.Workflow.FfiProblem pr in problems)
                    {
                        sb.Append("  ").Append(pr.IsError ? "error: " : "warning: ").Append(pr.Message).Append('\n');
                    }
                }
                var missing = externs.Where(b => !b.CName.StartsWith("lean_", StringComparison.Ordinal) && !functions.Any(f => f.Name == b.CName)).ToList();
                if (missing.Count > 0)
                {
                    sb.Append("\nC stubs for the missing ones (with #include <lean/lean.h>):\n\n");
                    foreach (Core.Workflow.ExternBinding b in missing)
                    {
                        sb.Append(Core.Workflow.Ffi.Stub(b)).Append('\n');
                    }
                }
                return Task.FromResult(sb.ToString().TrimEnd());
            }),

        new("profile",
            "Lean's profilers over a file: how long each declaration takes to elaborate (or how many heartbeats), costliest first, with the step inside it that costs the most, the path down Lean's trace to it, the tactic lines it is spent on, Lean's per-tactic and per-category times, and optionally what each declaration made Lean do (simp lemmas tried, instances used, definitions unfolded). Use it to find what makes a file slow, and with compare_content to check that a change made it faster. The file's imports must be built.",
            Schema(("path", "string", "The .lean file.", true),
                   ("content", "string", "Optional full text to profile instead of what is on disk.", false),
                   ("declaration", "string", "Profile only this declaration: its name or its 1-based line. The file is cut after it, so it is quicker.", false),
                   ("measure", "string", "\"time\" (default) or \"heartbeats\": Lean's deterministic work count, in maxHeartbeats units, the same on every run.", false),
                   ("runs", "integer", "Run Lean this many times (1 to 9, default 1) and report the median time of each declaration, with its spread.", false),
                   ("counters", "boolean", "Also count the simp lemmas, instances and unfoldings each declaration uses (one more run of Lean; default false).", false),
                   ("compare_content", "string", "Another version of the file (the text before a change, say): it is profiled the same way and each declaration's change is reported.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                LeanProject project = bench.ProjectFor(path);
                string text = OptStr(a, "content") ?? await File.ReadAllTextAsync(path, ct);
                ProfileUnit unit = OptStr(a, "measure") switch
                {
                    null or "time" or "seconds" => ProfileUnit.Seconds,
                    "heartbeats" => ProfileUnit.Heartbeats,
                    string m => throw new ToolException($"measure must be \"time\" or \"heartbeats\", not \"{m}\""),
                };
                int? line = OptStr(a, "declaration") is string d ? DeclarationLine(text, d) : null;
                var options = new ProfileOptions(unit, OptInt(a, "runs") ?? 1, OptBool(a, "counters") ?? false, line);
                var (report, error) = await Profiler.RunAsync(project, path, text, options, null, ct);
                if (error is not null)
                {
                    throw new ToolException(error);
                }
                ProfileReport? before = null;
                if (OptStr(a, "compare_content") is string old)
                {
                    int? oldLine = OptStr(a, "declaration") is string od ? DeclarationLine(old, od) : null;
                    var (b, berr) = await Profiler.RunAsync(project, path, old, options with { Line = oldLine, Counters = false }, null, ct);
                    if (berr is not null)
                    {
                        throw new ToolException("Lean could not profile compare_content: " + berr);
                    }
                    before = b;
                }
                return FormatProfile(report, before);
            }),

        new("profile_check",
            "A regression check of Lean's cost, as CI would run it: every Lean file changed since a revision (committed or not), and the files that import them, is profiled in heartbeats as it is now and as it was at that revision (built in a worktree), and each declaration is compared. Heartbeats are the same on every run, so any change is real. A declaration fails when it costs more than max_regression percent extra (and at least min_delta heartbeats more), or uses more than max_share percent of its maxHeartbeats. Use it before finishing a change to a slow file. The project must be built and in git.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("against", "string", "The branch, tag or commit to compare with (default main).", false),
                   ("max_regression", "number", "Percent more heartbeats a declaration may take before it fails (default 10).", false),
                   ("min_delta", "number", "Heartbeats (maxHeartbeats units) a declaration may grow by before it can fail (default 1000).", false),
                   ("max_share", "number", "Percent of its maxHeartbeats a declaration may use (default 50).", false),
                   ("all", "boolean", "Check every file of the project, not only the changed ones (default false).", false),
                   ("dependents", "integer", "Also check up to this many unchanged files that import a changed one, nearest first (default 20); the revision is then built in a worktree for their before. 0 checks only the changed files, with no build.", false)),
            async (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                double Num(string name, double fallback) => a[name] is JsonValue v && v.TryGetValue(out double d) ? d : fallback;
                var options = new CheckOptions(OptStr(a, "against") ?? "main", Num("max_regression", 10) / 100, Num("min_delta", 1000), Num("max_share", 50) / 100, OptBool(a, "all") ?? false, OptInt(a, "dependents") ?? 20);
                CheckReport report;
                try
                {
                    report = await ProfileCheck.RunAsync(s.Project, options, null, ct);
                }
                catch (InvalidOperationException e)
                {
                    throw new ToolException(e.Message);
                }
                return ProfileCheck.ToMarkdown(report, s.Project.Root).TrimEnd();
            }),

        new("unused_imports",
            "Which imports of a Lean file it doesn't need: those nothing in it uses, and those another import already brings in. Lean elaborates the file and the check follows every constant, tactic, macro and notation it uses to the module that provides it, so imports needed only for a tactic or a notation are kept. With apply=true, removes them from the file on disk. The file's imports must be built.",
            Schema(("path", "string", "The .lean file.", true),
                   ("content", "string", "Optional full text to check instead of what is on disk.", false),
                   ("apply", "boolean", "Remove the imports it doesn't need from the file on disk (default false).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = OptStr(a, "content") ?? await File.ReadAllTextAsync(path, ct);
                ImportReport report;
                try
                {
                    report = await ImportCheck.RunAsync(bench.ProjectFor(path), path, text, ct);
                }
                catch (InvalidOperationException e)
                {
                    throw new ToolException("Lean couldn't check the imports (are they built?): " + e.Message);
                }
                var sb = new StringBuilder();
                if (report.Errors > 0)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"warning: the file has {report.Errors} error(s), so some uses may be missed; fix them first.\n");
                }
                foreach (ImportVerdict i in report.Imports)
                {
                    sb.Append(i.Keep
                        ? $"keep   {i.Module}{(i.Uses.Count > 0 ? " (for " + string.Join(", ", i.Uses) + ")" : "")}\n"
                        : $"remove {i.Module}: {i.Explanation}\n");
                }
                if (report.Removable.Count == 0)
                {
                    sb.Append("every import is needed");
                }
                else if (OptBool(a, "apply") == true && report.Errors == 0)
                {
                    await File.WriteAllTextAsync(path, ImportCheck.Remove(text, report.Removable.Select(r => r.Module)), ct);
                    sb.Append(CultureInfo.InvariantCulture, $"removed {report.Removable.Count} import(s) from {path}");
                }
                return sb.ToString().TrimEnd();
            }),

        new("sort_imports",
            "Put the imports in a Lean file's header in order, as Mathlib's style asks: each run of import lines sorted by module name, repeats dropped, comments and the body untouched. Returns the sorted header; with apply=true, writes the file on disk.",
            Schema(("path", "string", "The .lean file.", true),
                   ("apply", "boolean", "Write the sorted file to disk (default false).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = await File.ReadAllTextAsync(path, ct);
                string sorted = ImportOrder.Sort(text);
                if (sorted == text)
                {
                    return "the imports are already in order";
                }
                if (OptBool(a, "apply") == true)
                {
                    await File.WriteAllTextAsync(path, sorted, ct);
                    return "sorted the imports of " + path;
                }
                return "would sort the imports (pass apply=true to write them):\n"
                    + string.Join('\n', sorted.Split('\n').Where(l => l.TrimStart().StartsWith("import ", StringComparison.Ordinal)
                        || l.TrimStart().StartsWith("public import ", StringComparison.Ordinal)));
            }),

        new("style_check",
            "Check a Lean file against the text rules Mathlib's CI holds it to: no trailing whitespace, no line over 100 characters, no tabs, LF line endings, exactly one newline at the end. In a project that uses Mathlib (or with mathlib=true) it also checks Mathlib's file conventions: the copyright header, a module docstring, theorem names in snake_case, type names in UpperCamelCase, and a doc comment on every public definition. With apply=true, fixes what has one obvious fix (the text rules, except long lines) on disk.",
            Schema(("path", "string", "The .lean file.", true),
                   ("apply", "boolean", "Fix the fixable problems on disk (default false).", false),
                   ("mathlib", "boolean", "Also check Mathlib's file conventions (default: when the project uses Mathlib).", false),
                   ("wrap", "boolean", "With apply, also break comment and docstring lines over 100 characters at a space (default false).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = await File.ReadAllTextAsync(path, ct);
                bool conventions = OptBool(a, "mathlib") ?? bench.ProjectFor(path).DependsOnMathlib;
                List<StyleProblem> problems = [.. StyleCheck.Find(text)];
                if (conventions)
                {
                    problems.AddRange(MathlibConventions.Find(text));
                    problems.AddRange(DocCoverage.Find(text));
                }
                if (problems.Count == 0)
                {
                    return "no style problems";
                }
                var sb = new StringBuilder();
                foreach (StyleProblem p in problems)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{path}:{p.Line + 1}: {p.Rule}: {p.Message}\n");
                }
                if (OptBool(a, "apply") == true)
                {
                    string fixedText = StyleCheck.Fix(text);
                    await File.WriteAllTextAsync(path, OptBool(a, "wrap") == true ? StyleCheck.WrapComments(fixedText) : fixedText, ct);
                    string[] fixable = ["trailing-whitespace", "tab", "crlf", "final-newline"];
                    int left = problems.Count(p => !fixable.Contains(p.Rule));
                    sb.Append(CultureInfo.InvariantCulture, $"fixed {problems.Count - left} problem(s); {left} are left for you");
                }
                return sb.ToString().TrimEnd();
            }),

        new("junk_values",
            "Find the places in a Lean file where Lean quietly returns a made-up value instead of failing, so a definition or statement can compile while describing something that does not exist: sInf/sSup/iInf/iSup of an empty set (0 on ℕ and ℝ), the xs[i]!, head!, get! family, which gives `default` when there is nothing to return. Read from the text, so nothing has to be built first. It cannot see types, so each hit is a place to look, not a bug; truncated natural subtraction needs types and is not covered. For a theorem only its statement is read, not its proof.",
            Schema(("path", "string", "The .lean file.", true),
                   ("division", "boolean", "Also list division by a variable no hypothesis says is nonzero (x / 0 = 0). Off by default: on Mathlib it mostly finds identities meant to hold at zero, so it is for application proofs.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = await File.ReadAllTextAsync(path, ct);
                IReadOnlyList<StyleProblem> hits = JunkValues.Find(text, OptBool(a, "division") == true);
                if (hits.Count == 0)
                {
                    return "no junk values found";
                }
                var sb = new StringBuilder();
                foreach (StyleProblem p in hits)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{path}:{p.Line + 1}: {p.Rule}: {p.Message}\n");
                }
                return sb.ToString().TrimEnd();
            }),

        new("doc_check",
            "Find the docstring claims about a definition that nothing backs up, the prose that lets a wrong definition pass a cursory read: Lean checks a proof against the statement as written, never that a definition is the one its comment names. Lists (1) a docstring that says a definition is equivalent to, the same as, or equals some other `Name`, when no theorem in the scope states the two together (prove `A ↔ B` to anchor it); (2) a docstring that claims generality (\"for any ring\", \"the standard\") when the definition requires a narrowing class such as [IsDomain R], [Field K], [CharZero K] or [Finite α] that the docstring never mentions. With strict=true, also lists \"the standard/usual definition\" claims that name no reference. Read from the text, so nothing has to be built first. It cannot say whether a definition is right: each hit is a claim to anchor with a theorem, not a bug. Definitions that are themselves equivalences (≃, Equiv, Iso) are skipped.",
            Schema(("path", "string", "The .lean file.", true),
                   ("project", "boolean", "Look for the backing theorems in every .lean file of the project, not only this file (default false).", false),
                   ("strict", "boolean", "Also list standard/usual-definition claims that name no reference (default false).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = await File.ReadAllTextAsync(path, ct);
                var scope = new DocCheck.Scope();
                scope.Add(text);
                if (OptBool(a, "project") == true)
                {
                    string root = bench.ProjectFor(path).Root;
                    foreach (string f in Directory.EnumerateFiles(root, "*.lean", SearchOption.AllDirectories)
                                 .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}.lake{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                             && !string.Equals(f, path, StringComparison.Ordinal)).Take(20_000))
                    {
                        scope.Add(await File.ReadAllTextAsync(f, ct));
                    }
                }
                IReadOnlyList<StyleProblem> hits = DocCheck.Find(text, scope, OptBool(a, "strict") == true);
                if (hits.Count == 0)
                {
                    return "no unanchored docstring claims found";
                }
                var sb = new StringBuilder();
                foreach (StyleProblem p in hits)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{path}:{p.Line + 1}: {p.Rule}: {p.Message}\n");
                }
                return sb.ToString().TrimEnd();
            }),

        new("stale_deprecations",
            "The deprecated declarations of a Lean file that are old enough to delete: Mathlib removes a deprecated alias some months after the rename. Reads each (since := \"yyyy-mm-dd\") and lists those at least `months` old (default 6). With apply=true, deletes them, with their doc comments, from the file on disk.",
            Schema(("path", "string", "The .lean file.", true),
                   ("months", "integer", "How old, in whole months, a deprecation must be (default 6).", false),
                   ("apply", "boolean", "Delete them from the file on disk (default false).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = await File.ReadAllTextAsync(path, ct);
                IReadOnlyList<StaleDeprecation> stale = StaleDeprecations.Find(text, DateOnly.FromDateTime(DateTime.Today), OptInt(a, "months") ?? 6);
                if (stale.Count == 0)
                {
                    return "no deprecation is that old";
                }
                var sb = new StringBuilder();
                foreach (StaleDeprecation s in stale)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{path}:{s.StartLine + 1}: {s.Name}, deprecated {s.Since:yyyy-MM-dd} ({s.AgeMonths} months ago)\n");
                }
                if (OptBool(a, "apply") == true)
                {
                    await File.WriteAllTextAsync(path, StaleDeprecations.Remove(text, stale), ct);
                    sb.Append(CultureInfo.InvariantCulture, $"removed {stale.Count} deprecation(s)");
                }
                return sb.ToString().TrimEnd();
            }),

        new("suggest_name",
            "A name for a theorem in Mathlib's naming scheme, worked out from its statement: the conclusion read left to right with each operation and relation as a word (a + b = b + a is add_comm, 0 + a = a is zero_add, a ≤ b → b < c → a < c is lt_of_le_of_lt), then _of_ before each assumption. A starting point only: it reads statements about operations and relations, and says so when it can't.",
            Schema(("statement", "string", "What follows the theorem's name, up to :=, such as \"(a b : ℕ) : a + b = b + a\".", true)),
            (a, ct) => Task.FromResult(TheoremNamer.Suggest(Str(a, "statement")) ?? "no name: the statement has no relation (=, ≤, <, ↔ …) to read")),

        new("merge_tactics",
            "Merge the tactics of a Lean file that follow each other and say the same thing once, where that cannot change the proof: `rw [a]` then `rw [b]` become `rw [a, b]` (also simp_rw, and the same `at` location), and two `intro` lines become one. Only whole lines that do nothing else are merged. With apply=true, writes the file on disk.",
            Schema(("path", "string", "The .lean file.", true),
                   ("apply", "boolean", "Write the merged file to disk (default false).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = await File.ReadAllTextAsync(path, ct);
                (string merged, int count) = TacticGolf.Merge(text);
                if (count == 0)
                {
                    return "nothing to merge";
                }
                if (OptBool(a, "apply") == true)
                {
                    await File.WriteAllTextAsync(path, merged, ct);
                    return $"merged {count} line(s) in {path}";
                }
                return $"{count} line(s) can be merged into the one before (pass apply=true to write them)";
            }),

        new("duplicate_statements",
            "Theorems of the project that state the same thing under different names: the statements are compared with the names of the variables they bind and the white space left out, so (a b : ℕ) : a + b = b + a matches (x y : ℕ) : x + y = y + x. Mathlib asks that a result is stated once. Statements are compared as text, so two that are equal only by unfolding are not found.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                IReadOnlyList<IReadOnlyList<TheoremStatement>> groups = DuplicateStatements.Scan(p.Root, ct);
                if (groups.Count == 0)
                {
                    return Task.FromResult("no two theorems state the same thing");
                }
                var sb = new StringBuilder();
                foreach (IReadOnlyList<TheoremStatement> group in groups)
                {
                    sb.Append("same statement: ").Append(group[0].Statement).Append('\n');
                    foreach (TheoremStatement t in group)
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"  {t.Name}  {Path.GetRelativePath(p.Root, t.Path)}:{t.Line + 1}\n");
                    }
                }
                return Task.FromResult(sb.ToString().TrimEnd());
            }),

        new("similar_proofs",
            "Theorems of the project whose proofs are the same, or nearly, up to the names of the variables they introduce: the same tactic script copied and edited, or one argument made twice. A group with the same statement is a duplicate; with different statements the argument may be worth a lemma. Proofs are compared as text (comments dropped, local names numbered, four-token runs compared), so two different scripts that close the same goal are not found. Proofs under 20 tokens are skipped.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("min_percent", "integer", "How alike two proofs must be, 1 to 100; default 85.", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                double threshold = Math.Clamp(OptInt(a, "min_percent") ?? 85, 1, 100) / 100.0;
                IReadOnlyList<ProofCluster> groups = SimilarProofs.Scan(p.Root, threshold, ct);
                return Task.FromResult(groups.Count == 0 ? "no two proofs are alike" : SimilarProofs.Describe(groups, p.Root));
            }),

        new("compare_proofs",
            "Two theorems' proofs side by side: how alike they are, how their statements differ, and the proofs token by token (what both have, and what only one has), with comments left out and the names of introduced variables numbered. When the files are built it also asks Lean whether the statements and proofs are the same compiled term and how many lemmas the proofs share. Names are as written, or their last components.",
            Schema(("a", "string", "The first theorem's name.", true),
                   ("b", "string", "The second theorem's name.", true),
                   ("project", "string", "Any path in the project; defaults to the server's project.", false)),
            async (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                IReadOnlyList<TheoremProof> all = SimilarProofs.Load(p.Root, ct);
                TheoremProof One(string key)
                {
                    IReadOnlyList<TheoremProof> found = CompareProofs.Find(all, key);
                    return found.Count switch
                    {
                        1 => found[0],
                        0 => throw new ToolException($"no theorem named {key} in {p.Root}"),
                        _ => throw new ToolException($"{key} is in {found.Count} places: " + string.Join(", ", found.Select(f => $"{Path.GetRelativePath(p.Root, f.Path)}:{f.Line + 1}"))),
                    };
                }
                TheoremProof x = One(Str(a, "a")), y = One(Str(a, "b"));
                var (compiled, _) = await CompareProofs.CompiledAsync(p, x, y, ct);
                return CompareProofs.Describe(CompareProofs.Compare(x, y), p.Root, compiled);
            }),

        new("project_health",
            "A project's state at a glance, counted from its Lean files without building anything: files, lines, theorems and definitions; sorry and TODO counts; the share of definitions with a doc comment; deprecated declarations and how many are old enough to delete; style problems; and the files with the most still to do. Markdown.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                return Task.FromResult(ProjectHealthReport.ToMarkdown(ProjectHealthReport.Scan(p.Root, DateOnly.FromDateTime(DateTime.Today), ct), p.Root).TrimEnd());
            }),

        new("sorry_history",
            "How a formalization is coming along: the number of sorry (and admit) words in the project's Lean files at each of its latest commits, oldest first, as a sparkline with the commits that changed the count. Read with git grep, so nothing is checked out or built; a sorry in a block comment still counts, one after -- does not.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("commits", "integer", "How many of the latest commits to read (default 30, at most 500).", false)),
            async (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                if (Core.Git.GitRepository.Find(p.Root) is not Core.Git.GitRepository repo)
                {
                    throw new ToolException($"{p.Root} is not in a Git repository, so there is no history to read");
                }
                return Core.Git.SorryHistory.ToText(await Core.Git.SorryHistory.ReadAsync(repo, OptInt(a, "commits") ?? 30, ct));
            }),

        new("statement_changes",
            "What a change means mathematically, the way a pull request is read: the theorems it adds, removes and restates, with proofs ignored (the names of bound variables and spacing do not count as a restatement). Compares two git refs of the project's Lean files; by default the current branch against where it left main. Markdown, ready to paste into a pull request.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("base", "string", "The ref to compare from (default: where the current branch left main).", false),
                   ("head", "string", "The ref to compare to (default HEAD).", false)),
            async (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                if (Core.Git.GitRepository.Find(p.Root) is not Core.Git.GitRepository repo)
                {
                    throw new ToolException($"{p.Root} is not in a Git repository");
                }
                string head = OptStr(a, "head") ?? "HEAD";
                string? baseRef = OptStr(a, "base") ?? await Core.Git.StatementDiff.DefaultBaseAsync(repo, ct);
                if (baseRef is null)
                {
                    return "this branch has no commits of its own since main, so there is nothing to compare (pass base)";
                }
                Core.Git.StatementChanges changes = await Core.Git.StatementDiff.ReadAsync(repo, baseRef, head, ct)
                    ?? throw new ToolException($"git could not compare {baseRef} with {head}");
                return Core.Git.StatementDiff.ToMarkdown(changes, baseRef.Length >= 40 ? baseRef[..7] : baseRef, head).TrimEnd();
            }),

        new("sorry_next_up",
            "For a very large formalization: the sorries that can be proved NOW, because every theorem they use is already fully proved, those that unblock the most other theorems first. Read from the sources (declarations and the names each mentions), so it needs no build and takes seconds on hundreds of thousands of lines. A name that only appears through `open` or notation can be missed.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("max", "integer", "How many to list (default 25).", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                return Task.FromResult(ScaleReports.NextUp(ScaleReports.ReadGraph(p.Root, ct), p.Root, OptInt(a, "max") ?? 25));
            }),

        new("sorry_blocking",
            "The sorries that hold up the most other declarations in a very large formalization: proving one moves every theorem that rests on it, however far up, a step closer. Says which can be started now and which wait on another sorry.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("count", "integer", "How many to list (default 15).", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                return Task.FromResult(ScaleReports.MostBlocking(ScaleReports.ReadGraph(p.Root, ct), p.Root, OptInt(a, "count") ?? 15));
            }),

        new("work_packages",
            "Share the sorries that can be proved now among a number of people (or agents) so that no share waits on another and the shares weigh about the same by how much each unblocks. Declarations of a file stay together.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("people", "integer", "How many people or agents to share the work among (default 5).", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                return Task.FromResult(ScaleReports.Packages(ScaleReports.ReadGraph(p.Root, ct), p.Root, OptInt(a, "people") ?? 5));
            }),

        new("sorry_age",
            "How long each sorry of the project has stood, the oldest first, from git blame of each file that has any: who wrote it, when, and the commit. The sorries that have sat for a year are hard, forgotten or waiting on something.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            async (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                if (Core.Git.GitRepository.Find(p.Root) is not Core.Git.GitRepository repo)
                {
                    throw new ToolException($"{p.Root} is not in a Git repository, so there is no blame to read");
                }
                IReadOnlyList<Marker> sorries = Core.Workflow.Markers.Scan(p.Root, ct);
                return ScaleReports.Age(await Core.Git.SorryAge.ReadAsync(repo, sorries, DateOnly.FromDateTime(DateTime.Today), ct), p.Root);
            }),

        new("sorry_forecast",
            "When the sorries might run out: a straight line through how many there were at each of the latest commits, with the day it reaches zero and how well the line fits (a formalization's pace is lumpy, so the confidence is stated). Says so when the number has not been falling.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("commits", "integer", "How many of the latest commits to fit (default 50).", false)),
            async (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                if (Core.Git.GitRepository.Find(p.Root) is not Core.Git.GitRepository repo)
                {
                    throw new ToolException($"{p.Root} is not in a Git repository");
                }
                int commits = OptInt(a, "commits") ?? 50;
                IReadOnlyList<Core.Git.SorryPoint> points = await Core.Git.SorryHistory.ReadAsync(repo, commits + 10, ct);
                return points.Count == 0 ? "no history to read" : Core.Git.Forecast.From(points, commits).Message;
            }),

        new("build_critical_path",
            "The longest chain of modules that must be built one after the other, which is the least a build can take however many machines it has; the chain, how much more machines can speed it up, and the modules on it that cost most (size in lines stands in for build time).",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) => Task.FromResult(ScaleReports.CriticalPathText(bench.ProjectFor(OptStr(a, "project")), ct))),

        new("split_advice",
            "Where a big Lean file could be split: groups of its declarations that do not use each other at all, each of which could be a file of its own, with what to check first (variables, opens, namespaces).",
            Schema(("path", "string", "The .lean file.", true),
                   ("min_lines", "integer", "Parts shorter than this stay with the first (default 100).", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                return ScaleReports.Split(path, await File.ReadAllTextAsync(path, ct), OptInt(a, "min_lines") ?? 100);
            }),

        new("long_proofs",
            "The longest declarations of the project by lines of code: the proofs most likely to want splitting into lemmas.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("count", "integer", "How many to list (default 15).", false),
                   ("min_lines", "integer", "Only those at least this long (default 0).", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                return Task.FromResult(ScaleReports.LongProofs(ScaleReports.ReadGraph(p.Root, ct), p.Root, OptInt(a, "count") ?? 15, OptInt(a, "min_lines") ?? 0));
            }),

        new("statement_lock",
            "Hold the statement of a theorem fixed: lock the main theorem so that a refactor that weakens it (which still compiles and verifies) is reported, however its proof or the names of its variables change. action=check (default) says what became of every locked statement; action=lock locks the theorem called `name`; action=list shows what is locked. Kept in .leanstudio/statement-locks.json.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false),
                   ("action", "string", "check (default), lock or list.", false),
                   ("name", "string", "With action=lock: the theorem to lock, as written in its declaration.", false)),
            (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                switch (OptStr(a, "action") ?? "check")
                {
                    case "list":
                        IReadOnlyList<LockedStatement> locks = StatementLock.Read(p.Root);
                        return Task.FromResult(locks.Count == 0 ? "nothing is locked" : string.Join('\n', locks.Select(l => $"{l.Name}: {l.Statement}")));
                    case "lock":
                        string name = Str(a, "name");
                        TheoremStatement t = ScaleReports.ReadGraphStatements(p.Root, ct).FirstOrDefault(s => s.Name == name)
                            ?? throw new ToolException($"no theorem called {name} in the project");
                        StatementLock.Write(p.Root, StatementLock.Lock(StatementLock.Read(p.Root), t));
                        return Task.FromResult($"locked {t.Name}: {t.Statement}");
                    default:
                        return Task.FromResult(ScaleReports.Locks(p.Root, ScaleReports.ReadGraphStatements(p.Root, ct)));
                }
            }),

        new("layer_check",
            "Check the project's module layers: the imports that reach up from a lower layer into a higher one, by .leanstudio/layers.json ({\"layers\": [[\"Proj.Basic\"], [\"Proj.Main\"]]}, lowest first, each a list of module prefixes). Says how to write the file when there is none.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) => Task.FromResult(ScaleReports.Layers(bench.ProjectFor(OptStr(a, "project"))))),

        new("lint",
            "Run the linters CI runs on a Lean file of a Lake project: Mathlib's standard set in a project that uses Mathlib (its style linters among them), every linter Lean has elsewhere, and Batteries' environment linters (missing docstrings, simp normal form, unused arguments…) where Batteries is available. Lints the file as saved on disk.",
            Schema(("path", "string", "The .lean file.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                LeanProject project = bench.ProjectFor(path);
                var (findings, error) = await Lint.RunAsync(project, path, ct);
                if (error is not null)
                {
                    throw new ToolException(error);
                }
                if (findings.Count == 0)
                {
                    return $"no findings ({Lint.LintersFor(project)}{(project.DependsOnBatteries ? " and Batteries' environment linters" : "")})";
                }
                var sb = new StringBuilder();
                foreach (LintFinding f in findings)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{Path.GetFileName(f.Path)}:{f.Line + 1}:{f.Column + 1}: {(f.IsError ? "error" : "warning")}{(f.Linter is null ? "" : " [" + f.Linter + "]")}: {f.Message}\n");
                }
                return sb.ToString().TrimEnd();
            }),

        new("lean_linter",
            "Run lean-linter on the module of a Lean file: lemmas whose names say the opposite of their statements (mislabel, name-shape), docstrings that describe the wrong property or name declarations that no longer exist (doc-mislabel, doc-refs), deprecation chains, duplicate statements and instances, and private code nothing uses. Reads the compiled module, so build first; the first run builds lean-linter with the project's Lean version. Each finding is a thing to read, not a verdict.",
            Schema(("path", "string", "The .lean file.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                LeanProject project = bench.ProjectFor(path);
                var (findings, error) = await LeanLinter.RunAsync(project, path, ct: ct);
                if (error is not null)
                {
                    throw new ToolException(error);
                }
                if (findings.Count == 0)
                {
                    return "no findings";
                }
                var sb = new StringBuilder();
                foreach (LeanLinterFinding f in findings)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{Path.GetFileName(path)}:{f.Line + 1}: [{f.Check}] {f.Declaration}: {f.Message}\n");
                }
                return sb.ToString().TrimEnd();
            }),

        new("heartbeats",
            "Heartbeats per top-level declaration of a Lean file (what maxHeartbeats limits; the default limit is 200000), heaviest first. Use it to see which proofs are close to the limit. The file's imports must be built.",
            Schema(("path", "string", "The .lean file.", true),
                   ("content", "string", "Optional full text instead of what is on disk.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                string text = OptStr(a, "content") ?? await File.ReadAllTextAsync(path, ct);
                var (counts, error) = await Heartbeats.RunAsync(bench.ProjectFor(path), path, text, ct);
                if (error is not null)
                {
                    throw new ToolException(error);
                }
                return counts.Count == 0 ? "no top-level declarations were counted"
                    : string.Join('\n', counts.Select(c => string.Create(CultureInfo.InvariantCulture, $"line {c.Line + 1}: {c.Heartbeats} ({c.OfLimit:P0} of the default limit)  {c.Declaration.Trim()}")));
            }),

        new("instances",
            "Every instance of a type class visible from a Lean file's imports, with its type, asked of Lean itself. The file's imports must be built.",
            Schema(("path", "string", "A .lean file whose imports decide what is visible.", true),
                   ("class", "string", "The class, e.g. Group or Inhabited.", true)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                try
                {
                    var (cls, found) = await Instances.OfAsync(bench.ProjectFor(path), path, await File.ReadAllTextAsync(path, ct), Str(a, "class"), ct);
                    return found.Count == 0 ? $"{cls} has no instances visible here"
                        : $"{found.Count} instances of {cls}:\n" + string.Join('\n', found.Select(i => $"  {i.Name} : {i.Type}"));
                }
                catch (InvalidOperationException e)
                {
                    throw new ToolException(e.Message);
                }
            }),

        new("blueprint",
            "Check the project's leanblueprint blueprint (blueprint/src/*.tex) against the last build, with Tenet: for each node, whether the declarations its \\lean{…} names exist and are proved, and where a \\leanok says more than Lean does. Run build first.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                ProjectSession s = bench.Session(OptStr(a, "project"));
                if (Blueprint.SourceFolder(s.Project.Root) is not string folder)
                {
                    throw new ToolException("this project has no blueprint folder (blueprint/src)");
                }
                TenetWorkspace ws = s.Tenet();
                IReadOnlyList<BlueprintCheck> checks = Blueprint.Check(Blueprint.Read(folder), ws.BlueprintStatus);
                var sb = new StringBuilder($"{checks.Count(c => c.Verdict == "done")} of {checks.Count} done; {checks.Count(c => c.Disagrees)} disagree with Lean.\n");
                foreach (BlueprintCheck c in checks.OrderBy(c => c.Disagrees ? 0 : 1))
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{(c.Disagrees ? "DISAGREES " : "")}{c.Node.Label} ({Path.GetFileName(c.Node.File)}:{c.Node.Line + 1}): {c.Verdict}\n");
                }
                return Task.FromResult(sb.ToString().TrimEnd());
            }),

        new("export_walkthrough",
            "Write a proof walkthrough of a Lean file as one self-contained web page: every tactic proof, step by step, with the goals before and after each tactic and what the tactic does in plain words. Also returns a link that opens the file in the Lean 4 web editor.",
            Schema(("path", "string", "The .lean file.", true),
                   ("output", "string", "Where to write the .html file; defaults to <file>-walkthrough.html beside it.", false)),
            async (a, ct) =>
            {
                string path = LeanFile(bench, a);
                ProjectSession s = bench.Session(path);
                FileReport r = await s.CheckAsync(path, null, ct);
                string[] lines = r.Text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
                IReadOnlyList<WalkProof> proofs = await Walkthrough.BuildAsync(await s.ServerAsync(ct), r.Uri, lines, ct);
                if (proofs.Count == 0)
                {
                    throw new ToolException("there are no tactic proofs (… := by …) in this file");
                }
                string output = OptStr(a, "output") is string o ? bench.Resolve(o)
                    : Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "-walkthrough.html");
                await File.WriteAllTextAsync(output, Walkthrough.Html(Path.GetFileName(path), proofs, r.Text), ct);
                return $"wrote a walkthrough of {proofs.Count} proof(s) to {output}\nopen it in the Lean 4 web editor: {Walkthrough.ShareUrl(r.Text)}";
            }),

        new("search_mathlib",
            "Search Mathlib by meaning, in plain English (e.g. \"the sum of the first n odd numbers is n squared\"), with LeanSearch (leansearch.net). Returns names, statements and informal descriptions. Use it when you do not know a lemma's name; use search_declarations or Loogle-style name search when you do.",
            Schema(("question", "string", "What the result says, in words.", true),
                   ("limit", "integer", "How many results (default 10, at most 50).", false)),
            async (a, ct) =>
            {
                int limit = Math.Clamp(OptInt(a, "limit") ?? 10, 1, 50);
                IReadOnlyList<Core.Workflow.MeaningHit> hits;
                try
                {
                    hits = await new Core.Workflow.LeanSearch().SearchAsync(Str(a, "question"), limit, ct);
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
                {
                    throw new ToolException(LeanSearch.Explain(e));
                }
                if (hits.Count == 0)
                {
                    return "no results";
                }
                var sb = new StringBuilder();
                foreach (Core.Workflow.MeaningHit h in hits)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{h.Name}  ({h.Kind}, {h.Module})\n  {h.Type}\n");
                    if (h.InformalStatement is { Length: > 0 } inf)
                    {
                        sb.Append("  ").Append(inf.Replace("\n", " ", StringComparison.Ordinal)).Append('\n');
                    }
                }
                return sb.ToString().TrimEnd();
            }),

        new("declaration",
            "A declaration from the compiled library: kind, type, docstring, module, source location and what it uses.",
            Schema(("name", "string", "Fully qualified declaration name.", true),
                   ("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                DeclarationDetails d = Scoped(() => ws.Details(Str(a, "name"), OptStr(a, "module"))) ?? throw new ToolException($"{Str(a, "name")} is not in the compiled library");
                var sb = new StringBuilder();
                sb.Append(CultureInfo.InvariantCulture, $"{d.Kind} {d.Name}\n  type: {d.Type}\n  module: {d.Module}\n");
                if (d.SourceFile is not null)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"  source: {d.SourceFile}:{d.Line}\n");
                }
                if (d.Deprecation is not null)
                {
                    sb.Append("  ").Append(d.Deprecation).Append('\n');
                }
                if (d.DocString is not null)
                {
                    sb.Append("  doc: ").Append(d.DocString.Trim().Replace("\n", "\n       ", StringComparison.Ordinal)).Append('\n');
                }
                sb.Append(CultureInfo.InvariantCulture, $"  uses ({d.Uses.Count}): {string.Join(", ", d.Uses.Take(60))}{(d.Uses.Count > 60 ? ", …" : "")}");
                return Task.FromResult(sb.ToString());
            }),

        new("search_declarations",
            "Search declaration names in the compiled library: the project, its dependencies (Mathlib included) and Lean's core. Every space-separated word must appear in the name, case-insensitively.",
            Schema(("query", "string", "Words in the name, e.g. \"add comm\" or \"Nat.succ_le\".", true),
                   ("limit", "integer", "At most this many results (default 50).", false),
                   ("project", "string", "Any path in the project; defaults to the server's project.", false)),
            (a, ct) =>
            {
                TenetWorkspace ws = bench.Session(OptStr(a, "project")).Tenet();
                var hits = ws.Search(Str(a, "query"), Math.Clamp(OptInt(a, "limit") ?? 50, 1, 500), ct);
                return Task.FromResult(hits.Count == 0 ? "no declarations match" : string.Join('\n', hits.Select(h => $"{h.Name}    ({h.Module})")));
            }),

        new("toolchains",
            "The Lean toolchains elan has installed and the one the project pins.",
            Schema(("project", "string", "Any path in the project; defaults to the server's project.", false)),
            async (a, ct) =>
            {
                LeanProject p = bench.ProjectFor(OptStr(a, "project"));
                IReadOnlyList<Toolchain> list = await Elan.ListAsync(ct);
                return $"project pins: {p.Toolchain ?? "(nothing: no lean-toolchain file)"}\ninstalled:\n"
                       + (list.Count == 0 ? "  (none)" : string.Join('\n', list.Select(t => "  " + t.Name + (t.IsDefault ? " (default)" : ""))));
            }),

        new("studio_context",
            "What the person is looking at in Lean Studio right now: the open file, cursor position, selected text, the goals at the cursor, and messages on that line. Needs Lean Studio to be running.",
            Schema(),
            async (a, ct) =>
            {
                JsonObject? r = await StudioBridge.RequestAsync(new JsonObject { ["method"] = "context" }, ct: ct);
                if (r is null)
                {
                    throw new ToolException("Lean Studio is not running (or not answering), so there is no editor context.");
                }
                return FormatContext(r);
            }),

        new("studio_show",
            "Open a file in the person's Lean Studio window at a 1-based line and column, so they can see a change or a problem. Needs Lean Studio to be running.",
            Schema(("path", "string", "The file to show.", true),
                   ("line", "integer", "1-based line (default 1).", false),
                   ("column", "integer", "1-based column (default 1).", false)),
            async (a, ct) =>
            {
                string path = bench.Resolve(Str(a, "path"));
                JsonObject? r = await StudioBridge.RequestAsync(new JsonObject
                {
                    ["method"] = "show",
                    ["path"] = path,
                    ["line"] = OptInt(a, "line") ?? 1,
                    ["column"] = OptInt(a, "column") ?? 1,
                }, ct: ct);
                if (r is null)
                {
                    throw new ToolException("Lean Studio is not running (or not answering).");
                }
                return r["error"] is JsonNode e ? throw new ToolException(e.GetValue<string>()) : $"Showing {path} in Lean Studio.";
            }),
    ];

    // ---- formatting ----

    private static string ProjectInfo(LeanProject p)
    {
        var sb = new StringBuilder();
        sb.Append("root: ").Append(p.Root).Append('\n');
        sb.Append("toolchain: ").Append(p.Toolchain ?? "(not pinned)").Append('\n');
        sb.Append("lake project: ").Append(p.IsLakeProject ? "yes (" + Path.GetFileName(p.Lakefile) + ")" : "no").Append('\n');
        sb.Append("uses Mathlib: ").Append(p.DependsOnMathlib ? "yes" : "no").Append('\n');
        sb.Append("built: ").Append(Directory.Exists(p.BuildLibDirectory) ? "yes" : "no").Append('\n');
        var files = p.SourceFiles().Select(f => Path.GetRelativePath(p.Root, f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        sb.Append(CultureInfo.InvariantCulture, $"source files ({files.Count}):\n");
        foreach (string f in files.Take(200))
        {
            sb.Append("  ").Append(f).Append('\n');
        }
        if (files.Count > 200)
        {
            sb.Append("  …\n");
        }
        return sb.ToString().TrimEnd();
    }

    private static string Severity(DiagnosticSeverity s) => s switch
    {
        DiagnosticSeverity.Error => "error",
        DiagnosticSeverity.Warning => "warning",
        DiagnosticSeverity.Information => "info",
        _ => "hint",
    };

    /// <summary>
    /// One diagnostic as <c>File.lean:line:column: severity: message</c>, with the file name only, a 1-based position, and
    /// continuation lines of the message indented.
    /// </summary>
    public static string FormatDiagnostic(string path, Diagnostic d) =>
        $"{Path.GetFileName(path)}:{d.Range.Start.Line + 1}:{d.Range.Start.Character + 1}: {Severity(d.Severity)}: {d.Message.Trim().Replace("\n", "\n    ", StringComparison.Ordinal)}";

    private static string FormatDiagnostics(FileReport r, string? label = null) =>
        string.Join('\n', r.Diagnostics.OrderBy(d => d.Range.Start).Select(d => FormatDiagnostic(label ?? r.Path, d)));

    /// <summary>
    /// A file's check result for a model to read: a verdict line (error and warning counts, and whether something still
    /// uses <c>sorry</c>), then every diagnostic in order of position.
    /// </summary>
    public static string FormatReport(FileReport r)
    {
        string verdict = r.Errors > 0 ? $"{r.Errors} error{(r.Errors == 1 ? "" : "s")}"
            : r.UsesSorry ? "no errors, but something uses sorry, so it is not proved"
            : "no errors";
        string head = $"{r.Path}: {verdict}" + (r.Warnings > 0 ? $", {r.Warnings} warning{(r.Warnings == 1 ? "" : "s")}" : "");
        return r.Diagnostics.Count == 0 ? head + ". Lean accepts the file." : head + "\n\n" + FormatDiagnostics(r);
    }

    /// <summary>
    /// Goals as text, with each hypothesis marked <c>+</c> when the tactic adds it and <c>-</c> when it removes it, and
    /// named cases marked new or closed; <c>no goals</c> when there are none.
    /// </summary>
    public static string FormatGoals(InteractiveGoals goals)
    {
        if (goals.Goals.Count == 0)
        {
            return "no goals";
        }
        var sb = new StringBuilder();
        sb.Append(goals.Goals.Count == 1 ? "1 goal" : $"{goals.Goals.Count} goals");
        foreach (InteractiveGoal g in goals.Goals)
        {
            sb.Append("\n\n");
            if (g.UserName is not null)
            {
                sb.Append("case ").Append(g.UserName);
                sb.Append(g.IsRemoved ? "   (closed by this tactic)" : g.IsInserted ? "   (new)" : "");
                sb.Append('\n');
            }
            foreach (InteractiveHypothesis h in g.Hypotheses)
            {
                sb.Append(h.IsInserted ? "+ " : h.IsRemoved ? "- " : "  ");
                sb.Append(string.Join(' ', h.Names)).Append(" : ").Append(h.Type.Text);
                if (h.Value is not null)
                {
                    sb.Append(" := ").Append(h.Value.Text);
                }
                sb.Append('\n');
            }
            sb.Append(g.GoalPrefix).Append(g.Type.Text);
        }
        return sb.ToString();
    }

    private static string Indent(string s, string by = "  ") => by + s.Replace("\n", "\n" + by, StringComparison.Ordinal);

    /// <summary>
    /// Tenet's verdicts as text: the totals, then each rejected declaration with its message, each that rests on
    /// <c>sorry</c> or a project axiom, and the names of up to 100 verified ones.
    /// </summary>
    public static string FormatVerification(VerificationReport r)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture,
            $"Tenet checked {r.Declarations.Count} declarations in {r.ModulesChecked} modules (Lean {r.LeanVersion}): "
            + $"{r.Verified} verified, {r.Conditional} resting on an assumption, {r.Rejected} rejected.\n");
        if (r.UnitsReused > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"{r.UnitsChecked} re-checked; {r.UnitsReused} unchanged since they last passed (same terms, same imports), not checked again.\n");
        }
        foreach (DeclarationVerdict d in r.Declarations.Where(d => d.Status == VerificationStatus.Rejected))
        {
            sb.Append(CultureInfo.InvariantCulture, $"\nREJECTED {d.Name} ({d.Module}{(d.Line is int l ? $":{l}" : "")}): {d.Message}");
        }
        foreach (DeclarationVerdict d in r.Declarations.Where(d => d.Status == VerificationStatus.RestsOnAssumption))
        {
            string why = d.Assumptions.Contains(d.Name) ? "is an axiom the project introduces"
                : "rests on " + string.Join(", ", d.Assumptions.Select(x => x == "sorryAx" ? "sorry" : x));
            sb.Append(CultureInfo.InvariantCulture, $"\n{d.Name} ({d.Module}{(d.Line is int l ? $":{l}" : "")}) {why}");
        }
        var ok = r.Declarations.Where(d => d.Status == VerificationStatus.Verified).Select(d => d.Name).ToList();
        if (ok.Count > 0)
        {
            sb.Append("\n\nverified: ").Append(string.Join(", ", ok.Take(100))).Append(ok.Count > 100 ? ", …" : "");
        }
        return sb.ToString();
    }

    /// <summary>The 0-based line of a declaration given by name or by 1-based line number.</summary>
    private static int DeclarationLine(string text, string declaration)
    {
        string[] lines = text.Split('\n');
        if (int.TryParse(declaration, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
        {
            return n >= 1 && n <= lines.Length ? n - 1 : throw new ToolException($"the file has {lines.Length} lines; there is no line {n}");
        }
        for (int i = 0; i < lines.Length; i++)
        {
            if (Profiler.DeclarationName(lines[i]) is string name && (name == declaration || name.EndsWith("." + declaration, StringComparison.Ordinal)))
            {
                return i;
            }
        }
        throw new ToolException($"no declaration named {declaration} in the file");
    }

    /// <summary>A profile for an assistant: each declaration with where its cost goes, then the file's categories.</summary>
    private static string FormatProfile(ProfileReport report, ProfileReport? before)
    {
        ProfileUnit u = report.Unit;
        if (report.Declarations.Count == 0)
        {
            return report.OnlyLine is not null
                ? "that declaration takes Lean less than " + (u == ProfileUnit.Heartbeats ? "20 heartbeats" : "a few milliseconds")
                : "nothing in this file takes more than " + (u == ProfileUnit.Heartbeats ? "20 heartbeats" : "a few milliseconds");
        }
        var sb = new StringBuilder(DeclarationTiming.Format(report.Total, u) + " in total");
        if (report.Runs > 1)
        {
            sb.Append(CultureInfo.InvariantCulture, $" (median of {report.Runs} runs)");
        }
        if (u == ProfileUnit.Heartbeats)
        {
            sb.Append(" (heartbeats in maxHeartbeats units; the default limit is 200000 per declaration)");
        }
        if (report.ImportSeconds > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"; loading the imports took {DeclarationTiming.Format(report.ImportSeconds)} more");
        }
        if (report.Errors > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"; the file has {report.Errors} error{(report.Errors == 1 ? "" : "s")}, so some of it may not have been checked");
        }
        sb.Append("; costliest first:\n");
        Dictionary<string, TimingChange>? changes = before is null ? null : Profiler.Compare(before, report).ToDictionary(c => c.Name);
        foreach (DeclarationTiming t in report.Declarations.Take(25))
        {
            sb.Append(CultureInfo.InvariantCulture, $"  line {t.Line + 1}: {t.Detail}");
            if (t.SpreadText.Length > 0)
            {
                sb.Append("  ").Append(t.SpreadText);
            }
            if (changes is not null && changes.TryGetValue(t.Name, out TimingChange? c))
            {
                sb.Append("  change: ").Append(c.Describe(u));
            }
            sb.Append("\n    ").Append(t.Declaration).Append('\n');
            IReadOnlyList<ProfileNode> path = t.HotPath();
            if (path.Count > 1)
            {
                sb.Append("    trace: ").Append(string.Join(" › ", path.Select(n => n.Label.Length > 50 ? n.Label[..50] + "…" : n.Label)))
                  .Append(CultureInfo.InvariantCulture, $" ({DeclarationTiming.Format(path[^1].Value, u)})\n");
            }
            if (t.LineCosts.Count > 0)
            {
                sb.Append("    by line: ").Append(string.Join(", ", t.LineCosts.OrderByDescending(kv => kv.Value).Take(6)
                    .Select(kv => $"{kv.Key + 1} ({DeclarationTiming.Format(kv.Value, u)})"))).Append('\n');
            }
            if (t.Steps.Count > 0)
            {
                sb.Append("    Lean's profiler: ").Append(string.Join("; ", t.Steps.Take(5)
                    .Select(s => s.What + " " + DeclarationTiming.Format(s.Seconds) + (s.Count > 1 ? $" ({s.Count}×)" : "")))).Append('\n');
            }
            foreach (var g in t.Counters.GroupBy(c => c.Kind).Take(6))
            {
                sb.Append("    ").Append(g.Key).Append(": ").Append(string.Join(", ", g.Take(5).Select(c => $"{c.Name} {c.Detail}"))).Append('\n');
            }
        }
        if (changes is not null)
        {
            var gone = changes.Values.Where(c => c.After is null).Take(10).ToList();
            if (gone.Count > 0)
            {
                sb.Append("No longer measurable: ").Append(string.Join(", ", gone.Select(c => $"{c.Name} (was {DeclarationTiming.Format(c.Before ?? 0, u)})"))).Append('\n');
            }
            sb.Append(CultureInfo.InvariantCulture, $"Total: {DeclarationTiming.Format(before!.Total, u)} before, {DeclarationTiming.Format(report.Total, u)} now.\n");
        }
        var categories = report.Categories.Where(c => c.Name is not ("import" or "initialization") && c.Seconds >= 0.001).Take(10).ToList();
        if (categories.Count > 0)
        {
            sb.Append("Where Lean's time went: ").Append(string.Join(", ", categories.Select(c => $"{c.Name} {DeclarationTiming.Format(c.Seconds)}"))).Append('\n');
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>The editor context Lean Studio reported (the <c>context</c> bridge request) as text.</summary>
    private static string FormatContext(JsonObject r)
    {
        if (r["file"] is null)
        {
            return "Lean Studio is open" + (r["project"] is JsonNode p ? $" on {p.GetValue<string>()}" : "") + ", with no file open.";
        }
        var sb = new StringBuilder();
        sb.Append("project: ").Append(r["project"]?.GetValue<string>() ?? "(none)").Append('\n');
        sb.Append("file: ").Append(r["file"]!.GetValue<string>()).Append('\n');
        sb.Append(CultureInfo.InvariantCulture, $"cursor: line {r["line"]}, column {r["column"]}\n");
        sb.Append("unsaved changes: ").Append(r["dirty"]?.GetValue<bool>() == true ? "yes" : "no").Append('\n');
        if (r["lineText"] is JsonNode lt)
        {
            sb.Append("line text: ").Append(lt.GetValue<string>()).Append('\n');
        }
        if (r["selection"] is JsonNode sel && sel.GetValue<string>().Length > 0)
        {
            sb.Append("selection:\n").Append(sel.GetValue<string>()).Append('\n');
        }
        if (r["goals"] is JsonNode goals && goals.GetValue<string>().Length > 0)
        {
            sb.Append("goals at the cursor:\n").Append(goals.GetValue<string>()).Append('\n');
        }
        if (r["messages"] is JsonArray msgs && msgs.Count > 0)
        {
            sb.Append("messages on this line:\n");
            foreach (JsonNode? m in msgs)
            {
                sb.Append("  ").Append(m!.GetValue<string>()).Append('\n');
            }
        }
        return sb.ToString().TrimEnd();
    }
}
