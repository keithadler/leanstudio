<p align="center">
  <img src="docs/images/icon.png" width="112" alt="Lean Studio icon">
</p>

<h1 align="center">Lean Studio</h1>

<p align="center">
  <b>The Lean 4 IDE that checks the checker.</b><br>
  A native desktop IDE for Lean 4, on macOS, Windows and Linux.<br>
  Lean checks your proofs as you type. Tenet, a second, independent kernel, re-checks everything you build.<br>
  Created by <b>Keith Adler</b>, <a href="https://x.com/keithadler">@keithadler</a> on X.
</p>

<p align="center">
  <a href="https://github.com/keithadler/leanstudio/releases/latest"><img src="https://img.shields.io/github/v/release/keithadler/leanstudio?label=release&color=2f6fdd" alt="Latest release"></a>
  <a href="https://github.com/keithadler/leanstudio/actions/workflows/ci.yml"><img src="https://github.com/keithadler/leanstudio/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <img src="https://img.shields.io/badge/platforms-macOS%20%7C%20Windows%20%7C%20Linux-555" alt="macOS, Windows and Linux">
  <img src="https://img.shields.io/badge/Lean-4-6b4fbb" alt="Lean 4">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-3a3" alt="MIT license"></a>
</p>

<p align="center">
  <a href="#install">Install</a> ·
  <a href="#tested-on-a-real-result-ζ5-is-irrational">The ζ(5) run</a> ·
  <a href="#how-it-compares">Compared with VS Code</a> ·
  <a href="#new-to-lean">New to Lean?</a> ·
  <a href="#features">Features</a> ·
  <a href="#ai-in-the-editor-on-your-own-computer">AI</a> ·
  <a href="#use-it-with-ai-assistants">AI assistants</a> ·
  <a href="#how-it-works">How it works</a> ·
  <a href="#building-from-source">Build from source</a> ·
  <a href="#keyboard-shortcuts">Shortcuts</a> ·
  <a href="#documentation">Docs</a>
</p>

![Lean Studio: the editor, the tactic state with the hypotheses in scope, and the proof's steps](docs/images/tactic-state.png)

A Lean proof is only as trustworthy as the kernel that accepted it. Lean Studio doesn't take one kernel's word for it. Every declaration you build is re-checked from the compiled `.olean` files by [Tenet](https://github.com/keithadler/tenet), a separate implementation of Lean's type checker. If Lean's kernel had a bug, Tenet would have to repeat the same bug to agree. Each theorem then shows, in the gutter, whether it is really proved, rests on `sorry`, or rests on an axiom, and **Why?** takes you to the lemma responsible.

Around that sits a complete IDE built only for Lean. It is a native app, not a plugin or a web view inside another editor. The tactic state gets a full panel, every step of a proof is listed with what it changed, **Prove It** tries 17 tactics on any `sorry` at once, and a tutorial, plain-English goals and explained errors make it the place to start if you are new to Lean.

```bash
brew install --cask keithadler/tap/lean-studio    # macOS
```

Windows and Linux: download from [Releases](https://github.com/keithadler/leanstudio/releases/latest), or see [Install](#install) for winget and the AppImage. It is free and open source.

<table>
  <tr>
    <td width="33%" valign="top"><a href="#five-things-other-lean-editors-dont-do"><img src="docs/images/prove-it.png" alt="Prove It"></a><br><b>Prove It.</b> 17 tactics tried on a <code>sorry</code> at once; one click puts the winner in.</td>
    <td width="33%" valign="top"><a href="#five-things-other-lean-editors-dont-do"><img src="docs/images/why-not-proved.png" alt="Why isn't this proved?"></a><br><b>Why isn't this proved?</b> The chain of lemmas from a theorem down to the <code>sorry</code> or axiom under it.</td>
    <td width="33%" valign="top"><a href="#and-five-more-for-real-proof-work"><img src="docs/images/counterexample.png" alt="A counterexample"></a><br><b>Is this even true?</b> When no tactic works, it looks for values that make the goal false.</td>
  </tr>
  <tr>
    <td valign="top"><a href="#independent-verification-with-tenet"><img src="docs/images/tenet.png" alt="Tenet's verdicts"></a><br><b>A second kernel.</b> Tenet's verdict on every declaration, in the gutter and in its panel.</td>
    <td valign="top"><a href="#five-things-other-lean-editors-dont-do"><img src="docs/images/timing.png" alt="Timing"></a><br><b>Where the time goes.</b> Every declaration by how long it takes to check, and the step that costs the most.</td>
    <td valign="top"><a href="#new-to-lean"><img src="docs/images/tutorial.png" alt="The tutorial"></a><br><b>New to Lean?</b> Ten lessons inside the editor, goals read in English, errors explained.</td>
  </tr>
</table>

## Tested on a real result: ζ(5) is irrational

In September 2026 Lean Studio ran [@mo271](https://github.com/mo271)'s formalization that ζ(5) is irrational ([mo271/zeta5](https://github.com/mo271/zeta5)), about 218,000 lines on top of Mathlib, start to finish on a Mac:

| Step | Result |
|---|---|
| Mathlib cache | 8,700 files in 2 minutes |
| Build, 8,951 jobs | No errors, in about 43 minutes |
| `Solution.lean` | No errors and no `sorry` |
| Tenet's independent re-check | 14,953 declarations in 213 modules, in 8 minutes: 14,952 verified, **0 rejected**. The one resting on `sorry` is the challenge statement, as intended. |
| Axioms under `irrational_five` | `propext`, `Classical.choice` and `Quot.sound`, and nothing else |

The statement `Solution.lean` proves is exactly the one in `Challenge.lean`, which is copied verbatim from Google DeepMind's [Formal Conjectures](https://github.com/google-deepmind/formal-conjectures). Any Lake project gets the same treatment: open it, **Build**, and **Verify with Tenet**.

<table>
  <tr>
    <td width="50%" valign="top"><img src="docs/images/zeta5-solution.png" alt="Solution.lean in Lean Studio: irrational_five closed by exact Apery.irrational_five, no errors"><br><code>Solution.lean</code>: the theorem closed, no errors, no <code>sorry</code>.</td>
    <td width="50%" valign="top"><img src="docs/images/zeta5-tenet.png" alt="Tenet checked 14,953 declarations in 213 modules: 14,952 verified, 1 resting on sorry, 0 rejected"><br>Tenet's re-check: 14,952 verified, 0 rejected.</td>
  </tr>
</table>

## How it compares

Most people write Lean in VS Code with the official lean4 extension, and it's very good. Here's what Lean Studio has, side by side:

| | VS Code + lean4 | Lean Studio |
|---|:---:|:---:|
| Goals and messages as you type, go to definition, hover, completion, rename, references | ✓ | ✓ |
| Unicode input (`\alpha`), semantic highlighting, inlay hints, call hierarchy, trace trees | ✓ | ✓ |
| Every step of a proof listed with what it changed | | ✓ |
| Prove It: a portfolio of tactics tried on each `sorry`, with counterexamples when the goal is false | | ✓ |
| Extract a goal as a lemma, with the hypotheses it needs | | ✓ |
| Independent re-checking of every declaration by a second kernel (Tenet) | | ✓ |
| Why a theorem isn't fully proved, and a map of what rests on `sorry` | | ✓ |
| A profiler: live as you edit, flame graphs, cost per tactic line, heartbeats, simp and instance counters, and a heartbeat regression check for CI | | ✓ |
| Search Mathlib in plain English, and Loogle, built in | | ✓ |
| Sorry Burndown: the project's `sorry` count over its last commits, from Git, and a branch's added, removed and restated theorems with proofs ignored, as Markdown for the pull request | | ✓ |
| Junk values: where Lean quietly returns a made-up value (`sInf` of an empty set, `xs[i]!`, `x / 0`), so a definition or statement can compile while describing something that does not exist | | ✓ |
| Docstring claims: a definition said to be equivalent to another with no theorem stating it, or a docstring that claims generality the definition's hypotheses lack, the prose that lets a wrong definition pass a cursory read | | ✓ |
| Definitions that changed under unchanged theorems: the statement diff lists each definition whose body changed, whether its docstring changed with it, and the theorems that mention it | | ✓ |
| Mathlib housekeeping: sort imports, tidy whitespace, wrap long comments, add the copyright header, delete old deprecations, a Mathlib-style name for a theorem, theorems that state the same thing, a project health summary | | ✓ |
| Proof walkthroughs as web pages; share links to the web editor | | ✓ |
| An onramp for people new to Lean: a tutorial, a puzzle a day with hints, goals read in English, errors explained, a hint for the goal under the cursor, a warning when a tutorial is Lean 3, practice typing symbols, badges for your firsts | | ✓ |
| Projects the size of Fermat's Last Theorem: which `sorry` to prove next, which block the most, work split fairly among N people, how old each is, a completion forecast, the build's critical path, locked theorem statements, module layer rules | | ✓ |
| C FFI: `@[extern]` checked against the C code, stubs, clangd | | ✓ |
| Built-in AI that prefers a model on your computer (Apple's on-device model on macOS 27, Ollama, LM Studio, llama.cpp, MLX), with every proof it suggests checked by Lean before you see it | | ✓ |
| An MCP server so AI assistants can use Lean | | ✓ |
| ProofWidgets and other JavaScript widgets in the infoview | ✓ | ✓ (Lean's own infoview, in the window or a browser) |
| Vim mode | ✓ (an extension) | ✓ built in |
| Integrated terminal, side-by-side diffs, merge-conflict actions, sticky scroll, breadcrumbs, minimap, Markdown preview | ✓ | ✓ |
| AI completion as you type | ✓ (Copilot, an extension) | ✓ checked by Lean before it is shown |
| Lean on another machine, in a dev container or in WSL | ✓ (no mount needed) | ✓ (SSH needs the folder mounted) |
| The VS Code ecosystem: its other extensions, Codespaces, the browser, Live Share | ✓ | |

Lean Studio is tested against real Lean on macOS, Windows and Linux on every change, and against a real Mathlib project every week.

## New to Lean?

Lean Studio is built to be the place to start, whether you're curious about theorems or you write code. Everything below is inside the editor, in the **Learn** menu (and the command palette), with nothing to install but Lean Studio itself.

![The welcome screen: new project, open a folder or file, the tutorial, and recent projects](docs/images/welcome.png)

![Lesson 1 of the tutorial, with the sorry explained in plain words](docs/images/tutorial.png)

### The onramp

**1. Start playing.** Open the **Playground**: one Lean file to experiment in, with no project to set up. `#eval` and `#check` answer at the end of their own line, like a notebook, and a file with a `main` gets a ▶ Run button. Pick a **snippet** (a function, a structure, a pattern match, a proof by induction, a `calc` chain) and fill it in.

**2. Learn in order.** The **tutorial** is ten short lessons, in Lean files, from `#eval 2 + 2` to induction and proving your own programs correct. Each ends in exercises (`sorry`s to replace), and the Learn tab ticks a lesson off when Lean accepts it. Every exercise is checked against real Lean by the tests, so none is impossible. **Famous theorems** (addition is commutative, reversing a list twice, the law of excluded middle and, with Mathlib, infinitely many primes and √2 is irrational) come with a plain-English statement, and "Try it in Lean" shows the exact statement and the axioms it rests on.

**3. Practise, with a puzzle a day.** **New Puzzle** opens a small proof to finish: twelve of them, easiest first, from `2 + 2 = 4` to "there is a number whose square is 49". Replace the `sorry` and Lean tells you at once. **Puzzle Hint** gives a bigger hint each time you ask, and **Show Puzzle Solution** is there when you have really tried. Today's puzzle comes first. Every solution is checked against real Lean by the tests.

**4. Get unstuck without being told the answer.**
- **Hint for This Goal** reads the goal under your cursor and gives three hints, each a little bigger: what it says in words, what kind of goal it is ("an if-then: assume the left side"), and the tactic to try, written out.
- **Explain This Declaration in Plain English** reads a `def`, `theorem`, `structure` or `inductive` aloud: "`double` is a function. Given n (a natural number), it gives back a natural number."
- **Hover** any tactic or keyword (`intro`, `simp`, `omega`, `theorem`) for what it does, in plain words, with an example. The Proof Steps list explains each step's tactic too.
- **Goals in words**, under each goal: "In words: For all propositions p and q: if p and q, then q and p."
- **Errors in plain words.** Under Lean's message, "What this means" gives the gist of "unsolved goals", "type mismatch", "unknown identifier" and more than twenty others, and what to try.
- **My Cheat Sheet** collects the tactics and keywords your file actually uses, each explained with an example, in the order you first used them. You learn from what you have already written.

**5. Dodge the traps.**
- **Is This Lean 3?** Most tutorials, forum answers and blog posts online are about Lean 3, which looks like Lean 4 and does not run in it. Paste something in and this finds `begin … end`, `λ x,`, `assume`, `cases h with x hx`, lower-case imports and more, and says what each is now.
- **Surprises in This File** explains the things that catch people who already program: `3 - 5` is `0` for natural numbers, `7 / 2` is `3`, `7 / 0` is `0`, decimals are approximate, `==` is not `=`, and a natural number never overflows. None of them is a mistake: they are how Lean works, and each says why.

**6. Type the symbols.** **Practice Typing Symbols** opens a worksheet in the editor: each line names a symbol (for all, there exists, an arrow…) and shows what to type (`\forall` and a space). Type it where the real abbreviation input works, then **Check My Symbol Practice** marks each line. The **symbol palette** in the Learn tab inserts ∀ ∃ → ℕ ⟨⟩ and the rest with a click and shows how to type each, and hovering any symbol in your code does the same.

**7. Coming from another language?** **Coming From…** writes out how a Python, Haskell, JavaScript or Rust idea is said in Lean: a function, if/else, a list, map and filter, a record, printing, "maybe nothing", a loop, a comment.

**8. See how far you have come.** **My Badges and What's Next** scores small firsts, worked out from the Lean files you have written (so there is nothing to track): your first `#eval`, first function, first proof Lean accepts with no `sorry`, first `induction`, and so on, seventeen in the order you meet them, and it tells you what to try next. **Tip of the Day** shows one small thing that makes Lean nicer.

**9. Start a real verified project.** **New Project…** offers three templates of Lean Studio's own, each a small program that is already fully proved, laid out the way verified code stays honest: `Spec.lean` (what it should do, written to be obviously right), `Impl.lean` (what runs), `Proofs.lean` (why they agree, for every input), `Tests.lean` (known answers), a README explaining the layout, and the assurance check in CI.
- **Verified crypto primitive**: modular exponentiation by square-and-multiply, the operation underneath RSA and Diffie–Hellman, proved equal to `b ^ e % m`, with Diffie–Hellman agreement proved and the textbook RSA example as a test.
- **Verified parser**: prefix arithmetic expressions, with the round trip `parse (print e) = some e` proved.
- **Verified file format**: tag-length-value records, the shape of TLS and ASN.1, with decoding an encoded file proved to give back exactly its records.

Each starts at 100% on the assurance report: no `sorry`, no axiom, no `native_decide`, and a theorem about every definition.

The Outline also shows, live, which theorems Lean accepts (✓), which still use `sorry` (◐) and which have errors (✗).

![The playground: results at the end of each line, a program run, and a famous theorem added](docs/images/playground.png)

## Very large projects

Fermat's Last Theorem and Navier–Stokes are not one file; they are hundreds of files and thousands of declarations, with a team and a blueprint. The **Big Projects** menu (and the command palette, and the MCP server) reads the whole project as one dependency graph, with no Lean running, and answers the questions a project lead asks. On 36,000 declarations in 600 files it takes about a second.

1. **Sorries to Prove Next**: the `sorry`s you can prove right now, because everything their statements use is already proved, biggest unblocker first.
2. **Sorries Blocking the Most**: the `sorry`s that most other declarations rest on, directly or not.
3. **Share Out the Work for N People**: the open `sorry`s in N balanced packages, each kept together by file so people do not collide.
4. **Oldest Sorries**: how long each `sorry` has stood, by `git blame`.
5. **Completion Forecast**: the burndown continued, with the date the last `sorry` would go at the recent rate.
6. **Build Critical Path**: the import chain that sets the minimum build time however many cores you have.
7. **Longest Proofs**: the proofs most worth splitting.
8. **Where to Split This File**: groups of declarations that share nothing, so a long file can be cut cleanly.
9. **Module Layers**: list your layers, lowest first, in `.leanstudio/layers.json` (`{"layers": [["Foundations"], ["Algebra"], ["Geometry"]]}`) and the editor finds the imports that point upward.
10. **Lock Statements**: freeze every theorem statement (not proof) as a hash, and later see which statements changed. A blueprint formalized by many hands stays faithful.

## Features

### Five things other Lean editors don't do

1. **⚡ Prove It.** Put the cursor on a `sorry` and press ⌘⌥P (Ctrl+Alt+P), or click **⚡ Prove it** in the Tactic State. Lean Studio tries `rfl`, `decide`, `simp`, `omega`, `norm_num`, `ring`, `linarith`, `nlinarith`, `positivity`, `aesop`, `grind`, `exact?` and more on that goal. Each tactic runs separately from the same state, with its own time budget, in a single pass of Lean. You see every one that closes the goal and how long it took; one click puts it in place of the `sorry`. **Every sorry in the file** does the whole file at once, and **Fill in every sorry it proved** applies them all. A search tactic like `exact?` is replaced by what it found (`exact Nat.mul_comm a b`), so the proof doesn't search again on every check. Tactics that your imports don't provide (Mathlib's, in a file without Mathlib) are skipped rather than breaking anything.

   ![Prove It: grind and exact Nat.mul_comm a b both close a * b = b * a](docs/images/prove-it.png)

2. **Why isn't this proved?** When Tenet says a theorem rests on `sorry` or on an axiom, **Why?** (in the Tenet panel, from the ◐ badge in the gutter, or from **Tenet ▸ Why Isn't This Proved?**) shows the chain of lemmas from that theorem down to the `sorry`. It finds the shortest chain through what each declaration uses, and marks the lemma that uses the `sorry` itself. Every link opens its source. In a big project, it answers "which lemma, three files away, is still unfinished?" in one click.

   ![Why not_not_elim is not fully proved: it uses the axiom em'](docs/images/why-not-proved.png)

3. **A profiler.** **Lean ▸ Profiler ▸ Profile File** (⌘⌥T, Ctrl+Alt+T) runs Lean's own profilers over the file and opens the Profiler panel. Every declaration is listed by how long it takes to check, costliest first, with the step inside it that costs the most (`omega`, a `simp` call, an instance search, the kernel). Click one for its details, and pick what to see beside it:
   - a **flame graph** of Lean's trace, every step as wide as its cost and the steps inside it underneath, coloured by the kind of work; click a step to zoom in on it;
   - **bottom up**: every step summed by what it is, so twenty cheap `simp` calls add up in one row;
   - **tactic lines**: the cost of each line of the proof, which the editor also shows at the end of the line;
   - **Lean's profiler**: Lean's time per category (elaboration, type class inference, `simp`, type checking, compilation) and per tactic;
   - **counters**: what it made Lean do, from `set_option diagnostics true`: the `simp` lemmas it tried and how many of those worked, the instances it used, the definitions it unfolded.

   **This declaration** profiles only the one at the cursor, so it is quick to repeat while you tune a proof. **Heartbeats** measures Lean's heartbeats instead of time: the unit of `maxHeartbeats`, the same on every run, with each declaration's share of the limit. Times vary a little between runs, so **Median of 3** or **5** runs Lean again and shows how much each time varied. **Live** profiles as you edit: a copy of the file with Lean's profilers on stays open in the running Lean server, and a moment after each change the panel and the editor show every declaration's cost as it is now, with the full trace of the one you are editing (any other's is fetched when you pick it). Lean re-checks only from your edit down, so this costs about what the edit does: on a 1,300-line Mathlib file, an edit shows in two seconds. **Baseline** sets what to compare with: this profile, the file as last committed, any branch or commit (profiled with today's toolchain and imports, so only the file's own change counts), or a profile saved earlier (every profile is kept, with the commit it was taken at). Each declaration then shows its change, live too. Under **More**, **Check for Regressions** runs the same check as CI (below), **Profile Whole Project** profiles every file and lists the costliest declarations of all of them, **Copy as Markdown** gives a table for an issue or Zulip, and **Save for the Firefox Profiler** saves Lean's trace for [profiler.firefox.com](https://profiler.firefox.com). The last build's slowest modules are under **Build**. It profiles unsaved text, and your file is never modified.

   ![The Profiler panel: the slow theorem, with omega as the step that costs the most, and its flame graph](docs/images/timing.png)

4. **Proof walkthroughs and share links.** **File ▸ Export Proof Walkthrough…** writes every tactic proof in the file to one self-contained web page, step by step. Each step shows the tactic, what it does in plain words, and the goals before and after, exactly as Lean reported them. You can step through with ← and →. It works for a class handout, a blog post or a code review, and readers don't need Lean installed. **Open in the Lean 4 Web Editor** and **Copy Share Link** give a link that runs the file at [live.lean-lang.org](https://live.lean-lang.org), which has Mathlib.
5. **Ask Mathlib in plain English.** The Library panel takes a description, such as "the sum of the first n odd numbers is n squared" or "a continuous function on a closed interval attains its maximum". It returns the Mathlib results that say that, with their informal statements, using [LeanSearch](https://leansearch.net). Loogle (below it) finds what you can name or write the shape of. This finds what you can only describe.

AI assistants get all five too: the `prove`, `why_not_proved`, `profile`, `export_walkthrough` and `search_mathlib` tools.

### And five more for real proof work

1. **"Is this even true?"** When no tactic closes a goal, Prove It looks for a counterexample. It tries small values of the goal's `Nat`, `Int` and `Bool` variables (and runs [Plausible](https://github.com/leanprover-community/plausible) where the project has it). If it finds values that satisfy every hypothesis and make the goal false, it says so ("✗ False when n = 4"). You find out the statement is wrong before spending an afternoon trying to prove it.

   ![Prove It finds that n * n < 10 is false when n = 4](docs/images/counterexample.png)

2. **Extract Goal as Lemma** (Lean ▸ Extract Goal as Lemma…, or from Prove It). Put the cursor on a `sorry` and its goal becomes a lemma of its own above the declaration, and the `sorry` becomes a use of it. Lean works out which hypotheses the goal needs, and prints the signature the way a person would write it:

   ```lean
   theorem key_step {a b : Nat} (h1 : a > 2) (h2 : b = a + 1) : a + b > 4 := by
     sorry
   ```

   It's the way to break up a long proof, or to set a hard step aside and come back to it. One undo takes it back.
3. **A REPL** (⌘⌥R / Ctrl+Alt+R). Type an expression or a command and Lean evaluates it in the file at the cursor, with everything above it in scope: your definitions, imports, namespaces and variables. Bare expressions are `#eval`ed, and ↑ / ↓ recall earlier inputs. It keeps one document open in Lean, so only the new input is checked each time.

   ![The REPL: double 21 is 42, and #check and_swap](docs/images/repl.png)

4. **Project Map** (Tenet ▸ Project Map…). The whole project as a graph: every declaration, what it uses, and whether it's fully proved (green), rests on `sorry` (amber), or rests on an axiom (purple). Columns run from foundations on the left to what builds on them. **Fix these first** lists the sorries and axioms that the most declarations depend on. Hover shows details, and a click opens the declaration.

   ![The project map](docs/images/project-map.png)

5. **Proof-State Map** (Lean ▸ Proof-State Map ▸ This File, or Whole Project). Every state your tactic proofs pass through, the goals Lean shows between one tactic and the next, merged across proofs: where two proofs reach the same state, they share it. On the right, the states two or more proofs reach, most shared first, each with the proofs to jump to and *Extract as Lemma…*: a state several proofs pass through is a lemma nobody has written yet. On the left, the same states in 3D, a point per state and a line per tactic, to turn and zoom; picking a state in either selects it in the other. You choose what counts as the same state: *Exact* (same hypotheses and goals, whatever the local names are called), *Same goal* (hypotheses ignored) or *Same shape* (numbers and names ignored too, so `n + 2 ≤ n * 5` meets `k + 3 ≤ k * 7`). Trivial goals like `False` and `a = a` are left out of the list.

Assistants get these through the `extract_lemma` and `project_map` tools, and through `prove`, which now reports counterexamples.

### C and Lean's FFI

For Lean code that calls C (`@[extern "c_name"]`):

- **Go to definition crosses the boundary.** F12 on an `@[extern]` declaration opens its C function. F12 on that C function opens the Lean declaration it implements.
- **Bindings are checked.** Problems flags an `@[extern]` whose C function the project doesn't have. It also flags a C function that takes a different number of arguments than Lean passes, which is easy to get wrong with `IO` functions and their extra world argument. Lean's own runtime functions (`lean_*`) are left alone.
- **C stubs with the right signature.** *Lean ▸ C and FFI ▸ Write C Stub for This Extern* writes the C function Lean expects:
  - scalar types (`UInt32`, `UInt64`, `Float`, `Bool`…) unboxed;
  - objects as `lean_obj_arg`, or `b_lean_obj_arg` when borrowed with `@&`;
  - the world argument and `lean_io_result_mk_ok` for `IO`.

  *New C Binding…* writes both sides from a name and a type. The tests compile these stubs with Lean's own C compiler, with `-Wall -Werror`.
- **clangd for the C files**, when it's installed. It adds errors as you type, hover, completion and go to definition. Lean's headers are on its include path, so `#include <lean/lean.h>` just works, and nothing is written into your project.

![A C file checked by clangd, and a binding without its C function in Problems](docs/images/ffi-c.png)

### A tactic state that follows every step

The panel on the right always shows the goals at the cursor, **with Lean's own diff of the tactic you're on**:

- Hypotheses the tactic **added** have a green background.
- Hypotheses it **removed** are struck through.
- Goals it closes or opens are marked on the goal's card.

Below the goals, **Proof Steps** lists every tactic in the proof around the cursor. Each step shows how many goals are left after it and what it did, e.g. `+hp`, `−h`, `~hx`, `+1 goal`, `goals accomplished`. Steps that fail are shown in red. Click a step to jump to it. The step list is computed once per version of the proof, so moving the cursor through it is instant.

The panel also shows the **expected type** of the term under the cursor and the **messages** on the current line. A **Plain** toggle switches to the text Lean prints.

### Independent verification with Tenet

![Tenet's verdict on every declaration, in the gutter and in its own panel](docs/images/tenet.png)

**Build** (⌘B / Ctrl+B) runs `lake build`. Tenet then re-checks every declaration Lean just compiled, using a kernel written separately from Lean's. Each declaration gets a badge in the gutter:

| Badge | Meaning |
|:-:|---|
| ✓ | Verified. It depends on nothing beyond `propext`, `Classical.choice` and `Quot.sound`. |
| ◐ | Rests on `sorry` or on an axiom your project introduces, and the panel names which one. |
| ✗ | Rejected by Tenet's kernel, with the kernel's reason. |

A green build tells you Lean accepted the file. These badges tell you whether each theorem is actually proved, and whether a second kernel agrees.

Verifying again re-checks only what changed. Each declaration gets a SHA-256 key over everything the kernel reads from it (its type, its value, every field of an inductive or recursor) and over the keys of the project's own declarations it uses, so an edited lemma re-checks itself and everything that rests on it, and nothing else. What the project imports is covered by a second key: Tenet's version, Lean's, and the exact files of every imported module. If any of those change, everything is checked again. A declaration is skipped only when exactly the same terms passed before against exactly the same imports, and a failure is never remembered. On [lean-aes](https://github.com/keithadler/lean-aes) (385 declarations, 20 modules), a full check takes about three minutes; after an edit, verifying again takes about a second. That makes *Verify After Every Build* cheap to leave on. `--no-cache` (and `fresh` over MCP) checks everything.

### An assurance report, and a check for CI

**Tenet ▸ Assurance Report** answers the question a reviewer, an auditor or a manager asks of a proof project: what can be relied on? Tenet re-checks every declaration, and one page says:

- what is **proved outright** (nothing beyond Lean's three standard axioms),
- what **rests on `sorry`**, and what **rests on axioms the project introduces**, with how much of the project rests on each,
- which proofs **trust compiled code**: `native_decide` and `bv_decide` (whose axioms Lean adds for you, under `_native`), `Lean.ofReduceBool` and `Lean.trustCompiler`. No kernel checks these; Lean's compiler is trusted instead,
- what **Tenet rejects**,
- and the **trust surface**: every `@[implemented_by]` and `@[extern]` (the code that runs is not the definition the proofs are about), `unsafe` (outside the logic), `partial` (proofs see an opaque constant, never the body that runs) and `opaque` declaration, each at its line.
- and **what the theorems are about**: which definitions no theorem's statement uses, directly or through the definitions it names. Nothing proved depends on those being right.

The report opens in the browser as one self-contained page (print it to PDF), and is also written as JSON, SARIF and Markdown to `.lake/assurance`. AI assistants have it as `assurance_report`.

In CI, `leanstudio --verify` builds the project, makes the same report, prints it as Markdown (and adds it to the GitHub Actions job summary), and fails when the policy is broken. By default that is a rejection or a `sorry`; `--fail-on` picks from `rejected`, `sorry`, `axiom`, `native`, `implemented_by`, `extern`, `unsafe`, `partial` and `opaque`, and `--allow-axiom` accepts axioms the project documents (Fermat's Last Theorem's `knownin1980s`, say). `--json`, `--sarif`, `--html` and `--badge` write the other formats; `--verify --help` lists them all. Exit code 0 passed, 1 failed, 2 could not run.

The GitHub Action does all of it, and comments the report on each pull request, updated in place on every push:

```yaml
permissions:
  contents: read
  pull-requests: write     # the comment
  security-events: write   # SARIF: each finding on its line, in the pull request's diff
jobs:
  verify:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: keithadler/leanstudio@v1.1.0
        with:
          fail-on: rejected,sorry
          sarif: true
```

**Git ▸ Add Assurance Check Workflow** writes that file for you. The action fetches Mathlib's build cache when the project uses Mathlib, keeps the reports as an artifact, and can write a [shields.io endpoint badge](https://shields.io/badges/endpoint-badge) (`badge: path/to/badge.json`): "proofs: 412 proved, 3 sorry". A green build says the code compiles; this says the proofs still check.

### What the theorems say about the code

A proof can be perfect and still prove the wrong thing. In practice the bugs in verified code are gaps between what a theorem says and what the code does, not broken proofs. **Tenet ▸ What's Proved About This?** lists every theorem whose *statement* mentions the definition at the cursor, each read in plain English:

```
2 theorems state something about `double`:

- `double_eq` (Cov.lean:20): `double_eq` is a theorem. It says that for any n (a natural number), double n equals 2 * n.
- `double_even` (Cov.lean:22): `double_even` is a theorem. It says that for any n (a natural number), IsEven (double n).
```

A theorem that only *uses* a definition in its proof says nothing about it, so it is not listed. **Tenet ▸ What the Theorems Are About** does the whole project: each definition with the theorems about it, and the ones no theorem's statement uses. A statement uses every definition that the definitions it names unfold to: a theorem about `Solves L moves` depends on the `step` function `Solves` runs, though it never names `step`, so `step` is not listed. For such a definition, What's Proved About This? names the definitions it is used through. Instances, structure projections and definitions of types and propositions are left out, since those are specifications rather than code. The assurance report carries the same list, and `--fail-on unstated` makes CI require a theorem about every definition. AI assistants have `proved_about`, `spec_coverage` and `explain_declaration`.

### A declaration navigator that reads the compiled library

![Searching declarations; statement, docs, axioms and dependencies of the selection](docs/images/navigator.png)

The **Library** tab searches everything the project can see: your code, its dependencies (Mathlib included), and Lean's core library. It reads straight from the `.olean` files through Tenet, so it needs no language server and no re-elaboration. For each declaration it shows:

- the statement and docstring
- where it is defined, with a link to open the source
- **every axiom it rests on**, computed by Tenet (the same answer as `#print axioms`)
- what it uses, and what uses it

Press ⌘⇧D / Ctrl+Shift+D on any name in the editor to open it here.

### Try this, with one click

![exact? found a proof; the tactic state offers it as a button](docs/images/try-this.png)

Write `exact?`, `apply?`, `simp?` or `rw?` where a proof is stuck. When Lean finds something, its "Try this" suggestion appears in the tactic state as a button, and clicking it puts the suggestion into your proof. ⌘. / Ctrl+. lists every suggestion and quick fix at the cursor.

### Git and GitHub

![The Git panel: branch, changes, commit, push, and GitHub](docs/images/git.png)

The **Git** tab is built on your own `git`, so your config, hooks, credentials and commit signing all apply:
- **Branch and changes:** the current branch, with how far it is ahead of or behind upstream, and the changed files. Click a file for its diff; stage, unstage or discard each one.
- **Commit and sync:** commit (with nothing staged, everything is committed), push, pull and sync. Switch or create branches, and see recent history.
- **Gutter:** a bar marks the lines you've changed since the last commit, green for added, blue for modified and red for deleted.
- **Status bar:** shows the branch; click it to open the panel.

GitHub works through the [GitHub CLI](https://cli.github.com) (`gh`), so your login is used and Lean Studio never sees a token:
- **Clone:** File ▸ Clone Repository… takes `owner/repo` or a URL. For a Mathlib project, it offers to download Mathlib's prebuilt files.
- **Publish to GitHub:** creates a private repository and pushes to it.
- **Create Pull Request:** pushes the branch first if it needs to, then shows the PR's link in the panel.
- **Open on GitHub:** jumps to the current file and line on github.com.
- **Add Lean CI Workflow:** writes the standard `leanprover/lean-action` workflow, so every push is built.

### See the C, look inside goals

![The Compiled C tab: the C function Lean emits for the definition at the cursor](docs/images/compiled-c.png)

- **Compiled C, side by side.** The Compiled C tab, beside the editor, shows the C that Lean's compiler emits for the definition under the cursor: its function (`Foo.bar` becomes `l_Foo_bar`), its boxed wrapper and any helpers split off it. It follows the cursor, and compiles the text as it is in the editor, saved or not. Theorems say they have no code, since proofs are erased.
- **Subterms you can inspect.** Move the pointer over a goal and the smallest subterm under it lights up. Rest there, and Lean says what it is: its type, the term written out in full, and its documentation.
- **Pinned goals.** 📌 keeps a goal state on screen while you work elsewhere, so you can compare.

### Fixes, one at a time or all at once

![Lightbulbs in the gutter where Lean offers fixes](docs/images/lightbulbs.png)

- **Lightbulbs.** A bulb marks each line where Lean offers a fix: a "Try this", or a hint marked [apply], such as an unused `simp` argument. Click it for the fixes.
- **Fix All in File** (⌘⌥. / Ctrl+Alt+.) applies one fix for every message that has one, as a single undoable edit.
- **Automatic fixes** (Lean ▸ Apply Lean's Suggestions Automatically) is off by default. When on, it puts the answer in as soon as an `exact?`, `simp?` or `apply?` you wrote finds exactly one.

### Built for daily work

![The Sorries panel, a pinned goal, and who last changed the line](docs/images/workbench.png)

- **Sorries & TODOs.** A panel lists every `sorry`, `admit` and TODO in the project, with its declaration, including files you haven't opened. Click one: the cursor lands on it, and the tactic state shows what's left to prove there.
- **Whole-project problems.** After a build, errors and warnings from every file appear in Problems, not just from open files.
- **Auto-save and local history.** With File ▸ Auto Save on, files save a moment after you stop typing and when the window loses focus. Every save keeps a version (the last 40 per file), and File ▸ Local History brings one back as an edit you can undo.
- **Search and replace across files,** with regex groups (`$1`). Open files are changed in the editor, unsaved, for review; other files keep their previous version in local history.
- **Refactoring.** Rename a symbol across the project (F2, through Lean). Rename a module, which moves the file and rewrites every `import` of it.
- **Loogle.** Search all of Mathlib by name or by the shape of a type (`_ * (_ ^ _)`, `|- tsum _ = _`) from the Library tab. The Library also links any declaration to its documentation page.
- **Blame.** The status bar says who last changed the current line, when, and in which commit.
- **Tasks.** ⌘⇧B / Ctrl+Shift+B runs `lake build`, `lake test`, `lake lint`, any executable or Lake script; Lean ▸ Run Shell Command runs anything else in the project.
- **Getting around.** Back and Forward after any jump (⌃- / ⌃⇧- on macOS, Alt+← / Alt+→ elsewhere). F8 and ⇧F8 go to the next and previous problem.
- **Imports that changed.** When a file you import changes, a banner offers to rebuild the imports and check the file again (what other editors call Restart File).
- **Add import.** On an "unknown identifier", the lightbulb looks the name up on Loogle and offers `import` of the module that defines it.
- **Files.** Right-click in Files to create a file or folder, rename (a Lean file is renamed as a module, imports and all), move to the trash, reveal it, open a terminal there, or copy its path. Drop files or a folder on the window to open them.
- **Settings, windows, resilience.** Preferences (⌘, / Ctrl+,) has every setting in one place. File ▸ New Window opens a second project. If Lean crashes it is started again, and an unexpected error is logged instead of closing the app.
- **Your layout.** Hide the sidebar (⌘⌥B), the bottom panel (⌘J) or the goals (⌘⌥I), or use zen mode (⌘⌥Z) for just the editor and the goals. There's also word wrap (⌥Z). Each file reopens with the cursor where you left it, and the file you were on comes back when the app starts.
- **A terminal.** ⌃` opens your shell in the bottom panel, in the project's folder, with `lake` and `lean` on its path: colours, full-screen programs, a scrollback, ⌘C / ⌘V (Ctrl+Shift+C / V) to copy and paste. *Open in Terminal* in Files opens it in that folder.
- **Where you are.** While the start of a namespace, section or proof is scrolled out of view, its first line stays pinned at the top of the editor (sticky scroll). Above the editor, breadcrumbs name the file and the namespace, sections and declaration the cursor is in; click one to go to it. Beside it, a minimap shows the whole file, with errors, warnings and slow declarations marked; click or drag it to scroll.
- **Diffs side by side.** *Git: Compare with the Last Commit*, *File ▸ Compare with a Saved Version*, and *Compare Side by Side* on a change in the Git panel show the two versions in panes that scroll together, each line level with its counterpart, the changed part of a line brighter. F7 steps through the changes.
- **Merge conflicts.** In a file git left conflicted, each side is tinted and its first line has **Keep mine**, **Take theirs** and **Keep both**; each is one edit you can undo.
- **Markdown preview.** *View ▸ Markdown Preview* shows the Markdown file being edited (a README, blueprint notes) as it will read, in the right column, and follows your edits. Links open in the browser, or in the editor for files of the project; images come only from disk.

### The editor knows what Lean knows

- **Semantic highlighting.** Bound variables and fields are coloured as Lean classifies them, which a grammar can't do. Deprecated names are struck through.
- **Typeset math in comments.** The LaTeX in a docstring (`$\sum_{k=1}^n k$`, `\frac{a}{b}`, matrices, `cases`) is drawn as maths in the editor, on the text baseline, and `**bold**` and `*italic*` show without their asterisks. The caret on a formula brings its source back. Settings turns it off.
- **Inlay hints.** What Lean fills in for you shows in the text, dimmed and boxed, such as `{α}` for a type variable it binds automatically.
- **Every use of the name under the cursor** is highlighted, by Lean's own resolution rather than a text search.
- **Who Uses This / What This Uses** (⌘⌥H / Ctrl+Alt+H). Lean's call hierarchy lists every declaration that uses the one at the cursor, at the place it uses it, and everything it uses.
- **Trace trees.** A message from `set_option trace.… true` is a tree you expand one step at a time in the Tactic State. Lean sends each level only when you open it, so even huge traces (instance search, `simp`) stay fast. Failed steps are marked in red.

![Inlay hints, semantic colours, the callers of square, and an instance-search trace expanded](docs/images/editor-intelligence.png)

### Lean's own infoview, widgets and all

The **Infoview** tab, next to Goals, is the infoview VS Code uses (the official `@leanprover/infoview`), inside Lean Studio's window. It follows the cursor and renders what that infoview renders. That includes user widgets such as those from **ProofWidgets**, because it's the same infoview loading them the same way. When Lean shows a widget at the cursor, the Tactic State says so with a **Widget** button that opens the tab. The tests check a widget defined in a Lean file, rendered in the window.

The tab uses the system's own web view: WebKit on macOS, WebView2 on Windows (built into Windows 10 and 11), WebKitGTK on Linux. On a Linux without WebKitGTK (`libwebkit2gtk-4.1`), the tab says so and offers the browser. *View ▸ Lean Infoview in Browser* opens the same infoview in a browser tab, on any system.

The infoview shares Lean Studio's Lean server, so nothing starts twice. "Try this", "go to definition" and "insert" from it act on Lean Studio's editor, and links in it open in your browser. It only accepts connections from this machine, with a secret token in the page's address. The Tactic State panel stays the everyday view.

![Lean's own infoview in the browser, rendering a user widget from a Lean file open in Lean Studio](docs/images/infoview-widgets.png)

### For Mathlib contributors

What CI and reviewers check, before you push:

- **Remove Unused Imports** (*Lean ▸ Remove Unused Imports*) takes out the imports a file doesn't need, as one undoable edit, and says why for each: nothing uses it, or another import already brings it in. Lean elaborates the file, and every constant, tactic, macro and notation it uses is traced to its module, so an import needed only for `ring` or a notation stays. It works on any file, not only `module` files like `lake shake`. It takes seconds on Mathlib files.
- **Sort Imports** (*Lean ▸ Sort Imports*) puts each run of `import` lines in the header in order by module name and drops repeats, as Mathlib's style asks, leaving comments, blank-line groups and the body alone.
- **Tidy Whitespace and Check Style** (*Lean ▸ Tidy Whitespace and Check Style*) holds a file to Mathlib's text rules: trailing whitespace, tabs, CRLF and the final newline are fixed in one undoable edit, and lines over 100 characters are listed for you to break.
- **Tidy File** does Sort Imports and the whitespace fixes in one edit; in a Mathlib project it also reports a missing copyright header or module docstring and theorem names that start with a capital, and **Add Mathlib Copyright Header** writes the header for you.
- **What This Branch Changed Mathematically** lists the theorems a branch adds, removes and restates since `main`, with proofs ignored, as Markdown for the pull request: what a reviewer reads first.
- **Sorry Burndown** draws the project's `sorry` count over its last 30 commits as a sparkline and names the commits that moved it, straight from Git, with nothing built.
- **Project Health Summary** counts the project's files into a report: size, sorries and TODOs, doc-comment coverage, deprecations and style problems, and where the most is left to do.
- **Find Duplicate Theorem Statements** lists theorems of the project that state the same thing under different names, with each one's file and line.
- **Merge Consecutive rw / intro Steps** turns `rw [a]` then `rw [b]` (or `simp_rw`, or two `intro`s) into one line, where that cannot change the proof.
- **Suggest a Name for This Theorem** works out the name Mathlib's scheme would give a theorem from its statement (`a + b = b + a` is `add_comm`; `a ≤ b → b < c → a < c` is `lt_of_le_of_lt`) and says whether yours matches.
- **Copy as a Zulip Message** (*File ▸ Copy as a Zulip Message*) puts the file in a `lean` fence with Lean's errors and warnings in a quote under it, ready to paste into the Lean Zulip chat.
- **Wrap Long Comment Lines** breaks over-long `--` comments and docstring prose at a space, the one style problem Tidy leaves to you; code is never touched.
- **Remove Deprecations Older Than Six Months** deletes the deprecated aliases whose `(since := "…")` is old enough, with their doc comments, in one undoable edit; Tidy File in a Mathlib project also lists public definitions with no doc comment.
- **Lint File** runs the linters CI runs and lists what they find in Problems. In a Mathlib project that's Mathlib's standard set, its style linters among them. Wherever Batteries is available it also runs Batteries' environment linters: missing docstrings, `simp` normal form, unused arguments. Elsewhere it runs every linter Lean has.
- **Find Similar Proofs** lists theorems whose proofs are the same, or nearly, up to the names of the variables they introduce: a tactic script copied and edited, or one argument made twice. Groups are listed with the ones a shared lemma would save most first, each member is a Problem you can click, and each group says how the statements differ. Same statement means a duplicate; different statements, the argument may deserve a lemma; a family of variants (`sum_push`, `prod_push`) is usually on purpose and is listed last. It compares text (comments dropped, local names numbered, four-token runs), so nothing has to be built first, and it cannot see two different scripts that close the same goal; lean-linter's `proof-clone` reads the compiled terms. MCP: `similar_proofs`.
- **Compare Proof at Caret With Its Closest Match** takes the theorem the caret is in, finds the proofs in the project most like it, and shows the closest one beside it: how alike they are, how the statements differ, the proofs token by token (what both have, what only one has), and, when the files are built, whether Lean's compiled statements and proofs are the same term and how many lemmas they share. The MCP tool `compare_proofs` does the same for any two theorems by name.
- **Check Names and Docstrings** runs [lean-linter](https://github.com/keithadler/lean-linter) on the file's module and lists what the type checker cannot see in Problems: names that say the opposite of their statements, docstrings that name declarations that no longer exist, duplicates, dead private code. It reads the compiled module, so build first; the first run builds the newest lean-linter with the project's Lean version and keeps it (0.5.2 if GitHub cannot be reached); it now includes `proof-clone` and `proof-variant`. The MCP tool is `lean_linter`.
- **Renames keep the old name working.** After Rename Symbol on a declaration, Lean Studio offers to add `@[deprecated (since := "…")] alias old := new` after it, as Mathlib asks. Without Batteries it writes the core Lean equivalent.
- **The library root stays complete.** A new file is added to its library's root file when that imports every module (as `Mathlib.lean` does), and a deleted one is taken out. *Import Every Module in the Library Root* adds any that are missing, like `lake exe mk_all`.
- **In the Mathlib repository,** *Get Mathlib Cache for Open Files* fetches only what the open files need.
- **Heartbeat regressions fail CI, not review.** `leanstudio --profile-check --against main` profiles every Lean file changed since `main`, and the files that import them (a new `simp` lemma or instance usually slows down its users, not its own file), in heartbeats, as they are now and as they were on `main`, and fails when a declaration costs more than 10% extra (and at least 1,000 heartbeats more) or uses more than half its `maxHeartbeats` (its own `set_option maxHeartbeats … in`, or the default). For the "before", `main` is checked out in a worktree under `.lake` and built there, sharing the project's dependencies, so Mathlib is not built again; `--dependents 0` skips that and checks only the changed files. Heartbeats are the same on every run and machine, so a failure is a real change, never noise. It prints a Markdown table, and adds it to the job summary on GitHub Actions. The thresholds are options (`--profile-check --help`); **Profiler ▸ Check for Regressions** runs it in the app, and AI assistants have it as `profile_check`.

  ```yaml
  - uses: actions/checkout@v5
    with:
      fetch-depth: 0   # the check reads main's version of each file
  - run: lake build
  - run: leanstudio --profile-check --against origin/main
  ```

### Editing like a pro

- **Split editor.** *View ▸ Split Editor* (⌘\\ / Ctrl+\\) shows two files, or two places in one, side by side. The side you're typing in is the one the Tactic State and every command follow.
- **Several cursors.** ⌘D (Ctrl+D) adds the next occurrence of the selection, ⌘⇧L (Ctrl+Shift+L) selects every occurrence, ⌘⌥↑/↓ (Ctrl+Alt+↑/↓) add a cursor above or below, and ⌥-click (Alt+click) adds one anywhere. Typing, Backspace and Delete happen at every cursor, as one undo step. ⌥-drag (Alt+drag) selects a column.
- **Your own shortcuts.** *View ▸ Keyboard Shortcuts File* opens `keybindings.json`, which binds any command in the command palette to any key: `{ "key": "Cmd+Alt+L", "command": "Lean: Lint File (the linters CI runs)" }`. `Cmd` means ⌘ on a Mac and Ctrl elsewhere. It starts with every command listed, and applies when you save it.
- **A project's own commands.** `.leanstudio/commands.json` in a project lists commands that belong to it: a program and its arguments, with `${file}`, `${module}`, `${line}`, `${word}`, `${selection}` and `${root}` filled in from where you are. Each shows in the command palette as *Project: …*, runs in the project folder with its output in Output, and can be bound to a key. *Project: Edit This Project's Commands* starts the file with an example.
- **Projects on another machine.** For a project that lives on a bigger machine (a workstation, a cluster node, a cloud box), *Remote: Open a Project on Another Machine (SSH)* runs Lean's server, Lake and elan there over SSH while you edit the files through a local mount of the folder (sshfs, or a network drive). Every path is rewritten both ways, so the editor, goals, Problems, go-to-definition and build output all name local files. Lean Studio runs `lake --version` there first, and remembers the project; the status bar says where Lean runs. SSH must log in without a password (a key or an agent), and elan must be installed on the remote machine. Tenet reads the build through the mount.
- **Dev containers and WSL.** A project with a `.devcontainer/devcontainer.json` (the format VS Code and Codespaces use) can run its Lean inside the container: *Remote: Use the Dev Container* finds it running (or starts it with the `devcontainer` command line), checks Lake there, and remembers the choice. The container mounts the folder, so nothing else is needed. On Windows, a folder in WSL (`\\wsl.localhost\Ubuntu\…`) runs its Lean inside WSL by itself.
- **Plugins.** A plugin is a .NET class library built against `LeanStudio.Plugins` (which depends on nothing else). Lean Studio loads plugins from the `plugins` folder in its settings folder at start, each in a load context of its own, and says in Output which loaded and why any didn't. A plugin adds commands to the palette (which keybindings.json can bind), reads and edits the file in the editor, reads Lean's messages, checks Lean with the project's Lean and dependencies, runs programs in the project folder, and hears when files open and save. [samples/Plugins/HelloLean](samples/Plugins/HelloLean) is a small, complete one, with how to build and install it; [samples/Plugins/LeanOut](samples/Plugins/LeanOut) is a larger one that puts the [leanout](https://github.com/keithadler/leanout) exporter in the palette: the axioms a declaration rests on, and a second-kernel check of it, from the caret. Plugins run with Lean Studio's permissions, like editor extensions: install only ones you trust.
- **Screen readers.** The editor is announced as an edit field named after its file, with its text readable, and every button, box and list has a spoken name. The tests check this through the accessibility API VoiceOver and Windows' UI Automation use.
- **Emacs keys.** *View ▸ Emacs Keys* turns on C-f/b/n/p/a/e, M-f/b, C-k and C-y (kills in a row add up, and go to the clipboard), the mark and region (C-SPC, C-w, M-w, C-x C-x), C-/ to undo, C-s to search, and C-x C-s to save.

### Vim mode

*View ▸ Vim Mode* (or Preferences) makes the editor modal:
- **Modes:** normal, insert, visual and linewise visual. The current mode is in the status bar, with a block cursor in normal mode.
- **Motions:** `h j k l w b e W B E 0 ^ $ gg G f t F T ; , % { }`, with counts.
- **Operators:** `d c y > <`, with any motion or text object: `iw aw ip`, and every bracket and quote pair, including Lean's `⟨⟩`, so `ci⟨` rewrites an anonymous constructor.
- **Editing commands:** `x X D C Y s S r J ~ p P o O i a I A`.
- **Undo, repeat and search:** `u` and Ctrl-R through the editor's own undo, `.` to repeat, and `/ ? n N * #`.
- **Ex commands:** `:w :q :wq :x :N`.

⌘ and other Ctrl shortcuts stay the app's, and Unicode input (`\alpha`) works in insert mode as usual.

### Everything else a Lean IDE needs

- **Lean-aware editor**:
  - Lean 4 syntax highlighting, with `sorry` flagged.
  - Squiggles under errors and warnings.
  - An amber gutter bar while Lean elaborates.
  - Hovers with type signatures and docstrings, and for any symbol, how to type it (hover `⊢`: "Type ⊢ with \\|- or \\vdash").
  - Completion (Ctrl+Space, or after `.`).
  - Brackets, including `⟨⟩`, `⦃⦄` and `⟦⟧`, close themselves; typing the closer steps over it, and backspace removes an empty pair. The bracket matching the one at the cursor is highlighted.
  - Enter indents the next line, two spaces deeper after `:= by`, `where`, `=>` or `do`.
  - Folding for declarations, namespaces and comments.
  - Toggle comments (⌘/ / Ctrl+/), find and replace, and go to line.
- **Navigation**:
  - Go to definition (F12 or ⌘/Ctrl-click).
  - Find references (⇧F12) and rename a symbol across the project (F2).
  - An **Outline** of the file's declarations.
  - **Go to File** (⌘P / Ctrl+P), **Go to Symbol** across the project and its dependencies (⌘T / Ctrl+T), and **Find in Files** with regex (⌘⇧F / Ctrl+Shift+F).
- **Command palette** (⌘⇧P / Ctrl+Shift+P): every command, by name.
- **Unicode input**: type `\alpha`, `\to`, `\forall`, `\N`, `\<`, `\_1` and get `α → ∀ ℕ ⟨⟩ ₁`.
  - About 430 abbreviations, with a pop-up list of matches as you type.
  - An abbreviation converts as soon as it can't be extended any further. Space or Tab converts it immediately.
- **Projects**:
  - Create a Lake project from a template: library, library plus executable, executable, or Mathlib library.
  - Open any folder or file.
  - Build, clean, update dependencies, and fetch Mathlib's prebuilt cache without leaving the app.
- **Toolchains**:
  - See what elan has installed, and install `stable`, `nightly` or any version.
  - Hear when a newer stable Lean is out, and move the project to it in one click: install, pin in `lean-toolchain`, restart Lean. Only for a project that depends on nothing; one that requires Mathlib or another package has to keep the Lean its dependencies were built for. It checks GitHub once per run, and not at all when update checks are off.
  - **Try a newer Lean before you move to it** (*Lean ▸ Try a Newer Lean (on a copy)…*, or `leanstudio --try-upgrade` in a terminal or a nightly CI job). A copy of the project under `.lake/leanstudio/upgrade` is moved to the newest stable Lean (for a project that uses Mathlib, to whatever `lake update` brings, and Mathlib's Lean) and built. You get what broke, by file and line: the errors; the names the new version deprecates, with Lean's replacement; and for each name it no longer has, the names it does have that it likely became, marked *same statement* when one states exactly what the old one did. Then, and only if you say so, the project moves: `lean-toolchain` and `lake-manifest.json` are replaced (the old ones are kept, and *Undo Last Dependency Update* puts them back) and the deprecated names are renamed. `--to v4.35.0` tries a particular version; the exit code is 0 when it builds cleanly, so a scheduled job can tell you the day a new Lean breaks the project. AI assistants have it as `try_upgrade`.
  - Pin a toolchain to the project, which writes `lean-toolchain` and restarts Lean on it.
  - Set elan's default.

  ![The toolchains panel](docs/images/toolchains.png)
- **Problems** and **Output** panels, recent projects, and dark and light themes. Open files are restored the next time the app starts.

![The light theme](docs/images/light-theme.png)

## AI in the editor, on your own computer

Lean Studio has an AI of its own, and it prefers one that runs on your computer, so your code stays there:

- **Apple's on-device model** on macOS 27 with Apple Intelligence on. Lean Studio reaches it through the `fm` command macOS 27 ships (`fm serve`, or `fm respond`), with nothing to install and nothing sent anywhere.
- **Ollama, LM Studio, llama.cpp's `llama-server`, or MLX's `mlx_lm.server`**, found at their usual addresses when one is running. With several models, one trained for Lean (DeepSeek-Prover, Kimina, Goedel) comes first, then ones trained for code or maths.
- **A cloud model** only if you choose one: Claude with your Anthropic API key, or any OpenAI-compatible service (OpenAI, Gemini, OpenRouter, a vLLM box) at an address you give. Keys go in the macOS Keychain (the keyring on Linux), never in settings.json. The automatic choice never falls back to the cloud unless you allow it.

**AI ▸ Choose a Model…** shows what it found and lets you pick. What the AI does:

1. **Suggests proofs, and Lean checks them.** *AI ▸ Ask AI to Prove This Sorry* (⌘⌥A / Ctrl+Alt+A) sends the goal and the declaration, asks for several proofs, and runs every one in Lean from the sorry's own state, the way Prove It runs its portfolio. Only proofs Lean accepts with no `sorry` left are offered, ✦-marked, shortest first; a click puts one in the file, laid out on its own lines if it has several. An invented lemma costs a failed trial, never a wrong proof. If nothing works, it asks once more with the rejected attempts listed.
2. **Steps in when Prove It is stuck.** When no tactic in Prove It's portfolio closes a goal, the card asks the AI too (turn this off in the AI menu), or offers *✦ Ask AI for a proof* on any goal it couldn't close.
3. **Explains.** *AI ▸ Explain This* explains Lean's error at the cursor (what it means, why, and the fix), or else the goal.
4. **Answers questions.** *AI ▸ Ask AI…* (⌘⌥K / Ctrl+Alt+K) opens a conversation that starts with the code around the cursor, the goal and Lean's messages there. Code in an answer has *Insert at Cursor*, and Lean checks it the moment it lands.

Prompts are sized to the model: Apple's on-device model sees 4096 tokens, so it gets the goal and the declaration; a large model gets more of the file.

## Use it with AI assistants

Lean Studio is also an **MCP server**, so Claude Code, Gemini CLI, Codex, Grok CLI, Cursor, or any other assistant that speaks the [Model Context Protocol](https://modelcontextprotocol.io) can use Lean itself while it works, instead of guessing whether its Lean is right. The same binary does both: `LeanStudio --mcp` runs the server with no window.

**Connect one:** open **AI ▸ Connect an AI Assistant…** in Lean Studio.
- Claude Code, Gemini CLI and Codex have a one-click **Set up** button.
- Every assistant gets a snippet to copy, including ones not listed.

Or do it by hand:

```bash
claude mcp add --scope user leanstudio -- /path/to/LeanStudio --mcp
```

For Gemini CLI (`~/.gemini/settings.json`), Grok CLI, Cursor and most others, add the server to the tool's MCP configuration:

```json
{ "mcpServers": { "leanstudio": { "command": "/path/to/LeanStudio", "args": ["--mcp"] } } }
```

For Codex (`~/.codex/config.toml`):

```toml
[mcp_servers.leanstudio]
command = "/path/to/LeanStudio"
args = ["--mcp"]
```

On macOS the path is `/Applications/Lean Studio.app/Contents/MacOS/LeanStudio`. From source, the command is `dotnet` and the arguments are `["path/to/LeanStudio.dll", "--mcp"]`.

**What the assistant gets:**

| Tool | What it does |
|---|---|
| `check_file` | Elaborates a file and waits for Lean. Returns every error, warning and `#eval` result with its line and column. Can check unsaved text. |
| `goals` | The goals and hypotheses at a line and column, marking what the tactic there added or removed. |
| `proof_steps` | Every step of a tactic proof, with the state after it and what it changed. |
| `hover` | The type and documentation at a position. |
| `suggestions` | Lean's "Try this" results for `exact?`, `apply?`, `simp?` and `rw?` on a line. It can apply the one chosen and re-check the file. |
| `references` | Every use of a name across the project. |
| `run_lean` | Runs a snippet (`#eval`, `#check`, `#print axioms`) inside the project, so its imports work. |
| `build`, `verify` | `lake build`, then Tenet's independent check of every declaration: verified, rests on `sorry` or an axiom, or rejected. |
| `try_upgrade` | Try a newer Lean (or Mathlib) on a copy of the project: what broke, by file and line, with Lean's replacements for deprecated names and likely new names for removed ones; `adopt` moves the project. |
| `proved_about`, `spec_coverage`, `explain_declaration` | What the theorems state about a definition, in plain English; which definitions no theorem's statement uses, directly or through other definitions; any declaration read aloud. |
| `assurance_report` | What can be relied on, in one report: proved outright, resting on `sorry` or project axioms, trusting compiled code (`native_decide`), rejected, and the trust surface (`implemented_by`, `extern`, `unsafe`, `partial`, `opaque`). Markdown, JSON, SARIF or HTML. |
| `search_declarations`, `declaration`, `axioms` | Read the compiled library, Mathlib included. |
| `prove` | Tries a portfolio of tactics on each `sorry` in a file and reports which ones close it. It can write the first that works in place of each `sorry`. When nothing works, it looks for a counterexample. |
| `why_not_proved` | For a theorem that rests on `sorry` or an axiom, the chain of lemmas down to it, with file and line. |
| `profile` | How long each declaration takes Lean (or how many heartbeats), costliest first: the costliest step in each, the path down Lean's trace to it, the tactic lines the time is spent on, Lean's categories, and optionally the simp lemmas, instances and unfoldings it uses. It can profile one declaration, take the median of several runs, and compare with another version of the file. |
| `profile_check` | The regression check CI runs: every file changed since a revision, profiled in heartbeats now and then, and each declaration that got costlier or is near its `maxHeartbeats`. |
| `search_mathlib` | Finds Mathlib results from a plain-English description (LeanSearch). |
| `export_walkthrough` | Writes a step-by-step proof walkthrough web page, and returns a Lean 4 web editor link. |
| `extract_lemma` | Turns the goal at a `sorry` into a lemma of its own, with the hypotheses it needs, and uses it there. |
| `project_map` | The project's proof state, and the sorries and axioms the most declarations depend on. |
| `ffi_bindings` | Every `@[extern]` and the C function behind it, what doesn't match, and C stubs for the missing ones. |
| `project_info`, `toolchains` | The project's layout, toolchain and build state. |
| `studio_context` | What *you* are looking at in Lean Studio: file, cursor, selection, goals, messages. |
| `studio_show` | Opens a file at a line in your Lean Studio window, so you can review what it did. |

The assistant edits files on disk the way it always does. Open files in Lean Studio reload when it changes them; files with your own unsaved edits are left alone. The server also tells the assistant how to work: check after every edit, and don't call anything proved while `sorry` remains.

This is tested with a real assistant. Claude Code, given the sample project and only these tools, proved `unfinished` by induction. It confirmed the proof with `check_file`, built the project, and got Tenet's verdict: verified.

## Install

Lean Studio needs **[elan](https://github.com/leanprover/elan#installation)**, Lean's toolchain manager. elan is the standard way to install Lean, so you may have it already. If not, Lean Studio offers to install it for you with the official installer, together with the latest stable Lean. Lean Studio has the right Lean version for each project installed through it.

Every build is self-contained, so nothing else needs installing. Pick whichever way suits you:

| | macOS | Windows | Linux |
|---|---|---|---|
| **Package manager** | [Homebrew](#homebrew-macos) | [winget](#winget-windows) | [AppImage](#appimage-linux) |
| **Download** | [`.zip` with `Lean Studio.app`](#download) | [`.zip`](#download) | [`.tar.gz`](#download) |

### Homebrew (macOS)

```bash
brew install --cask keithadler/tap/lean-studio
```

This installs `Lean Studio.app` for Apple silicon or Intel, and puts `leanstudio` on your PATH (for `leanstudio --mcp` in AI assistants' settings; `leanstudio --help` lists the options). `brew upgrade` keeps it current. The cask lives in [keithadler/homebrew-tap](https://github.com/keithadler/homebrew-tap) ([docs/packaging/homebrew.md](docs/packaging/homebrew.md)). Until releases are notarized, macOS asks you to allow the app on first launch (see [Unsigned builds](#unsigned-builds)).

### winget (Windows)

```powershell
winget install KeithAdler.LeanStudio
```

This installs the x64 or ARM64 build and puts `leanstudio` on your PATH; `winget upgrade` keeps it current. It works once the package is accepted into the winget repository ([docs/packaging/winget.md](docs/packaging/winget.md)).

### AppImage (Linux)

One file that runs on most distributions, for x86_64 and aarch64. Download `LeanStudio-<version>-x86_64.AppImage` (or `-aarch64.AppImage`) from the [Releases](../../releases) page, then:

```bash
chmod +x LeanStudio-*.AppImage && ./LeanStudio-*.AppImage
```

It doesn't need FUSE 2 on the host. AppImages are attached to releases after 0.5.0 ([docs/packaging/appimage.md](docs/packaging/appimage.md)).

### Download

Every release on the [Releases](../../releases) page has:

| Platform | File |
|---|---|
| macOS (Apple silicon / Intel) | `LeanStudio-<version>-osx-arm64.zip` / `-osx-x64.zip` contains `Lean Studio.app` |
| Windows (x64 / ARM64) | `LeanStudio-<version>-win-x64.zip` / `-win-arm64.zip`: run `LeanStudio.exe` |
| Linux (x64 / ARM64) | `LeanStudio-<version>-linux-x64.tar.gz` / `-linux-arm64.tar.gz`: run `LeanStudio` |

Lean Studio checks GitHub for a newer release once a day and offers to download it (Help ▸ Check for Updates…; you can turn the automatic check off there).

### Unsigned builds

Until releases are code-signed ([docs/packaging/signing.md](docs/packaging/signing.md)), your system asks you to confirm the first launch:

- **macOS**: if macOS says it can't check the app, open **System Settings ▸ Privacy & Security** and click **Open Anyway** for Lean Studio. On macOS 14 and earlier, you can also right-click the app and choose **Open**.
- **Windows**: choose **More info → Run anyway** in SmartScreen.

## How it works

```mermaid
flowchart LR
    subgraph Studio["Lean Studio (.NET, Avalonia)"]
        Editor["Editor<br/>highlighting · Unicode input · hovers"]
        Info["Tactic state<br/>goals · diff · proof steps"]
        Nav["Declaration navigator"]
        Verify["Tenet panel<br/>gutter verdicts"]
    end
    Server["Lean's language server<br/>lake serve / lean --server"]
    Lake["Lake<br/>lake build"]
    Olean[(".olean files")]
    Tenet["Tenet kernel<br/>(in process)"]

    Editor <-- "LSP + Lean RPC" --> Server
    Info <-- "getInteractiveGoals" --> Server
    Verify --> Lake --> Olean
    Olean --> Tenet
    Tenet --> Verify
    Tenet --> Nav
```

Lean Studio divides the work so it never has to trust itself about Lean:

- **Elaboration is Lean's.** Lean Studio talks to Lean's own language server (`lake serve` in a Lake project, `lean --server` elsewhere) over LSP and Lean's RPC protocol. Goals come from `Lean.Widget.getInteractiveGoals`, which is where the before/after diff flags come from. So tactics, macros, notation and Mathlib behave exactly as they do under `lake build`.
- **Checking is Tenet's.** Tenet is an independent implementation of the Lean 4 kernel in C#, and it runs in the same process. It memory-maps the `.olean` files Lake produced and type-checks every declaration again. It also computes each declaration's axioms without relying on Lean's own `#print axioms`.

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and elan. [CONTRIBUTING.md](CONTRIBUTING.md) has the full setup, and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains how the code is organized.

```bash
git clone --recurse-submodules https://github.com/keithadler/leanstudio
```

Tenet is a git submodule. If you cloned without `--recurse-submodules`, run `git submodule update --init --recursive` before building.

```bash
cd leanstudio && dotnet run --project src/LeanStudio.App
```

You can pass a folder or a `.lean` file as an argument to open it on start: `dotnet run --project src/LeanStudio.App -- path/to/project`.

To build a self-contained release for one platform:

```bash
packaging/publish.sh osx-arm64
```

The runtime IDs are `osx-arm64`, `osx-x64`, `win-x64`, `win-arm64`, `linux-x64` and `linux-arm64`. The zip or tarball lands in `artifacts/`; on macOS the script also assembles `Lean Studio.app`.

### Tests

```bash
dotnet test --project tests/LeanStudio.Tests
```

The tests run against a **real Lean server** and a **real Lake build**, on the toolchain `leanprover/lean4:v4.37.0-rc1` (`elan toolchain install leanprover/lean4:v4.37.0-rc1`). They also speak MCP to the server, carry a request across the bridge, and check that the Gemini and Codex setup keeps everything else in those config files. They start `lean --server`, check the goals, hypotheses and diff flags at known positions, build `samples/Proofs`, and confirm Tenet's verdicts on it. When Lean isn't installed, the tests that need it are skipped.

```bash
dotnet run --project tools/LeanStudio.Snapshot -- . snapshots
```

This drives the **whole app** without a display, against a live Lean server. It opens a project, waits for elaboration, and reads the goals. It then plays an AI assistant: it asks the window for your context, moves your cursor, and edits the file on disk to check that the editor reloads. Finally it builds, verifies with Tenet, searches the navigator and types Unicode abbreviations. It saves a screenshot at each stage (the images in this README come from it) and fails if anything doesn't behave. CI runs it on macOS and Linux.

### Layout

| Path | What it is |
|---|---|
| `src/LeanStudio.Lsp` | JSON-RPC and LSP client for Lean's server, including Lean's goal and RPC extensions |
| `src/LeanStudio.Core` | Projects, Lake, elan, proof-step analysis, Unicode abbreviations, Tenet verification and navigation, and the workbench and bridge that AI assistants drive |
| `src/LeanStudio.Mcp` | The MCP server and its tools (`LeanStudio --mcp`) |
| `src/LeanStudio.Plugins` | The plugin API: what a compiled plugin implements and the host it talks to |
| `src/LeanStudio.App` | The Avalonia desktop app |
| `tests/LeanStudio.Tests` | Unit tests and integration tests against real Lean |
| `tools/LeanStudio.Snapshot` | Headless end-to-end run with screenshots |
| `external/tenet` | [Tenet](https://github.com/keithadler/tenet), as a git submodule |
| `samples/` | Small Lean projects the tests and snapshots use, and an example plugin |
| `docs/` | The architecture guide, and the screenshots in this README |
| `packaging/` | Release scripts, the macOS bundle template, icons, the Linux desktop entry |

The build generates XML documentation for every project in `src/`, and a public type or member without a `///` comment fails it, so hovering anything in an IDE gives its documentation.

## Keyboard shortcuts

| Action | macOS | Windows / Linux |
|---|---|---|
| Build | ⌘B | Ctrl+B |
| Verify with Tenet | ⌘⇧V | Ctrl+Shift+V |
| Go to definition | F12 or ⌘-click | F12 or Ctrl-click |
| Show declaration in the Library | ⌘⇧D | Ctrl+Shift+D |
| Command palette | ⌘⇧P | Ctrl+Shift+P |
| Go to file / Go to symbol | ⌘P / ⌘T | Ctrl+P / Ctrl+T |
| Find in files | ⌘⇧F | Ctrl+Shift+F |
| Quick fix / Try this | ⌘. | Ctrl+. |
| Prove It (tactics on the sorry at the cursor) | ⌘⌥P | Ctrl+Alt+P |
| Ask AI to prove the sorry at the cursor (Lean checks it) | ⌘⌥A | Ctrl+Alt+A |
| Ask AI about the code at the cursor | ⌘⌥K | Ctrl+Alt+K |
| REPL at the cursor | ⌘⌥R | Ctrl+Alt+R |
| Profile the file | ⌘⌥T | Ctrl+Alt+T |
| Who uses this (callers) | ⌘⌥H | Ctrl+Alt+H |
| Find references / Rename | ⇧F12 / F2 | Shift+F12 / F2 |
| Insert a snippet | Learn ▸ Insert a Snippet… | Learn ▸ Insert a Snippet… |
| Fix all in file | ⌘⌥. | Ctrl+Alt+. |
| Run a task | ⌘⇧B | Ctrl+Shift+B |
| Toggle sidebar / panel / goals | ⌘⌥B / ⌘J / ⌘⌥I | Ctrl+Alt+B / Ctrl+J / Ctrl+Alt+I |
| Zen mode / word wrap | ⌘⌥Z / ⌥Z | Ctrl+Alt+Z / Alt+Z |
| Completion | Ctrl+Space | Ctrl+Space |
| Toggle comment | ⌘/ | Ctrl+/ |
| Restart Lean | ⌘⇧R | Ctrl+Shift+R |
| Save / Save all | ⌘S / ⌘⇧S | Ctrl+S / Ctrl+Shift+S |
| Open file / New file / Close | ⌘O / ⌘N / ⌘W | Ctrl+O / Ctrl+N / Ctrl+W |
| Find / Go to line | ⌘F / ⌘L | Ctrl+F / Ctrl+G |

## Status

Lean Studio is at **1.9**, and the [changelog](CHANGELOG.md) lists what is new in each release. The whole workflow works end to end and is tested against real Lean 4.37.0-rc1. It has been used by hand on macOS; on Windows and Linux it is built and tested by CI. Known gaps:

- User widgets render in the Infoview tab, not in the Tactic State panel, which shows Lean's interactive text. On Linux the tab needs WebKitGTK; without it, widgets open in the browser.
- Tenet's badges describe the last build. After you edit a file, rebuild to refresh them.
- Release builds aren't signed or notarized.

## Documentation

| Document | What it covers |
|---|---|
| [README](README.md) (this page) | What Lean Studio does, installing it, connecting AI assistants |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | How the code is organized: the projects (the plugin API and the MCP server included), how each feature talks to Lean, Lake, Tenet and AI models, diagrams of the edit and build loops, settings, files and environment variables, the tests, where to start for common changes, and the conventions the code follows |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Building, running the tests and the headless snapshot run, and what a good change looks like |
| [CHANGELOG.md](CHANGELOG.md) | What changed in each release |
| [samples/Proofs](samples/Proofs) | The small Lake project the tests, the snapshot run and the screenshots use |
| XML doc comments in `src/` | Every public type and member, documented where it is defined |

## Author

Lean Studio is created and maintained by **Keith Adler**, [@keithadler](https://x.com/keithadler) on X, who also wrote [Tenet](https://github.com/keithadler/tenet). Follow him there for updates.

## License

[MIT](LICENSE). Tenet, included as a submodule, is MIT OR Apache-2.0.
