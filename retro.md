# Retrospective

A log of each completed task: what was done, what went well, what didn't, and what to change going forward. Newest entries go at the top.

## Task 9 follow-ups (from the engineer's manual testing)

**Done:**
- Toggle checks didn't show; no icon drew at all (see the Task 9 entry below).
- Sort kept children with their parents but never sorted them. Nobody had decided that; I left it at the top level without saying so. The engineer decided:
  - Sort sorts every level by default.
  - The editor gets a right-click menu with the edit items and Sort. In a list, Sort offers Shallow Sort, Deep Sort (each with A-Z and Z-A), and Custom Sort..., whose dialog asks how many levels to sort, counted from the top.
- `LineSorter` sorts nested list items within their parent, down to an optional number of levels. Below the top level only list items move, so text wrapped inside an item is never reordered. A list sort without a selection covers the list around the cursor.
- Writing the quote test found an older bug: indentation was measured before `>` markers, so nested lists in quotes were flattened. Fixed.
- New `ContextMenu` component and `contextMenu.js`. Menu styles moved to `MenuList.razor.css`, and `menus.js` shares its key, click, and focus handling between the bar and context menus. `MenuNavigator` gained a context-menu mode.
- Tests: 536 Core, 87 component, and 221 JavaScript tests pass. JavaScript coverage is 100%, and the `Bugadillo.UI` package is at 97.6% line and 96.2% branch coverage.
- Launched the app and right-clicked a list: the menu draws, list detection works, and the list Sort submenu opens.

**Went well:**
- Checking the real app with screenshots caught the icon bug that the component tests missed.

**Went wrong:**
- I made the child-sorting decision silently when building Sort. It should have been one of the open rules I asked about.
- My scripted keystrokes didn't reach the window, so the context menu's keyboard use (Menu key, Shift + F10, arrows) is untested in the app.

**To change:**
- When an approved rule leaves a case open (here, nested levels), ask about the case instead of picking a behavior.

### Second round

**Done:**
- A sort of a plain line, a blank line, and a list split the list around the blank line. Cause: the rule I wrote, that blank lines stay in place while lines move around them, mixed lines from different blocks. The engineer redesigned Sort around Markdown blocks (see design.md, "Sorting"):
  - lines never move between blocks;
  - comparison uses the shown text;
  - paragraphs stay whole except at hard line breaks;
  - a dialog for mixed blocks offers in-place or by-first-line sorting, with checkboxes for which contents to sort.
- I filled the cases the answers left open, to confirm with the engineer:
  - plain paragraphs alone are arranged by first line;
  - a single block has its contents sorted;
  - lists and quotes start checked, tables and code unchecked;
  - adjacent blocks move as one group.
- Lazy continuation lines now move with their list item. Before, they stayed behind as separators.
- A context menu's submenu near the bottom of the window opened above its item: the menu's upward shift is an inheriting CSS custom property, so the submenu applied it twice. Every menu now gets its own value.
- Dialogs gained checkboxes.
- Tests: 574 Core, 92 component, and 222 JavaScript tests pass. Confirmed in the app: the engineer's example, the dialog, the sorted result, and the submenu's position.

**Went wrong:**
- The blank-line rule was mine and was never asked about; the same miss as the first round.
- Clicking blind at a guessed menu position in the app ran Comment on the test note. It was undone, and nothing is saved yet, but next time I'll screenshot before clicking.

**To change:**
- When driving the app, screenshot before each click whose target I haven't seen.

### Third round

**Done:**
- The engineer confirmed sorting works. Sort's dialog was cleaned up:
  - just the title, no message;
  - the checkboxes on one evenly spaced line while they fit, otherwise one per line;
  - the choices as links, one per line;
  - Cancel replaced by a close button (×) in the corner.
- Dialogs gained a layout (`Buttons` or `Links`) and an optional message. Only Sort uses `Links`; the other dialogs are unchanged.
- CSS can't decide "all on one line or one per line" when the threshold depends on the labels, so a small script (`wwwroot/layout.js`) checks whether the row overflows and stacks it.
- Fixed in passing:
  - Enter on a focused dialog button picked the default choice, because the dialog's Enter handler ran before the button's click. Enter is now left to the focused button.
  - A dialog's `max-width` measured only the content box, so a dialog could fill the whole window. It now uses `border-box`.
- Tests: 574 Core, 97 component, and 223 JavaScript tests pass. Confirmed in the app: the dialog's look, the close button, stacking in a narrow window and back on a wide one, and a link sorting.

**Went wrong:**
- Nothing new. The narrow-window check caught the `max-width` problem, which tests couldn't have shown.

### Process feedback after task 9

The engineer raised three process problems:
- **Task 9 was checked off while still in review.** It is unchecked again. plan.md's workflow now says a task stays unchecked until the engineer accepts it.
- **bUnit was recorded only in design.md and the README.** Adding it changed how work is tested, so it belonged in plan.md's workflow too. The workflow now lists bUnit, and says to record each decision everywhere it applies. I asked whether the 85% target covers components instead of guessing; the engineer said yes, and plan.md, the README, and design.md now say so.
- **I chose how nested lists sort without asking.** Rules I filled in myself have caused rework more than once (nested lists, then blank lines in sorts). The workflow now says to ask whenever a requirement leaves a behavior open.

**To change:**
- Before writing a behavior the request doesn't state, ask.
- After each decision, check README, design.md, plan.md, tasks.md, and retro.md for every place it belongs.
- Check a task off only after the engineer accepts it.

## Task 9: Add toolbars

**Done:**
- Scope, set by the engineer:
  - Wire everything already built, plus new small commands, plus Sort and Clear Formatting.
  - Placeholders are shown disabled.
  - Icons are vendored Lucide SVGs.
  - bUnit for component tests.
- The engineer settled the open rules:
  - Clear Formatting removes everything except comments, only inside the selection, with a dialog for footnotes and the table separator as a project setting (default spaces).
  - Sort compares naturally and ignores case.
  - Comment and Uncomment are one-way, and Blockquote only adds.
  - I proposed the remaining Clear Formatting rules, and the engineer approved them.
- Menu bar (File, Edit, Insert, View) with Windows keyboard conventions, built from data in `Bugadillo.Core/Menus` and drawn by `AppMenuBar`. Toolbar buttons with a table-size picker. A dialog service and host.
- New text operations in C#, each one undo step: `LineSorter`, `ClearFormatting`, `Blockquotes`, `MarkdownTables`, and one-way `HtmlComments.Comment` and `Uncomment`. `TextLines` holds the shared line helpers, and `SelectionEdit` replaces `CommentToggle`.
- The editor's commands now live in one map (`commands.js`) used by keys, menus, and buttons. `textCommands.js` replaces `comments.js`.
- Installed bUnit 2.15.2 (new `tests/Bugadillo.UI.Tests`) and vendored Lucide 1.77.0 icons, both approved.
- Tests:
  - 491 Core tests: 99.5% line and 96.8% branch coverage.
  - 70 component tests: 97.2% line and 96.6% branch coverage of `Bugadillo.UI`.
  - 198 JavaScript tests: 100% coverage, now including the hand-written scripts in `wwwroot`, which had no tests before.

**Went well:**
- Writing expected results by hand found real problems before the engineer would have:
  - nested formatting resolved its boundary delimiters in the wrong order;
  - an empty footnote definition inlined as "()".
- Asking the engineer to approve a written-out set of Clear Formatting rules up front kept the edge cases from becoming guesses.

**Went wrong:**
- I told the engineer the dialog host keeps focus inside the dialog. It doesn't: Tab isn't confined yet. Corrected, and recorded in plan.md.
- I took `index.html`'s close glyph for encoding damage and replaced it. It was a valid character that PowerShell 5 displayed wrongly, so I put it back, as an entity.
- No icon drew in the real app, including the toggle checks the engineer reported missing. The icon URL was relative, and WebView2 resolved it against the UI library's CSS bundle instead of the page. The component tests only checked that the URL was there, not that it loads. Fixed with a root-absolute path, then confirmed by launching the app and screenshotting the View menu.
- Several first attempts at tests failed for harness reasons: the `|` cursor marker clashed with table pipes, bUnit's `InvokeAsync` waited for the dialog, and a stale element after a re-render.

**To change:**
- Read files in PowerShell 5 with an explicit UTF-8 encoding before calling anything garbled.
- Claim a behavior only after it's written and tested.
- For visual work, launch the app and screenshot it before handing over; bUnit can't show whether CSS or assets resolve.

## Before task 9: JavaScript tests and coverage

**Done:**
- Added Vitest 5.1.2, @vitest/coverage-v8 5.1.2, and jsdom 31.0.1, with the engineer's approval. There are now 144 JavaScript tests covering every editor module: 100% of lines and 99.6% of branches. The coverage run fails below 85%.
- Added the `markdown` attribute for Markdown inside HTML blocks, as the engineer specified. Otherwise, footnote syntax in raw HTML blocks and tags is plain text, matching the preview.
- 291 .NET tests pass, with 99.8% line and 99.1% branch coverage.

**Bugs found by the new tests:**
- A footnote reference inside a raw HTML block made the internal marker `[^1-2]` show up in the preview.
- Footnote syntax in an unclosed code fence was treated as real footnotes, and clean-up could delete one. Markdig's position data for an unclosed fence covers only its opening line.
- Footnote syntax inside an HTML tag's attribute was treated as a real footnote.
- In the find bar, Ctrl + Z after typing in a field did nothing, because the undo binding prevented the browser's default even when it didn't run.
- Two renderer tests checked for a garbled form of the invisible marker character, so they could never fail. The marker is now written as `\u200B` in source.

**Went wrong:**
- I told the engineer during the task 7 follow-ups that the untested lines in `ReusedFootnoteLabels` (76–79 and 82) were unreachable. Then I treated their review as still pending, although they had already done it. While writing these tests, I found inputs that reached those lines after all (the bugs above). With those bugs fixed, no input I've found reaches them, so they are defensive again.
- Node 24.14 is below what jsdom supports. The engineer will upgrade Node; the README now asks for 24.15.

**To change:**
- Close out a review item once the engineer has answered it, instead of carrying it forward as pending.
- Invisible characters in source should be written as escapes.

## Task 8 follow-ups (from the engineer's manual testing)

**Done:**
- Ctrl + / on part of a comment uncomments only that part and splits the comment around it.
- Find bar:
  - Find in selection keeps the editor's selection when it's turned on or off. The search area has its own highlight.
  - Added the preserve case option, with the rule in C# (`PreservedCase`).
  - Ctrl + F and Ctrl + H refocus an open bar and take text the user selected. A match selected by find doesn't replace the query.
  - Undo and redo after a replace act on the note.
  - The tab order is find, then replace, then the rest, with close last. The close button is at the far right.
  - The whole word icon is underlined.
- The app now logs when its window opens and closes and when the process exits.
- Second round: clicking in the left margin selects a line, the find bar shows a match count ("3 of 12"), and Ctrl + H always focuses the find field. The bar never had a count before; the engineer had expected one, and it's added now with a limit in the environment file.
- Third round: dragging selected text started a new selection instead of moving the text. CodeMirror uses native drag and drop, which doesn't complete in the WebView2 host. `dragMove.js` now moves the text with mouse events. It hasn't been confirmed whether native drag fails in WebView2 itself or in MAUI's BlazorWebView layer; the mouse-event version works either way.
- Also fixed: the "No matches" status didn't update while typing, because the panel skipped queries it had made itself.
- 260 tests pass, with 100% line and branch coverage of the changed C# classes, and 99.7% line, 98.0% branch overall. Application Control blocked nothing this run, so the renderer tests ran again.

**Went wrong:**
- The engineer found a Bugadillo.App process still running with no window. I checked what I had run. Earlier in task 8, a running app (process 32156) locked the build output. According to the log, that app started at 11:06 on December 1. My own test launches that day were at 9:24 and 9:57, and each was stopped by its process ID after 8 seconds. The log has nothing from that run after the editor script loaded, so the cause can't be told from it. The new lifecycle log entries will show whether a window closed without its process exiting.

- Manual testing was then blocked as well. The CodeIntegrity event log showed Smart App Control blocking `Bugadillo.App.dll`. The engineer asked for a self-signed certificate. Smart App Control doesn't accept those, so none was made. The engineer turned Smart App Control off on the development machine.

**To change:**
- After launching the app for a check, confirm the process has exited, not just that it was asked to stop.
- When something fails to load, read the CodeIntegrity event log first. It names the exact file that was blocked.
- Focus once it leaves the find bar is unclear. This is recorded in plan.md for when the rest of the app exists.

## Task 8: Add text editor keyboard shortcuts

**Done:**
- The engineer set the scope: the editor's keys, in-editor find and replace, and zoom. Tab, save, explorer, Alt menu, and project-wide find shortcuts wait for their own tasks.
- Added a C# shortcut registry (`Shortcuts`). It has three scopes: editor, application, and native. Menus will take their labels from it.
- Replaced CodeMirror's default keymap with an explicit one. The defaults bound Alt + letter keys that the menus will need. Added the missing Ctrl+Shift+Z redo.
- Ctrl + / now toggles comments using `HtmlComments.Toggle` in C#, with the rules the engineer approved. Alt+Up/Down stays with CodeMirror, and design.md now records that exception to the "text operations in C#" rule.
- Installed `@codemirror/search` 6.7.2, with the engineer's approval. The custom find bar sits on top of it: find only by default, and expandable to replace.
- Added zoom for the document pane, with limits in the environment file.
- Moved Markdig's code and front-matter detection into `LiteralRegions`, shared by the footnote scanner and the comment toggle.
- Wrote 81 new tests (237 total).

**Went well:**
- Writing the expected results out by hand from the stated rules, before running anything, caught one wrong expectation in my own test.
- Reading the coverage report showed two missing cases, which became tests. It also showed a compiler-generated branch, which an explicit `ToString()` removed.

**Went wrong:**
- Application Control blocked `AngleSharp.Css.dll` this time, a third-party library. All 34 preview renderer tests failed to load it. The other 203 tests passed. Coverage could be collected this time, at 84.7% overall, low only because the renderer went unexercised. The new code has 100% line and branch coverage.
- The full solution build couldn't run because the app was open and locked its output. The UI and test projects were built on their own.
- The engineer asked after the install whether the newer search release, 6.7.3, fixed anything critical. I should have read its changelog before recommending a version. It fixes two edge cases in whole-word search, and nothing security-related. The engineer judged a fix release that small to be low risk, and it was upgraded to 6.7.3 at the end of the task.

**To change:**
- When recommending a package version, read the changelogs of any newer releases first, and say what they fix.
- The editor keys, find bar, and zoom can't be exercised from here. They need the engineer's manual check.

## Task 7: Add additional/atypical Markdown syntax

**Done:**
- The preview renders highlight, subscript, superscript, strikethrough, footnotes, task lists, and `\\\` page breaks. Page breaks use a custom Markdig extension.
- The editor highlights the new syntax.
- Typing `[^` inserts a footnote and moves to its definition, and Esc returns to the reference. Footnotes renumber when one is inserted or removed. All of this logic is in C#, and the editor applies the minimal edit it returns.
- Added `coverage.runsettings` so compiler-generated code doesn't distort coverage.
- Wrote 52 new tests (91 total), with 100% line and branch coverage.

**Went well:** Returning a minimal text edit from C# kept the JavaScript small, and kept undo and the cursor natural.

**To change:**
- Five of the first test failures were my own miscounted positions and assumed attribute order. Build expected values from the code's real output, or count positions mechanically, rather than by hand.
- The footnote interaction couldn't be tested in the real editor from here. It needs a manual check by the engineer.

### Task 7 follow-up (engineer feedback)

**Done:**
- Footnote definitions now stay in numeric order in the editor.
- Added the `footnotes.onDelete` setting (`comment` by default, `delete`, `nothing`). It runs after editing pauses, and only on footnotes the deletion affected.
- Footnote syntax in code, HTML comments, and front matter is now ignored. Markdig finds those regions in C#, and the editor checks its syntax tree.
- Documented the export footnote settings.
- Added a delay setting to the environment file.

**Second follow-up:**
- Footnote insertion now undoes in three steps: definition, then reference, then typing.
- Commenting out a footnote part comments out its partner, unless `onDelete` is `nothing`.
- The new tests caught a scanner bug: the scanner didn't recognize `<!-- [^1]: ...` as a definition.
- The Application Control block had cleared by this run. All 121 tests pass with 100% coverage, and the app launches cleanly.

**Third follow-up:**
- Renumbering is now based on both references and definitions: each reference–definition pair gets its own number. Commented-out footnotes are left as they are. A rebound definition and the footnote after it therefore return to 1 and 2.
- My first version misread the request. I renumbered and moved commented-out parts instead, which made deleting reference 1 look like footnote 2's definition had been commented out. The engineer caught it in the editor. The unit tests checked my design, not the behavior the engineer described. When a request describes a scenario, write that scenario as a test first, with its expected result taken from the request.
- Clean-up now runs when footnotes are added as well as removed.
- Labels can be reused. References and definitions with the same label pair up in order, and leftovers link to the last item of the shorter side. The pairing applies everywhere: in the preview, for Esc, for ordering definitions, and for deciding what a deletion orphaned. The preview gives reused labels internal labels before Markdig parses the note, then fixes up the back links of leftover definitions afterward.
- Documented `exports.restartFootnoteNumbering` (default `false`).
- Footnote styles were assessed as not small and given their own task.
- Results: 149 tests pass, with 99.6% line and 97.8% branch coverage.

**Fourth follow-up:**
- Uncommenting a definition that comes before a live footnote now gives it its old number back, and the live footnote returns to its own number.
- Two changes made this work:
  - A part that reappears under a label that already has a pair becomes its own footnote.
  - A footnote with only a definition is numbered by where its definition sits.
- As a side effect, with `onDelete: nothing`, a definition left without a reference now keeps its place in the numbering instead of moving to the end.
- The engineer's scenario was written as a test before any code changed.
- Restarting footnote numbering at in-app page breaks was noted in plan.md for later.

**Fifth follow-up:**
- The engineer decided that new parts never bind to orphaned ones.
- Cutting and pasting a footnote reference now keeps its definition. The clean-up after a cut waits for the next edit instead of a pause.
- Moving a reference, including by drag and drop, now triggers renumbering. Previously only a change in the number of footnotes did.
- The C# needed no change for this. Its two new tests passed against the existing code, and all 156 tests passed.
- Application Control blocked again. The plain test run passed, but the coverage run was blocked: coverlet rewrites `Bugadillo.Core.dll` to instrument it, and the policy blocks the rewritten file. Each rebuild produces a new file that can be blocked until Windows clears it. So coverage is unmeasured for the last two follow-ups.
- One test failed falsely. xUnit's `Assert.DoesNotContain` compares using the current culture by default, where a zero-width space is ignorable and so always "found". Pass `StringComparison.Ordinal` when checking for invisible characters.
- Writing a file with PowerShell 5.1's `Set-Content -Encoding utf8` added a byte order mark, which I then removed. Use the Edit tool, or `[IO.File]::WriteAllText` with BOM-less UTF-8.

**Went wrong:** Windows Application Control blocked the newly built `Bugadillo.Core.dll` from loading, so the final test run couldn't execute. Every test failed with "An Application Control policy has blocked this file." An earlier run of the same tests had passed (109 of 109, before the last three tests were added). The final code compiles, but the tests are unverified until the block is resolved. I didn't try to work around the policy.

**To change:**
- Two more of my own test expectations were wrong: a position, and how unreferenced definitions renumber. Derive positions in code, for example with `IndexOf`, as the fix did.

## Task 6: Create basic text editor

**Done:**
- Added a CodeMirror 6 editor with Markdown highlighting, word wrap, undo/redo, and CodeMirror's standard keys. These cover the spec's navigation, selection, clipboard, word-delete, and undo/redo keys.
- Added a sanitized Markdown preview, rendered in C#, and an Edit/Preview toggle in the document header.
- The editor's JavaScript is bundled by esbuild during the .NET build, only when its source changes.
- Added CSS color variables to prepare for the planned light/dark toggle.
- Wrote 14 new tests (39 total), with 100% coverage of `Bugadillo.Core`.
- Spellcheck was split into its own task, and the installer question was added to the plan.

**Went well:** Tests caught that the sanitizer rewrites CSS in `<style>` blocks. Keeping the text logic in C# keeps it testable.

**To change:**
- The app was only checked for startup errors in its log. I can't see the window, so the engineer has to try the editor manually. Getting visual feedback earlier would help.
- The editor bundle is about 500 KB because `lang-markdown` brings in embedded-language highlighting. Check bundle contents when adding packages.

## Rename to Bugadillo (between tasks 5 and 6)

**Done:** Renamed the working name "Notes" to the working title "Bugadillo" throughout the code and docs: solution, projects, namespaces, window title, the `BUGADILLO_` environment variable prefix, and log file names. The project file is now `project.bdproj`. The app ID and publisher, which set the data folder location, were left unchanged.

**Went wrong:** A PowerShell bulk replace corrupted six files. A list holding one find-and-replace pair was flattened into two plain strings, so each file had one character replaced everywhere, for example every `<` became `A`. A case-insensitive regex also changed the app ID. All six files were restored from known content, and the build and tests confirmed the fix.

**To change:**
- Use the Edit tool for targeted replacements. Use scripts only for mechanical renames that are verified straight afterward.
- In PowerShell, pass `-creplace` when case matters, and don't build nested one-element arrays.

## Task 5: Plan file structures

**Done:** Wrote [docs/file-structure.md](docs/file-structure.md). It covers:
- the project layout and which items are shown where
- the formats of the project file, `bookmarks.yaml`, note front matter, templates, and view files
- the user's application data directory

The engineer settled eight questions. Related changes were made to the design doc, the plan (a deferred "keep sorted" option), and the README (a sample `.gitignore` for notes projects).

**Went well:**
- Drafting concrete YAML examples with the proposals made the questions quick to answer.
- Writing it out exposed a conflict between two earlier decisions: sort state stored in front matter versus sorting that rewrites the Markdown.

**To change:** One question (Q4) didn't name the field it was about or say where the value would come from, so it needed a follow-up. A proposal should say how the thing would work, not only whether to do it.

## Task 4: Create project and any relevant scaffolding, and boilerplate

**Done:**
- Created the solution:
  - `Notes.Core`: logic
  - `Notes.UI`: shared Razor components
  - `Notes.App`: MAUI host, Windows only
  - `Notes.Core.Tests`
- Removed the template's sample content (Bootstrap, sample pages, iOS and Mac folders).
- Applied the WebView2 rules from the design doc.
- Added environment settings, file logging with limits on output, and top-level error handling.
- Wrote 25 tests: 100% line and branch coverage of `Notes.Core`.
- Measured the performance baseline, which passed.

**Went well:**
- The tests caught a real bug: invalid JSON throws `JsonException`, which the configuration loader didn't catch.
- Keeping all logic out of the host made it fully testable.

**To change:**
- Measuring VS Code took far too long. Its launcher kept exiting because this shell inherits VS Code's environment variables, and I kept debugging instead of stepping back. If a measurement isn't working after two attempts, report and ask.
- `dotnet add package` picks the newest major version (11.x) even when it doesn't match the runtime. Specify versions when adding packages.

## Task 3: Decide on project tech stack

**Done:** Compared Blazor Hybrid (MAUI), Avalonia 12, Tauri 2, and WPF/WinUI. The engineer chose Blazor Hybrid on .NET 10, with native WPF as the fallback, and Windows as the only platform for now. Recorded in [docs/design.md](docs/design.md#tech-stack). This also resolved auto-save, the last open question from task 1.

**Went well:** Web searches caught two recent changes that affected the comparison: Avalonia's web view became MIT-licensed, and a MAUI single-file publishing bug drops scoped CSS.

**To change:**
- Answer the question asked. A Linux question got a broad survey of Linux hosts when the engineer wanted the effect on the decision, and the reply misread "additional setup" as "additional hardware."
- Lightweight performance was a stated goal from the start. Its numbers should have been in the first comparison, not a follow-up.

## Task 2: Create documents for tracking work done and README

**Done:** Created [README.md](README.md), [plan.md](plan.md), this file, and [docs/design.md](docs/design.md).

**Notes:**
- `plan.md` and `retro.md` are in the root next to `tasks.md` and `concept.md`, because the task workflow refers to them together.
- `README.md` is also in the root, where tools and code hosts expect it. All other documentation goes in `docs/`.
- The maintenance, emergency response, and user documents are not created yet, because there is nothing to describe until code exists. They will be added when the first maintainable or user-facing parts exist. The deployment document will be added before the first deployment.

## Task 1: Review the design document and clarify any details needed

**Done:** Reviewed [concept.md](concept.md) and resolved 31 questions with the engineer over three rounds. The decisions are recorded in [docs/design.md](docs/design.md). Open questions and deferred work are in [plan.md](plan.md).

**Went well:** Grouping the questions by when they had to be answered (before the stack and scaffolding, versus later features) kept the early decisions focused.

**To change:**
- The questions included explanations the engineer had to ask about: the storage interface, the auto-linking question, and the tag content file question. Future questions should be self-explanatory the first time.
- One question was missed: the hard-delete confirmation (item 27). It is now in plan.md's open questions. Check that every part of a multi-part question has been answered before closing it.
