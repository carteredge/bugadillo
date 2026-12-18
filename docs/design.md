# Design and Architecture

This document records the technical design of the project and the reasoning behind each decision. The product specification is [concept.md](../concept.md); this document resolves its ambiguities and records decisions made since. Where the two disagree, this document is authoritative.

## Platforms

| Platform | Status |
|---|---|
| Windows desktop | Current focus. The only platform being built and tested. |
| Android | Planned, after Windows |
| Cloud backend and web app | Planned, after Android |
| Linux | Desired eventually. It is preferred over macOS because it shares the project's open-source philosophy. |
| macOS | Not planned |

## Tech Stack

**Blazor Hybrid on .NET 10, hosted in .NET MAUI.** The interface is a library of Razor components (HTML and CSS) rendered in a browser control: WebView2 on Windows. All application logic is plain C# in .NET class libraries.

### Why

- **CSS and HTML features come free.** The preview, user stylesheets, `<style>` blocks, HTML export, and printing all use a real browser engine, so they render consistently.
- **One interface for future platforms.** MAUI can host the same components on Android, and a Blazor web app can host them on the web. Only Windows is built for now, but nothing has to be rewritten to add the others.
- **C#**, which is the preferred language.
- **Testable.** Logic lives outside the UI in plain class libraries. The 85% coverage target applies to those libraries, to the Razor components (tested with bUnit), and to the editor's JavaScript.
- **Lighter than Electron.** WebView2 is part of Windows 11, so no browser engine is bundled. Expected footprint: an install of about 100–150 MB self-contained, roughly 150–250 MB of memory when idle, and a cold start of 1–2 seconds. These are typical figures for the stack, not measurements of this app; see [Performance baseline](#performance-baseline).

### Options considered

| Option | Verdict |
|---|---|
| **Blazor Hybrid (MAUI)** | Chosen. |
| **Native WPF** (with AvalonEdit for editing and WebView2 for the preview only) | **Fallback**, if the performance baseline fails. It is lighter than Blazor Hybrid, but it supports Windows only and the UI would be rewritten for other platforms. The class libraries would carry over unchanged. |
| **Avalonia 12** | Rejected. Editing would be native and the preview a web view, two technologies that are hard to keep consistent for split view and styling. Its web view is not supported in the browser target. |
| **Tauri 2 + TypeScript** | Rejected. It gives up C# and shares no more UI than Blazor Hybrid. |
| **WinUI 3** | Rejected. It supports Windows only, without the advantages of the WPF fallback. |

### Performance baseline

The target is at or below VS Code with no extensions. If the app misses it, the project falls back to native WPF.

Baseline, measured on November 26, 2026, on a self-contained Release build of the empty shell on the engineer's machine:

| Measure | Bugadillo (empty shell) | VS Code, no extensions |
|---|---|---|
| Install size | 232 MB | about 1.1 GB (measured on the same machine) |
| Time until the window appears | about 0.7 s (warm start) | not measured |
| Idle private memory | about 280 MB across 7 processes (app plus WebView2) | about 300–500 MB (commonly published figure, not measured) |

The baseline passes. Most of the install size is the Windows SDK and WinUI libraries; trimming at publish time may reduce it, but it has not been tested. Re-measure as features are added.

### Rules that follow from the stack

- **Only host projects use MAUI APIs.** Platform services (storage, clipboard, file pickers, windows) sit behind interfaces, with an implementation for each platform. This keeps the WPF fallback and future platforms cheap.
- **Text operations are plain C# functions.** Sorting, comment toggling, renumbering footnotes, and clearing formatting are written in C#. The editor's JavaScript only connects key presses to them. The functions are called on demand, not on every keystroke, so the round trip between JavaScript and C# is not a cost. Operations that CodeMirror already performs exactly as specified, such as moving lines with Alt+Up/Down, are not reimplemented in C#.
- **WebView2 browser shortcuts are disabled** (`AreBrowserAcceleratorKeysEnabled = false`). The app handles every shortcut itself. Without this, WebView2 intercepts shortcuts such as Ctrl+F, Ctrl+P, Ctrl+Plus/Minus, and Ctrl+R.
- **Files dropped onto the window are handled by the app.** WebView2 opens a dropped file by default. Dropped file paths reach C# through WebView2's API for passing file objects to the host, because the browser side cannot see paths.
- **Menus are built in HTML.** One component provides the menu bar, context menus, and toolbar drop-downs. It follows Windows keyboard conventions: Alt toggles menu-bar focus and shows the shortcut letters, Alt+letter opens a menu, arrow keys navigate, Enter activates, Esc closes one level, and focus returns when the menu closes. It uses ARIA menu roles for screen readers, takes shortcut labels from the same registry that handles the shortcuts, and flips or shifts submenus that would extend past the window edge. MAUI's native menu bar was not used because it exists only on Windows and macOS and sits outside the web view, which would split keyboard focus between native and HTML menus.
- **No single-file publishing.** It conflicts with the LGPL rule (see [Licensing](#licensing)), and it currently drops scoped CSS in MAUI Blazor Hybrid builds for Windows.
- **Only standard web features.** Chromium-only APIs are avoided so that a future Linux host, which would render with WebKitGTK, needs a test pass rather than rework.

### Libraries

| Need | Library | License |
|---|---|---|
| Markdown | [Markdig](https://github.com/xoofx/markdig), with custom extensions for this project's syntax | BSD-2-Clause |
| Editor | [CodeMirror 6](https://codemirror.net/). It is lightweight and works well on mobile; Monaco does not. In-editor find uses its [`@codemirror/search`](https://github.com/codemirror/search) package, and keeping several editors on one note uses [`@codemirror/collab`](https://github.com/codemirror/collab) 6.1.1 (installed in task 12). | MIT |
| YAML | [YamlDotNet](https://github.com/aaubry/YamlDotNet) 18.1.1, installed in task 10 | MIT |
| HTML sanitizing | [HtmlSanitizer](https://github.com/mganss/HtmlSanitizer) | MIT |
| Spellcheck | [WeCantSpell.Hunspell](https://github.com/aarondandy/WeCantSpell.Hunspell) 6.0.3, installed in task 11, with Hunspell-format dictionaries. Each dictionary's license is checked separately. | MPL 1.1 / GPL 2.0 / LGPL 2.1, inherited from Hunspell |
| US English dictionary | [en_US Hunspell dictionary](https://wordlist.aspell.net/dicts/) from SCOWL, release 2026.02.25, bundled in task 11 | SCOWL's permissive notice; the affix file is under Geoff Kuenning's BSD-style license |
| DOCX export | [DocumentFormat.OpenXml](https://github.com/dotnet/Open-XML-SDK) | MIT |
| XLSX export | [ClosedXML](https://github.com/ClosedXML/ClosedXML) | MIT |
| PDF export | WebView2's print-to-PDF, so no extra dependency | — |
| Unit tests | [xUnit](https://xunit.net/) | Apache-2.0 |
| Component tests | [bUnit](https://bunit.dev/) 2.15.2, in `tests/Bugadillo.UI.Tests` | MIT |
| Icons | [Lucide](https://lucide.dev/) 1.77.0. Only the SVGs used are copied into `Bugadillo.UI/wwwroot/icons/`, with the license; there is no package dependency. The footnote icon is drawn to match, and `folder-filled.svg` is Lucide's folder, filled. | ISC (some icons MIT, from Feather) |
| Coverage | [coverlet](https://github.com/coverlet-coverage/coverlet) | MIT |
| Editor JavaScript tests | [Vitest](https://vitest.dev/) with its V8 coverage provider, in [jsdom](https://github.com/jsdom/jsdom). Development only; not part of the app. jsdom was chosen over happy-dom for its more complete DOM, at the cost of needing Node 24.15 or later. | MIT |
| Configuration | Microsoft.Extensions.Configuration (JSON, environment variables, binder) | MIT |
| Logging | Microsoft.Extensions.Logging, [Serilog.Extensions.Logging](https://github.com/serilog/serilog-extensions-logging), [Serilog.Sinks.File](https://github.com/serilog/serilog-sinks-file) | MIT / Apache-2.0 / Apache-2.0 |

Microsoft.Extensions packages are pinned to the 10.x line to match the .NET 10 runtime and MAUI 10, even when 11.x versions are available.

### Version support

.NET 10 is a long-term support release, supported until November 2028. MAUI has its own, shorter support policy: [MAUI 10 support ends May 11, 2027](https://dotnet.microsoft.com/en-us/platform/support/policy/maui). The project needs to move to the next MAUI release before then.

## Architecture Principles

### Storage abstraction

All file access (list, read, write, move, delete, watch for changes) goes through a single storage interface. No feature touches the disk directly.

- **Why:** Android does not generally expose plain file paths for user-chosen folders, and the planned cloud backend is not a file system at all. With the interface in place from the start, adding those is a new implementation rather than a rewrite.
- **Paths:** Locations inside a project are represented as project-relative paths with `/` separators. Each storage implementation translates them to whatever its platform uses. Display (breadcrumbs, explorer, links) uses project-relative paths only.
- **Implementations:**
  - Local disk: used by the desktop app at runtime.
  - In-memory: a test double only, never used at runtime. It keeps unit tests fast, isolated, and off the disk. It does not reproduce file locks, permissions, slow drives, or Windows path quirks, so a small set of integration tests runs the local disk implementation against a temporary directory.

### Errors and logging

- Errors are handled where they occur. Anything unhandled is caught at the top level and logged:
  - the .NET application domain and background tasks, by `UnhandledExceptionLogger` in `Bugadillo.Core`
  - the Windows UI thread, by the WinUI app's `UnhandledException` event
  - UI components, by an `ErrorBoundary` around the shell, which shows an error panel instead of a blank window
- Logging uses the standard `Microsoft.Extensions.Logging` interfaces. [Serilog](https://serilog.net/) writes the log files. Files roll over daily and at a size limit, and only a set number of files is kept.
- File logging is off unless enabled by the environment file or the `BUGADILLO_LOGGING__ENABLED` environment variable.
- By default, only an exception's type and message are logged. Full stack traces must be turned on explicitly (`IncludeExceptionDetail`), because they can contain file paths and other details that shouldn't leak.
- Logs are stored in the user's application data directory, never in the project.
- The app logs when its window opens and closes and when the process exits, with the process ID, at Information level (so Debug builds log them, and production only if the level is lowered). A process that keeps running after its window has closed shows "Window closed" without a matching "Process exiting".

### Configuration constants

Constants that a developer may want to vary between environments or tune (for example, debounce delays and size limits) live in environment files, not in code:

- `environment.json` holds production defaults. `environment.Debug.json` overrides them in Debug builds only.
- Both are compiled into the app as embedded resources, so they can't go missing at runtime.
- An environment variable with the `BUGADILLO_` prefix overrides any value. `__` separates section and key, for example `BUGADILLO_LOGGING__MINIMUMLEVEL`.
- Each section binds to a settings class in `Bugadillo.Core` with built-in defaults. An unreadable file or an invalid value doesn't stop the app: the defaults are used and the problem is logged.

## Files and Formats

| Data | Format |
|---|---|
| Notes | Markdown (`.md`) with optional YAML front matter |
| Templates | Markdown, named `*.tmpl.md` |
| Views | YAML view files |
| Styles | CSS |
| Project settings | `project.bdproj` in the project root (YAML content) |
| Bookmarks | `bookmarks.yaml` in the project root, or per user |
| User settings | YAML in the user's application data directory |
| Session (open windows and tabs) | JSON, `session.json` in the user's application data directory |
| Encoding | UTF-8 (configurable encodings and save options are deferred, see [plan.md](../plan.md)) |
| Line endings | LF by default, configurable as a program setting and overridable per project |

LF was chosen as the default because it renders correctly on the most platforms: Android, web, Linux, macOS, version control tools, and modern Windows editors, including Notepad since 2018. CRLF is mainly a convention of older Windows tools.

When an existing file's line endings differ from the configured setting, saving it asks the user whether to convert them. The prompt has a "Do not ask again" checkbox that remembers the answer. Many users don't use version control and won't care, while for those who do, a conversion rewrites every line of the file.

A file with mixed line endings matches neither setting, and the editor works in LF internally, so it can't be kept as it is. Saving it asks which ending to use: LF, CRLF, or Default (the user's or project's setting). "Do not ask again" remembers that choice for every mixed file. Answers are remembered in `state.yaml`.

### Saving

- Every save writes to a temporary file, then renames it over the original. A crash can't leave a half-written file.
- When Auto Save is on, a file is saved after a pause in typing (about one second, set in the environment file), when the user switches tabs, when the window loses focus, and when the app closes.
- Auto Save also has a maximum interval: if a file has unsaved changes and has not been saved within that interval, it is saved even while the user is still typing. This limits what a crash during long, uninterrupted typing can lose.
- Auto Save skips untitled notes, which have no path yet. Their recovery copy protects them instead, even when Auto Save is on.
- **Recovery copies** (optional) protect unsaved work when Auto Save is off. Each copy is written on the same schedule, but to the user's application data directory, never over the file itself. Keeping copies out of the project keeps the project root clean and keeps crash files out of syncing and version control. After a crash, the next launch lists them in the recovery tab (see below). A copy is deleted when its file is saved normally or closed without saving.
- The settings below can be set as program settings, and a project setting overrides each one. Their defaults are in the environment file.

| Setting | Default |
|---|---|
| Auto Save | Off |
| Delay after typing stops | 1 second |
| Maximum interval while typing | 60 seconds |
| Save when switching tabs | On |
| Save when the window loses focus | On |
| Recovery copies (when Auto Save is off) | On |

A future cloud backend will need its own, longer delay.

### Opening and saving

Each note opens in a tab (see [Tabs](#tabs)). What waits for projects is listed in plan.md ("File handling until projects exist").

- **File menu:** New Note, Open File, Open Project/Folder, Open Recent File, Open Recent Project, Save (Ctrl + S), Save As, Save All (Ctrl + Shift + S; the same as Save while one note is open), Auto Save, Project Settings (for a note in an open project), and Close Project (see [Project Explorer](#project-explorer)).
- **Open File** offers Markdown (`*.md`, `*.markdown`), Text (`*.txt`), and All Files. A file that isn't valid UTF-8 opens read-only with a warning: its unreadable characters are shown as replacement characters, Save is disabled so the original isn't damaged, and Save As still works.
- **Save As** offers Markdown (`*.md`) and Text (`*.txt`), and saves the note's text as it is either way: Markdown syntax in a `.txt` file is just text (decided by the engineer after the project explorer task, since `.txt` files open in the editor). Choosing a type changes the name's extension, and a `.txt` note's Save As starts on Text. HTML is future work (see plan.md).
- **Shortcuts:** Ctrl + S (Save) and Ctrl + Shift + S (Save All), as in concept.md; Ctrl + T and Ctrl + N open a new tab. Open File has none.
- **Settings items:** File > Settings is renamed App Settings, to tell it apart from the new Project Settings item placed just before it.
- **Unsaved changes:** opening or creating another note, closing the window, or exiting asks Save, Don't Save, or Cancel first.
- **Open Recent File and Open Recent Project** are separate submenus, each keeping the most recent entries (the count is in the environment file). Entries show their full path, numbered, with 1 to 9 as access keys. Choosing a file that no longer exists says so and removes it from the list. Open Recent File ends with Clear Recent Files after a separator; with no recent files it still opens, showing only "No recent files", which can't be chosen (a message item, `MenuItem.Message`; decided by the engineer in task 12). Open Recent Project works the same way, with Clear Recent Projects and "No recent projects"; a project whose folder no longer exists says so ("Project Not Found") and is removed.
- **Removing recent files** (decided by the engineer in task 12): the new-tab page lists the same recent files, each with a ✕ that removes it (shown while its row is hovered or focused, like a tab's ✕), and Clear Recent Files below the list. The File menu has no ✕ of its own. Removing or clearing doesn't ask, and changes both places, since both read the one list in `state.yaml`. Nothing remembers a removal: opening the file again adds it back. A "Show Recent Files" program setting waits for App Settings (see plan.md).
- **Window title:** the note's title (see [Titles](#titles)), with a ● while it has unsaved changes.
- **Dropped files** insert a Markdown link to the file at the drop point; they aren't opened. The path is relative to the note's folder, with spaces encoded as `%20`. Image files (png, jpg, jpeg, gif, svg, webp) get image syntax, `![name](path)`; copying them into the media folder waits for the image drag-and-drop task. Dropping onto an untitled note offers to save it first, since there is no folder to be relative to; declining inserts nothing. Several files dropped together insert one link per line. A file on another drive has no relative path, so it gets an absolute `file:///` link (see plan.md for exports).
- **File > Auto Save** changes the setting where the open note gets it (decided by the engineer in task 12, replacing a disabled item). When the note's project sets `saving.autoSave`, it changes the project's value, and the project keeps its own value even when it matches the program setting (decided by the engineer), unlike the Project Settings page, which removes an override equal to what's inherited. Otherwise it changes the program setting (`settings.yaml`). The check shows the value that applies to the note.
- **Changes from other programs:** the open file is watched. If it changes on disk and the note has no unsaved changes, it's reloaded. If it has unsaved changes, the user is asked whether to reload (losing them) or keep their version, which overwrites the outside changes on the next save.
- **A file that's gone** (deleted, or moved somewhere the watcher can't follow, by another program or in the project explorer): the note stays open with its tab title crossed out. A message says the file is gone when another program removed it; a delete in the explorer shows none, since the user knows what they did (the engineer's choice). It counts as unsaved only if it was edited, so closing it without edits doesn't ask; Save recreates the file at its old path. If the file comes back, the note is no longer crossed out. A crossed-out note comes back crossed out after a restart, even with no edits: it keeps a recovery copy marked "unedited" (in the copy's YAML), which the session's tab claims at the next launch; an unedited copy no tab claims is deleted rather than listed in the recovery tab, since it holds no unsaved work. At a normal exit, the copy holds the text last saved, so changes the user chose not to save don't come back. (All decided by the engineer in the explorer's second stage.)
- **A file that's renamed** in its folder by another program, or renamed or moved in the project explorer, takes its open note along: the tab shows the new name, and the recovery copy, the watcher, the project, and the recent files follow it, even when only the case of the name changed.
- **After a crash,** the app's first window opens on the **recovery tab** instead of a new-tab page, listing every recovery copy left behind, newest first (decided by the engineer after the multiple-windows task, replacing a dialog that offered only the newest copy):
  - Each copy shows its note's title, when it was written, and, for a saved note, its folder (its full path is the tooltip). It looks like the new-tab page's recent files; both are drawn by `StartPage` and `FileList`.
  - Clicking a copy restores it in a tab after the recovery tab; its ✕ discards it without asking, as removing a recent file does. Restore All restores every copy, in list order. The tab closes itself once its list is empty.
  - Closing the tab while copies are left asks "What do you want to do with recovered files?" (the engineer's wording): Keep for Next Time (first, where the focus starts, so Enter deletes nothing) or Delete Them, with ✕ to cancel. Kept copies stay on disk and are listed at the next start. Closing the window or Exit keeps them without asking.
  - The recovery tab can't be split or moved to a new window, as there's one per app.
  - A copy of a file that's already open is restored as an untitled note, so neither writes over the other. A copy restored before its file is opened becomes that file's open note instead, so later openings share it. The two cases differ on purpose: making them match was judged not worth it.
  - Opening a listed file another way (Open File, recent files) opens the file and leaves its copy listed. Saving it alerts "A Recovery Copy of This Note Has Other Changes" with Save or Save As... (✕ cancels), when the copy's text differs; after Save is chosen once, that note isn't asked again.
  - Saving a restored copy whose file was saved after the copy was written alerts "The File Changed After This Recovery Copy", with the same choices, until the note is first saved.
  - Every opening of a note gets its own recovery copy ID, so a copy can't be written over by another copy of the same file, such as one written while an older copy waits in the recovery tab.
  - With session restore on, a copy belonging to a tab in the session comes back in that tab instead of being listed (see [Session restore](#session-restore)).
- **Remembered between sessions:** Word Wrap and zoom in `settings.yaml`, Status Bar visibility in `state.yaml` (window layout), and the open windows and tabs in `session.json` (see [Session restore](#session-restore)), as in [file-structure.md](file-structure.md#user-application-data).

How it's built:

- **`NoteDocument`** (`Bugadillo.Core/Documents`) is one open note: its text, its file, and every decision about them (what to ask, when to save, which line endings to write). `OpenNotes` (app-wide) keeps one `NoteDocument` per open file, shared by every tab and window showing it. `Workspace` (`Bugadillo.Core/Tabs`, one per window) holds the window's tabs and the window-wide work: the window title, the unsaved-changes check on closing, Save All, saving when the window loses focus, dropped files, and the recovery tab at start. `RecoveryList` (held by `OpenNotes`, so app-wide) is the list of copies found at start; notes check it before saving. The host supplies only the window, the system file dialogs, a file watcher, and dropped files, through interfaces in `Bugadillo.Core/Hosting`, so the logic is tested with fakes.
- **The text lives in C#** (`SharedText`, decided by the engineer in task 12), so several editors can show one note: a duplicate tab, a split, or another window. Each editor is a client in [@codemirror/collab](https://codemirror.net/examples/collab/)'s protocol (`sync.js`): it pushes its edits with the version it last saw, and `SharedText` accepts them only if no other editor's came first. Otherwise the editor pulls the others' edits, collab fits its own after them, and it pushes again. `SharedText` applies CodeMirror's change format (`ChangeSetJson`) to its copy and asks every editor to pull. Edits from other editors are marked remote, so they aren't in that tab's undo history (Ctrl + Z undoes the tab's own edits), and features that react to typing, such as footnote clean-up, skip them. Loading a file replaces the text as an update every editor receives. Every accepted update is kept for the note's lifetime; dropping old ones once every editor has them is possible later if it's ever needed.
- **Unsaved changes** are worked out in `SharedText`, by comparing its text with the text last saved, so undoing back to the saved text clears the ●.
- **Timing:** `SaveScheduler` is plain timekeeping (a pause as long as the delay, or the maximum interval since the first unwritten change); each `NoteDocument` arms one timer from it. The title is refreshed on the same schedule, not on every keystroke.
- **Saving** writes a temporary file beside the note and moves it over the note. Files are read and written as UTF-8, keeping a byte-order mark if the file had one. The editor works in LF; endings are converted on save.
- **Outside changes:** the watcher's events are only hints. The file is read and compared with what the app last read or wrote, so the app's own saves (which arrive as a rename onto the note) don't count.
- **File dialogs** use the classic Windows dialogs (`GetOpenFileName` and `GetSaveFileName` in comdlg32) rather than WinRT's pickers, which can't show named filters such as "Markdown (*.md, *.markdown)".
- **Dropped files:** the page can't see file paths, so `fileDrop.js` sends the files to the host with WebView2's `postMessageWithAdditionalObjects`, the host reads their paths, and `Workspace` answers with the links, which the active tab's editor inserts where the files were dropped.
  - MAUI creates its Windows WebView2 control with `AllowDrop` off, which blocks every drop from outside the app, so `MainPage` turns it on. MAUI 10.0.120 turns it on itself ([dotnet/maui#37904](https://github.com/dotnet/maui/pull/37904)); the line is harmless after that.
  - While a drag is over the editor, the browser keeps the file list empty, so `dragover` checks the drag's types for "Files" instead. Only the `drop` event has the files.
  - Files dragged from a WinForms test program reach `dragover` but never `drop`; files dragged from Explorer work. Test drops with Explorer.
- **Web addresses dropped from a browser** (decided by the engineer after task 10) become web links, not links to the temporary file the browser attaches to the drag.
  - `fileDrop.js` checks the drag's `text/uri-list` first. If it holds an address that isn't a `file:` address or a page of the app itself (a link dragged out of the preview), the address goes to .NET instead of the files.
  - `DroppedFileLinks.ForWebAddress` returns `[title](address)` for http, https and mailto addresses. It returns `![alt](address)` for images, which the preview loads from the web; nothing is saved locally. For any other address it returns null, and the editor inserts the drag's plain text.
  - The title is the link's text, or the image's alt text, taken from the drag's `text/html`; `DOMParser` reads it without running anything. Otherwise it's the attached file's name without `.url` or `.download`, or the image file's name. With no title, the address is inserted as `<address>`.
  - What Edge puts on a drag, observed in the app:

    | Dragged | Attached file | `text/html` |
    |---|---|---|
    | A link in a page | none | `<a href="…">link text</a>` |
    | An image | a copy, e.g. `photo.png` | `<img src="…" alt="…">` |
    | The address bar icon | `<page title>.download` | none |

  - Firefox wasn't observed: a fresh test profile stops at a first-run terms prompt. Its address and title rules are expected to work the same, but this is unconfirmed.
- **Following links** (decided by the engineer after task 10):
  - **How:** clicking a link in the preview follows it. In the editor, Ctrl + click follows it, as in VS Code and Word, and a plain click places the cursor. While Ctrl is held, the link under the pointer is underlined and shows a hand cursor (`linkFollow.js`). That covers inline links, images, reference links, and `<…>` autolinks. Footnote references look like links to the parser and are skipped.
  - **Only Markdown link syntax makes a link** (decided by the engineer after task 10). Bare addresses (`https://…`, `www.…`, `name@example.com`) stay plain text in both views, because `<…>` already marks an address as a link. Neither the preview's Markdig pipeline (no `UseAutoLinks`) nor the editor's parser (no GFM `Autolink` extension) looks for them.
  - **Email:** `<name@example.com>` and `[text](mailto:name@example.com)` both open the default mail program. `[text](name@example.com)` is a relative file link under CommonMark, so a long-form email link needs `mailto:`.
  - **What a link does** (`NoteLinks` classifies it, `LinkFollower` acts on it):
    - Web and email links open in the default browser or mail program.
    - Notes (`.md`, `.markdown`) open in a new tab beside the link's tab, or switch to a tab in the window already showing them. A `#heading` part scrolls to that heading: the preview scrolls to the heading's element, and the editor puts the cursor on the heading's line. Headings are found by the preview's GitHub-style identifiers (`HeadingAnchors`). A missing heading shows a message.
    - Other files open in their default program, and folders open in Explorer (`IShellLauncher`, which is a shell execute in the host).
    - Programs and scripts (`.exe`, `.bat`, `.ps1`, `.lnk`, `.msi`, and the rest of `NoteLinks.ProgramExtensions`) ask "Run a Program?" first, with Cancel as the default, because a shared note could link to one.
    - Other schemes (for example `ms-settings:` or `javascript:`) aren't followed, since they can start programs, and show a message.
    - Missing files show a message.
  - **Relative links** are relative to the note's folder. In an untitled note, following one asks to save the note first.
  - **Preview clicks** are caught by `preview.js` on the document pane, so Blazor doesn't treat a relative link as one of its own pages. Links to an element of the preview itself (headings, footnotes) scroll at once without involving .NET.
- **Local images in the preview** (decided by the engineer: any image path the note uses, including other drives):
  - The page is served from the app's own origin and can't load files from disk. While sanitizing, `MarkdownRenderer` rewrites a local image's address (Markdown or HTML `<img>`) to `https://local-image.bugadillo/?path=…` (`LocalImages`).
  - The host's `LocalImageServer` answers those requests through WebView2's `WebResourceRequested`, only for image requests and only for image file types. Anything else gets a 403, and an unreadable file gets a 404.
  - Web images load as before. In an untitled note, relative images can't be resolved and show as broken.
  - `file:` links are allowed through the sanitizer so they can be clicked; the page never loads them itself.
- **Settings files** are read as YAML trees (`YamlSettingsFile`) rather than into classes, so keys the app doesn't know yet survive a rewrite. A value that isn't valid is skipped and logged, and the next layer's value is used (project, then program, then the environment file's default).
- **Startup:** `settings.yaml` and `state.yaml` are loaded before the window opens, on a worker thread. Waiting on the UI thread for a read that resumes on the UI thread deadlocked startup in testing.

### Project Settings

File > Project Settings shows a settings page in the document pane, in place of the note, sectioned like the `project.bdproj` schema. It lists only the settings the app uses so far; others are added as their features arrive. A setting has a description only when its label doesn't explain it. Settings that only apply with Auto Save say so in their label (for example, "Auto save delay after typing stops (milliseconds)"), as decided by the engineer. Each change applies and is written at once. Rewriting the file keeps keys the page doesn't show, but drops comments, because YamlDotNet doesn't preserve them (accepted by the engineer). A close button (×), pinned to the page's upper-right corner so scrolling doesn't move it, and Esc return to the note, with its cursor and undo history intact. While the page is showing, the Edit and Insert commands and Toggle Preview are disabled, as in the preview; File commands still work. Opening, creating, or restoring a note closes the page. A note opened while the preview is showing is shown in the preview.

Defaults are shown without moving the controls (the engineer's choice, replacing per-setting Reset buttons, which shifted the inputs). A setting's default is what the project would inherit: the app's `settings.yaml` value if it sets one, otherwise the built-in default.

- **Dropdowns** start with a "Default (…)" option naming the default; choosing it removes the setting from the project file.
- **Checkboxes** show "Default: On" or "Default: Off" in muted text after the description. Setting one back to its default removes it from the project file, so the project follows later changes to the default (the engineer's choice over storing it explicitly).
- **Number boxes** show "Default: …" the same way and are empty when the project doesn't set them, with the default as grayed placeholder text. Clearing the box removes the setting.
- Any value equal to the default is removed rather than stored, whichever control set it, and the control then shows it as the default.
- **Restore All Defaults** at the bottom of the page asks first (Cancel is the default button), then removes every setting the page knows from the project file, including invalid values, and keeps everything else. It's disabled when the project sets nothing.

Project Settings is for a note in an open project; it uses the project's `project.bdproj`, which is created, if saving a note hasn't already, the first time a setting is changed from its default. A note outside every open project has no project settings (see [Project Explorer](#project-explorer)).

### Front matter

Note metadata uses Jekyll-style YAML front matter (a `---` block at the top of the file). This keeps files readable by other Markdown tools. Front matter holds:

- `created`: the creation timestamp. Filesystem dates are unreliable as a permanent record, because copying, syncing, and version control checkouts reset them. They are therefore read only once, to estimate `created` the first time a note from elsewhere is saved, and then stored in the note.
- `template`: the path of the template a note is generated from.
- Template property values.
- Filter state for tables inside the note.
- `spellcheck: true` or `false`: the note's own spellcheck setting, written by View > Spellcheck (see [Spellcheck](#spellcheck)).

The exact formats are in [file-structure.md](file-structure.md).

### Project settings

The project file holds all project settings. It is YAML with its own extension, so that opening it opens the project. Bookmarks are kept separately in `bookmarks.yaml`, so they can sync with the project while a team's version control ignores them. State that belongs to a specific view (board positions, table view sorts and filters) is stored in that view's file. If a later feature (for example, search indexing) needs more, a hidden project directory will be considered then.

Security-sensitive decisions, such as which files or projects are trusted to run scripts, are stored in user settings and never in the project. Otherwise a shared project could mark itself as trusted.

## Notes and the Editor

### Titles

A note's title is its first heading, in document order, at or above the lowest title heading level (`notes.lowestTitleHeadingLevel`, H1 to H6; by default H6, so any heading counts). Headings below that level are skipped rather than ending the search, so with a level of 3, a note starting with an H4 and then an H2 takes the H2. The level is a project setting, so a project whose notes keep their H1s for sections can limit titles to H1. The title is worked out again when the settings change, for example when the note's project file loads. A templated note follows the same rule: its title is the first template property used in a heading at or above that level (decided by the engineer after task 10). If there is no title, the filename without its extension is used.

### Plain text

Text files (`.txt`), and project data in text formats with no screen of their own (YAML files, `.json`, the project's `dictionary.txt`), are edited in the editor's plain mode (the engineer's choice after review of the explorer's second stage): no Markdown coloring, footnote tidying, link following, links for dropped files, or spellcheck. Preview, spellcheck, and the commands that read or write Markdown (Clear Formatting, comments, list sorts, and the Insert items and toolbar buttons) are disabled; sorting lines, find and replace, and the rest still work. A plain file's tab title is its file name. `ExplorerItemKinds.PlainTextExtensions` lists the formats, and `NoteDocument.IsPlainText` tells the editor (`options.plain` in `editor.js`) and the menus (`EditorState.IsPlainText`).

### Edit and preview

The default is a toggle between edit mode and preview mode. A setting offers a split view showing both side by side.

**Implementation:**
- **Editor:** CodeMirror 6, assembled from individual packages (`state`, `view`, `commands`, `language`, `lang-markdown`, `search`, and `autocomplete` for [link suggestions](#link-suggestions)) rather than its `basicSetup`, which adds line numbers, code folding, and general autocomplete that a notes editor doesn't need. The browser's own spellcheck is turned off in the editor; Bugadillo's spellcheck is described under [Spellcheck](#spellcheck).
- **Preview:** rendered in C# by `MarkdownRenderer`. Markdig converts the Markdown with front matter skipped, pipe tables, and GitHub-style heading anchors. Bare addresses aren't turned into links. HtmlSanitizer then cleans the result. The extra syntax (highlight, footnotes, and so on) is added in its own task.
- **Markdown inside HTML:** as in CommonMark, the content of an HTML block (for example, lines inside `<div>…</div>`) is raw HTML, and Markdown in it isn't rendered. There are two ways to use Markdown inside HTML:
  - CommonMark's own way: blank lines between the tags and the Markdown.
  - A `markdown` attribute on the opening tag, for example `<div class="aside" markdown>`. A value isn't needed (`markdown="1"`, as used by PHP Markdown Extra, also works). It suits tools that wrap text without blank lines.

  `MarkdownInHtml` implements the attribute by rewriting such a block into CommonMark's form before parsing: the tags go on lines of their own with blank lines around the content, and the attribute is removed. The rewrite's position map lets `LiteralRegions` report positions in the original text, so footnote editing and comment toggling treat the content as Markdown too. Limits:
  - Only blocks at the top level of the note are rewritten. A block inside a list or a block quote isn't, because the inserted blank lines would end the list or quote.
  - `pre`, `script`, `style`, and `textarea` keep raw content, since HTML treats their content as raw.
  - Markdown inside inline HTML, such as `<span>*text*</span>` within a paragraph, already renders, as CommonMark specifies.
- **Toggle:** the toolbar's Toggle Preview button switches modes. The editor stays loaded but hidden while the preview is shown, so its undo history and cursor survive switching back. The text is read from the editor only when the preview is opened. There is no per-keystroke traffic between JavaScript and C#. Focus moves to the preview when it opens and back to the editor when it closes. Editing commands are disabled while the preview is shown.
- **Sanitizing:** HtmlSanitizer keeps `<style>` blocks, but rewrites their CSS in a normalized form (for example, `green` becomes `rgba(0, 128, 0, 1)`) and drops properties it doesn't recognize. It also allows `class` and `id` attributes and `mailto:` links, and removes scripts, event handlers, `javascript:` URLs, and frames.
- **Bundle size:** the editor bundle is about 500 KB minified, mostly because `lang-markdown` includes HTML, CSS, and JavaScript highlighting for embedded code. It loads from disk, so this hasn't been optimized. If startup measurements show it matters, the embedded-language support can be trimmed.

### Editing commands

| Command | Behavior |
|---|---|
| Ctrl + / (comment) | Applies to the selection if there is one, otherwise the current line. See [Comment toggling](#comment-toggling). |
| Click in the left margin | Selects the whole line, including its line break. Dragging selects line by line, and Shift + click extends the selection by whole lines. The margin is an empty CodeMirror gutter (`lineSelection.js`) that takes the place of the content's left padding. A line that wraps is selected in full. |
| Drag selected text | Moves it; holding Ctrl when releasing copies it instead. A caret shows where it will land, and Esc cancels. A click inside the selection without dragging places the cursor there. Dropping onto the selection itself does nothing. The move is one undo step. CodeMirror relies on the browser's native drag and drop for this, which didn't work in the app's WebView2 host in testing: the drag never took over, and CodeMirror fell back to starting a new selection. `dragMove.js` therefore moves text with mouse events. The distance the pointer must move before a drag starts is `Editor:DragThresholdPixels` in the environment file (4, matching Windows' default). Near the editor's top or bottom edge, within `Editor:DragScrollMarginPixels` (24 by default), the editor scrolls, faster the further the pointer goes into the margin or past the editor. Dragging text in from other apps still uses native drag and drop. |
| Alt + Up / Alt + Down (move block) | Applies to the selection if there is one, otherwise the current line. A partial selection moves every line it touches. CodeMirror's own `moveLineUp` and `moveLineDown` do exactly this. |
| Edit > Comment / Uncomment | One-way versions of Ctrl + /, with the same rules. Comment is disabled when the section is already entirely inside one comment; Uncomment is disabled when it isn't. |
| Edit > Sort > A-Z / Z-A | Sorts the lines the selection touches, or the whole note (after any front matter) with no selection, and selects the sorted lines. See [Sorting](#sorting). |
| Edit > Clear Formatting | See [Clear formatting](#clear-formatting). |
| Edit > Cut / Copy / Paste | The menu items go through the host's clipboard (`ISystemClipboard`), because the web view lets only a key press read the clipboard. With nothing selected, Cut and Copy take the whole line, as the keys do. Paste replaces the selection and counts as a paste, so footnote clean-up treats it like Ctrl + V. |
| Insert > Table | Asks for the size in a dialog: rows (including the header) and columns, up to `Editor:TableSizeLimit` (100). The toolbar button offers a grid instead, `Editor:TablePickerSize` cells square (8). The table goes on a blank current line, or after the current line, with a blank line on each side, and the cursor lands in the first header cell. `MarkdownTables` in C#. |
| Insert > Footnote | Inserts a footnote after the selection, exactly as typing `[^` does. |
| Insert > Blockquote | Adds `> ` to each line the selection touches, or to the current line. It only adds: quoted lines gain another level. Blank lines among several get `>` alone, so the quote continues without trailing spaces. `Blockquotes` in C#. |
| View > Word Wrap | Turns line wrapping on or off. On by default, and remembered in `settings.yaml`. |
| View > Spellcheck | Turns spellcheck on or off for the open note, in its front matter. See [Spellcheck](#spellcheck). |

### Keyboard shortcuts

- **One registry.** `Shortcuts` in `Bugadillo.Core/Keyboard` lists every command shortcut: the command name, its scope, and its keys. The first key is the one shown in menus (for example, Redo is labeled Ctrl+Y and also bound to Ctrl+Shift+Z). Menu items take their shortcut labels from this list.
- **Scopes:**
  - `Editor`: bound in CodeMirror's keymap, so they work while the editor has focus. The editor receives the list from C# when it's created and binds each command name to the function of the same name in `commands.js`, the map that menus and toolbar buttons run as well.
  - `Application`: work wherever focus is. `shortcuts.js` listens for key presses before any element sees them and calls `Shell.RunCommand`, which passes the command to `ApplicationCommands`. Zoom, Save (Ctrl + S), Save All (Ctrl + Shift + S), and the tab and group keys so far; the explorer will add more. A shortcut can be a chord with a prefix key, such as Ctrl + K then Left (see "Split groups").
  - `Native`: cut, copy, and paste, which the web view handles itself. They're in the registry only for their labels.
  - `Explorer`: the project explorer's own keys, which work while its tree has focus and take the place of what those keys do elsewhere (Ctrl + N makes a file there rather than a tab). `shortcuts.js` leaves a key to an element that owns it while focus is inside it, so the application listener skips them in the tree; `ExplorerPanel` runs them (`Shortcuts.ExplorerCommandFor`). Their keys may repeat other scopes' keys, but not each other's (the tests check both).
- **Explicit keymap.** CodeMirror's `defaultKeymap` isn't used, because it binds keys the app will need: Alt+L, Alt+A, and Alt+U would block Alt + letter menu access, and Ctrl+I, Ctrl+[ and Ctrl+], Ctrl+Shift+K, and Ctrl+M are taken too. `keymap.js` instead lists the movement and editing keys the spec asks for (arrows, Ctrl + arrows, Home and End, Ctrl+Home and Ctrl+End, Page Up and Page Down, Backspace and Delete, Ctrl+Backspace and Ctrl+Delete, Enter, and Tab). Updating CodeMirror can't add bindings silently.
- **Home** goes to the start of the line's text, then to the start of the line, as the spec requires. With word wrap, it goes to the start of the visual line first.
- **Single-character keys and Shift.** For keys such as `+` or `/`, the character typed already reflects Shift (Shift + `=` types `+`), so Shift isn't compared for them, as in CodeMirror. Ctrl+Plus therefore works with or without Shift, and on the number pad. It's also bound to Ctrl+= so that it works without Shift.

### Clear formatting

Edit > Clear Formatting removes Markdown formatting from the selection, or from the current line with no selection, leaving the text as the preview reads it. `ClearFormatting` in C# parses the note with Markdig (with source positions) and works in three passes: whole blocks, line prefixes, then inline delimiters.

- **Inline formatting is removed only inside the selection:** bold, italic, strikethrough, highlight, subscript, superscript, and inline code lose their delimiters; links become their text; images become their alt text; autolinks (`<https://…>`) lose their brackets; HTML tags are removed, keeping the text between them; hard line breaks become soft.
- **Partly selected formatting** closes just outside the selection: `**ab [cd** ef]` becomes `**ab** cd ef`, and `[ab](u)` with `b` selected becomes `[a](u)b`. A delimiter put back at the selection's edge moves away from it past spaces and removed text, so it stays valid Markdown (a closing `**` can't follow a space). If that leaves the formatting outside the selection empty, its other delimiter is removed instead. Nested formatting resolves from the inside out. An image is replaced whole even when only partly selected.
- **Block formatting applies to every line the selection touches:** heading markers (including a setext underline), list and task markers with the list's indentation (so nested items can't become code), and quote markers are removed. Horizontal rules and page breaks (`\\\`) are removed as lines. Indented code loses the four spaces that made it code.
- **Structures that can't survive being split are cleared whole when touched:** a fenced code block loses both fences and keeps its content; a table becomes one line per row, with each cell's formatting cleared and the cells separated by a single space, spaces that keep the columns aligned, or tabs (`clearFormatting.tableCellSeparator` in the README). Aligned columns measure text with `DisplayWidth`, which counts East Asian wide characters and emoji as two columns, as monospaced fonts show them; it uses the main blocks of Unicode's East Asian Width classes rather than the full table.
- **Kept as they are:** comments, front matter, link reference definitions (`[id]: url`), backslash escapes, and entities. Unescaping `\*` could create formatting rather than remove it.
- **Footnotes:** if the section has footnote references, a dialog asks whether to keep them, remove the references, or inline each footnote's text in parentheses (`word (the note)`). An empty definition inlines as nothing. Definitions are kept in every case; footnote clean-up then handles any orphaned by the change, as with any edit.
- **Known limitation:** a block inside an HTML element with the `markdown` attribute is seen as raw HTML here, so Clear Formatting removes its tags but not the Markdown formatting inside it.

### Comment toggling

Ctrl + / toggles an HTML comment. `HtmlComments.Toggle` in C# decides the edit, and the editor applies it as one undo step.

1. The section is exactly the selected text. With no selection, it's the current line's text, without its indentation and trailing spaces.
2. If the section is entirely inside one comment, only the section is uncommented:
   - If the section covers all of the comment's text (with or without the `<!--` and `-->`), the comment is removed, along with one space inside each delimiter.
   - If it covers part of the text, the comment is split. The text before and after the section stays commented, as `<!-- a --> b <!-- c -->`, and whitespace next to the section moves outside the comments. With no selection, this applies to the current line, so the line is taken out of a multi-line comment.
   - With no selection on an empty line inside a comment, the whole comment is removed.
3. Otherwise the section is wrapped as `<!-- text -->`. HTML comments can't nest, so a comment that straddles the section's edge is taken in whole, and the delimiters of comments inside are removed. The result is one comment.
4. On an empty line, `<!--  -->` is inserted with the cursor in the middle.
5. The selection, or the cursor, stays on the same text.

`<!--` inside code or front matter isn't a comment. A comment with no `-->` runs to the end of the note, as in HTML. Commenting a footnote part is still a removal for [`footnotes.onDelete`](#atypical-markdown-syntax), so its partner is commented too.

Known limitation: if the text being commented contains `-->` inside code, for example `` `-->` ``, that `-->` ends the comment early when rendered, because HTML ignores Markdown code inside a comment.

### Sorting

Sort works on Markdown blocks, as the preview shows them, not on raw lines. Decided by the engineer after task 9.

- **Blocks:** the note is split into its top-level blocks with Markdig (paragraphs, lists, tables, code blocks, quotes, headings, and so on). Lines never move from one block to another. Lines Markdig takes out of the document, such as link and footnote definitions, form blocks of their own.
- **Inside each block:**
  - A paragraph is one item: lines joined by soft line breaks render as one paragraph and stay together. Hard line breaks (two or more trailing spaces, a trailing `\`, or `<br>`) split it into items, which are sorted. Each break stays at its position, so the last item still ends the paragraph.
  - A list's items are sorted. Lines indented further than the least indented ones belong to the item above them, so items keep their nested children, blank lines inside them, and lazy continuation lines (unindented text right after an item's text). Nested items are sorted within their parent, at every level, or to a set number of levels for Shallow and Custom Sort. Below the top level only list items move: a paragraph or code inside an item, after a blank line, stays in place and splits the nested items around it into runs sorted separately. When every item in a run is numbered, the numbers stay in place and the items move between them. Indentation is measured after any `>` quote markers.
  - A table's rows are sorted below its header, cell by cell.
  - A code block's lines are sorted between its fences, as written; blank lines stay where they are.
  - A quote's contents are sorted as a document of their own, by these same rules, with its `>` markers staying in place.
  - Headings, rules, HTML blocks, and definitions aren't sorted inside.
- **Arranging blocks:** with "by first line", groups of blocks are also reordered by their first shown line after their contents are sorted (a table by its header, a code block by its first line of code). Blocks with no blank line between them, such as a heading and its paragraph, move as one group, so a move can't merge blocks into a different structure. Blank lines between groups, and at the top and bottom, stay where they are.
- **When to ask:** if the lines span several blocks and at least one isn't a paragraph (looking inside quotes too), a dialog offers "Sort Blocks in Place" and "Sort Blocks by First Line" as bold links, with a close button in place of Cancel and no message under the title, plus checkboxes for the contents to sort: List Items, Table Rows, Code Contents, and Blockquote Contents, offering only the kinds present. Lists and quotes start checked; table rows and code start unchecked, because their order usually means something. Paragraphs split by hard breaks are always sorted. Otherwise no dialog is shown: several paragraphs are arranged by their first line, and a single block has its contents sorted.
- **Comparison** is by the text the preview shows: list, task, quote, and heading markers, formatting, link targets (a link compares by its text, an image by its alt text), footnote references, and HTML tags are left out (`SortKeys`, which renders the line with Markdig's plain-text output). Code compares as written. Comparison is natural and ignores case: numbers compare by value (item 2 before item 10). Equal items keep their order.
- **One undo step.** `LineSorter` (regions and the public API), `BlockSorter` (blocks and arranging), `ListItemSorter`, and `SortKeys` in C#; the dialog is `EditingDialogs.SortBlocks`, asked by `MarkdownEditor`.

### Find and replace

Ctrl + F opens a find bar at the top of the editor; Ctrl + H opens it with the replace row showing. A button expands or collapses the replace row. The search engine, match highlighting, and the next, previous, replace, and replace-all commands come from `@codemirror/search`. Its default panel always shows the replace field, so `findPanel.js` provides its own panel through the package's `createPanel` option. Find in the preview isn't supported yet; project-wide find is its own task.

- **Options:** match case (`Aa`), whole word (`ab`, underlined), regular expression (`.*`), and find in selection (`≡`) on the find row; preserve case (`AB`) on the replace row. The bar shows the match count: "3 of 12" when a match is selected, "12 matches" otherwise, or "No matches" or "Invalid pattern". Counting stops at `Editor:FindMatchCountLimit` in the environment file (10,000 by default) and shows "10000+" beyond it, so that a common word in a long note can't slow typing.
- **Keys:** Enter and F3 go to the next match, Shift + Enter and Shift + F3 to the previous one, Enter in the replace field replaces the current match, and Esc closes the bar.
- **Opening and refocusing:** Ctrl + F and Ctrl + H also refocus the bar when it's already open. Both focus the find field; Ctrl + H also expands the replace row. Text the user selected, on a single line, replaces the find text. A match that find or replace selected doesn't, so pressing Ctrl + F after finding keeps the query (`selectedBySearch` tracks this). A multi-line selection doesn't either, because it's more likely meant for find in selection. With the regular expression option on, the selected text is escaped.
- **Find in selection:** turning the option on fixes the search area to the selection at that moment, or the cursor's line if nothing is selected. Unlike VS Code, turning it on or off never changes the editor's selection, so a large selection doesn't have to be made again. Selecting other text afterwards, including by finding matches, doesn't move the area; to change it, turn the option off, select, and turn it on again. The area has its own background color (`--search-area`), separate from the selection's. It follows edits, and text typed at its edges joins it. Closing the bar turns the option off. It's implemented in `searchArea.js` as a state field and a match filter on the query.
- **Preserve case:** each replacement copies the matched text's case pattern: all capitals, all lowercase, or a capital first letter. Matches with any other pattern, such as `iPhone`, or with no letters, are replaced as typed. The rule is `PreservedCase` in C#, following the text operations rule. `replace.js` runs the package's replace command without applying it, sends the matched and replacement text to C#, and applies the adjusted result if the note hasn't changed meanwhile.
- **Undo in the bar:** after Replace or Replace All, Ctrl + Z and Ctrl + Y in the bar undo and redo in the note. After typing in a field, they act on that field, as in any text box. Undo and redo therefore have two bindings each in `keymap.js`: one for the editor, and one scoped to the find bar that doesn't prevent the browser's default, so a field's own undo still works when the bar hasn't changed the note.
- **Tab order:** the expand button, the find field, the replace field (when showing), the find options, previous and next, the replace row's buttons, and the close button last. The close button sits at the far right of the bar.

### Spellcheck

Misspelled words in the editor get a wavy red underline (`--misspelling-underline`). The preview isn't checked. Decided by the engineer in task 11:

- **Library and dictionary:** [WeCantSpell.Hunspell](https://github.com/aarondandy/WeCantSpell.Hunspell) 6.0.3, a pure .NET port of Hunspell, so no native library is needed on any platform. The US English dictionary is the official en_US Hunspell dictionary from [SCOWL](https://wordlist.aspell.net/dicts/) (release 2026.02.25, size 60, the default). Hunspell dictionaries exist for most languages, which leaves room for more later. The `.aff` and `.dic` files are embedded in `Bugadillo.Core` (`Spelling/Dictionaries/`), and their README, which holds the license, is copied to `Licenses/` in the app's output. Each language is listed in `SpellingLanguages`.
- **Where checking happens:** C#, like the other text rules. `spellcheck.js` sends the whole note to `SpellChecker` once at load and then `Spelling:CheckDelayMilliseconds` (500 ms) after typing stops. It shows the answer only if the note hasn't changed meanwhile, and the underlines move with edits until then. Answers from Hunspell are cached per word.
- **What's checked:** `SpellingScanner` finds words: letters, marks, and digits, with apostrophes (straight or curly) inside a word. Hyphenated words are checked as their parts. A word right after an apostrophe is correct with or without it, since the apostrophe may belong to the word (`'tis`) or open a quote (`'quoted'`); the underline covers only the word (decided by the engineer after task 11's review). Never checked: code, link and image targets and titles, reference labels and definitions, `<…>` autolinks, HTML tags (the text between them is checked), footnote labels, and plain numbers. Five settings skip more: words with digits (on by default), words in all capitals, HTML comments, front matter, and web and email addresses written as plain text (all off). Markdown inside `markdown` HTML blocks is parsed as Markdown, through `MarkdownInHtml`'s position map.
- **Settings:** `spellcheck.*` project settings, with program defaults in `settings.yaml`, like the other settings. The language is a setting with one choice (`en-US`) for now.
- **A note's own setting:** View > Spellcheck writes `spellcheck: false` or `spellcheck: true` into the note's front matter, creating the front matter if needed. It's a normal edit, so it can be undone, and the note needs saving. It wins over the project and program settings. Toggling back to the project's value keeps the explicit line, so later project changes never affect that note. The menu item's check mark shows whether the note is checked, whichever setting decides it.
- **When the project or program setting changes** while a note with its own, different setting is open, the note keeps its setting, and a notice above the document says so. A note whose own value matches the new value gets no notice, since nothing about it changed (decided by the engineer after task 11's review). The notice reads: "This note has its own spellcheck setting, so it wasn't changed." It's followed by a link, "Remove this note's setting", which removes the line (and the front matter, if nothing else is left in it). The notice also has a ✕ to dismiss it, and it goes away when the note is reloaded. `NoteDocument.SpellcheckSettingChanged` reports only changes while the note is open; loading its project when it opens isn't a change. Project Settings also refreshes every other open note in the same folder, which counts as a change for them.
- **Right-click menu on a misspelled word:** up to `Spelling:SuggestionLimit` (6) suggestions, without access keys, as in Windows ("No Suggestions" when there are none); then Add to Dictionary, Add to Project Dictionary (only for a saved note), and Ignore All; then the usual items. The word under the cursor counts, or a selection that covers exactly one misspelled word. Choosing a suggestion puts the cursor after the new word, as in Word and VS Code (decided by the engineer); otherwise CodeMirror would move a cursor inside the word to its start.
- **Added words:** Add to Dictionary writes to `dictionary.txt` in the user data folder, for every note. Add to Project Dictionary writes to `.bdproj/dictionary.txt` in the note's project root, and is disabled for a note outside every open project. The engineer chose to collect project data files other than `project.bdproj` in the `.bdproj/` folder. Both lists are UTF-8, one word per line, and are re-read when they change, so removing a word by editing the file works without a restart. A manager for them waits for App Settings. As in Hunspell, a word added in lowercase also matches when capitalized or in all capitals; the first letter counts, so `'tis` also matches `'Tis`. Adding a word that follows an apostrophe asks which form to save. The dialog has only its title (the Add command's name) and the two forms as written, `'Tis` and `Tis`, as links like the Sort dialog's, with the ✕ to cancel (decided by the engineer). The form without the apostrophe is the default, so a quote mark isn't saved by accident. Ignore All ignores the word without the apostrophe, which covers both forms. Ignore All isn't saved; it lasts until Bugadillo closes.
### Zoom

Ctrl + Plus, Ctrl + Minus, and Ctrl + 0 zoom the document pane's text (the editor and the preview), not the rest of the window. Steps and limits are in the environment file's `Zoom` section: 10% steps from 50% to 300% by default. Invalid values (a step that isn't positive, or a range that doesn't include 100%) are logged, and the defaults are used. The zoom level belongs to the window (`DocumentZoom` is a scoped service) and is remembered in `settings.yaml`. The project explorer will get its own scale, as the spec describes.

### Atypical Markdown syntax

| Feature | Syntax |
|---|---|
| Highlight | `==text==` |
| Subscript | `~text~` |
| Superscript | `^text^` |
| Footnote | `[^n]`, numbered and renumbered automatically |
| Task list | `- [ ]` / `- [x]` |
| Page break | `\\\` alone on a line. A line with other content or extra whitespace renders literally. |
| Strikethrough | `~~text~~` (standard GitHub syntax, also supported) |

**Implementation:**
- **Preview:** Markdig's emphasis extras (strikethrough, subscript, superscript, and marked text; inserted text `++text++` is left off), footnotes, and task lists. Page breaks use a small custom Markdig extension (`PageBreakExtension`) that renders `<div class="page-break"></div>`. It shows as a dashed line in the preview and becomes a real page break when printed.
- **Editor highlighting:** CodeMirror's built-in Markdown extensions for strikethrough, subscript, superscript, and task lists, plus a small custom parser for `==highlight==`.

**Footnote behavior:**
- Typing `[^` inserts the next footnote. A numbered reference replaces the `[^`, and a matching definition is added in numeric order among the existing definitions. The cursor moves to the new definition. If there are no definitions yet, the first one goes at the end of the note after a blank line.
- Insertion is three undo steps, undone in this order:
  1. the generated definition, which leaves a reference without a definition, ready to bind to an existing one
  2. the completed reference and any renumbering, which leaves the `[^` as typed
  3. the typing itself
- Pressing Esc anywhere in a footnote definition moves the cursor to just after the reference it pairs with.
- **Reused labels:** a label can appear on more than one footnote, for example after uncommenting a definition, or in a note written elsewhere. The references and definitions with the same label pair up in reading order: the first reference with the first definition, the second with the second, and so on. If one side has more items, the leftovers all pair with the last item of the shorter side. Extra references link to the last definition, and extra definitions link back to the last reference. The same pairing (`FootnotePairs`) is used everywhere: in the preview, for Esc, for renumbering, for reordering definitions, and for deciding what a deletion orphaned. Because renumbering gives each pair its own number, reused labels in the editor are only temporary: the next renumbering splits them. Markdig links every reference with a label to a single definition and drops any other definitions with that label, so before parsing, `ReusedFootnoteLabels` gives each reused definition its own internal label and points each reference at its pair. A leftover definition gets a hidden marker reference placed next to the last reference, so Markdig keeps and numbers it. After parsing, the marker is removed and the definition's back link is pointed at that reference. The preview numbers footnotes continuously in reading order, whatever their labels.
- Numeric footnotes are renumbered in reading order, and their definitions are reordered to match, so the numbers are in order in the editor as well as in the preview. Numbers are based on both references and definitions. Each footnote, meaning a reference and the definition it pairs with, gets its own number, so two footnotes that share a label are split apart. References that share one definition (more references than definitions) keep sharing its number. Footnotes with a reference are numbered in the order of their first reference. A footnote with only a definition is numbered just before the first referenced footnote whose definition comes after it, so an unreferenced definition keeps its place in the sequence. Unreferenced definitions after all the others are numbered last. A part that reappears under a label that already has a reference and a definition (typed, pasted, or uncommented) becomes its own footnote. Otherwise reading-order pairing would let it take over the existing pair. Definitions are then put in number order. Reordering swaps definitions between the places definitions already occupy. A group of definitions stays together, and scattered definitions stay where they are. A definition includes its continuation lines. Named footnotes (`[^source]`) are never renumbered or moved.
- **Commented-out footnotes are left exactly as they are.** They aren't renumbered or moved, so a commented part keeps the number it had, even if a live footnote takes that number. Rebinding relies on the per-footnote numbering. For example, after reference 1 is deleted, its definition becomes `<!-- [^1]: ... -->`, and footnote 2 becomes 1. Typing `[^` where the old reference was inserts a new footnote 1, and the other footnote goes back to 2. Undoing the generated definition, then uncommenting the old `[^1]` definition, binds it to the new reference. If the definition is uncommented first instead, it becomes an unreferenced footnote 1 in its own right, and the other footnote goes back to 2. A new reference never binds to an orphaned definition, and a new definition never binds to an orphaned reference. Rebinding by hand is deliberate: the engineer decided that guessing would be arbitrary.
- **Moving a reference with cut and paste keeps its definition.** After a cut that removes a footnote, the editor doesn't wait for a pause. It holds the clean-up until the next edit. If that edit is the paste, the clean-up compares the text from before the cut with the text after the paste. The reference was never lost, so nothing is orphaned. The footnote keeps its number unless the move changed the reading order, in which case the footnotes renumber. If the next edit is anything else, the cut is treated as an ordinary deletion. A drag-and-drop move is one edit, and it renumbers in the same way.
- Footnote syntax inside code (inline, fenced, or indented), raw HTML blocks, HTML tags (for example in an attribute), HTML comments, and front matter is ordinary text. It never triggers insertion and is never renumbered, which matches the preview, where Markdig doesn't treat it as a footnote either. In C#, Markdig parses the note to find those regions (`LiteralRegions`). In the editor, CodeMirror's syntax tree is checked before `[^` starts a footnote. A code fence that is never closed counts as code to the end of the note: Markdig's position data for such a fence covers only its opening line, so `LiteralRegions` takes the block's end from its content lines instead.
- **When part of a footnote is deleted:** if an edit removes a footnote's last reference, or its definition, the remaining part is handled according to the project setting `footnotes.onDelete`: `comment` (the default), `delete`, or `nothing`. The values are described in the [README](../README.md#footnotesondelete). Clean-up runs once editing pauses after any edit that changes the live footnotes in reading order, so commenting, deleting, adding, uncommenting, or moving one all trigger it. Only removals can orphan anything; additions only renumber. The pause is `Editor:FootnoteCleanupDelayMilliseconds` in the environment file, 1 second by default. Waiting means that retyping a reference one character at a time doesn't trigger it. It applies only to footnotes the deletion affected; for example, a reference you've typed but not yet given a definition is left alone. Renumbering and reordering follow in the same step. Until project settings exist (file handling task), the editor uses the default, `comment`.
- Commenting out a whole reference or definition is treated like deleting it. Unless `onDelete` is `nothing`, the partner is commented out, even when `onDelete` is `delete`.
- With a reused label, a deletion is matched to the specific reference or definition removed: the part of the text that changed is found by comparing the text before and after, and only that part's partner is orphaned. If several items with the same label were touched by the same edit, the first ones are taken as the ones removed.
- All footnote logic is in C# (`Footnotes`, `FootnoteScanner`, `FootnotePairs`, `ReusedFootnoteLabels`) and returns the smallest edits that produce the result, so the cursor and undo history behave normally. The editor applies a result only if the text hasn't changed while waiting for it.

### Links

- Standard Markdown links with relative paths. Wiki-style links are not supported.
- Section links use GitHub-style heading anchors.
- Links are updated when a note or folder is renamed or moved in the project explorer, after asking (see [Project Explorer](#project-explorer)). Moves by other programs don't update links.
- While a link is being typed, the editor suggests titles and filenames. Words are never detected and linked automatically.

#### Link suggestions

Decided by the engineer at the start of the link hint text task.

- **Typing `[`** opens a list of notes by title (the first heading, else the file name), each with its path from the project's top folder in muted text. Typing filters the list fuzzily (CodeMirror's matching: letters in order, word starts weighted higher), against the title. Enter or Tab writes `[Title](relative/path.md)`, with the path relative to the note's folder and encoded as dropped files' links are. `[` and `]` in a title are escaped.
- **Sections:** typing `#` after the text (`[Meeting Notes#`) lists the headings of the notes whose title or file name is that text, ignoring case, and `[#` lists the note's own headings. Picking one writes `[Heading](path.md#anchor)`, or `[Heading](#anchor)` in the same note, with the preview's GitHub-style anchors (`HeadingAnchors`). Headings are listed in their order in the note.
- **Between `](` and `)`**, the list suggests the link alone: notes by their relative link, then, after `#`, that note's headings. This is also how to pick a heading after a note's link is written.
- **Not suggested:** footnotes (`[^`), images (`![`), escaped brackets, the text of a link that's already closed (`]` right after the cursor), and anything in code. Plain text files get no suggestions.
- **Which notes:** `.md` and `.markdown` files in the note's project, other than the note itself, skipping folders whose names start with a dot. A note that isn't in an open project gets the notes in its own folder and below. An untitled note has no folder for relative links, so it gets only its own headings.
- **Unsaved changes count:** an open note's title and headings come from its current text (`NoteTexts`).
- **Keys:** Enter or Tab accepts, Esc closes, and the arrow and Page keys move through the list. They're bound only while the list is open, so Enter and Tab work as usual otherwise. Ctrl + Space isn't bound. CodeMirror ignores accepting for 75 ms after the list opens, against keys typed before it appeared.
- **How:** `linkSuggest.js` uses CodeMirror's [autocomplete package](https://codemirror.net/docs/ref/#autocomplete) (already installed with the Markdown language, and now a direct dependency at the same version). C# lists the candidates (`LinkSuggestions`) once each time the list opens; CodeMirror filters and draws them. The list opens above the cursor when there's no room below, as plan.md asks of suggestion popups.
- **Cost:** opening the list reads every note in the project, for its title. Fine at the sizes tested; plan.md's performance checks track it for large projects.

#### Broken links

Decided by the engineer at the start of the link hint text task, after it was suggested in stage 2 of the project explorer.

- **A yellow wavy underline** (`--broken-link-underline`) marks links to files or folders that don't exist, and links to `#headings` that the note (or the linked note) doesn't have. Heading names ignore case, as following a link does.
- **What's checked:** inline links, images, and reference definitions (a link that uses a reference is marked at its definition). Web links aren't checked, nor relative links in an untitled note. Links in code aren't links.
- **When:** at load, `Editor:BrokenLinkCheckDelayMilliseconds` (1 second) after typing stops, and whenever the editor gets focus, since other files may have been created, deleted, or renamed meanwhile. Like spellcheck, an answer is shown only if the note hasn't changed while waiting. Plain text files aren't checked.
- **How:** `BrokenLinks` in C#, using `NoteLinks` to resolve links the way following them does. `brokenLinks.js` and `spellcheck.js` share `checkedRanges.js`, which sends the note, waits, and draws the underlines.

### Tags

- A tag is `#` followed immediately by one or more letters, digits, `-`, or `_`.
- `#` followed by a space at the start of a line is a heading.
- Tags are case-insensitive.
- Text inside code spans and code blocks is never parsed as a tag.
- A project setting displays underscores in tags as spaces in the preview.

## Folder and Tag Views

- A view file is YAML with a standardized format: the properties each view type requires, with little customization. It is named in the same way as the view's content file: `index.yaml`, or a file with the same name as the folder. The naming tells view files apart from other YAML files.
- All views of a folder share its one view file. The active view is recorded as a property. Each view type's properties are grouped in their own section, so a change to one view can't accidentally affect another.
- A view's content file is the folder's `index.md`, or a file with the same name as the folder. If both exist, `index.md` takes precedence.
- Tag content files live at `/tags/<tag>.md` in the project root, and tag view files at `/tags/<tag>.yaml`. The directory name is fixed.
- Opening a tag (for example, clicking `#foo`) and opening its content file (for example, following a link to `/tags/foo.md`) show the same tag view. This lets a note link to a tag without carrying that tag. The content file is edited in the view's header section, which has the same edit/preview toggle as the editor.

### Cards

- Card sizes are approximate inches, converted to a standardized pixel size and scaled with zoom.
- Presets: 2.5x3.5 (default), 2x3, 3x5, 4x6, and Custom.
- A portrait/landscape toggle replaces listing both orientations.

### Timeline

The Timeline view is deferred until properties have data types, so that it can be built on a chosen date property.

## Tables

- Sorting rewrites the Markdown.
- **Sort Column** reorders only the selected column, because not every table relies on linked rows. **Sort Table by Column** reorders whole rows.
- Filter state for a table in a note is stored in the note's front matter. Sort state isn't stored, because sorting rewrites the Markdown. For a table view, both sort and filter state are stored in the view file.
- Footer calculations are written into the Markdown as formulas that need no cell references: `=COLUMNSUM()`, `=COLUMNMAX()`, `=COLUMNMIN()`, `=COLUMNMEAN()`, and `=COLUMNMEDIAN()`.
  - Each formula operates on its own column and excludes the footer row.
  - The last row is the footer if any of its cells holds a formula. Its other cells can hold plain text, such as a "Total" label.
  - Blank and non-numeric cells are skipped, as with the numeric filters.
  - The preview shows the calculated value. The Markdown keeps the formula.
  - A result has no more decimal places than the column's own values. Other Markdown tools show these formulas as literal text, which is why the Markdown export resolves them to values.

## Styles

- Any folder can have `styles.css` or `styles/styles.css`. If both exist, `styles.css` takes precedence and the footer shows a warning.
- Folder styles apply to the folder and its subfolders by default. A project setting limits them to the folder itself.
- The project-wide stylesheet (`project.css` or `styles/project.css`, with the name configurable in project settings) always applies to the entire project.
- `<style>` blocks inside files are supported. A file that provides a view's content styles the whole view.
- Cascade, from lowest to highest precedence: project stylesheet, ancestor folder stylesheets, the current folder's stylesheet, then `<style>` blocks in the file.
- `/styles/export.css` applies only to exports. It is merged with the other styles and takes precedence over them.

## Security

- Preview HTML is sanitized by default: scripts, event handlers, and embedded frames are removed, while `<style>` and layout HTML are kept.
- When a file contains active content, the user is warned and can choose to trust the file or trust the project. Trust is stored in user settings (see [Project settings](#project-settings)).

## Project Explorer

Decided by the engineer at the start of the project explorer task, built in two reviewed stages (see plan.md). The first stage, accepted by the engineer, is the panel, opening and closing projects, the tree, keyboard navigation, the name search, and per-project state. The second, built and waiting for review, is soft-opened tabs (see [Tabs](#tabs)) and file operations, below.

"Project" is the word for a folder opened in a window (the engineer's choice), to keep it apart from a folder inside the project, which will have its own folder view; only Open Project/Folder names the folder.

- **One project per window.** File > Open Project/Folder (or the same link in the panel and on the new-tab page) opens a folder as the window's project, and File > Open Recent Project (or the new-tab page's Recent Projects) reopens one; either replaces the project open in the window, as in VS Code. A project already open in another window isn't opened twice: that window comes to the front, and this one is left as it was. File > Close Project closes it. Opening or closing a project closes the window's tabs first, asking about unsaved notes as closing them would; Cancel stops it. A new window has no project.
- **Recent projects** are listed like recent files: in File > Open Recent Project, and on the new-tab page under Recent Files, as Recent Projects, by the project folder's name and the folder it's in, each with a ✕ and with Clear Recent Projects below (the engineer's choice). A project whose folder no longer exists says so ("Project Not Found") and is removed.
- **Reopening a project** brings back its tabs, split groups, and expanded folders as they were when it was last closed in a window, from `projects/<project-id>/state.json` in the user data folder (see file-structure.md). Only notes saved to files come back this way; a note that's gone is listed in "Some Files Couldn't Be Reopened". Session restore reopens each window's project too.
- **A note's project** is the open project whose folder contains it (the innermost, if projects are nested in different windows). It uses that project's `project.bdproj` and `.bdproj/` (project settings and the project dictionary). A note outside every open project, opened with Open File, uses program settings only, even if a `project.bdproj` sits beside it, and Project Settings and Add to Project Dictionary are disabled for it (decided by the engineer).
- **Opening a project writes nothing to its folder.** Saving a note in it creates `project.bdproj`, with only its version, if there's none; changing a project setting does too.
- **The panel** (`ExplorerPanel`) is on the window's left. View > Project Explorer and Ctrl + Shift + B show or hide it (not Ctrl + B, kept for Bold, as concept.md expects); dragging its right edge resizes it, between `Editor:MinimumExplorerWidthPixels` (120) and `Editor:MaximumExplorerWidthFraction` (0.6) of the window, starting at `Editor:ExplorerWidthPixels` (256). Both are remembered in `state.yaml`. Ctrl + Shift + E shows the panel and focuses the tree. With no project open, the panel holds only an Open Project/Folder link.
- **The header** shows the project's title (`title` in `project.bdproj`, or the project folder's name; its full path is the tooltip), a search button, and a "..." menu with Show All Files.
- **The tree** lists every file, folders first, then files, each A–Z with numbers in order (2 before 10), with their extensions, as in VS Code (the engineer's choice). Hidden unless Show All Files is on: YAML files (the project file too), names starting with a dot (such as `.git` and `.bdproj`), and the root's `tags/` folder, which will get its own section (the full rules are in [file-structure.md](file-structure.md#visibility)). Folders are read when first expanded, and the tree follows changes on disk.
- **Icons** show what each row is (the engineer's choices): folders are filled, and a `.bdproj` data folder is an outline, so it stands back; project data (`project.bdproj`, YAML files, and anything in a `.bdproj` folder, such as `dictionary.txt`) has a gear; notes (`.md`, `.markdown`, `.txt`) have a page with lines; images the preview can show (`.png`, `.jpg`, `.jpeg`, `.gif`, `.svg`, `.webp`) have a picture; anything else, programs included, has a plain page.
- **Clicking** a file opens it: `.md` and `.markdown` in the editor, `.txt` in the editor's plain mode (see [Plain text](#plain-text)), and anything else in its Windows app. System files (the project file, YAML files, and anything in `.bdproj/`) aren't soft-opened: a single click only selects them, and double-click or Enter opens the screen that changes them (the project file opens Project Settings), or, for a text file with no screen of its own, the editor's plain mode (the engineer's choices). A system file in another format opens in its Windows app. A system file with a screen also has **Edit As Plain Text** at the top of its right-click menu, which opens the file itself in plain mode, beside its screen; saving it there makes the project's open notes read their settings again, as the Project Settings page does. A program or script (the extensions links treat as programs) asks "Run a Program?" first, with Cancel as the default, as a link to one does. Clicking a folder only selects it, since a single click will open its folder view once views exist; the chevron beside it expands or collapses it (decided by the engineer).
- **Keys** (the tree has focus): Up and Down move; Right expands a collapsed folder or moves on; Left collapses an expanded folder or goes to the folder containing the item; Home and End go to the first and last items; Ctrl + Right expands every folder, and Ctrl + Left collapses them all; Enter opens the item; Ctrl + F opens the search.
- **The name search** (the magnifying glass, or Ctrl + F in the tree) filters the tree by text in the name, without regard to case, showing the matches and the folders leading to them, expanded. Enter or Down goes to the matches; Esc clears the search and goes back to the tree. Fuzzy matching (letters in order anywhere in the name) is possible future work.
- **Show All Files** is a toggle in the View menu and in the explorer's "..." menu, remembered in `state.yaml`.

File operations (the second stage; the engineer's choices unless marked otherwise):

- **Where they are:** a right-click menu on a file or folder (New File..., New Folder...; Cut, Copy, Paste; Rename, Delete, Delete Permanently) and on the tree's empty space (New File..., New Folder..., Paste); New File and New Folder buttons in the header, beside search; and the keys: Ctrl + N (new file), F2 (rename), Ctrl + X, C, and V, Delete, Shift + Delete, Ctrl + Z, Ctrl + Y or Ctrl + Shift + Z (redo), and Ctrl + A (select all), while the tree has focus. Right-clicking an item outside the selection selects it alone first, as in Windows Explorer.
- **Selecting several:** Ctrl + click adds or removes an item, Shift + click selects from the last item clicked, Shift with Up or Down extends the selection, and Ctrl + A selects every row. Clicking with Ctrl or Shift doesn't open anything. The operations act on the selection.
- **The cursor** (the engineer's choices after review): an outline, not a highlight, on the row the keys move from, shown while the tree has focus. It's where new files and folders go and where a new selection starts. Esc deselects everything and leaves the cursor; clicking the tree's empty space deselects everything and moves the cursor to the project's top folder, so New File and Paste go there. Space selects the item at the cursor and soft-opens a file; Ctrl + Up and Down move the cursor without changing the selection, and Ctrl + Space adds the cursor's item to the selection or takes it out.
- **New file and folder:** an inline name box, in the selected folder (which expands), beside the selected file, or in the project's top folder when nothing is selected (or from the empty space's menu). A file name without an extension gets `.md`. A new note opens in a normal tab. Search is closed first, since it hides most of the tree.
- **The name box** (new items and Rename): Enter or clicking elsewhere keeps the name, Esc cancels. A name that can't be used (taken, with characters Windows forbids, ending in a space or dot, or a device name such as CON) is outlined in red once something is typed, and isn't kept; clicking away then cancels. Rename starts with the name selected up to its extension. Changing only the case of a name works.
- **Delete** moves the selection to the Recycle Bin after asking "Move "notes.md" to the Recycle Bin?" (or "Move 3 Items to the Recycle Bin?") with Move to Recycle Bin and Cancel. **Shift + Delete** deletes for good after "Permanently Delete "notes.md"?", with Delete and Cancel, Cancel the default. Each has "Do not ask again", remembered for the program (`doNotAsk.moveToRecycleBin` and `doNotAsk.deletePermanently` in `state.yaml`) and taking effect only if the delete is confirmed. A note open in a tab is crossed out (see [Opening and saving](#opening-and-saving)).
- **Undo and redo** cover new files and folders, renames, moves, copies and pastes, and deletes to the Recycle Bin (put back from it); a permanent delete can't be undone. The history is per project, for this run of the app, shared by the windows showing the project (`ProjectHistories`). A step that fails (an item no longer in the Recycle Bin, or its place taken) is reported, "Couldn't Undo" or "Couldn't Redo", and stays where it was.
- **Clipboard:** Cut and Copy put the items on the Windows clipboard the way Windows Explorer does, and Paste takes files cut or copied there, so either can paste what the other put there. What was cut moves once and the clipboard is cleared; what was copied is copied each time. Paste goes where New File would.
- **Dragging:** items move onto a folder, onto a file (meaning its folder), or onto the empty space (the project's top folder); holding Ctrl when releasing copies them. The dragged rows fade, the target is outlined, and a label beside the pointer names the item, or says how many ("3 items"), with a + while Ctrl is held (the engineer's choice); Esc cancels. Files dragged in from Windows Explorer are copied. Nothing moves into itself, and an item dropped in its own folder stays.
- **Name clashes** (paste, copy, drag, or a drop from Windows Explorer) ask ""notes.md" Already Exists" with Replace, Skip, Keep Both (the default), and Cancel, with "Apply to all" when more clashes follow. Replace moves the existing item to the Recycle Bin, so undo brings it back. Keep Both numbers the name ("notes (2).md", then "notes (3).md"), since the item may be a different file with the same name rather than a copy (the engineer's choice); a copy into its own folder is numbered that way without asking.
- **Updating links:** after every rename or move, the user is asked "Update Links to "notes.md"?" with Update and Don't Update and "Do not ask again", which remembers the answer for the project (`doNotAsk.updateLinks.<project-id>` in `state.yaml`). The question comes before looking for links, whether or not any would change: finding them reads every note in the project, so on a large project or a slow machine the user decides whether that's worth doing now (the engineer's choice, after review). Updating changes both directions: other notes' links to the moved files (including into moved folders), and a moved note's own relative links, worked out again from its new folder. Inline links, images, and reference definitions are covered, keeping each link's `#heading` and angle brackets; web links, links within the note, and links in code are left alone. Open notes change in the editor, as unsaved edits; closed notes are rewritten on disk with their line endings and byte order mark kept (a file that isn't valid UTF-8 is skipped). Notes in folders whose names start with a dot, such as `.git`, aren't searched. Undoing the move undoes the link changes too.
- **Failures** (a name taken meanwhile, a file in use, no permission) are logged and shown ("Couldn't Create", "Couldn't Move", and so on, with the system's message), and the operation stops where it got to.

How it's built:

- **`ExplorerTree`** (`Bugadillo.Core/Projects`, one per window) holds the open project's root, the expanded folders (as paths relative to the root, so they can be saved with the project), the selected item, and the name filter, and lists the rows to draw (`Items`). A folder's entries are read once and kept until `FolderWatcher` reports a change in that folder (or that changes were missed, which reads everything again). `ExplorerVisibility` holds the hiding rules, and `ExplorerItemKinds` decides each row's kind (and which files open in the editor), which `ExplorerPanel` turns into an icon.
- **`ExplorerOperations`** (`Bugadillo.Core/Projects`, one per window) does the file operations, asks the questions (`ExplorerDialogs`), records undo steps in the project's `ProjectHistory`, moves open notes along (`OpenNotes.MoveAsync`), and keeps the tree's expanded folders and selection in step (`ExplorerTree.Moved`). `ExplorerNames` checks names and names copies. `LinkRewriter` (`Bugadillo.Core/Files`) finds the links to rewrite with Markdig and returns the edits; open notes take them through `SharedText.Edit`, which sends them to every editor as an update from the app.
- **The Recycle Bin** is `IRecycleBin`, provided by the app: `WindowsRecycleBin` recycles with the shell's `SHFileOperation` (with the flag that warns before an item too large for the bin would be deleted for good), and restores by reading the bin's own records: each recycled item is a `$R` file or folder beside a `$I` record of its original path and deletion time, in `$Recycle.Bin\<user SID>` on its drive. Recycling returns the `$I` record as the item's key, and each undo step keeps the keys of the items it recycled, so undo puts back exactly those items, even when another item was recycled from the same path since.
- **The clipboard's files** are `IFileClipboard`: `WindowsFileClipboard` uses WinRT's `DataPackage` with storage items, whose requested operation (move or copy) is Windows Explorer's cut or copy.
- **Dragging within the tree** uses pointer events in `explorer.js`, like tab dragging, since native drag and drop doesn't complete inside the WebView2 host (see [Tabs](#tabs)); the threshold is `Editor:DragThresholdPixels`. Files from Windows Explorer arrive as a native drop: `explorer.js` posts them to the host with the folder they were dropped on (`explorerFilesDropped:` and the folder), the host reads their paths (`WebViewFileDrops`), and `ExplorerPanel` copies them in, only into folders in the project.
- **`OpenProjects`** (app-wide) lists the project root open in each window; a `NoteDocument` asks it for its `ProjectRoot`. When a project opens or closes, every open note reads its project again (`OpenNotes.RefreshProjectsAsync`).
- **`Workspace`** (`WorkspaceProject.cs`) opens and closes the window's project. Its state for the next opening is recorded by `SessionRecorder` alongside the session, and when the window leaves the project. Like `session.json`, it's JSON rather than YAML (kept by the engineer), since the nested layout reads straight back into records.
- **The panel's edge** is dragged in `explorer.js`, which shows the width through the window's `--explorer-width` and sends it to .NET when the drag ends. It also keeps the tree's keys from scrolling the tree or reaching the browser, and scrolls the selected row into view.
- **The folder picker** is the shell's `IFileOpenDialog` set to pick folders; WinRT's folder picker fails in an unpackaged app after a folder is chosen.

Still to come:

- The tags section lists tags like files. The `tags/` folder itself is hidden from the file tree.
- YAML files are hidden by default, because they are changed through views and menus rather than by hand. **Show All Files**, a toggle in the View menu and in the explorer's "..." menu, shows them along with `tags/`. The full visibility rules are in [file-structure.md](file-structure.md#visibility).
- The bookmarks section's context menu has **Import Bookmarks**, which asks whether to replace the current bookmarks or add to them. **Export Bookmarks** appears only when bookmarks are stored per user. When they're stored in the project, `bookmarks.yaml` can simply be copied.
- The indexes are grouped together at the bottom. The file index lists files alphabetically by title. The tag index lists tags alphabetically, each with the files that contain it.

## Tabs

Planned in task 12 in three stages (see plan.md): tabs in one window (task 12), split groups (the task after it in tasks.md), then multiple windows (the one after that). Tabs, split groups, and multiple windows are built.

- **The strip** (`TabStrip`) shows each tab's title, scrolling sideways when the tabs don't fit; the wheel scrolls it and the active tab is kept in view (`tabs.js`). Tabs keep their full size when they don't fit. The scroll bar shows only while the strip is hovered, and it covers the bottom of the tabs rather than shrinking them (the engineer's choice, after stage 2 of the explorer). The ✕ shows on hover. An unsaved tab shows ● in its place until hovered. Pinned tabs sit at the front and show a pin, which unpins when clicked. Dragging reorders tabs (by pointer events, since native drag and drop doesn't finish in WebView2); pinned and unpinned tabs each stay in their own part of the strip. While dragging, a copy of the tab follows the pointer, the tab itself fades, and a vertical line marks where it will land. The line follows the same pinned rule as the drop. The ● is drawn as a circle rather than typed, so it sits centered whatever the font.
- **Kinds of tab:** a note, the new-tab page, Project Settings, and the recovery tab (see [Opening and saving](#opening-and-saving)). Each tab keeps its own `DocumentPane`, hidden while inactive, so its editor keeps its cursor, scroll, undo history, and edit or preview mode.
- **Double-clicking the strip's empty space** past the tabs opens a new-tab page at the end of the strip (decided by the engineer in task 12), unlike Ctrl + T, which opens it after the active tab. Double-clicking a tab keeps it if it was soft-opened, and otherwise does nothing.
- **Soft-opened tabs** (concept.md, built in the explorer's second stage): a single click on a file in the project explorer opens it in the active group's soft-opened tab, shown in italics, which the next single click reuses. It takes the place of the one already there, or of a new-tab page, or comes after the active tab. Double-clicking the tab or the file, pressing Enter on the file, pinning the tab, opening the file another way, or editing the note keeps the tab. Soft-opened tabs come back soft after a restart and when a project is reopened. The single click leaves focus in the explorer (`Tab.LeavesFocus`), so the keys go on moving through the tree.
- **Middle-clicking a tab** closes it, as the ✕ does (requested by the engineer in the split-groups task). A pinned tab, which has no ✕, stays open. Pressing the middle button on the strip doesn't start the browser's scrolling mode.
- **The new-tab page** (Ctrl + T, Ctrl + N, File > New Tab) offers New Note, New View (disabled until views exist), Open File, Open Project/Folder, and the recent files and recent projects (see [Project Explorer](#project-explorer)). It's centered in the pane and scrolls when the window is too small. When the page is at least 720 pixels wide, the actions get more space around them (at the same text size) and Recent Files and Recent Projects sit side by side below them; when it's narrower, they stack and each heading has a chevron that collapses its list, starting expanded on every new-tab page and not remembered, and the page sits at the top of the pane instead of in the middle, so collapsing a list doesn't move the rest (the engineer's choices). The width is the page's own (a CSS container query), so the explorer and split groups count against it, and it's fixed in the stylesheets because container queries can't read CSS variables. A recent file shows its name, then its folder; a folder too long to fit is cut at the start, so its end shows. A note opened while it's showing takes its place. A window starts with one, and shows one when its last tab closes.
- **Opening:** a note opens in a tab after the active one, or the window switches to a tab already showing it. A note open in several tabs or windows is one shared note (see "The text lives in C#" above).
- **Closing:** closing the active tab shows the most recently used tab in its strip. A note's last tab asks about unsaved changes as before. Closing several tabs at once (Close All, Close Others, to the Left or Right, Close Unpinned), closing the window, or Exit asks once, listing every unsaved note, with Save All, Don't Save, and Cancel; a note that can't be saved stops the close. Pinned tabs close like any other.
- **Project Settings** opens in its own tab, once per project in the window: from a note in the project (File > Project Settings), or from the project's file in the explorer. The tab holds its own document standing for the project's file (`NoteDocument.IsProjectSettings`), which is never read or edited as a note, so it stays open when the project's notes close, and the session records the project file's path.
- **Tabs with the same title** (anywhere in the window) show what tells them apart in subtler text after the title (`TitleDetails`; the engineer's choice): the end of the folder's path, just long enough to differ from the others' (so usually only the folder names that differ, such as `…\Work\Drafts`), or the file name when they share a folder.
- **Reopen Closed Tab** (Ctrl + Shift + T) reopens the most recently closed note whose file still exists, or Project Settings tab whose project is still open.
- **Keys:** Ctrl + Tab and Ctrl + Shift + Tab go through tabs in most-recently-used order without changing that order until Ctrl is released; Ctrl + Page Up and Ctrl + Page Down go through the strip in order, wrapping around. Ctrl + W or Ctrl + F4 closes the active tab.
- **The tab menu:** New Tab (after that tab, in its group), Close All Tabs, Close Other Tabs, Close Tabs to the Right, Close Tabs to the Left, Close Unpinned (all in that tab's group), Pin or Unpin Tab, Duplicate Tab (notes only), Select All Tabs (deferred until tab grouping, see plan.md), Split Right/Left/Up/Down (not on Project Settings or the recovery tab), and Move to New Window (not on Project Settings, the recovery tab, or a window's only tab). `ContextMenus.IsTabItemEnabled` decides which items apply; one that doesn't is disabled without the "Not available yet" tooltip, which is only for unbuilt features.
- **Auto Save when switching tabs** (`saving.saveOnTabSwitch`, on by default) saves a note with unsaved changes when another tab becomes active, if Auto Save is on.
- **File > Close File** closes the active tab.

### Split groups

Decided by the engineer in the split-groups task. Groups work like VS Code's editor groups: each has its own tab strip and shows its own active tab, and groups nest in rows and columns.

- **The layout** (`GroupLayout` in `Bugadillo.Core/Tabs`) is a tree: a `LayoutSplit` is a row or a column whose children are groups (`TabGroup`) or other splits, each with a share of the split that adds up to 1. The UI scales the shares to the window. Splitting a group beside another in a split running the same way adds it to that split, halving the target's share; otherwise the target is replaced by a new split holding both. Removing a group gives its share to the rest of its split in proportion, and a split left with one child gives its place to that child (joining that child's children to the parent when they run the same way).
- **Splitting:** Split Right, Left, Up, and Down are in the tab menu and under View > Split (for the active tab), and Ctrl + \ splits right. A note opens again in the new group, as another tab sharing the note (see "The text lives in C#"). A new-tab page opens another new-tab page. Project Settings, one tab per project, can't be split.
- **The active group** holds the window's active tab. Commands without a tab, opening notes, New Tab, Ctrl + Tab, and Ctrl + Page Up/Down act on it. Only its active tab has the blue underline; other groups' active tabs show plain. Clicking or focusing inside a group's pane makes it active. Focus is followed by `registerGroupArea` in `tabs.js`, which ignores focus coming back from outside the page (it has no `relatedTarget`): when a native dialog such as File > Open File closes, focus returns to the pane that had it, and activating that pane would switch back from the tab just opened. Ctrl + 1 to Ctrl + 8 focus the groups in order (left to right, top to bottom), and Ctrl + K then an arrow focuses the group on that side (the one beside the middle of the active group's edge). Ctrl may still be held when pressing the arrow, as in VS Code's Ctrl + K Ctrl + arrow.
- **Opening a note** goes to the active group. If another group already shows the note, it still opens as another tab in this group, sharing the note; a tab already in this group is switched to. A link opens in the group of the tab it was followed from.
- **Closing:** a group whose last tab closes or is dragged out closes, and the most recently used group left becomes active. The last group shows a new-tab page instead. The unsaved-changes list, Save All, saving on focus loss, and closing the window cover every group. Project Settings is one tab in the window, in whichever group shows it.
- **Dragging a tab** (`registerGroupArea` in `tabs.js`): over a strip, a line marks where it lands, as before. Over a group's content, a shaded area shows the result: the whole group moves the tab to the end of that group's strip, and the outer quarter on any side (`Editor:GroupDropEdgeFraction`, 0.25) splits the group there, moving the tab into the new group. Dropping on its own group's middle does nothing, and a group's only tab can't split its own group. Pinned tabs stay pinned and among the pinned tabs. Moving a tab keeps its note open, so it doesn't count as closing.
- **Dividers** between groups can be dragged to resize them. A group stays at least `Editor:MinimumGroupSizePixels` (120) wide or high. Double-clicking a divider gives the two groups on either side of it equal shares (requested by the engineer). The pointer's position is sent at most once a frame while dragging. A divider shows the double-headed resize arrow (`ew-resize` or `ns-resize`, requested by the engineer; `col-resize` and `row-resize` show a barred cursor on Windows) and holds the pointer while dragged, so the arrow stays when the pointer gets ahead of the line.
- **Placement** (`GroupArea`): strips, panes, dividers, and the drop marks are all placed absolutely in one area, from the layout's fractions, rather than nested in elements that follow the tree. Each tab's `DocumentPane` stays in the page in the order its tab opened, whichever group shows it, so moving a tab between groups doesn't rebuild or move its editor: it keeps its cursor, undo history, and scroll position. A new pane opened by a split starts at the top of the note.
- **Chords:** a shortcut can have a prefix key (`Shortcut.Prefix`). `shortcuts.js` catches the prefix and waits for the next key; a key no chord uses after the prefix goes on as usual.
- **Remembered** with the rest of the window by session restore (see [Session restore](#session-restore)).

### Windows

Decided by the engineer in the multiple-windows task. Every window is in one process, so a note open in two windows is one shared note, as with two tabs (see "The text lives in C#").

- **New Window** (Ctrl + Shift + N, File > New Window) opens a window with a new-tab page and no project. Only the app's first window shows the recovery tab at start.
- **Move to New Window** (the tab menu) takes the tab out of its window and opens it alone in a new one. A note tab keeps its cursor and selection, the line at the top of its view, its edit or preview mode (with the preview's scroll), and its pin; its undo history stays behind, since it belongs to the old editor. The note stays open while it moves: the old window holds it once more before letting go of its tab, and the new window's tab takes over that hold. A moved tab isn't added to Reopen Closed Tab. It's disabled for a window's only tab (the engineer's choice) and for Project Settings, which belongs to the note it was opened from in its window.
- **Placement:** a new window is the size of the window it came from, shifted right and down by `Editor:NewWindowOffsetPixels` (30), as Notepad and VS Code do.
- **Closing a window** asks only about unsaved notes no other window shows; a note still open in another window keeps its changes there. Closing the last window ends the app.
- **Exit** asks once, in the window it was chosen from, about every unsaved note in every window, then closes them all.
- **Shared app state:** recent files and program settings are shared, so a window redraws when it's activated, to show changes made in another one.
- **Which window a note uses:** a note's dialogs, and the work its file watcher and Auto Save timer start, go to the window it was last shown in (`NoteDocument.UseWindow`). When a window closes, each note it shared moves to a window still showing it.
- **How the parts connect:** each window has its own web view, and each web view gets its own service scope, so `Workspace`, `DialogService`, and the other scoped services are per window. The host (`AppWindows` in `Bugadillo.App/Hosting`) creates each window with its own `MauiWindowHost` and `WebViewFileDrops`, and passes them to the window's `Shell` as a `WindowStart` parameter, with the moved tab if any. The scoped services are created before the shell knows its window, so they're given a `WindowConnection` (the scoped `IWindowHost` and `IFileDrops`), which the shell connects to the window's own host. `OpenWindows` (app-wide) lists every window's `Workspace`, for Exit and for handing notes over. A window's host raises `Closed` when it closes, and the workspace lets go of its notes then, rather than waiting for the web view's services to end, which MAUI doesn't do reliably when a window closes. File dialogs belong to the active window.
- **Not built:** dragging a tab between windows (see plan.md).

### Session restore

Decided by the engineer in the session-restore task. The windows open when Bugadillo last closed reopen at launch, with their tabs.

- **"Reopen files on start"** (`startup.reopenFiles` in `settings.yaml`, on by default from `Session:ReopenFiles`) turns it on or off. It's changed only in `settings.yaml` until the App Settings page exists. When it's off, the app starts as before: a new-tab page, or the recovery tab after a crash.
- **What comes back:** every window, at its position and size, maximized if it was, and on its virtual desktop; its split groups and their sizes; each tab's note, pin, cursor and selection, the line at the top of its view, and its edit or preview mode (with the preview's scroll); the active tab of each group, and the active group. New-tab pages and Project Settings tabs come back too. The recovery tab doesn't; it's made again from the copies left over.
- **Closing:** closing a window with its ✕ drops it from the session, unless it's the last window. Closing the last window or Exit keeps the session as it was, after asking about unsaved notes as before: notes saved to a file reopen, and untitled notes and changes the user chose not to save don't come back.
- **A crash or a Windows restart** leaves the session as last recorded, including untitled notes and each note's recovery copy ID. At the next launch, a tab whose note has a recovery copy from that session comes back with its unsaved changes in place (untitled notes too), and that copy leaves the recovery list. Copies not in the session, such as ones kept from earlier, are listed in the recovery tab, which opens at the end of the first window's active group and is active. An untitled note with no copy had nothing unsaved, so it isn't reopened.
- **When Windows ends the user's session** (shutting down, restarting, or signing out), nothing is asked: each window hears `WM_QUERYENDSESSION`, and the first one to hear it writes a recovery copy of every note's unsaved changes and the session at once, then stops recording. Windows may stop the app as soon as that message is answered, so this can't wait for the editors; the cursor and scroll positions are the ones last read (at most `Session:CaptureIntervalSeconds`, 30, old). A window asked to close afterwards closes without asking.
- **Restart registration:** at launch the app calls `RegisterApplicationRestart`, so Windows relaunches it after a restart for users who let Windows restart their apps. It's registered not to be relaunched after a crash, a hang, or an update (the engineer's choice), since a crash at start could otherwise repeat.
- **Missing files:** a note whose file no longer exists, and has no recovery copy, is skipped. (A note that was crossed out when the app closed has one, so it comes back crossed out; see [Opening and saving](#opening-and-saving).) Once every window has reopened, the first window lists them in one message, "Some Files Couldn't Be Reopened", with OK. A group left with no tabs closes up, and a split left with one part gives its place to it; a window left with nothing shows a new-tab page.
- **A window off every screen**, such as one last shown on a monitor that's been disconnected, opens at the top left of the main screen, shrunk to fit it if needed. A virtual desktop that no longer exists leaves the window on the current one.
- **Recent files** aren't changed by reopening notes, only by opening them.

How it's built:

- **`session.json`** in the user data folder (see [file-structure.md](file-structure.md#user-application-data)) holds the windows (`SavedSession` in `Bugadillo.Core/Sessions`). It's JSON rather than YAML like the other user files because it's nested, written only by the app, and System.Text.Json reads it back into records directly. `SessionFile` writes it atomically (through a temporary file, as notes are written) and skips writing a session identical to the last one. A file that can't be read or understood is logged and nothing reopens.
- **Recording** (`SessionRecorder`, app-wide): a window's `Workspace.Changed`, or a window opening or closing, records the session after `Session:SaveDelayMilliseconds` (1000), so a burst of changes is written once. Cursor and scroll positions change without notice, so the session is also recorded every `Session:CaptureIntervalSeconds` (30). Each window captures itself (`Workspace.CaptureAsync`), reading its tabs' positions from their editors through `Workspace.ReadPlacement`, which the `Shell` provides. Nothing is recorded while windows are still reopening, so a crash then doesn't lose the windows not yet back. Closing normally ends the session (`EndAsync`), recording only notes saved to files; nothing is recorded after that, so the windows closing as the app quits stay in it.
- **A hidden tab's position:** a pane that isn't showing can't scroll and reads its scroll position as 0. So an editor and a preview remember the position they last showed (`editor.js`, `preview.js`) and report that while hidden, and a tab reopened behind another keeps the position it was given until it's first shown.
- **Reopening** (`SessionRestore`, app-wide): the host takes the saved windows once at launch (`AppWindows.CreateFirst`), makes the first window from the first, and opens one window for each of the rest, each placed by its host (`MauiWindowHost`) as soon as its native window exists. Each window's `Workspace` then rebuilds its layout and tabs from its `SavedWindow`. The windows take turns, since a note shared by several windows must be opened once: a note already reopened for another tab is shared (matched by recovery copy ID or path), a listed copy with the tab's recovery copy ID is restored in place, and otherwise the file is opened.
- **The Win32 calls** are in `NativeWindows` (`Bugadillo.App/Platforms/Windows`): `GetWindowPlacement` and `SetWindowPlacement` for the bounds (the window's normal bounds, in workspace coordinates, and whether it's maximized), `MonitorFromRect` to tell whether those bounds are on a screen, [`IVirtualDesktopManager`](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ivirtualdesktopmanager) for the desktop, a window subclass for `WM_QUERYENDSESSION`, and [`RegisterApplicationRestart`](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-registerapplicationrestart).

## Status Bar

The footer shows:

- cursor line and column
- file size
- word count and line count
- zoom level
- a Caps Lock indicator
- `OVER` when Insert mode is off
- warnings, such as conflicting folder stylesheets

View > Status Bar hides and shows it (`WindowLayout`). It's shown by default, and the choice is remembered in `state.yaml`.

## Toolbar and Menus

The window header holds the menu bar on the left and the toolbar buttons in the center, as concept.md's "Header Toolbars" section describes. The menus and buttons are defined as data in `Bugadillo.Core/Menus` (`MenuBar`, `Toolbar`) and drawn by `AppMenuBar` and `ToolbarButtons`.

- **Placeholders:** an item or button without a command is a feature that isn't built yet. It's shown disabled, with the tooltip "Not available yet", and keyboard navigation skips it. A submenu made only of placeholders (the export menus) is a placeholder too. A message item, such as "No recent files", isn't a placeholder: it can't be chosen and has no tooltip, but its submenu opens. The View button's menu of views is all placeholders, so the button is disabled.
- **Access keys** are marked in the item's text with `&` (`E&xit`), as in Windows, and `&&` stands for a literal `&` (recent file paths use it). They are underlined while the menus are used from the keyboard. Tests check that every item has one and that no menu repeats a letter, except in the File menu, which ran out of letters in task 10: the engineer approved Save sharing S with Project Settings, and Export Project sharing J with Open Recent Project. Pressing a shared letter moves between the items that use it.
- **Keyboard:**
  - Alt pressed and released on its own enters the menu bar, focusing File and showing the access keys; pressing it again leaves.
  - Alt + a menu's letter opens that menu.
  - In the bar, Left and Right move between menus, and Down, Up, Enter, or Space open the focused one.
  - In a menu, Up and Down move (skipping separators and disabled items, and wrapping), Home and End jump to the ends, Right opens a submenu (or moves to the next menu), Left closes a submenu (or moves to the previous menu), Enter or Space chooses, and Esc closes one level at a time. A letter chooses the item with that access key, or moves between items sharing it.
  - Tab closes the menus.
  - The logic is `MenuNavigator` in C#; `menus.js` catches the keys, because Alt has to be seen before the editor or the web view acts on it, and a key's default must be prevented as it's pressed.
- **Pointer:** clicking a menu opens or closes it, hovering over another menu while one is open switches to it, hovering over a submenu opens it, and clicking outside closes everything. Hovering over items follows pointer movement (`mousemove`), not `mouseenter`: when a menu scrolls under a still pointer, Chromium sends `mouseenter` for the item now under it, which would take the highlight away from the keyboard.
- **Focus** returns to where it was before the menus took it, once they close. A command from the editor's menus then runs in the editor, which takes focus back. The menu bar is not a Tab stop, as in Windows: it's reached with Alt or the mouse.
- **State:** each time the menus open, they ask the editor for a snapshot (text, selection, undo and redo depth, word wrap), and `CommandAvailability` decides what is enabled and checked. Undo and Redo follow the history, Comment and Uncomment follow the selection, toggles show their state, and every text command is disabled while the preview is shown.
- **Command routing:** menus, buttons, and application shortcuts all go through `Shell.RunCommandAsync`. File and tab commands run in `Workspace` (Save and Save As in the active tab's `NoteDocument`), window commands (zoom, Status Bar, Exit) in `ApplicationCommands` (Exit after `Workspace` asks about unsaved changes), Toggle Preview and Toggle Spellcheck in the active tab's `DocumentPane`, and everything else in the editor, by name, through `commands.js`. Commands whose edit is computed in C# (comment, sort, clear formatting, quotes, tables) call back into `MarkdownEditor`, and the editor applies the result as one undo step if the note hasn't changed meanwhile, as footnote edits do.
- **Staying in the window:** menus are HTML inside the web view, so they can't extend past the window, unlike Notepad's native Windows menus. The engineer chose VS Code's approach instead (after task 10): a menu that doesn't fit scrolls, and its scroll bar shows only then. Native menus were rejected because they'd need a second renderer for each platform and for the future web app, which has the same limit.
  - `keepMenusInView` in `menus.js` places every menu after each render, and again when a menu scrolls or the window resizes. Menus are `position: fixed`, so a scrolling menu doesn't clip its submenus. They're hidden until placed, so they don't flash at an unplaced position.
  - A top-level menu opens below its anchor (the menu bar button, or the pointer for a context menu). If it only fits above, it opens above, as Windows context menus do. If it fits on neither side, it takes the side with more room and scrolls, so a menu bar menu never covers the bar.
  - A submenu opens beside its item, lined up with it, or to the left when there's no room on the right. It moves up as far as needed, and scrolls only when it's taller than the window.
  - A menu's full height is measured from its content (`scrollHeight`), not by lifting its height cap. Lifting the cap, even briefly, clamps the scroll position of a menu that is already scrolled, which left keyboard navigation one item short of the bottom.
- **Shared drawing:** `MenuList` draws every menu, from the bar or a context menu, and owns the menu styles (`MenuList.razor.css`) and the rule for where keyboard focus goes (`MenuList.FocusSelector`).
- **Toolbar buttons** are View (views of the current item), Toggle Preview (pressed while the preview is shown), Insert Table (a grid of sizes: arrow keys or the pointer choose, Enter or a click inserts, Esc closes), Insert Footnote, and Bookmark. Insert buttons are disabled in the preview.
- **Icons** are Lucide SVGs drawn as a CSS mask over the text color, so they follow the theme. `Icon.razor` passes the file to the stylesheet as a `--icon` custom property, and that URL must be root-absolute (`/_content/...`). WebView2 resolves a relative `url()` inside a custom property against the stylesheet that uses it, which is the UI library's bundle under `/_content/Bugadillo.UI/`, not the page, so a relative path silently draws nothing.

### Context menus

Right-clicking the editor, or pressing the Menu key or Shift + F10 in it, opens the editor's own menu instead of the browser's. Context menus are defined in `ContextMenus` (`Bugadillo.Core/Menus`) and drawn by `ContextMenu`, which reuses `MenuList` and `MenuNavigator`. The navigator treats a context menu as a bar with one hidden menu, so Esc in its top menu closes it and Left and Right don't switch menus.

- **Editor menu:** Undo, Redo, Cut, Copy, Paste, Clear Formatting, Comment, Uncomment, Select All, and Sort, enabled by the same `CommandAvailability` rules as the Edit menu. On a misspelled word, suggestions and the spelling actions come first (see [Spellcheck](#spellcheck)). The chosen item's argument (a suggestion) goes back with its command.
- **Sort:** outside a list, Sort offers A-Z and Z-A, the same commands as Edit > Sort. When the selection or cursor touches a list (found by Markdig), it offers instead Shallow Sort (top level only) and Deep Sort (every level), each with A-Z and Z-A, and Custom Sort..., which asks in a dialog for the number of levels, counted from the top (at most as many as the list has), and offers Sort A-Z, Sort Z-A, and Cancel. These list sorts act on the selected lines, or with no selection on the whole list around the cursor rather than the whole note. Every sort follows the rules in [Sorting](#sorting), including its dialog when the lines span mixed blocks.
- **Opening:** at the pointer for a right-click, which first moves the cursor there if it's outside the selection, as in Windows text boxes; at the cursor for the keyboard, with the first item highlighted and access keys underlined. `contextMenu.js` catches both and calls `MarkdownEditor.OpenContextMenu`, which takes an editor snapshot so the menu reflects that moment. The browser also sends its own contextmenu event after the Menu key; one arriving within 500 ms of the key is ignored, so the menu doesn't open twice.
- **Not covered:** the find panel's text boxes and the preview keep the browser's menu.

### Dialogs

`DialogService` in `Bugadillo.Core/Dialogs` shows one dialog at a time: a caller awaits `ShowAsync` with a `DialogRequest` (title, an optional message, choices, optional number fields and checkboxes, and a layout), and the window's `DialogHost` draws it. A null answer means it was canceled. Esc cancels. Enter chooses the default choice unless a button has focus, in which case the button handles Enter itself; otherwise the keypress would pick the default before the focused button's click. Number fields are clamped to their range. When a dialog opens, focus goes to its first field, otherwise its default choice, otherwise its first choice. These are tried in that order, rather than taking whichever comes first on the page, which once put focus on Reload instead of the default Keep My Version.

- **Focus** moves into the dialog when it opens and stays there while it's open (`holdFocus` in `focus.js`): anything outside that takes focus gives it straight back, and becomes where focus goes when the dialog closes; otherwise focus returns to where it was when the dialog opened. This matters most at launch, when a restored note's editor finishes loading after a message such as "Some Files Couldn't Be Reopened" is open, and would otherwise take the keyboard from it. Tab can't leave the dialog either, but doesn't wrap around inside it.
- **Layouts:** `Buttons` puts the choices in a row of buttons at the bottom, with Cancel as one of the choices. `Links` puts each choice on its own line as a link and replaces Cancel with a close button (×) in the upper right. Links suit a dialog whose choices are the answer itself, such as Sort's; buttons suit a form that is filled in and confirmed.
- **Checkboxes** sit in one evenly spaced row while it fits, and one per line otherwise, never split across lines part way. CSS can't make that all-or-nothing choice when the threshold depends on the labels, so `wwwroot/layout.js` (`keepOnOneLine`) checks whether the row overflows when it opens and when the window resizes, and adds the `stacked` class if it does. Dialogs can also have checkboxes. The dialogs so far are Clear Formatting's footnote question, Insert Table's size, Custom Sort's levels, and Sort's question about mixed blocks (`EditingDialogs`).

## Exports

In addition to the formats in concept.md, files, folders, and projects can be exported as portable Markdown:

- Table formulas are replaced with their calculated values.
- Page breaks become `<div style="page-break-after: always"></div>`.
- Highlight, subscript, and superscript become `<mark>`, `<sub>`, and `<sup>`.
- Templated notes are filled in, and the template reference is removed from the front matter.
- Footnotes and task lists are kept as they are.

## Licensing

The project is released under the MIT license. Permissive dependencies (MIT, BSD, Apache) are preferred. LGPL dependencies are acceptable if they are used unmodified and dynamically linked, so that users can replace them. They must not be merged into a single-file executable. The licenses and notices of all dependencies are distributed with the application. Bundled data counts too: the en_US spellcheck dictionary's README, which holds the SCOWL notice and the affix file's BSD-style license, is copied to `Licenses/` in the app's output.
