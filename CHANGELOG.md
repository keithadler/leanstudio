# Changelog

## Unreleased

**What the Theorems Are About no longer lists code a theorem depends on.** It counted only the definitions a theorem's statement names, so a definition the statement reaches through another one was listed as code "nothing proved depends on". On HeartGrid it listed 21 such definitions, among them the game's `worldTurn` and `playerMove`, which every theorem about `Solves` depends on. A statement now uses every definition that the definitions it names unfold to, and only definitions no statement uses either way are listed: none on HeartGrid. The assurance report, `--fail-on unstated`, What's Proved About This? (which now names the definitions it is used through) and the `proved_about` and `spec_coverage` tools follow.

## 1.9.7

**Microsoft Store package.** CI builds an MSIX bundle (x64 and arm64) for the Microsoft Store on every release, with `leanstudio` as its command. A Store copy leaves updates to the Store and points assistants at the `leanstudio` command, whose target stays current across updates. `PRIVACY.md` says what Lean Studio sends over the network. Notes: `docs/packaging/microsoft-store.md`.

**Lean follows `lean-toolchain` when it changes on disk.** A pull, a branch switch or an assistant that moved the project to another Lean version left Lean running the old one until Restart Lean. Lean Studio now restarts Lean on the new version as soon as the file changes, and says so in the Output panel.

**The Git panel's branch drop-down no longer goes blank after a new branch.** It went empty whenever the current branch was one its list did not have yet, as after creating one; it now shows the branch. Checked in the window by `LeanStudio.Snapshot`.

## 1.9.6

**ProofWidgets plots draw in Lean's infoview.** Every Recharts chart (`LineChart` and the rest, as in ProofWidgets' `Demos/Plot.lean`) failed with "Error: Invariant failed", in the Infoview tab and in the browser. The infoview loaded ProofWidgets' recharts module once for each part of the chart drawn at the same time, and recharts' parts only find each other within one copy. The infoview page now gives each widget module one address, so it is loaded once. **The Infoview tab no longer stays empty.** It sometimes missed the message that Lean had started, sent before it was listening, and waited for good; it now asks only once it is ready. Notes and a check: `docs/notes/proofwidgets-recharts.md`, `LeanStudio.Snapshot --native-recharts`.

## 1.9.5

Lean 4.37.0-rc1. The tests and the sample projects now run on Lean 4.37.0-rc1 (before, 4.35.0), and the bundled Tenet is 0.11.4, which checks 4.36.0 and 4.37.0-rc1 exports with the 4.37 definitional-equality rules. On the first run 3 tests failed, from two changes in Lean:
- **Instances of Class at Cursor failed on Lean 4.37** with "failed to synthesize instance ForIn". Lean's instance table is now a `DeclKeyedMap`, which can't be looped over directly. The query now goes through `.toList`, which both the old and the new table have (tried on 4.33.1, 4.35.0 and 4.37.0-rc1).
- **The assurance report failed every project with an inductive on Lean 4.37.** Lean 4.37 gives each inductive with more than one constructor a `T.ctorIdx` marked `@[implemented_by T.ctorIdx._impl]`, and the report counted these as the project's own `implemented_by`. Lean generates both, so they are no longer counted.

Claude: the default model is now Claude Sonnet 5.5 (`claude-sonnet-5-5`, before `claude-sonnet-5`). The models offered are Claude Opus 5.5, Claude Fable 5.2 and Claude Haiku 5.5 (before, Opus 5.5 and Haiku 4.5).

## 1.9.4

Lint File works on older Lean. It always ran `lake lint --builtin-only`, which Lake before 4.35 does not have, so on a project pinned to Lean 4.29.1 it failed with "unknown long option". It now asks Lake whether it can do builtin linting and, if not, builds the file with the same linter options (`lake env lean -Dlinter.all=true`), which gives the same findings. The lean-linter it falls back to when GitHub cannot be reached is now 0.5.2, which builds on Lean older than 4.35 (0.5.0 and 0.5.1 did not, so Check Names and Docstrings failed on those versions).

## 1.9.3

Lean 4.35.0. **Prove It found nothing on Lean 4.35.** The Lean it adds to your file to try each tactic used `String.trim`, which 4.35 removed, so that code did not compile and every sorry was reported as "not reached". It now uses a small trim of its own that compiled on every version tried (4.24, 4.26, 4.33.1, 4.34.0 and 4.35.0). The bundled Tenet is 0.11.3, which checks Lean 4.35.0 exports. The tests and the sample projects now run on Lean 4.35.0 (before, 4.34.0): 3 tests failed on the first run, one from this bug and two because the samples still pinned 4.34.0.

## 1.9.2

The Learn menu answers where you can see it. Tip of the Day, the hints, *Explain This Declaration*, *Is This Lean 3?*, *Surprises in This File*, the cheat sheet, the puzzle and symbol-practice commands, *My Badges* and *Coming From* wrote their answer to the Output panel without showing it, so with the Problems panel open (the default) they seemed to do nothing. They now bring the Output panel to the front first. A test fails if a Learn command logs without doing so.

## 1.9.1

Typeset math, polished: round brackets (`\left( \right)`, `pmatrix`) are drawn as arcs instead of pointed slashes, italic letters sit together (`ad`, not `a d`), the label of `\overset` and `\underset` hugs a lone symbol, and a sum's stacked limits no longer run into what follows.

## 1.9.0

**Typeset math in comments.** The LaTeX in Lean docstrings and comments is drawn as maths, in place, where it is written: `$\sum_{k=1}^n k = \frac{n(n+1)}{2}$` shows as a sum with its limits above and below and a stacked fraction, sitting on the baseline of the text round it. `**bold**` and `*italic*` show as bold and italic, without their asterisks. Put the caret on a formula, or next to it, and its source comes back to edit; move away and it is typeset again. The file is never changed: this only draws.
- Drawn by Lean Studio itself (no web view): fractions, sums, products and integrals with limits (stacked for sums and `lim`, at the side for integrals), sub- and superscripts, roots (`\sqrt[3]{x}`), brackets that grow with what they hold (`\left( \right)`, `\left\{ \right.`), accents (`\overline`, `\hat`, `\vec`, `\underline`), `\underbrace` and `\overbrace` with labels, `\overset` and `\underset`, `\binom`, matrices (`matrix`, `pmatrix`, `bmatrix`, `Bmatrix`, `vmatrix`, `Vmatrix`), `cases`, `aligned`, and the Greek and symbol names Lean's Unicode input knows. `\mathbb`, `\mathcal`, `\mathfrak` and `\mathbf` use Unicode's mathematical alphabets.
- Only math found inside block comments (`/-- -/`, `/-! -/`, `/- -/`) is drawn; not code, strings, line comments or backticks, and `$5 or $6` is not math. A formula or emphasis that runs over more than one line is left as source.
- *Settings ▸ Typeset math and emphasis in comments* turns it off. On by default.
- Anything the drawing does not know is shown as typed, so no formula is ever lost, and a malformed one cannot throw.
- Checked by 51 unit tests (the reader of formulas and the finder of math in comments, including random-input runs) and by `LeanStudio.Snapshot --typeset`, which draws the formulas in the headless window and checks their sizes, the caret reveal, the setting, and the time taken on a 20,000-line file (an edit and redraw: 23 ms).

## 1.8.2

Tenet 0.11.2. The bundled kernel now rejects an export with no metadata record (an empty file, or one that is not lean4export output) instead of reporting it as a pass; before, such a file printed `OK: 0 checked`. Verify in Lean Studio always feeds Tenet an export it has just written, so this closes a gap rather than a reported failure.

## 1.8.1

*Check Names and Docstrings* now builds the newest lean-linter instead of the one Lean Studio shipped with. It asks GitHub for the highest `vX.Y.Z` tag (once per run of the app, with an eight-second limit), builds that with the project's Lean version the first time, and keeps it. If GitHub cannot be reached, or the newer release does not build with that Lean, it uses the release it was made with (0.5.0) and says so in Output.

## 1.8.0

**Compare Proof at Caret With Its Closest Match** (*Lean ▸ Compare Proof at Caret With Its Closest Match*, and `compare_proofs` over MCP): the answer to "could one parse both and compare them". Put the caret in a theorem and it finds the proofs in the project most like it and shows the closest beside it: how alike they are, how the statements differ, and the proofs token by token (`= 25 tokens`, `- aes_cst`, `+ aes_bij`). When the files are built it also asks Lean whether the two statements and the two proofs are the same compiled term, and how many lemmas the proofs share. `compare_proofs` takes any two theorems by name.

## 1.7.0

**Find Similar Proofs, better.** Run on all of Mathlib it takes 34 seconds and lists 661 groups, so the list had to be worth reading.
- The groups that would save the most come first (the proof's size times the copies after the first), not the ones found first.
- Each group says how its statements differ (`Ioo → Ico`), and a family of variants (`sum_push` and `prod_push`: names that differ in one word) is listed last, since those are usually written together on purpose.
- Every member is now a Problem you can click, instead of a line in Output.

**lean-linter 0.5.0** is what *Check Names and Docstrings* now builds. It adds `proof-clone` (different theorems whose compiled proofs apply the same lemmas in the same order) and `proof-variant` (the same, for a family of lemmas).

## 1.6.0

**Find Similar Proofs** (*Lean ▸ Find Similar Proofs*, and `similar_proofs` over MCP): lists theorems whose proofs are the same, or nearly, up to the names of the variables they introduce. Same statement is a duplicate; different statements, the argument may be worth a lemma. Read from the text, so nothing has to be built first; proofs under 20 tokens are skipped.

## 1.5.0

**LeanOut plugin** (`samples/Plugins/LeanOut`): palette commands built on [leanout](https://github.com/keithadler/leanout), a clean-room Lean 4 exporter. *Export: Axioms of the Declaration at the Caret* lists what the declaration under the caret rests on (the standard axioms, a `sorry`, or an axiom a dependency adds); *Export: Check the Declaration at the Caret with Another Kernel* exports it with its dependencies and has Tenet re-check it; *Export: This File's Module to NDJSON* writes a validated export for any checker or CI. The exporter is built once per Lean toolchain, like lean-linter.

## 1.4.0

**Check Names and Docstrings** (*Lean ▸ Check Names and Docstrings (lean-linter)*, and `lean_linter` over MCP): runs [lean-linter](https://github.com/keithadler/lean-linter) on the open file's module and lists in Problems what Lean's type checker cannot see: lemmas whose names say the opposite of their statements (`mislabel`, `name-shape`, `namespace`), docstrings that describe the wrong property or name declarations that no longer exist (`doc-mislabel`, `doc-refs`), deprecation chains, duplicate statements and instances, and private code nothing uses.
- It reads the compiled module, so build first. The first run in a project clones lean-linter v0.1.0 and builds it with the project's own Lean version, and keeps it for the next run.
- Each finding is a thing to read, not a verdict: English is looser than Lean.

## 1.3.0

Prompted by a thread on frontier models smuggling an incorrect definition into a formalization under a correct docstring. Lean checks that a proof proves the statement as written, never that a definition is the one its comment names, so these two changes read what Lean does not.

**Definitions that changed under unchanged theorems** (*Lean ▸ What This Branch Changed Mathematically*, and `statement_changes` over MCP): the statement diff compared theorem statements as text, so when a definition's body changed and the theorems about it did not, it said nothing was restated. It now also lists each definition whose body changed (spacing, comments and bound-variable names do not count), says whether its docstring changed with it (the prose was relabeled along with the code), and names the theorems that mention it, including those in files the change did not touch. "No theorem was added, removed or restated" is no longer printed when a definition changed.

**Docstring claims** (*Lean ▸ Check Docstrings Against Definitions*, and `doc_check` over MCP): lists the docstring claims about a definition that nothing backs up.
- A docstring that says a definition is equivalent to, the same as, or equals some other `Name`, when no theorem in the scope states the two together; fix it by proving `A ↔ B`. And "equivalently" with nothing to resolve it to, when no theorem in the scope states an equivalence about the definition. `doc-claim-unproved`.
- A docstring that claims generality ("for any ring", "the standard") when the definition requires a narrowing class such as `[IsDomain R]`, `[Field K]`, `[CharZero K]` or `[Finite α]` that the docstring never mentions. `doc-overclaims-generality`.
- With `strict=true`: "the standard/usual definition" claims that name no reference. `doc-claim-unanchored`.
- Read from the text, so nothing has to be built first. `project=true` looks for the backing theorems in every file of the project. Definitions that are themselves equivalences (`≃`, `Equiv`, `Iso`) and references to theorem names are skipped.
- It cannot say whether a definition is right: each hit is a claim to anchor with a theorem, not a bug. On Mathlib it lists 152 claims over 8,603 files, mixed in quality; on OpenAI's Navier–Stokes, Euler and Saxl formalizations and on two small proof projects it lists none. It does not see a definition changed with a docstring that makes no claim, which is what the statement diff above is for.

## 1.2.0

**Junk values** (*Lean ▸ Find Junk Values*, and `junk_values` over MCP): lists the places where Lean quietly returns a made-up value instead of failing, so a definition or statement can compile while describing something that does not exist. Prompted by *Navier–Stokes lost in translation* (Bastounis, Circelli and Hansen), whose Example 4.2 is an `sInf` over an empty set, which Lean takes to be 0.
- `sInf`, `sSup`, `iInf`, `iSup`, `⨅` and `⨆` of a set that may be empty or unbounded (0 on ℕ and ℝ), and `xs[i]!`, `head!`, `get!`, which panic when compiled but are `default` to Lean's proofs, so a theorem about them says nothing about the empty list or an out-of-range index.
- Division by a variable that no hypothesis says is nonzero (`x / 0 = 0`). Off over MCP unless `division=true` (the menu command includes it): on Mathlib it mostly finds identities meant to hold at zero, so it is for application proofs.
- Left alone: `ENNReal` and the other complete lattices, where the sup of nothing is a real answer; and a declaration that carries a `Nonempty`, `BddAbove` or `IsCompact` hypothesis. When a theorem elsewhere in the file proves the guard (a `jetValues_nonempty` for `jetValues`), the hit says so and names the line.
- Read from the text, so nothing has to be built first. For a theorem only its statement is read, not its proof. It cannot see types, so each hit is a place to look, not a bug, and truncated natural subtraction (`2 - 3 = 0` on ℕ) is not covered.
- Run over OpenAI's Navier–Stokes and Euler formalization it lists 9 places to look, over 2,659 files.

## 1.1.1

**Fixes**:
- *What the Theorems Are About* (and the assurance report's list of definitions no theorem mentions) listed definitions that macros and deriving handlers make, which nobody wrote and nobody would state a theorem about: on a LeanAPI project, 29 of its 42 entries, all "at line 1". A definition whose source line does not name it is now left out.

## 1.1.0

1.0.0 was tagged but never published (its release run failed on the scroll race fixed below), so its changes, listed under 1.0.0, arrive with this release too.

**An assurance report, and a check for CI** (*Tenet ▸ Assurance Report*, `leanstudio --verify`, the GitHub Action, and `assurance_report` over MCP; see *An assurance report, and a check for CI* in the README):
- One page that says what a project's proofs can be relied on for: what is proved outright, what rests on `sorry` or on axioms the project introduces (and how much rests on each), which proofs trust compiled code, what Tenet rejects, and the trust surface.
- **Proofs that trust compiled code** are found whichever way Lean recorded them: the axiom `native_decide` and `bv_decide` add under `_native` (Lean 4.24 and later), `Lean.ofReduceBool`, `Lean.ofReduceNat` and `Lean.trustCompiler`. Tenet refusing to run compiled code counts here, not as a rejection: such a proof is not wrong, it is one no external kernel can follow.
- **The trust surface**, read from the build's constants and attribute tables: every `@[implemented_by]`, `@[extern]`, `unsafe`, `partial` and `opaque` declaration, at its line, with what it means for someone relying on the project.
- In the app, the report opens in the browser as a self-contained page that prints to PDF, and is written as HTML, JSON, SARIF and Markdown to `.lake/assurance`.
- **`leanstudio --verify`** builds, makes the report, prints it as Markdown (and adds it to the GitHub Actions job summary) and fails (exit 1) when the policy is broken: by default a rejection or a `sorry`. `--fail-on` chooses from `rejected`, `sorry`, `axiom`, `native`, `implemented_by`, `extern`, `unsafe`, `partial` and `opaque`; `--allow-axiom` accepts axioms the project documents; `--json`, `--sarif`, `--html` and `--badge` (a shields.io endpoint) write the other formats.
- **A GitHub Action** (`uses: keithadler/leanstudio@v…`): installs Lean and Lean Studio, fetches Mathlib's cache when the project uses Mathlib, runs the check, comments the report on the pull request (one comment, updated on every push), uploads SARIF so each finding shows on its line, and keeps the reports as an artifact. *Git ▸ Add Assurance Check Workflow* writes the workflow.

**What the theorems say about the code** (*Tenet ▸ What's Proved About This?*, *Tenet ▸ What the Theorems Are About*, and `proved_about`, `spec_coverage` and `explain_declaration` over MCP):
- For the definition at the cursor, every theorem whose statement mentions it, with its statement read in plain English. A theorem that uses a definition only in its proof says nothing about it, and is not listed.
- For the whole project, each definition with the theorems about it, and those no theorem mentions: code nothing proved depends on. Instances, structure projections, and definitions of types and propositions are left out.
- The assurance report lists the definitions no theorem mentions, and `--fail-on unstated` fails CI on them.

**Try a newer Lean before moving to it** (*Lean ▸ Try a Newer Lean (on a copy)…*, `leanstudio --try-upgrade`, and `try_upgrade` over MCP):
- A copy of the project, under `.lake/leanstudio/upgrade`, is moved to the newest stable Lean (or the one named with `--to`; for a project with dependencies, to what `lake update` brings and its Lean) and built. The project is not touched.
- What broke comes back at the project's own files and lines: the errors; deprecated names, with Lean's replacement; and for each name the new version no longer has, the names it does have that it likely became, closest first. A candidate whose statement is exactly the old name's (read from the project's current build) comes first, marked *same statement*: a rename, not a change.
- Then the project moves only if asked: `lean-toolchain` and `lake-manifest.json` are replaced (backed up where *Undo Last Dependency Update* finds them) and deprecated names are renamed. From a terminal, `--adopt`.
- Exit code 0 when it builds cleanly, 1 when something broke, so a scheduled CI job can say when a new Lean breaks the project.

**Verifying again re-checks only what changed**:
- Each checking unit gets a SHA-256 key over everything the kernel reads from it and over the keys of the project's own declarations it uses; a second key covers Tenet's version, Lean's and every imported module's files. A unit is skipped only when exactly the same terms passed before against exactly the same imports. Failures are never remembered.
- An edited lemma re-checks itself and what rests on it, nothing else. The window, `verify` and `assurance_report` over MCP, and `leanstudio --verify` all use it; `--no-cache` and `fresh` check everything. The cache is `.lake/leanstudio/tenet-cache.json`.

**Verified project templates** (*New Project…*): a crypto primitive (modular exponentiation, with Diffie–Hellman agreement), a parser (with a proved round trip) and a file format (tag-length-value records, with a proved decode/encode round trip). Each is laid out as `Spec.lean`, `Impl.lean`, `Proofs.lean` and `Tests.lean`, with a README that explains the layout and the assurance workflow, and each passes the strictest assurance check from the start: everything proved outright, nothing widening the trust surface, and a theorem about every definition. The tests build each one and hold it to that.

**Fixes**:
- A jump made just after switching back to an open file (Go to Definition, a click in Problems) could be undone: the editor restores where the file was scrolled to once the layout is done, and that restore ran afterwards, throwing the view back with the caret off screen. A newer scroll now wins, and a restore never lands on a file that is no longer shown. This race was also what failed the 1.0.0 release run on Linux.
- Verify's progress counted modules from 2 ("module 2 of 1") and its bar ran past the end: Tenet numbers modules from 1, and Lean Studio added one more.

## 1.0.0

**For projects the size of Fermat's Last Theorem or Navier–Stokes** (the *Big Projects* menu, the command palette and MCP tools; see *Very large projects* in the README): a declaration-level dependency graph of the whole project, built from text in about a second for 36,000 declarations, answers:
- **Sorries to Prove Next** (the frontier of the proof) and **Sorries Blocking the Most**.
- **Share Out the Work for N People**: balanced work packages, kept together by file.
- **Oldest Sorries** (git blame) and **Completion Forecast** (a regression over the burndown).
- **Build Critical Path**: the longest import chain.
- **Longest Proofs** and **Where to Split This File**.
- **Check Module Layers**: upward imports against a layer file.
- **Lock Statements** and **Check Locked Statements**: theorem statements hashed, so a changed statement is caught.

**An onramp for beginners** (the *Learn* menu and the command palette; see *New to Lean?* in the README):
- **Hint for This Goal**: three hints for the goal under the cursor, each a little bigger (what it says in words, what kind of goal it is, the tactic to try and how it is written), never the whole proof.
- **Explain This Declaration in Plain English**: reads a `def`, `theorem`, `structure` or `inductive` aloud ("`double` is a function. Given n (a natural number), it gives back a natural number.").
- **Is This Lean 3?**: most tutorials online are Lean 3, which looks like Lean 4 and does not run in it. Finds `begin … end`, `λ x,`, `assume`, `cases h with x hx`, `open_locale`, lower-case imports and more, and says what each is now.
- **Surprises in This File**: the arithmetic surprises that catch people who already program (`3 - 5` is `0`, `7 / 2` is `3`, `7 / 0` is `0`, decimals are approximate, `==` is not `=`, naturals never overflow), each with why.
- **My Cheat Sheet**: the tactics and keywords your file uses, each explained with an example, in the order you first used them.
- **New Puzzle**, **Puzzle Hint** and **Show Puzzle Solution**: twelve small proofs to finish, easiest first, with three hints each; today's first. Every solution is checked against real Lean by the tests.
- **Practice Typing Symbols** and **Check My Symbol Practice**: a worksheet in the editor for typing `\forall`, `\exists` and the rest, marked line by line.
- **My Badges and What's Next**: seventeen small firsts worked out from the Lean files you have written, and what to try next.
- **Coming From…** Python, Haskell, JavaScript or Rust: how their ideas are said in Lean.
- **Tip of the Day**.
- The README's *New to Lean?* section is now an onramp, in the order a beginner needs it.

## 0.11.0

**What VS Code had and Lean Studio didn't**:
- **An integrated terminal** (⌃`, *View ▸ Terminal*): your shell in the bottom panel, in the project's folder, with `lake` and `lean` on its path. A real pseudo-terminal and xterm's emulator, so colours, full-screen programs and resizing work; a 5,000-line scrollback; copy and paste. *Open in Terminal* in Files now opens it there (*Open in External Terminal* is the old one).
- **Sticky scroll**: the first line of the namespace, section and declaration you are reading stays pinned at the top of the editor while its start is out of view. Click one to go there.
- **Breadcrumbs** above the editor: the file's folders and name, then the namespace, sections and declaration the cursor is in.
- **A minimap** beside the editor, with errors, warnings and the profiler's slow declarations marked. Click or drag to scroll.
- **Side-by-side diffs**: against the last commit, a saved version from local history, or a change in the Git panel (*Compare Side by Side* on its right-click menu). The two panes scroll together, each line level with its counterpart, and the changed part of a changed line is brighter; F7 and ⇧F7 step through the changes.
- **Merge conflicts**: each side tinted, and **Keep mine**, **Take theirs** or **Keep both** on the conflict's first line, as one undoable edit.
- **Markdown preview** in the right column, following your edits; links open in the browser or, for the project's files, in the editor.
- **AI completion as you type** (off until turned on in Preferences, as it needs a model): after a pause at the end of a line, the model in use suggests what comes next, as grey text; Tab takes it, Esc or typing drops it. In a Lean file, Lean checks the suggestion first, and one it rejects is never shown.
- **Dev containers and WSL**: *Remote: Use the Dev Container* runs a project's Lean in its dev container (found running, or started with `devcontainer up`), which mounts the folder, so no sshfs is needed. On Windows, a folder in WSL runs its Lean inside WSL by itself.
- Each file came back scrolled to the top after switching to another and back: AvaloniaEdit's `ScrollToVerticalOffset` does nothing in the version used. It now keeps its place.

**New**:
- **Sort Imports** (*Lean ▸ Sort Imports*, and in the command palette): puts each run of `import` lines in the file's header in order by module name and drops repeats, as Mathlib's style asks. Blank lines and comments between runs stay, so a deliberate grouping is kept; nothing below the header moves. One undoable edit that touches only the lines that changed.
- **Tidy Whitespace and Check Style** (*Lean ▸ Tidy Whitespace and Check Style*): holds the file to the text rules of Mathlib's style linter. Trailing whitespace, tabs, Windows line endings and a missing or doubled final newline are fixed as one undoable edit; lines over 100 characters are listed in Output for you to break.
- **Tidy File** (*Lean ▸ Tidy File*) does both in one undoable edit: sorts the imports, fixes the whitespace, and lists what is left (long lines and, in a project that uses Mathlib, the file conventions).
- **Mathlib's file conventions**: the copyright header, a module docstring, and theorem names that start with a capital are reported by *Tidy File* in a Mathlib project and by `style_check` over MCP (`mathlib=true` forces it). **Add Mathlib Copyright Header** puts the header on a file that has none, for this year and the name git is set up with.
- **Remove Deprecations Older Than Six Months** (*Lean ▸ Remove Deprecations Older Than Six Months*): Mathlib deletes a deprecated alias some months after the rename. Reads each `(since := "…")`, and deletes those past the age, with their doc comments, as one undoable edit; each is named in Output. The counterpart of the deprecated alias *Rename* writes. `stale_deprecations` does the same over MCP, with `months` and `apply`.
- **Doc comments on definitions**: in a Mathlib project, Tidy File and `style_check` also list each public `def`, `abbrev`, `structure`, `class` and `inductive` with no doc comment, as Mathlib's `docBlame` linter asks, read from the text, so nothing has to be built first.
- **Wrap Long Comment Lines** (*Lean ▸ Wrap Long Comment Lines*): breaks the `--` comment and docstring lines over 100 characters at a space, which Tidy cannot do for you, as one undoable edit. Code, code fences, indented code in a docstring and words longer than the limit (a URL) are never touched. `style_check` takes `wrap=true` with `apply`.
- Structure, class and inductive names that start with a lowercase letter are now reported by the Mathlib conventions check.
- **Copy as a Zulip Message** (*File ▸ Copy as a Zulip Message*, and under Share in the palette): the active file in a `lean` fence and, in a quote below it, what Lean says about it, errors first, ready to paste into the Lean Zulip chat. The fences grow when the code has backticks of its own.
- **Suggest a Name for This Theorem** (*Lean ▸ Suggest a Name for This Theorem*): reads the statement of the theorem at the cursor and gives the name Mathlib's scheme would: the conclusion read left to right with each operation and relation as a word, then `_of_` before each assumption. `a + b = b + a` is `add_comm`, `0 + a = a` is `zero_add`, `a ≤ b → b < c → a < c` is `lt_of_le_of_lt`. It says whether the theorem's own name matches; *Rename Symbol* applies it. A starting point for statements about operations and relations, not an oracle. `suggest_name` does the same over MCP.
- **Merge Consecutive rw / intro Steps** (*Lean ▸ Merge Consecutive rw / intro Steps*): `rw [a]` then `rw [b]` become `rw [a, b]` (also `simp_rw`, and for the same `at` location), and two `intro` lines become one, as one undoable edit. Only whole lines that do nothing else are merged, so the proof means exactly what it did. `merge_tactics` does the same over MCP.
- **Find Duplicate Theorem Statements** (*Lean ▸ Find Duplicate Theorem Statements*): looks through the project's Lean files for theorems that state the same thing under different names, with the names of the variables they bind and the spacing left out (`(a b : ℕ) : a + b = b + a` is `(x y : ℕ) : x + y = y + x`), and lists each group in Output with its files and lines. Mathlib asks that a result is stated once. Statements are compared as text, so two that are equal only by unfolding are not found. `duplicate_statements` does the same over MCP.
- **Project Health Summary** (*Lean ▸ Project Health Summary*): the project's state at a glance, counted from its Lean files without building anything: files, lines, theorems and definitions; `sorry` and TODO counts; the share of definitions with a doc comment; deprecated declarations and how many are old enough to delete; style problems; and the five files with the most still to do. `project_health` does the same over MCP, as Markdown.
- **Sorry Burndown** (*Lean ▸ Sorry Burndown*): how a formalization is coming along. The number of `sorry`s the project had at each of its last 30 commits, as a sparkline (`▇▅▃▁`) and the commits that moved the count (`2026-09-02  2222222  −3  Prove a`). Read with `git grep` on each commit, so nothing is checked out or built and a long history takes seconds. `sorry_history` does the same over MCP, with `commits`.
- **What This Branch Changed Mathematically** (*Lean ▸ What This Branch Changed Mathematically*): the theorems the current branch adds, removes and restates since it left `main`, the way a reviewer reads a pull request, with the proofs ignored. A theorem proved differently, or with renamed variables, is no change; one whose statement differs is listed with its before and after. Markdown in Output, ready to paste into the pull request. `statement_changes` does the same over MCP, between any two refs.
- **Over MCP**, `sort_imports` and `style_check` do the same for assistants, each with `apply` to write the file.

**Fixes**:
- `verify` over MCP kept returning the declarations of the build it first read after the project was built again outside it (`lake build` in a terminal), until the server restarted ([#2](https://github.com/keithadler/leanstudio/issues/2)). Tenet now notes the build it opened (each `.olean`'s size and time, the manifest and the toolchain) and reads the new one when it has changed; the window's Verify, Why?, the project map and the blueprint check do the same.
- A request to Lean left waiting when its server stopped could surface later as an error no one caught; the error now also names the request.
- An answer from Lean nested more than 64 levels deep was dropped unread, and its request waited forever: the goals of a long sum (sixty `+ 1`s) never showed, and a live profile could stall on a deep trace. Answers may now nest 1,024 levels, and one that cannot be read fails its request instead.
- A project opened with a trailing slash (`open -a "Lean Studio" Proofs/`, or a path pasted from a shell) made *Check for Regressions* find no changed files, and put the project in Recent twice. Its folder is now kept without the slash, and the doubles are merged.
- A goals request cancelled as the cursor moved on, while the file's connection to Lean was still being made, cancelled that connection for the request that replaced it too, so the Goals panel stayed empty until the cursor moved again.

**A first-class profiler** (Lean ▸ Profiler, ⌘⌥T / Ctrl+Alt+T; the Timing panel is now the Profiler panel):
- A flame graph of Lean's trace for the whole file or one declaration: each step as wide as its cost, coloured by the kind of work (elaboration, instances, `simp`, unification, reduction, the kernel), failed attempts outlined. Hover to read a step; click to zoom in.
- Bottom up: every step of the trace summed by what it is, by its own cost.
- The cost of each tactic line, in the panel and at the end of the line in the editor.
- Lean's own profiler (`set_option profiler true`): its time per category, and per tactic, instance problem and check.
- Counters (`set_option diagnostics true`, in a run of its own): the simp lemmas each declaration tries and how many succeed, the instances it uses, the definitions it unfolds.
- Heartbeats instead of time: deterministic, in `maxHeartbeats` units, with each declaration's share of the default limit.
- The median of 3 or 5 runs, with how much each time varied.
- A baseline: after an edit, each declaration's change, and the total before and after.
- Profile only the declaration at the cursor (the file is cut after it, so it is quick to repeat), or every file of the project.
- Copy a profile as a Markdown table; save Lean's trace for the Firefox Profiler.
- The `profile` MCP tool gets all of it: `declaration`, `measure` (time or heartbeats), `runs`, `counters`, and `compare_content` to check that a change made a file faster.

**Profiling as you edit, and regressions caught before they land**:
- **Live**: the profile follows the file as you type. A copy with Lean's profilers on stays open in the running Lean server and is re-checked only from each edit down; a moment after you stop, every declaration's cost, its flame graph and its tactic lines are up to date in the panel and the editor.
- **Baseline** compares with the file as last committed, with any branch or commit (profiled with today's toolchain and imports, so only the file's own change counts), or with any earlier profile: every profile is now saved, with the commit it was taken at.
- **A heartbeat regression check** for CI: `leanstudio --profile-check --against main` profiles every Lean file changed since `main`, now and then, and fails (exit code 1, with a Markdown report, also written to the GitHub Actions job summary) when a declaration costs 10% more, or uses more than half its `maxHeartbeats`, which it reads from `set_option maxHeartbeats … in`. In the app, *Profiler ▸ Check for Regressions*; for assistants, the `profile_check` MCP tool.
- The check also profiles the files that import a changed one (the nearest 20, `--dependents N`): a new simp lemma or instance slows down its users, not its own file. Their "before" is the revision built in a worktree under `.lake`, sharing the project's dependencies, so Mathlib is not built again. A declaration that was too cheap to measure then and is costly now counts as a regression, not as new.
- Live on a large file: each update reads every declaration's cost in one request and the full trace only of the one being edited; any other's is fetched when it is picked. On a 1,300-line Mathlib file the first live profile takes about as long as Lean's own check, an edit shows in two seconds, and picking a declaration shows its trace in a tenth of a second (it took over a minute when every trace was fetched).
- Time profiles say when Lean's parallel checking makes the declarations' times add up to more than the whole check took.
- Every profiler feature is timed on a large Mathlib file each week (`LeanStudio.Snapshot --scale-profiler`), each against an aim set from Lean's own time for the file.
- A declaration's doc comment and attributes now count as part of it: Lean reports some of its work there, which showed up as a separate row.
- Declarations too quick for Lean's trace are still listed, from Lean's own profiler lines.

## 0.10.0

**A newer Lean, when it's safe to say so.** The Toolchains panel says when a stable Lean newer than the project's is out, e.g. "Lean v4.34.1 is out. This project uses v4.34.0.", and *Use it for this project* installs it, pins it in `lean-toolchain` and restarts Lean. It stays quiet for a project that requires Mathlib or any other package, whose Lean has to follow its dependencies, and for one pinned to a release candidate, a nightly or the `stable` channel. The latest release is looked up on GitHub once per run, only while update checks are on (the same switch as Lean Studio's own).

A long toolchain name in the Toolchains list, such as a nightly, was cut off mid-word with nothing to show there was more. It ends in an ellipsis now, with the whole name on hover.

**Tests:**
- `ExtractsAGoalAsALemmaThatLeanAccepts` compared Lean's two `sorry` warnings in the order they arrived. Lean elaborates declarations in parallel, so on a CI Mac the second sometimes came first. It compares them in file order now, which is what the test meant.
- The headless run's Toolchains screenshot named a nightly the project no longer pinned: the run pins one to test *Use for project*, writes the file back, and never refreshed the panel. It refreshes now, and the three new checks cover the offer (made to a project with no dependencies, not to one that requires Mathlib, not with update checks off) against a stand-in for GitHub.
- A test now pins that a `sorry` behind a structure's field is not verified. A theorem that takes such a structure mentions neither `sorry` nor the constructor, only the type, and a walk that follows only types never reaches the field. Tenet had exactly that bug until 54dbb20; every Lean Studio release already has the fix, so this guards the next submodule bump. Checked by pointing the submodule at the commit before the fix, where the test fails with the theorem marked verified.
- `ServesManyRequestsAtOnceAndTurnsStrangersAway` failed about one run in three on a busy machine. Its 300 simultaneous connections overflowed the listen queue, which macOS caps at 128 (`kern.ipc.somaxconn`) and resets past, so it was testing the operating system rather than the bridge. It still sends 300 requests at once, over at most 64 connections, as a browser would: 0 failures in 20 runs under the same load.

## 0.9.1

**Fixes, found by driving the app from outside** (Finder, `open`, AppleScript, VoiceOver, an MCP assistant):
- A window that crashed left its assistant pipe (a socket file on macOS and Linux) behind, and every window opened after it quietly stopped serving assistants: `studio_context` and `studio_show` answered "Lean Studio is not running" while it was. A socket nothing is listening on is now reclaimed, and a window that can't serve says so in Output.
- The crash behind it: a picker (Go to File, the command palette, snippets, quick fixes and the rest) being dismissed while it was already closing ended the app.
- A `.lean` file or project opened from Finder, the Dock or `open -a "Lean Studio" file.lean` was ignored, and the last session opened instead. It now opens, at launch and while Lean Studio is running.
- AppleScript's `quit app "Lean Studio"` (and anything else that sends the quit Apple Event) was told "User canceled" (-128) although Lean Studio quit: Avalonia accepts a quit by telling macOS "cancel" and ending the app itself. Lean Studio now answers the quit event itself, with success, or with "User canceled" only when it stops to ask about unsaved changes. A quit with nothing unsaved no longer cancels and closes the window again afterwards.
- VoiceOver and other accessibility tools read the toolbar's buttons (and every button or menu item with an icon beside its text) as "Avalonia.Controls.StackPanel". They are read by their text now, or their tooltip.
- After Restart File, the infoview said "Click somewhere in the Lean file to enable the infoview" until the cursor moved. It shows the state at the cursor again when the file reopens.
- `leanstudio --help` opened the IDE instead of printing help, and `-h` was taken as a file name. Both print the options now, and `--version` prints the version.
- `brew uninstall --zap` removed `~/.config/LeanStudio`, but on macOS the settings and crash log are in `~/Library/Application Support/LeanStudio`.

## 0.9.0

**Proof-State Map** (Lean ▸ Proof-State Map ▸ This File / Whole Project):
- Every tactic step's goals, from Lean's language server, merged across proofs into one map of states: where different proofs reach the same state they share it. The window lists the states two or more proofs reach, most shared first, with the proofs to jump to and *Extract as Lemma…*, which has Lean write the lemma for that state above the first proof that reaches it.
- The same states in 3D beside the list, in the window's own web view (the browser where there is none): drag to turn, scroll to zoom. Picking a state in the list selects it in 3D and the other way round, and the view follows the light and dark themes. It is drawn by a small script of its own, with no library added.
- What counts as the same state is a choice: exact (up to renaming local names), same goal (hypotheses ignored), or same shape (names and numbers ignored). Trivial goals (`False`, `True`, `a = a`, numbers only) are never listed.

**AI in the editor, on your own computer**:
- Lean Studio has its own AI, and prefers a model that runs locally: Apple's on-device model on macOS 27 (through the `fm` command, started and stopped by Lean Studio), or Ollama, LM Studio, llama.cpp or MLX when one is running. Claude (with your Anthropic key) or any OpenAI-compatible service can be chosen instead; the automatic choice never uses the cloud unless you allow it. Keys are kept in the Keychain. *AI ▸ Choose a Model…* shows what was found.
- *AI ▸ Ask AI to Prove This Sorry* (⌘⌥A): the model suggests several proofs, Lean runs each from the sorry's own state, and only the ones Lean accepts are offered, ✦-marked, in the Prove It card. If none works, it asks again with the rejected attempts. Proofs of several lines keep their layout when filled in.
- Prove It asks the AI too when no tactic in its portfolio closes a goal (the AI menu turns this off), and each goal it can't close has *✦ Ask AI for a proof*.
- *AI ▸ Explain This* explains the error or goal at the cursor; *AI ▸ Ask AI…* (⌘⌥K) is a conversation about the code at the cursor, with *Insert at Cursor* on every code block.
- Prompts are cut to fit the model: the goal and the declaration for Apple's 4K-token model, more of the file for larger ones. Reasoning models' `<think>` sections are hidden.

**macOS 27**:
- The app needs macOS 14 or later, as .NET 10 does (it said 12). The Homebrew cask says so too.
- The Intel build running under Rosetta on an Apple silicon Mac says so in Output, and the update check offers the Apple silicon build: macOS 27 is the last macOS to run Intel apps.
- `.lean` files are declared as source code, so Finder, Spotlight and Quick Look treat them as text; the app is filed under Developer Tools.
- CI uses the Node 24 versions of GitHub's actions.

**Following a long build**:
- A build dashboard: while a build, the Mathlib cache or Tenet runs with no file open (or from *Details* on the progress banner), the editor area shows the whole task: the stage (toolchain, cache, build, verify), the bar and the time left, the modules compiling now, the slowest so far, and warnings and errors as they come.
- The progress shows on the app's icon: the percentage as a badge on the Dock icon on macOS, and the taskbar button's progress bar on Windows. When a long task ends while Lean Studio is in the background, the Dock icon bounces once, or the taskbar button flashes.
- Problems groups repeated messages: 205 uses of one deprecated lemma are one row, "205 × … in 12 files", which opens to list them.
- The progress banner no longer misses the last lines of a burst (a warning printed right after a module).

**Fixes, found by stress and fuzz testing** (new: thousands of random inputs through every parser and editing engine, and concurrency, crashes, floods and garbage thrown at the Lean connection, the MCP server and the app):
- One unexpected message from Lean's server (not a JSON object, or one a handler choked on) stopped all reading from it, so everything after it hung. Such a message is now skipped and logged.
- Assistants checking the same file at the same moment could get each other's messages, and two `run_lean` snippets each other's results; Prove It and the other checks that use a scratch copy could cross the same way. Checks of one file now take turns.
- Requests and edits still on their way when Lean restarted failed in a way nothing caught; they now fail as a closed connection does.
- Vim: repeating (`.`) in visual mode a change that had typed a `.` repeated forever until the stack overflowed, which would close the app. `i(` on the empty last line crashed, and `{` and `}` took seconds in a large file.
- Emacs keys: after a kill, the mark could point past the end of the text, and the next move crashed.
- Several cursors: Backspace or Delete where a selection meets another cursor crashed.
- A number where text belongs in commands.json or keybindings.json broke the command palette or the keys; it is now taken as text, or reported.
- A Loogle answer of an unexpected shape crashed the search, and closing a window after its project was put away logged an error.
- Every file ever opened stayed in memory after it was closed (the editor remembered each one's scroll position): about 0.7 MB per closed file of that size, all day. Closed files are now freed, and the tests check it.

**Fixes, found by checking every feature against what it says**:
- Uses of deprecated names are struck through again. Lean sends no semantic token for most names, so the strike-through now comes from Lean's "has been deprecated" warning.
- Cancel stops every long task: a task from the Tasks menu or a project command, and Tenet's verification, not only builds and cache fetches.
- A long task's closing note counts the warnings it printed at the very end.
- Local history keeps every version when two saves land in the same millisecond.
- Prove It's counterexamples from Plausible (in Mathlib projects, for lists, reals and more) are reported again, as `xs = [1, 0]`: Plausible's message starts with a rule of `=` signs, which hid it.
- When LeanSearch's service has trouble, the Library says so ("LeanSearch is having trouble right now (it answered HTTP 500)"), instead of saying it could not be reached.
- Comments fold, as the README says: Lean's server folds declarations and namespaces but not comments, so the editor now finds multi-line `/- … -/` comments itself.
- Completion right after typing answers about what was just typed: the edit Lean hadn't been sent yet is sent first, instead of waiting a fixed moment and hoping.
- Move to Trash on macOS uses the system's Trash directly, so it no longer asks for permission to control Finder, and Put Back still works.

## 0.8.0

**For Mathlib contributors and everyone who writes a lot of Lean**:
- *Lean ▸ Remove Unused Imports* removes the imports a file doesn't need, as one undoable edit, and says why for each: nothing uses it, or another import already brings it in. Lean elaborates the file and every constant, tactic, macro and notation is traced to its module, so an import needed only for `ring` or a notation stays. Works on any file, not only `module` files like `lake shake`.
- *Lean ▸ Lint File* runs the linters CI runs and lists what they find in Problems: Mathlib's standard set (its style linters among them) in a Mathlib project, every linter Lean has elsewhere, and Batteries' environment linters (missing docstrings, `simp` normal form, unused arguments) wherever Batteries is available.
- Renaming a declaration offers to keep the old name as a deprecated alias, as Mathlib asks: `@[deprecated (since := "…")] alias old := new` with Batteries, and the same in core Lean without it.
- A new file joins its library's root file when that file imports every module (as `Mathlib.lean` does), and *Import Every Module in the Library Root* adds any that are missing, like `lake exe mk_all`.
- In the Mathlib repository, *Get Mathlib Cache for Open Files* fetches only what the open files need.
- MCP tools `unused_imports` and `lint`.

**Editing like a pro**:
- *View ▸ Split Editor* (⌘\\ / Ctrl+\\) puts two files, or two places in one, side by side. Each side has its own file; the one you're typing in is the one the Tactic State, the status bar and every command follow.
- Several cursors: ⌘D (Ctrl+D) adds the next occurrence of the selection, ⌘⇧L selects every occurrence, ⌘⌥↑/↓ add a cursor on the line above or below, ⌥-click adds one anywhere. Typing, Backspace and Delete act at every cursor, as one undo step. ⌥-drag selects a column.
- Your own keyboard shortcuts: *View ▸ Keyboard Shortcuts File* opens keybindings.json, which binds any command-palette command to any key (`{ "key": "Cmd+Alt+L", "command": "Lean: Lint File (the linters CI runs)" }`). It's listed with every command to start from, and applies as soon as it's saved.
- Screen readers: the editor is announced as an edit field named after its file, with its text readable, and every button, box and list (dialogs included) has a spoken name. The headless test checks all of them through the same accessibility API VoiceOver and UI Automation use.
- *View ▸ Emacs Keys*: C-f/b/n/p/a/e, M-f/b, C-k and C-y with a kill ring that adds up, the mark and region (C-SPC, C-w, M-w, C-x C-x), C-/ to undo, C-s to search, C-x C-s to save. Kills go to the clipboard.

**The Tactic State, as VS Code's infoview has it**:
- Its ⋯ menu hides type assumptions (`α : Type`), instances, inaccessible names (`n✝`) and let values, and can put each goal's target before its hypotheses. The choices are remembered.
- *Pause* keeps showing the state while the cursor moves elsewhere; a Paused chip resumes it.
- *Copy Goals*, and *Goals as a Comment Above the Cursor* (VS Code's Copy Contents to Comment).
- The end of each proof is marked in the editor: a quiet ✔ where Lean says the goals are accomplished, "⊢ goals left" where they aren't (Preferences can turn it off). Lean's silent "Goals accomplished!" messages are asked for and kept apart, so they never show as messages.

**Tools for large projects and for troubleshooting**:
- Math in docstrings reads as text in hovers and the Library: `$\sum_{i < n} x_i^2 \le C$` shows as `∑_(i < n) xᵢ² ≤ C`, with ℝ, ℕ, fractions, roots and Greek.
- Unicode abbreviations of your own: *View ▸ Unicode Abbreviations File* opens abbreviations.json (`{ "zeta5": "ζ(5)" }`, VS Code's `customTranslations` format). Yours win over built-in ones, and apply when saved.
- *Lean ▸ Imports and Imported By* lists what a module imports and which of the project's modules import it, and says how many modules rebuild when it changes.
- *Lean ▸ Instances of Class at Cursor* asks Lean for every instance of a type class the file can see, with its type. Pick one to see it in the Library.
- *Lean ▸ Lean's Processes* lists Lean's file workers, biggest first, with their memory and time running. Pick one to stop it (the file restarts if it's open).
- *Lean ▸ Count Heartbeats* measures each declaration in `maxHeartbeats`' units, heaviest first, with its share of the default limit, and warns about any past half of it. It works in core Lean, without Mathlib's `#count_heartbeats`.
- *Lean ▸ Update Mathlib (and see what broke)* updates Mathlib and moves the project to Mathlib's toolchain. It then fetches the cache, builds, and reports the commits before and after and the errors by file. It also offers to rename every use of a name the update deprecated, to what Lean says to use instead. *Undo Last Dependency Update* puts lake-manifest.json and lean-toolchain back.
- *Tenet ▸ Check the Blueprint Against Lean* reads a leanblueprint blueprint (`blueprint/src/*.tex`) and checks each node against the last build: done, proved but not marked `\leanok`, ready to prove, not started. Disagreements come first: a `\leanok` over a declaration that rests on sorry, or a `\lean{…}` that names a declaration Lean doesn't have. Click one to go to it in the .tex file.
- Builds show more of what they're doing: the modules being compiled right now, and for how long, under the progress bar (Lake names a module only when it finishes, so they're read from the running `lean` processes); marks in the file tree (✓ built, ⋯ compiling, ◐ uses sorry, ✗ errors, and a folder shows the worst inside it); and the slowest modules of the last build in the Timing panel, where a click opens one. Files opened during a build, or whose imports went stale, are checked again when it ends, instead of keeping errors the build has fixed.
- Remote projects: *Remote: Open a Project on Another Machine (SSH)* runs Lean's server, Lake and elan on another machine over SSH while you edit through a local mount of its folder (sshfs, a network drive), with paths rewritten both ways so everything in the editor names local files. The tests run a real Lean server this way, through a stand-in for ssh and a mount whose path differs from the remote one.
- Plugins: a .NET class library built against the new `LeanStudio.Plugins` assembly, put in the `plugins` folder of the settings folder, is loaded at start in a load context of its own. It can add palette commands, read and edit the active file, read Lean's messages, check Lean code with the project's dependencies, run programs, and hear files open and save. Output lists what loaded and why anything didn't; *Plugins: Open the Plugins Folder* and *Plugins: List Loaded Plugins* are in the palette. `samples/Plugins/HelloLean` is a complete example.
- Project commands: `.leanstudio/commands.json` gives a project commands of its own (a program and arguments with `${file}`, `${module}`, `${line}`, `${word}`, `${selection}`, `${root}`). They show in the command palette as "Project: …" and can be bound to keys.
- MCP tools `heartbeats`, `instances` and `blueprint`.
- Measured on the Mathlib repository itself (about 8,500 files): the project opens at once, Tenet reads its build in 23 s, a Library search takes under 1 s, Sorries & TODOs under 3 s, find in files under 1 s, and Lean checks `Algebra/Group/Basic.lean` in 13 s. `LeanStudio.Snapshot --scale` repeats the measurement.
- Preferences: arguments for Lean's server (such as `-DmaxHeartbeats=400000`), and a log of every message with it, for troubleshooting.

**Progress you can read**:
- A build, the Mathlib cache and Tenet's verification show a real progress bar: Lake's own `[done/total]`, what came from the cache and what was compiled, the time left (from the rate of real work, not replayed jobs), the module just finished, and the slowest ones so far. It sits in the status bar and in a banner over the editor, with Cancel. The percentage rounds down, so 8,705 of 8,712 reads 99%.
- Warnings and errors reach Problems while the build is still running.
- When Lean has to be downloaded or installed first, the status bar says so.
- A long task ends with a note of how long it took and what it found.
- Proof Steps no longer calls a `sorry` "goals accomplished": it says "put off with sorry".

**Fixes**:
- Tenet no longer counts a module whose source file was deleted but whose build was left behind.
- A name declared in two of the project's modules that don't import each other (a benchmark's challenge statement and its solution) was dropped from Tenet's report, and its axioms came back empty. Each module's declarations are now read from that module, such a name is resolved as the module reading it sees it, and asking about it without saying which module is refused rather than guessed. Found while validating the ζ(5) formalization (mo271/zeta5).
- Keeping a renamed declaration's old name as a deprecated alias added LF lines to a file with Windows (CRLF) line endings. It now matches the file.

## 0.7.0

**Lean's infoview, widgets and all, inside the window**:
- The Infoview tab, next to Goals and Compiled C, is the infoview VS Code uses. It renders ProofWidgets and every other user widget.
- It uses the system's web view: WebKit on macOS, WebView2 on Windows, and WebKitGTK on Linux (where, without WebKitGTK, it offers the browser).
- When Lean shows a widget at the cursor, the Tactic State has a Widget button that opens the tab.
- The infoview follows the app's light or dark theme as it changes, in the window and in the browser.
- Links in the infoview open in the browser.

**Installing**: the Homebrew tap is live, so `brew install --cask keithadler/tap/lean-studio` installs Lean Studio on a Mac.

## 0.6.0

**Vim mode** (off by default):
- Normal, insert and visual modes.
- Motions and operators with counts, and text objects including Lean's ⟨⟩.
- `.` to repeat, search, `:w` and `:q`, and the mode shown in the status bar.

**Lean's own infoview, with widgets**: *View ▸ Lean Infoview in Browser* opens the official `@leanprover/infoview`,
connected to Lean Studio's Lean server and following its cursor. It renders ProofWidgets and every other user
widget. It runs on 127.0.0.1 only, with a secret token.

**Tested against real Mathlib**, weekly in CI:
- In Prove It, `positivity` is suggested before `nlinarith`.
- Library searches (`exact?`, a minute in Mathlib) only run when no other tactic closed the goal.


**The editor knows what Lean knows**:
- Semantic highlighting of variables and fields, with deprecated names struck through.
- Inlay hints.
- Every occurrence of the name at the cursor is highlighted.
- Who Uses This / What This Uses, from Lean's call hierarchy.
- Trace messages are expandable trees, fetched level by level.

Semantic highlighting and inlay hints are Preferences options, both on by default.

**C and Lean's FFI**:
- Go to definition goes from an `@[extern]` to its C function and back.
- `@[extern]` bindings are checked against the project's C files (missing functions, wrong argument counts) in Problems.
- C stubs are written with the signature Lean expects, and New C Binding… writes both sides.
- clangd serves C files, with Lean's headers on the include path.
- MCP tool `ffi_bindings`.

**Installing**:
- A Homebrew cask for Apple silicon and Intel Macs, and winget manifests for Windows x64 and ARM64, published once the tap and the winget submission are live.
- An AppImage for Linux x86_64 and aarch64 with every release.
- Releases can be signed with a Developer ID and notarized on macOS, and Authenticode-signed on Windows, when the signing secrets are set.

**Fixes**:
- A second Lean Studio window could take over the assistant bridge from the first. The first window now keeps it.
- When an MCP tool failed in an unexpected way, the assistant got no answer to that request, and the server could stop when the assistant disconnected. It now answers with an internal error and keeps serving.

**Documentation**:
- An architecture guide ([docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)) and a contributor guide ([CONTRIBUTING.md](CONTRIBUTING.md)).
- Every public type and member in `src/` has an XML doc comment, and the build fails without one.
- The README's status section is brought up to date, and it compares Lean Studio with VS Code and the lean4 extension, gaps included.

## 0.5.0

**Four more features**:
- **Counterexamples**: when no tactic closes a goal, Prove It looks for values that make it false.
- **Extract Goal as Lemma**: Lean writes the lemma, with just the hypotheses the goal needs.
- **A REPL** that runs in the file at the cursor.
- **The Project Map**: a graph of the project's declarations, what rests on sorry, and what to fix first.

MCP tools: `extract_lemma` and `project_map`, and `prove` now reports counterexamples.

**Polish**:
- The menu, toolbar and tab strips share one surface, and panels are divided by hairlines.
- Vector icons are drawn for the toolbar, file tree and Tactic State.
- Panel buttons are consistent chips.
- Empty panels say what will appear in them.
- The welcome screen is redesigned, and the light theme is fixed throughout.
- Dialogs have themed backgrounds and wrapping prompts, and the Preferences buttons stay in view.

**Fixes**: when Lean was asked whether a file was done, it could answer with an early batch of messages; it now waits until they stop arriving.

## 0.4.0

**Five new features**:
- **Prove It** runs a portfolio of tactics (rfl, decide, simp, omega, norm_num, ring, linarith, aesop, grind, exact? and more) against each `sorry`, independently and in one pass of Lean. Use any that works with a click, or fill in every sorry it proved.
- **Why isn't this proved?** shows the chain of lemmas from a theorem down to the `sorry` or axiom it rests on, found by Tenet.
- **A performance heat map** shows Lean's profiler per declaration, with the costliest step in each, in a Timing panel and in the editor.
- **Proof walkthroughs**: every proof in a file, step by step, as a web page anyone can read. Share links open the file in the Lean 4 web editor.
- **Plain-English search of Mathlib** uses LeanSearch.

MCP tools for all five: `prove`, `why_not_proved`, `profile`, `export_walkthrough`, `search_mathlib`.

**Essentials**: "Install Lean" for a computer without it (the official elan installer and the latest stable
Lean); back and forward through jumps; next and previous problem (F8); a banner to rebuild imports and recheck
when an imported file changes; "Add import" for unknown names, found on Loogle; creating, renaming (as a
module, imports and all), trashing, revealing files and opening terminals from the file tree; drag and drop;
a Preferences window; New Window; Lean restarted if it crashes; unexpected errors logged instead of fatal.

**Fixes**: the Git panel could keep listing deleted files when a partial refresh cancelled a full one.

## 0.3.0

**Power tools**: the C Lean emits for the definition at the cursor, side by side; hover any subterm of a goal
for its type, full form and docs; pin goals to compare; lightbulbs where Lean offers fixes, Fix All in File,
and optional automatic application of a lone Try this.

**Daily work**: a Sorries & TODOs panel for the whole project; build errors from every file in Problems;
auto-save and local history; search and replace across files with regex groups; rename a module with its
imports; Loogle search of all of Mathlib and documentation links; line blame in the status bar; tasks (lake
test, lint, executables, scripts, shell commands); layout toggles, zen mode and word wrap; cursor and file
restored between sessions.

**Fixes**: the unsaved marker could be wrong after a whole-file change, which disabled blame and misled
auto-save; restoring a version could not be undone; the release job attached screenshots to releases.

## 0.2.0

**For newcomers**: a ten-lesson tutorial in the editor with progress; plain-English explanations of tactics,
keywords and errors; goals read aloud in English; a playground; famous theorems to try; `#eval` results at the
end of the line; ▶ Run for programs with `main`; snippets; a symbol palette; live ✓/◐/✗ proof status in the
Outline.

**Editing and navigation**: Try this suggestions as buttons and a quick-fix menu; rename; find references;
outline; go to symbol; go to file; find in files; command palette; auto-closing brackets (including `⟨⟩`);
bracket matching; smart indentation; folding; how to type any symbol on hover.

**Git and GitHub**: a Source Control panel over your own git (diffs, stage, commit, push, pull, branches),
change bars in the gutter, clone `owner/repo`, publish to GitHub, pull requests, open on GitHub, and the Lean CI
workflow, via the GitHub CLI.

**AI assistants**: `LeanStudio --mcp` is an MCP server for Claude Code, Gemini CLI, Codex, Grok and others, with
a bridge to the open window; AI ▸ Connect an AI Assistant sets them up.

**Updates**: Lean Studio checks GitHub Releases once a day and offers the new version for download.

**Fixes**: Output text was invisible in the dark theme; switching files could blank the editor; underscores
vanished from names on buttons.

## 0.1.0

The first version: the editor, tactic state with proof steps, Tenet verification, the declaration navigator,
projects and toolchains, packaging for macOS, Windows and Linux.
