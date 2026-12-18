# Retrospective

A log of each completed task: what was done, what went well, what didn't, and what to change going forward. Newest entries go at the top.

## Link hint text (link suggestions and broken links)

**Done:**
- **The engineer chose** (plan.md lists every answer): `[` starts the list, `#` after a note's name lists its headings, broken links get a yellow wavy underline in this task, notes only, the note's own folder outside a project, title plus muted path, and fuzzy matching. `@codemirror/autocomplete` became a direct dependency at the version already installed, approved by the engineer; `npm install --offline` downloaded nothing.
- **C#:**
  - `LinkSuggestions` lists notes and headings.
  - `BrokenLinks` finds links to missing files or headings, resolving them with `NoteLinks`, as following them does.
  - `NoteTexts` reads an open note's current text before the file's.
  - `NoteFiles` is the note scan, moved out of `ExplorerOperations` so both use it.
  - `HeadingAnchors.All` lists headings with their text; `HeadingText`, taken out of `NoteTitle`, gives that text.
- **JavaScript:**
  - `linkSuggest.js` works out what's being typed (`linkContext`) and asks C#. CodeMirror filters and draws the list.
  - `spellcheck.js`'s checking and underlining moved to `checkedRanges.js`, which `brokenLinks.js` shares; broken links are also checked again when the editor gets focus.
- **Tests:** 1,192 Core and 211 component tests, passing three runs in a row, and 325 JavaScript tests, at 100% lines.
- **Checked in the app** with a scratch project (data backed up and restored by hash):
  - Only the missing file and the missing heading were underlined. The working links, the same-note heading, the web link, and the link in code weren't.
  - `[` listed "Meeting Notes" with `Work\meeting.md` muted, and `[mtg` still found it. Tab wrote `[Meeting Notes](Work/meeting.md)`.
  - `[meeting#` listed its headings, and Enter wrote `[Action Items](Work/meeting.md#action-items)`. `[#` listed the note's own heading.
  - Esc closed the list, and `](Work/meeting.md#` listed that note's headings.

**Went wrong:**
- The first in-app check listed headings alphabetically, CodeMirror's order for equal scores; they're now boosted to keep note order.
- A test expected an unclosed backtick to count as code, which it isn't in Markdown; the test was wrong.
- The JavaScript tests for accepting a suggestion failed at first because CodeMirror ignores accepting for 75 ms after the list opens. The tests now wait, and design.md notes it.

## Project explorer, stage 2 (file operations and soft-opened tabs)

**Done:**
- **The engineer chose** (plan.md lists every answer):
  - The right-click menus, header buttons, and inline name box.
  - Soft-opened tabs that come back soft.
  - Crossed-out tabs for missing files, unsaved only if edited, and back after a restart.
  - Tabs following renames.
  - Name clashes asked each time.
  - Links updated both ways.
  - Undo per project for the session.
  - The dialogs' wording.
- **Built:**
  - Core:
    - `NoteDocument.IsMissing` and `MoveToAsync`; "unedited" recovery copies; `FileWatcher` reporting renames.
    - Soft tabs in `Workspace`.
    - Multi-select in `ExplorerTree`.
    - `ExplorerOperations`, `ExplorerNames`, `ProjectHistory`, `ExplorerDialogs`, `LinkRewriter`, and `SharedText.Edit`.
    - The `Explorer` shortcut scope.
  - App: `WindowsRecycleBin` (restoring from the bin's `$I` records) and `WindowsFileClipboard`.
  - UI: `ExplorerNameBox`; the panel's menus, buttons, keys, and selection; pointer dragging and Windows Explorer drops in `explorer.js`; key ownership in `shortcuts.js`.
- **Tests:** 1,154 Core, 205 component (three passing runs in a row), and 313 JavaScript, all passing. JavaScript is at 100% line coverage; the new .NET files are at 93–100%.
- **Checked in the app** with a scratch project, after setting the engineer's session aside and backing up the user data folder (restored afterwards and verified by hash):
  - A single click soft-opened a note in italics and the next click reused its tab.
  - F2 renamed a note, updating an open note's link as an unsaved edit and a closed note's on disk.
  - Delete crossed out the open tab, and Ctrl + Z brought the file back from the real Recycle Bin.
  - Copy put the file on the Windows clipboard as Windows Explorer reads it, and a file cut the way Windows Explorer does pasted in, moving it and clearing the clipboard.
  - New File refused a taken name and made `fresh.md`, opening it.
  - A file dropped from outside was copied in.
  - Dragging moved a note into a folder and back to the top, updating links.
  - The right-click menu showed with its shortcuts, and Ctrl + N in the tree opened the name box rather than a new tab.

**Went wrong:**
- I built row dragging with native drag and drop, although design.md and the retro already said native drag doesn't complete inside the WebView2 host. It cost several rounds of in-app checks and a temporary diagnostic before I found the note; the drag now uses pointer events like the tabs. **Lesson:** check design.md for known platform limits before choosing an approach.
- A single click moved focus to the editor, so F2 and typing went into the note (my test typing had to be undone). Now the click leaves focus in the tree.
- Undoing a copy that replaced a file restored the copy instead of the original, because both were recycled from the same path and restore picked the newest. Each step now keeps the bin's key for each item it recycled, and restore keys are taken before recycling.
- Renaming only the case of a name didn't move the open note, since paths were compared without case.
- A component test hung: it awaited a key press whose handler waited on a dialog the test answered only afterwards. Test runs now use a hang timeout.
- I compared records holding lists again (the clipboard test), which compares references.
- The new-item box was missing the chevron spacer, and dragging selected page text; both were seen only in the app.

**From the engineer's second review:**
- No "File Not Found" message for deletes in the explorer: the explorer marks the notes it removes as gone at once, quietly, so the watcher has nothing left to report.
- A label beside the pointer while dragging, deselecting with Esc and empty-space clicks, a cursor with Space, Ctrl + Space, and Ctrl + Up and Down, empty-space clicks targeting the top folder, numbered names instead of " - Copy", tab title details, system files opening their screens or plain text, and the editor's plain mode.
- Project Settings needed a document of its own to open from the project's file, so its tab now holds one standing for the project's file, instead of borrowing (and closing with) the note it was opened from. Six tests that expected the old ties were updated.
- The engineer asked for American English everywhere; a sweep fixed "cancelled", "cancelling", "greyed", "colour", and "colouring" across code, tests, and docs (the spellcheck test's "colour" is deliberate).
- **Edit As Plain Text** on the project file's menu (the engineer's addition). Opening the file as text mustn't find Project Settings' own document, which has the same path, so `OpenNotes.Find` skips those; saving the file as text refreshes the project's notes, awaited by the save.
- **Tab strip scrolling** (the engineer's addition): the strip's always-on scroll bar took its height from the tabs, whose height was 100% of the strip. Tabs now have a fixed height, and the bar shows only on hover (`scrollbar-width: none`, then `thin`), covering the tabs' bottom edge. CSS only, so no tests; checked in the app with 23 tabs, with and without hover.
- **Tests:** 1,176 Core, 210 component, and 314 JavaScript, the .NET suites passing three runs in a row.
- **Checked in the app** (after the engineer stopped their session; data backed up and restored by hash): single clicks only selected system files; double-clicking `project.bdproj` opened Project Settings; Edit As Plain Text opened it beside them; `notes.txt` showed no Markdown coloring with the Markdown toolbar buttons disabled; two "Plan" tabs showed `…\review-project` and `…\Work`; Esc left only the cursor outline; dragging showed the name beside the pointer; deleting an open note crossed it out with no message (undone from the real Recycle Bin); and pasting into empty space made `plan (2).md` in the top folder.
- **Went wrong:** a pre-existing race in a spellcheck component test (reading `dictionary.txt` before its save finished) failed once; it now waits. The first refresh after saving the project file ran unawaited and raced its test, so the save now awaits it. The app check waited until the engineer stopped their debugging session, since a test instance shares their user data folder.

**From the engineer's first review:**
- The link question first ran the project-wide search, and asked only when something would change. The engineer asked for the question first, every time, so a user on a slower machine decides when the search runs; the README explains this, and the wording is unchanged. Two component tests that renamed or moved items then hung on the new question, which they now answer; the hang timeout caught it.

## Project explorer, stage 1

**Done:**
- **The engineer chose:**
  - Two reviewed stages, with soft-opened tabs and file operations second.
  - One folder per window, replacing the one open; a folder open elsewhere brings that window forward.
  - Tabs close when a folder opens or closes.
  - A project's tabs and expanded folders come back when it's reopened.
  - Notes outside every open folder use program settings only.
  - Every file is listed, with extensions, folders first, in natural order; dot names are hidden like YAML files.
  - Clicking a folder only selects it, with a chevron to expand it.
  - The panel is toggled with Ctrl + Shift + B (Ctrl + B is kept for Bold) and resized by its edge.
  - The search filters by text in the name; fuzzy matching is future work.
  - Programs ask "Run a Program?" first.
- **Built:**
  - `Bugadillo.Core/Projects` (`ExplorerTree`, `ExplorerVisibility`, `OpenProjects`, `ProjectPaths`, `ProjectFile`), `FolderWatcher`, `WorkspaceProject.cs`, and per-project state (`ProjectStateFile`, written by `SessionRecorder`).
  - Notes find their project through `OpenProjects`; saving a note in an open folder creates `project.bdproj`.
  - The `ExplorerPanel` component and `explorer.js`.
  - The folder picker (`IFileOpenDialog`).
  - Check marks in context menus.
- **Tests:** 1,067 Core, 191 component, and 305 JavaScript, all passing. The new Core files and the new and changed components are at 100% line coverage; JavaScript is 100% line, 99.4% branch.
- **Checked in the app** with a scratch project, after setting the engineer's session aside and backing up the user data folder (restored afterwards and verified by hash):
  - Opening a folder; the title from `project.bdproj`; what's hidden; natural order.
  - The chevron; clicking a file; the keys; the search; a file added outside the app appearing.
  - `run.bat` asking first; Show All Files.
  - Hiding the panel and dragging its width, which was saved.
  - Closing the folder, then reopening it from Open Recent Project with its tab and expanded folders back.
  - Opening the same folder from a second window, which brought the first forward.
  - Exit and relaunch reopening both windows, the first with its folder.

**Went wrong:**
- WinRT's folder picker threw a generic COM error after a folder was chosen, and the error took down the window's UI. The dialog is now the shell's `IFileOpenDialog`, and a failure counts as canceling.
- I compared arrays inside tuples in xUnit assertions again, which compares references; it cost a test round.
- A Python script failed on `\N` in a Windows path inside a normal string literal; nothing was written, but it needed a rerun.
- `Set-Content -Encoding utf8` in PowerShell 5.1 added a byte-order mark to a test file, unlike the rest.

**From the engineer's review:**
- "Project", not "folder", in the UI, docs, comments, and code names (Open Project/Folder, Close Project, Project Not Found, `ProjectRoot`, `CloseProjectAsync`). I had written "one folder per window", which would clash with folder views.
- JSON kept for the project state and the session, with the reason recorded.
- Recent projects moved to the new-tab page under the recent files, with Open Project/Folder beside Open File. The app check showed the Recent Projects heading pressed against Clear Recent Files, so a heading after a lone link now gets the space a list leaves.
- Save As now offers only Markdown and Text (All Files is gone from it), starting on Text for a `.txt` note; checked in the app, where choosing Text renamed the file to `.txt` and saved the text unchanged. HTML is future work.

**From the engineer's second review:**
- The new-tab page lays itself out by its own width (a container query at 720 pixels, chosen by the engineer): actions with more space around them and the two recent lists side by side, or stacked lists that collapse with a chevron (`StartPageSection`), expanded each time. The heading-spacing rule from the first review gave way to spacing between sections.
- Explorer icons by kind (`ExplorerItemKinds`): a gear for project data, a picture for images, lined pages for notes, plain pages for the rest, filled folders, and an outline `.bdproj` folder. Lucide's `image` and `settings` icons were added from the same release; the filled folder is Lucide's folder with a fill.
- **Tests:** 1,092 Core and 195 component, passing on three runs in a row; the new files are at 100% line coverage. JavaScript is unchanged.
- **Checked in the app** (user data backed up, the session set aside, and everything restored and verified by hash): the wide layout at full width; chevrons at 900 pixels, collapsing only their own list; every icon kind in a scratch project with Show All Files on.
- **Went wrong:** I read "a larger column" as larger text for the actions; the engineer meant the full-width column, with better spacing, and the text is back to its usual size. A padding rule for the actions tied on specificity with the start page's own rule, which comes later in the stylesheet bundle, so it would have lost; caught by reading the generated CSS, not in the app. The start page centered its content vertically, so collapsing a list moved the chevron out from under the pointer; at the engineer's choice, the new-tab page now sits at the top when narrow.
- Two component tests were flaky: Project Settings' Restore All Defaults read the project file and the dialog before the change handlers finished (an older race that the project refresh made likelier), and my new recent-projects test clicked elements found before a re-render. Both now wait, or click inside `InvokeAsync`; six runs in a row passed.

**To change:**
- Use one word for one idea from the start, and keep it apart from words later features will need (here, "folder").
- In bUnit, find and click in one `InvokeAsync` when the click can cause a re-render, and wait for anything an async handler writes.
- Never compare collections inside tuples in assertions; assert them separately.
- Use raw strings in scripts that contain Windows paths, and edit files with the Python helper rather than PowerShell's `Set-Content`.
- Prefer Win32 dialogs over WinRT pickers in this unpackaged app.

## Session restore

**Done:**
- **The engineer chose:**
  - "Reopen files on start" on by default, changed only in `settings.yaml` for now.
  - Closing a window drops it from the session unless it's the last.
  - Exit still asks about unsaved notes.
  - Windows ending the session closes without asking and recovers at the next launch.
  - Everything comes back, down to cursor and scroll.
  - Missing files are listed in "Some Files Couldn't Be Reopened".
  - After a crash, unsaved changes come back in their tabs.
  - Windows relaunches the app only after a restart.
- **Built:**
  - `Bugadillo.Core/Sessions` (`SavedSession`, `SessionFile` for `session.json`, `SessionRecorder`, `SessionRestore`).
  - Capturing and rebuilding a window (`WorkspaceSession.cs`).
  - The host's side: window placement, virtual desktops, `WM_QUERYENDSESSION`, and restart registration (`NativeWindows`, `MauiWindowHost`, `AppWindows`).
  - Hidden tabs keep their scroll position (`editor.js`, `preview.js`, `DocumentPane`).
- **Also fixed:** an open dialog now keeps focus (`holdFocus`).
- **Tests:** 993 Core, 177 component, and 300 JavaScript, all passing. The new Core and changed Razor files are at 100% line coverage; Core overall is 99.5% line, 96.7% branch, and JavaScript 100% line, 99.4% branch.
- **Checked in the app** with scratch notes, after backing up the user data folder and restoring it afterwards (verified by hash):
  - A split window and a second window were killed with unsaved changes, and both came back where they were, with the changes in place and an untitled note in the second window. Only the engineer's older copy was left in the recovery tab, which was added at the end of the active group and active.
  - Sending `WM_QUERYENDSESSION` right after typing wrote the copy and the session at once. The window then closed without asking, and the text came back after a relaunch.
  - Closing the second window normally dropped it from the session.
  - Exit with Don't Save kept the session with saved files only. The window came back maximized and un-maximized to its old bounds.
  - Bounds moved off every screen came back at the main screen's top left.
  - A renamed note was reported as missing.
  - A long note scrolled to line 107 and then hidden behind another tab came back at line 107 when shown.
  - With `startup.reopenFiles: false`, nothing reopened.
  - The restart registration read back as flags 7 (no crash, hang, or update relaunch).
  - Virtual desktops weren't tested: the desktop ID is recorded, but moving a window back needs a second desktop, which I didn't create on the engineer's machine.

**Went wrong:**
- The first launch crashed: `AppWindows` depended on `SessionRecorder`, which depends (through `OpenNotes` and the file dialogs) on `AppWindows`. No test builds the app's service container, so only a launch showed it. `AppWindows` now raises `SessionEnding`, and `App` passes it to the recorder.
- In the app check, the restored editors finished loading after the missing-files message opened and took focus from it, so Enter went into a note behind the message. It was fixed generally, since any dialog could meet it, and the message now also comes after the recovery tab is added.
- `session.json` was written with CRLF, because System.Text.Json indents with the system's line ending; that also meant a session read back looked changed. `NewLine = "\n"` fixed both.
- My line-ending checks with `grep $'\r$'` in Git Bash counted LF files as CRLF, and one of my earlier edits had left `OpenNotes.cs` with mixed endings. I now count endings with Python, and my edit script keeps each file's dominant ending.
- Some scripted input missed: Ctrl+O isn't bound on the new-tab page, so the second window got an untitled note instead of the file, and one click landed in the wrong pane. Neither changed anything outside the scratch notes.

**To change:**
- After adding a service or a dependency to one, launch the app before anything else; tests don't build the real container.
- Check focus whenever something can open a dialog during startup.
- Count line endings with a tool known to report CR, not Git Bash's grep.

## Recovery tab (from the multiple-windows review)

**Done:**
- **Reported by the engineer:** after closing with three unsaved tabs, only one was restored. Startup offered only the newest recovery copy (a task 10 decision that didn't fit once tabs made several unsaved notes usual); the others were still on disk.
- **The engineer chose:** a recovery tab like the new-tab page's recent files, with Restore All; closing it asks to remove or keep the copies, or cancel; a ✕ per copy that discards without asking; the tab closing itself when empty; closing the window or Exit keeping copies silently; opening a listed file keeping its copy, with an alert on saving in both directions (Save, Save As, or cancel); a copy of an already-open file restoring as an untitled note.
- **Built:**
  - `RecoveryList` (the copies found at start, in `OpenNotes`), `RecoveryStore.AllAsync`, and unique recovery IDs per opening, so copies of one file can't overwrite each other.
  - The recovery tab (`TabKind.Recovery`, `RecoveryPage`), and the two save alerts in `NoteDocument`.
  - The new-tab page's layout and recent-file list moved into `StartPage` and `FileList`, which the recovery tab shares.
- **Tests:** 948 Core and 173 component, all passing. Checked in the app with scratch notes: three unsaved tabs (one a saved file) killed and relaunched were all listed; the save alert showed for a file opened while its copy was listed, and canceling left the file unchanged; restoring that copy while the file was open gave a separate tab; closing the tab asked, and Keep for Next Time listed the copies again after a restart; Restore All opened all four in order and closed the tab.

**Went wrong:**
- My first version settled the recovery list whenever any tab closed, so closing an ordinary tab would have emptied it. A test caught it before the app check.
- In the links dialog the focus starts on the first link, so Enter picks it whatever the default says. I had put Remove Them first; the app check showed it, and Keep for Next Time now comes first.
- To keep the engineer's two real recovery copies out of the app check, I moved them aside, but the destination folder didn't exist, so the first file was renamed to the folder's name. I had copied them to a backup first, put the file back, checked all four against the backup, and returned them unchanged after the check.
- Found while checking: after File > Open File, the tab that had focus before the system dialog sometimes became active again, instead of the opened file's tab. It wasn't new to this change. Fixed at the engineer's request: when the dialog closes, focus returns to the old pane from outside the page, and that pane's `focusin` activated it after the new tab opened. Focus is now followed in `tabs.js`, which ignores focus with no `relatedTarget`; clicks still activate through `mousedown`. Checked in the app by opening four files in turn.
- The engineer found the first closing prompt's title unclear. It's now their wording, "What do you want to do with recovered files?", with Delete Them in place of Remove Them.
- Vitest failed every file with "failed to find the current suite" when run from the session's `c:\` (lowercase) working directory; run from `C:\` it passes. The lowercase drive letter makes it load `vitest` twice.

**To change:**
- When a feature goes from one item to many (one note to many tabs), recheck decisions made for one item.
- Create the destination folder before moving files into it, and back up first.
- In a links dialog, put the safe or default choice first.
- Run the JS tests from a path with an uppercase drive letter.

## Multiple windows (stage 3 of the tabs plan)

**Done:**
- **The engineer chose:** session restore as its own task (added to tasks.md after this one); Move to New Window disabled for a window's only tab; a new window the size of the one it came from, offset down and right; a moved tab keeping its cursor, scroll, mode, and pin.
- **Built:**
  - New Window (Ctrl + Shift + N, File > New Window) and Move to New Window (the tab menu).
  - Exit asking once about every window's unsaved notes, and closing one window asking only about notes no other window shows.
  - Per-window host services: `AppWindows` creates each window with its own `MauiWindowHost` and `WebViewFileDrops`, passed to the window's `Shell` as `WindowStart`; `WindowConnection` is the scoped `IWindowHost` and `IFileDrops` the services see. `OpenWindows` lists every window's `Workspace`.
  - Notes follow the window they were last shown in (`NoteDocument.UseWindow`), and move to another window when the one they used closes.
  - Editor placement (`placement` in `editor.js`, `TabPlacement`) and preview scroll helpers, for the moved tab.
  - One environment value: `Editor:NewWindowOffsetPixels`.
- **Tests:** 930 Core, 169 component, and 293 JavaScript (100% of lines), all passing. Checked in the app: Move to New Window (the new window's place and size, the unsaved text, the cursor), Ctrl + Shift + N, Exit listing a note from another window, closing one window asking about its note while the app stays open, and Exit afterwards quitting without asking.

**Went wrong:**
- The in-app check found that closing a window didn't release its workspace, so Exit still asked about a note from the closed window. I had relied on disconnecting the web view's handler to end its services. Fixed by having the window host raise `Closed` and the workspace release its notes then; the same check passed afterwards.
- A scripted insert into two test files didn't match their CRLF line endings, so it changed one file and failed on the other, and my follow-up edit then doubled a `using`. Caught when the test count didn't match; fixed.

**To change:**
- Don't rely on framework teardown for app state; end it from an event the app controls.
- Check a file's line endings before inserting text into it with a script.

## Split tab groups (stage 2 of the tabs plan)

**Done:**
- **The engineer chose:** dropping tabs on strips, group middles, and group edges; groups closing when empty; draggable dividers that even out on a double click; opening a note in the active group even when another group shows it; Ctrl + \, Ctrl + 1 to 8, and Ctrl + K then an arrow; splitting a new-tab page into another one, and not splitting Project Settings; only the active group's tab underlined; a Split submenu under View.
- **Built:**
  - `GroupLayout` (the tree of rows and columns), and `Workspace` with many groups, an active group, splitting, moving between groups, focusing groups, and resizing.
  - `GroupArea`, which places every strip, pane, and divider absolutely, so a tab's pane never moves in the page.
  - `tabs.js` split into `registerTabStrip` (wheel, scrolling to the active tab, double click) and `registerGroupArea` (dragging tabs and dividers).
  - Chorded shortcuts (`Shortcut.Prefix`) in `Shortcuts` and `shortcuts.js`.
  - Two environment values: `Editor:MinimumGroupSizePixels` and `Editor:GroupDropEdgeFraction`.
  - The tab menu's Duplicate and Split items are disabled per tab without the "Not available yet" tooltip, which had been shown on Duplicate for non-note tabs.
- **Tests:** 917 Core, 165 component, and 291 JavaScript (100% of lines), all passing. Checked in the app: Ctrl + \ splitting, typing showing in both groups, dragging a divider, dropping a tab on a group's bottom edge (with the shaded half), the emptied group closing, double-clicking a divider, Ctrl + K then Up, and the unsaved-changes list on closing.

**Went wrong:**
- Several of my test expectations were wrong at first (group order after nested splits, sizes after evening out, a ghost's offset). The code was right each time; I had worked the numbers out too quickly.
- I first wrote a fallback in `GroupLayout.Neighbor` (the group sharing the most edge) that no layout can reach, and removed it once a test showed it couldn't be covered.
- My first scripted tab drag started on empty strip space, because the tab had moved when I resized the groups.
- The dividers used `col-resize` and `row-resize`, which Windows draws as a barred cursor that doesn't read as resizing; the engineer asked for the double-headed arrow. Review fixes also added middle-click to close a tab (not a pinned one, as the engineer chose).

**To change:**
- Work out expected layout numbers on paper before writing them into a test.
- Re-read positions from a fresh screenshot before each scripted drag.
- Pick cursors by how they look on Windows, not by their CSS names.

## Task 12, stage 1: tabs in one window

Accepted by the engineer, who checked off task 12 after stage 1. Stages 2 (split groups) and 3 (multiple windows) became their own tasks in tasks.md.

**Done:**
- **The engineer chose:**
  - The full scope (tabs, split groups, multiple windows) in three reviewed stages.
  - A new-tab page.
  - Shared documents for duplicates, splits, and windows.
  - Undo per tab.
  - Scrolling tabs.
  - The most recently used tab after a close.
  - Project Settings in its own tab.
  - Links opening new tabs.
  - Ctrl + Tab in recent order and Ctrl + Page Up/Down in strip order.
  - Drag to reorder and between groups (between windows is future work).
  - One unsaved-changes list when closing several notes.
  - Session restore left for App Settings.
  - Installing `@codemirror/collab` 6.1.1.
- **Built:**
  - The one-note-per-window `NoteFiles` became a per-note `NoteDocument` (`Bugadillo.Core/Documents`), with a per-window `Workspace` and the tab model (`Bugadillo.Core/Tabs`), and the app-wide `OpenNotes`.
  - A note's text now lives in C# (`SharedText`), and every editor on it syncs through collab (`sync.js`), which replaced `savedText.js`.
  - UI: `TabStrip` with `tabs.js`, `NewTabPage`, `DocumentPane` per tab, and the tab menu.
  - Tab shortcuts and the Ctrl release in `shortcuts.js`.
  - The `saving.saveOnTabSwitch` setting, already in design.md's saving table, now exists.
  - Dialogs can show a list.
  - The old `NoteFiles`, `INoteEditor`, `savedText.js`, and their tests were moved to the scratchpad, not deleted. Their tests were rewritten as `NoteDocumentTests`, `WorkspaceTests`, and `SharedTextTests`.
- **Tests:** 885 Core (99% of lines), 154 component (95.8% of the UI assembly's lines), and 272 JavaScript (100% of lines and functions, 99.3% of branches), all passing.

**Went wrong:**
- The tab strip didn't redraw when tabs changed. Every test rendered it after the tabs existed, so only the app showed it. It now listens for changes, and a test opens a tab after the strip is drawn.
- Inactive tabs' panes weren't hidden: the `hidden` class had no style for panes. Caught in the app.
- `sync.js` first pushed again right after an accepted push, before pulling to confirm it, which C# would only refuse. It now pulls first. The two-tab tests caught it.
- I removed the tab strip's arrow-key handling before finishing it. It would have fought with the active tab taking focus, and it wasn't asked for.
- The in-app check was incomplete at first: after the two fixes above, the computer was on the lock screen. The review below finished the strip and drag checks.

**To change:**
- A component test should change state after rendering, not only render a ready-made state, so missing change notifications show up.

**Engineer's review of stage 1:**
- **The ✕ sat low and was clipped.** The rule placing the ● and the icon in one grid cell was scoped CSS (`.tab-button > *`), so it never matched the icon's span, which carries the `Icon` component's scope. The icon fell into a second row. It now uses `::deep`, and the ● is drawn as a circle so the font can't shift it.
- **Dragging needed feedback.** A copy of the tab now follows the pointer, the tab fades, and a line marks where it will land, following the pinned rule. A canceled pointer drops nothing.
- **The new-tab page** is now centered and scrolls when the window is too small. Long folders are cut at the start, so the end shows (right-to-left with a `bdi` keeping the path's order). File names no longer wrap.
- Checked in the app: the ✕ and ● are level with the title, a drag shows the copy and line and lands there, and a small window scrolls the page.
- Tests: 278 JavaScript (100% of lines) and 154 component, all passing.

- **Recent files can be removed** (asked after the first review): a ✕ per file on the new-tab page and Clear Recent Files there and at the end of File > Open Recent File, both changing the one list. Checked in the app with a scratch note: the ✕ shows on hover, and the removed file left both lists. Tests: 887 Core and 155 component, all passing.

- **Two File menu fixes** (asked after the second review): an empty Open Recent File was a placeholder with "Not available yet", and Auto Save was disabled when the project set it, my choice in task 10, not the engineer's. Now the empty submenu opens to "No recent files", and Auto Save changes the project's value in that case, through `ProjectSettingsEditor.SetInProjectAsync`. At first it followed the page's rule of removing a value equal to the program setting; the engineer chose to keep the value in the project once it's set there. A component test, `OpenFileAndRecentFiles_OpenInThePagesPlace`, failed once in this run: it checked for the opened tab right after clicking a recent file, without waiting for the file to be read. It now waits, as the Open File check beside it already did. It didn't fail again in 18 more runs. Tests: 888 Core and 155 component, all passing. Not checked in the app, since it would have cleared the engineer's recent files or changed their project file; the component and Core tests cover both.

- **Double-clicking the empty tab strip** (asked after the third review) opens a new-tab page at the end, as the engineer chose, through `tabs.js` and `Workspace.NewTab(atEnd: true)`. Checked in the app: it added a tab at the end even with the first tab active, and double-clicking a tab added nothing. Tests: 279 JavaScript, 156 component, and 888 Core, all passing.

**To change (from the review):**
- When I disable something to avoid a confusing result, that's an open behavior: ask rather than decide.
- Scoped CSS only reaches a child component's elements through `::deep`. Check child-component styling in the app, not only in tests.

## Task 11: Add spellcheck

**Done:**
- **The engineer chose:**
  - Install WeCantSpell.Hunspell 6.0.3 and bundle the official en_US dictionary (SCOWL 2026.02.25).
  - Both a program-wide and a project word list.
  - Skip words with digits by default; the other skip rules are settings, off by default.
  - A project setting with program defaults, plus View > Spellcheck writing the note's own value into its front matter.
  - A notice with a remove link when a project or program change doesn't apply to a note that has its own value.
  - Ignore All for the session only.
  - Edit the word lists by hand for now.
  - Collect project data files in `.bdproj/`, leaving `project.bdproj` in the root.
- **Built:**
  - Core `Spelling/`: `SpellChecker`, `SpellingScanner`, `WordListFile`, `NoteSpellcheckSetting`, `SpellingLanguages`, and `SpellingOptions`.
  - Seven `spellcheck.*` settings.
  - `NoteFiles.SpellcheckSettingChanged`.
  - The spelling items in the editor's right-click menu.
  - `spellcheck.js` (the underlines).
  - The notice in `DocumentPane`.
  - A `Spelling` section in the environment file.
  - `ContextMenu` now passes the chosen item's argument with its command.
- **Checked in the app:**
  - Underlines on "sentense", "speling", "teh", and "linc", but not on inline code or the link target.
  - Right-click suggestions; choosing "the" replaced "teh".
- **After review:** a suggestion now puts the cursor after the new word, at the engineer's choice. Before, it followed CodeMirror's default: a cursor inside the replaced word moved to its start. My first report wrongly said the cursor stayed where you right-clicked; a quick test showed what actually happened.
  - Add to Project Dictionary created `.bdproj/dictionary.txt`.
  - View > Spellcheck added `spellcheck: false` front matter and cleared the underlines.
  - Turning the project setting off showed the notice, and its link removed the front matter.
- **Leading apostrophes (after review):** `'Tis` was flagged as `Tis`, so only `tis` could be added. A word after an apostrophe is now correct with or without it, and adding one asks which form to save. In the app, `'twas` and `'quoted'` passed and only `Tis` was underlined. The dialog wasn't checked in the app: the pointer moved during my scripted right-click, which suggested the engineer was using the computer, so I stopped sending input. Unit tests cover the dialog's choices. The engineer found the first dialog's message wordy and repetitive; it's now just the title and the two forms as links, with the ✕ to cancel, like the Sort dialog.
- **Flaky test fixed:** a Project Settings page test failed once in six runs. It read the project file while the last write was still in progress; the app already runs saves one at a time. Both of its file checks now wait for the write.
- **Tests:** 858 Core (99.5% of lines), 142 component (98.6% of the UI assembly's lines), and 266 JavaScript (100% of lines and functions, 99.4% of branches), all passing.

**Went wrong:**
- A NuGet audit advisory published two days before blocked the UI, App, and test builds partway through: GHSA-rqwp-67g9-2w53 (CVE-2026-136568) against `Microsoft.Extensions.Validation` 10.0.0–10.0.15. Warnings are errors here, so it was a build error. At the engineer's choice, `Microsoft.AspNetCore.Components.Web` went from 10.0.5 to 10.0.16, which brings the fixed version.
- I gave the Spellcheck setting a description that wasn't agreed on, and removed it before building further.
- Two assumptions about Markdig were wrong:
  - Its front matter block is a kind of code block, so the front matter skip never ran.
  - For `[text][]`, its "label" span is the link text itself, which would have hidden real words.
  - A probe program showed the real spans, and tests cover both.
- In the app, the notice also appeared when the note's own value matched the project's new value, so nothing would have changed anyway. I asked rather than decided; the engineer chose to show it only when the values differ, and it now does.
- The app doesn't open a file given on the command line, so in-app tests open notes through File > Open.

**To change:**
- Check what a parser actually records (spans, node types) with a small probe before relying on it.
- Run a full solution build early in a task, so outside changes such as new advisories show up before the work depends on them.
- Before scripting input, check whether the engineer is active (for example, their own instance running), and stop at the first sign of interference.

## Task 10 follow-up: web addresses dropped from a browser

**Done:**
- **What the engineer reported:** dragging an address from Firefox or Edge inserted a link to a file in `AppData/Local/Temp`.
- **Cause:** browsers attach a temporary file to link and image drags, and the editor took any drag with files as a file drop.
- **The engineer chose:**
  - `[title](address)` for links.
  - `![alt](address)` for images, pointing at the web address.
- **Built:**
  - `fileDrop.js` checks the drag's address first.
  - `DroppedFileLinks.ForWebAddress` builds the Markdown.
  - `NoteLinks.IsWebAddress` shares the list of web schemes with link following.
- **Checked in the app, with Edge:**
  - A link in a page inserts `[Example link text](https://example.com/docs/Bug_%28insect%29)`.
  - An image inserts `![A photo](http://localhost:8765/photo.png)`.
  - The address bar icon inserts `[Drag test page](http://localhost:8765/page.html)`.
- **Tests:** 797 Core, 128 component, and 260 JavaScript (100% of lines and functions, 99.4% of branches), all passing.

**Went wrong:**
- I assumed every browser drag carries a `.url` shortcut whose name is the title. A temporary diagnostic in the scratch build showed otherwise:
  - Edge attaches no file to an in-page link drag.
  - For an address bar drag, Edge names the file `<title>.download`.
  - The link text is only in `text/html`.
  - The diagnostic was added to the scratch copy of the bundle only; the source never had it.
- Firefox couldn't be tested. A fresh profile opens a first-run prompt that accepts Mozilla's terms, and I wasn't going to accept terms on the engineer's behalf.
- The fresh Edge test profile signed itself in with the Windows account and showed a sync notice. I dismissed it in that window only. The profile is in the scratchpad.
- Killing my test instance left crash-recovery data in the shared app data, which the next launch offered to restore. I discarded it from my own instance, and closed the last instance normally so nothing was left for the engineer's next launch.

- **Bare addresses (engineer's correction):** in the previous follow-up I made bare addresses links in the editor so Ctrl + click could follow them. Nobody asked for that, and Markdown already has `<…>` for it.
  - The editor's GFM `Autolink` extension is removed.
  - At the engineer's choice, so is the preview's Markdig `UseAutoLinks`, which dated from the initial commit; `SortKeys` dropped it too.
  - `mailto:` links and `<name@example.com>` still work, and are now tested in both views.

**To change:**
- Look at what the host actually receives before designing around it.
- Don't widen what the app treats as a link, or any other syntax, beyond what was asked.
- Close test instances through the app, not by killing the process, because recovery data is shared with the engineer's installation.

## Task 10 follow-up: following links and local images

**Done:**
- **What the engineer reported:** clicking links did nothing, and local images showed as broken.
- **What the app actually did:**
  - In the preview, web links already opened in the browser, through MAUI's default handling.
  - Relative links did nothing, because Blazor treated them as pages of the app.
  - Local images resolved against the app's own address.
  - In the editor, no link could be followed.
- **The engineer chose:**
  - Ctrl + click in the editor.
  - Notes open in Bugadillo.
  - Other files open in their default program, and programs and scripts ask first.
  - Any local image path may be shown.
- **Built:**
  - Core: `NoteLinks`, `LinkFollower`, `LocalImages`, `HeadingAnchors`, `IShellLauncher`, and `LinkDialogs`.
  - Host: the shell launcher and the local image server.
  - UI: `linkFollow.js` (Ctrl + click and underline), `preview.js` (preview clicks), and heading jumps in both views.
  - The editor's parser now finds bare addresses (GFM `Autolink`).
- **Checked in the app:**
  - A local image shows.
  - In the preview: the heading link scrolls, a note link opens the note, the file link opened Notepad, and the program link asks first.
  - In the editor: the Ctrl underline, and Ctrl + click on a note link and a heading link.
- Added the "Reopen files on start" program setting and File > Exit closing every window to plan.md, under session restore.
- **Tests:** 777 Core, 127 component, and 254 JavaScript (100% of lines and functions, 99.4% of branches), all passing.

**Went wrong:**
- I assumed "links do nothing" meant every link. Testing first showed web links in the preview already worked, which narrowed the problem.
- My automated clicks caused trouble outside Bugadillo:
  - Two clicks went to the wrong window, once into the engineer's open Notepad. A single click only moved Notepad's cursor and changed nothing.
  - A command left a second test instance running, and I closed it.
  - The fix: a helper that refuses to click unless my Bugadillo window is in front, and that checks a dialog belongs to my instance before typing into it.
- Ctrl + click seemed to fail in the app several times, and I spent time on theories about focus. The cause was my script releasing Ctrl immediately after the mouse button. With realistic timing, every case worked. The temporary diagnostics are removed.
- The engineer's debug session held the build output, so I built the app into the scratchpad instead of stopping their session.

**To change:**
- Reproduce a reported bug before deciding what's broken.
- Verify which window is in front before sending any click or keystroke, and never script input without that check.
- Give scripted key and mouse input realistic timing before treating a failure as an app bug.

## Task 10 follow-up: file drops and settings defaults

**Done:**
- **File drops:** the engineer found that files couldn't be dragged into the app at all; the cursor showed it was blocked.
  - Cause: MAUI creates its Windows WebView2 control with `AllowDrop` off (fixed in MAUI 10.0.120, [dotnet/maui#37904](https://github.com/dotnet/maui/pull/37904)). `MainPage` now turns it on.
  - The editor also now accepts the drag while it hovers by checking the drag's types, because the browser keeps the file list empty until the drop.
  - Checked in the app: a file dragged from Explorer inserted `[dropped.txt](dropped.txt)` at the drop point.
- **Project Settings defaults:** replaced the Reset buttons, which moved the inputs.
  - Dropdowns: a "Default (…)" option.
  - Checkboxes and number boxes: muted "Default: …" text.
  - Empty number boxes show the default as a placeholder.
  - Restore All Defaults at the bottom of the page, asking first.
  - The engineer chose how numbers work, that a checkbox set to its default is removed from the project, and the confirmation.
  - Checked in the app: the page, Restore All Defaults' dialog, and the project file after restoring.
- Added program-wide defaults for project settings to plan.md, as the engineer asked.
- Tests: 738 Core, 120 component, and 240 JavaScript (100%), all passing.

**Went wrong:**
- Task 10 shipped file drops tested only by unit tests and listed them as needing a manual check. They never worked in the app.
- My first in-app test used a drag source I wrote with WinForms. Its drops reached `dragover` but never `drop`, which looked like a second bug in WebView2. Only a drag from Explorer showed the app was working. Temporary diagnostics found this; they're removed.
- The first build put the "Default: …" text right against the description ("used.Default: 6"). Razor drops the whitespace between an expression and the next element. Caught in the screenshot.

**To change:**
- When a feature depends on the host (drops, native dialogs, windows), find a way to drive it in the real app before calling it done, rather than leaving it as a manual check.
- Test drag and drop with Explorer, not with a drag source I wrote myself.

## Task 10 follow-up: title heading level

**Done:**
- In review, the engineer noticed that "Title from first H1" wasn't what they wanted. A note's title is now its first heading of any level, in document order.
- Added the `notes.lowestTitleHeadingLevel` setting (1 to 6, default 6) in a new Notes section, first on the Project Settings page.
- Headings below that level are skipped. If no heading qualifies, the title is the file name.
- The title is worked out again whenever settings change. That covers a project file that loads after its note opens.
- Tests: 720 Core, 115 component, all passing.

**Went wrong:**
- The title option I offered during task 10 said "first H1", copied from design.md, without asking whether other heading levels should count.

- Removed the line under each setting on the Project Settings page that said where its value came from ("Default", "From the app settings", "Set by this project"). The engineer found it unnecessary. The Reset button still shows which settings the project sets.
- At the engineer's request, I relabeled the Project Settings and removed descriptions that only repeated the label. The Auto Save settings now say "Auto save" in their label, "Recovery copies" is now "Save recovery back-ups", and the footnote setting is "Partial footnote deletion action". Descriptions remain only for the title heading level, the footnote action, and the table cell separator.
- Pinned the Project Settings close button (×) to the upper-right corner, so it stays in place when the page scrolls. Checked in the app at a short window height.
- In that check, the "no project file yet" sentence broke in the middle of words ("c/hanged"), caused by `word-break: break-all`, which I had used so long paths would wrap. I replaced it with `overflow-wrap: anywhere`, which wraps at spaces where it can.
- Table cell separator options are now Single Space (`space`, as before), Spaces (Aligned) (`aligned`, new), and Tab. The engineer chose how aligned columns work: two spaces between columns, columns follow the alignment markers, and wide characters count as two columns. Added `DisplayWidth` to measure text width.
- Tests: 734 Core, 115 component, all passing.
- At a short window height, the File menu was cut off at the window's bottom, so its last items couldn't be reached. Menus are HTML in the web view and can't extend past the window. The engineer chose VS Code's approach over native menus: menus fit the window and scroll, with a scroll bar only when needed. Menus are now fixed-position and placed by `keepMenusInView`. A menu bar menu stays below the bar, and context menus open above the pointer when only that fits.
- Bugs found in the app while building it:
  - A tall menu first moved up over the menu bar.
  - Chromium sends `mouseenter` when a menu scrolls under a still pointer, which took the highlight from the keyboard. Hover now follows `mousemove`.
  - Measuring a menu by briefly lifting its height cap clamped its scroll position, so End stopped one item short of Exit.
  
  All three are fixed and checked in the app: End reaching Exit, the wheel, a submenu from a scrolled menu, and no scroll bar in a tall window.
- Added restoring windows to their virtual desktops to plan.md, with session restore, for the tabs and New Window work.
- Tests: 116 component and 240 JavaScript (100%), all passing.

**To change:**
- When an option repeats an existing design rule, still ask whether the rule itself fits.
- Test UI at small window sizes, not just the default size. The menu problem only showed up in a short window.
- Write a setting description only when the label alone leaves the user guessing.
- Don't add explanatory text to the UI beyond what was agreed. I added the source line without asking.

- Templated notes follow the same rule: the first property used in a heading at or above the level (the engineer's answer).

## Task 10: Add file handling (create/open/save functionality)

**Done:**
- Before any code, I asked the engineer about every behavior the plan left open, in several rounds:
  - scope, the project file, Open Recent, recovery, dropped files, outside changes, line endings;
  - encoding, title format, shortcuts, access keys, and the settings page's behavior.

  The answers are in design.md ("Opening and saving", "Project Settings"), file-structure.md, and plan.md ("File handling until projects exist"). Mid-task, I removed one sentence I had written into design.md without asking (what happens when the open file is deleted) and asked instead.
- New Note, Open File, Open Recent File, Save, Save As, Save All, Auto Save, and Project Settings, with:
  - the unsaved-changes question on new, open, close, and Exit;
  - recovery copies, and the offer to restore after a crash;
  - watching the open file for outside changes;
  - line-ending questions, including mixed files;
  - read-only opening of files that aren't UTF-8;
  - links for dropped files;
  - remembered zoom, Word Wrap, and Status Bar.
- Installed YamlDotNet 18.1.1 (approved).
- Tests: 710 Core (99.4% line, 97.0% branch overall), 115 component (Bugadillo.UI 98.4% line, 96.3% branch), and 235 JavaScript (100%). Checked in the app with screenshots:
  - Save As with the suggested name and filters, and the saved file's bytes;
  - silent reload, and the question when there are unsaved changes;
  - the close question, and a crash followed by restore;
  - the File menu, the settings page creating `project.bdproj`, and Auto Save after a pause;
  - the CRLF question and the kept endings;
  - zoom and Word Wrap surviving a restart.

**Went wrong:**
- A PowerShell rename script hit an error partway through and carried on, deleting `WindowsFilePicker.cs` before its replacement was written. It was my own new file from this task, and I recreated it from its contents in this session. Since then, multi-step file scripts run with `$ErrorActionPreference = 'Stop'` and check before deleting.
- Startup deadlocked on the second launch: blocking on `UserData.LoadAsync` on the UI thread. The first launch passed only because the files didn't exist yet, so nothing awaited. Found in the app, not by tests.
- Bugs found by tests rather than in review:
  - YamlDotNet writes CRLF on Windows whatever the writer asks for;
  - the File menu didn't pick up a new recent file until something else re-rendered.
- The outside-change dialog focused Reload instead of the default Keep My Version, because the focus selector picked whichever button came first on the page. With Enter now going to the focused button, that could have discarded edits. Fixed, with a test.
- Two of my own test expectations were wrong (link text encoding, a trailing `&`), and one test couldn't reach the state it claimed to test, so I removed it.

**To change:**
- Launch the app twice when a change touches startup or saved state: first-run and later-run paths differ.
- Check dialog focus whenever a dialog's default isn't its first button.
- Multi-step file scripts stop on the first error.

Not done: dropping files onto the editor wasn't tried in the app, since a file drag can't be scripted with the tools used here. The link logic and both sides of the bridge are unit tested, but the WebView2 message path is only exercised in the app.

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
