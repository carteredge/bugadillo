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
- **Testable.** Logic lives outside the UI in plain class libraries, which is where the 85% coverage target applies.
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
| Editor | [CodeMirror 6](https://codemirror.net/). It is lightweight and works well on mobile; Monaco does not. In-editor find uses its [`@codemirror/search`](https://github.com/codemirror/search) package. | MIT |
| YAML | [YamlDotNet](https://github.com/aaubry/YamlDotNet) | MIT |
| HTML sanitizing | [HtmlSanitizer](https://github.com/mganss/HtmlSanitizer) | MIT |
| Spellcheck | [WeCantSpell.Hunspell](https://github.com/aarondandy/WeCantSpell.Hunspell), with Hunspell-format dictionaries. Each dictionary's license is checked separately. | MPL 1.1 / GPL 2.0 / LGPL 2.1, inherited from Hunspell |
| DOCX export | [DocumentFormat.OpenXml](https://github.com/dotnet/Open-XML-SDK) | MIT |
| XLSX export | [ClosedXML](https://github.com/ClosedXML/ClosedXML) | MIT |
| PDF export | WebView2's print-to-PDF, so no extra dependency | — |
| Unit tests | [xUnit](https://xunit.net/) | Apache-2.0 |
| Component tests | [bUnit](https://bunit.dev/) | MIT |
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
| Encoding | UTF-8 (configurable encodings and save options are deferred, see [plan.md](../plan.md)) |
| Line endings | LF by default, configurable as a program setting and overridable per project |

LF was chosen as the default because it renders correctly on the most platforms: Android, web, Linux, macOS, version control tools, and modern Windows editors, including Notepad since 2018. CRLF is mainly a convention of older Windows tools.

When an existing file's line endings differ from the configured setting, saving it asks the user whether to convert them. The prompt has a "Do not ask again" checkbox that remembers the answer. Many users don't use version control and won't care, while for those who do, a conversion rewrites every line of the file.

### Saving

- Every save writes to a temporary file, then renames it over the original. A crash can't leave a half-written file.
- When Auto Save is on, a file is saved after a pause in typing (about one second, set in the environment file), when the user switches tabs, when the window loses focus, and when the app closes.
- Auto Save also has a maximum interval: if a file has unsaved changes and has not been saved within that interval, it is saved even while the user is still typing. This limits what a crash during long, uninterrupted typing can lose.
- **Recovery copies** (optional) protect unsaved work when Auto Save is off. Each copy is written on the same schedule, but to the user's application data directory, never over the file itself. Keeping copies out of the project keeps the project root clean and keeps crash files out of syncing and version control. After a crash, the next launch offers to restore them. A copy is deleted when its file is saved normally or closed without saving.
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

### Front matter

Note metadata uses Jekyll-style YAML front matter (a `---` block at the top of the file). This keeps files readable by other Markdown tools. Front matter holds:

- `created`: the creation timestamp. Filesystem dates are unreliable as a permanent record, because copying, syncing, and version control checkouts reset them. They are therefore read only once, to estimate `created` the first time a note from elsewhere is saved, and then stored in the note.
- `template`: the path of the template a note is generated from.
- Template property values.
- Filter state for tables inside the note.

The exact formats are in [file-structure.md](file-structure.md).

### Project settings

The project file holds all project settings. It is YAML with its own extension, so that opening it opens the project. Bookmarks are kept separately in `bookmarks.yaml`, so they can sync with the project while a team's version control ignores them. State that belongs to a specific view (board positions, table view sorts and filters) is stored in that view's file. If a later feature (for example, search indexing) needs more, a hidden project directory will be considered then.

Security-sensitive decisions, such as which files or projects are trusted to run scripts, are stored in user settings and never in the project. Otherwise a shared project could mark itself as trusted.

## Notes and the Editor

### Titles

A note's title is its first H1. A templated note's title is the first template property mapped to an H1. If there is no title, the filename without its extension is used.

### Edit and preview

The default is a toggle between edit mode and preview mode. A setting offers a split view showing both side by side.

**Implementation:**
- **Editor:** CodeMirror 6, assembled from individual packages (`state`, `view`, `commands`, `language`, `lang-markdown`, `search`) rather than its `basicSetup`, which adds line numbers, code folding, and autocomplete that a notes editor doesn't need. The browser's own spellcheck is turned off in the editor; spellcheck is its own task.
- **Preview:** rendered in C# by `MarkdownRenderer`. Markdig converts the Markdown with front matter skipped, pipe tables, bare-URL links, and GitHub-style heading anchors. HtmlSanitizer then cleans the result. The extra syntax (highlight, footnotes, and so on) is added in its own task.
- **Markdown inside HTML:** as in CommonMark, the content of an HTML block (for example, lines inside `<div>…</div>`) is raw HTML, and Markdown in it isn't rendered. There are two ways to use Markdown inside HTML:
  - CommonMark's own way: blank lines between the tags and the Markdown.
  - A `markdown` attribute on the opening tag, for example `<div class="aside" markdown>`. A value isn't needed (`markdown="1"`, as used by PHP Markdown Extra, also works). It suits tools that wrap text without blank lines.

  `MarkdownInHtml` implements the attribute by rewriting such a block into CommonMark's form before parsing: the tags go on lines of their own with blank lines around the content, and the attribute is removed. The rewrite's position map lets `LiteralRegions` report positions in the original text, so footnote editing and comment toggling treat the content as Markdown too. Limits:
  - Only blocks at the top level of the note are rewritten. A block inside a list or a block quote isn't, because the inserted blank lines would end the list or quote.
  - `pre`, `script`, `style`, and `textarea` keep raw content, since HTML treats their content as raw.
  - Markdown inside inline HTML, such as `<span>*text*</span>` within a paragraph, already renders, as CommonMark specifies.
- **Toggle:** the editor stays loaded but hidden while the preview is shown, so its undo history and cursor survive switching back. The text is read from the editor only when the preview is opened. There is no per-keystroke traffic between JavaScript and C#.
- **Sanitizing:** HtmlSanitizer keeps `<style>` blocks, but rewrites their CSS in a normalized form (for example, `green` becomes `rgba(0, 128, 0, 1)`) and drops properties it doesn't recognize. It also allows `class` and `id` attributes and `mailto:` links, and removes scripts, event handlers, `javascript:` URLs, and frames.
- **Bundle size:** the editor bundle is about 500 KB minified, mostly because `lang-markdown` includes HTML, CSS, and JavaScript highlighting for embedded code. It loads from disk, so this hasn't been optimized. If startup measurements show it matters, the embedded-language support can be trimmed.

### Editing commands

| Command | Behavior |
|---|---|
| Ctrl + / (comment) | Applies to the selection if there is one, otherwise the current line. See [Comment toggling](#comment-toggling). |
| Click in the left margin | Selects the whole line, including its line break. Dragging selects line by line, and Shift + click extends the selection by whole lines. The margin is an empty CodeMirror gutter (`lineSelection.js`) that takes the place of the content's left padding. A line that wraps is selected in full. |
| Drag selected text | Moves it; holding Ctrl when releasing copies it instead. A caret shows where it will land, and Esc cancels. A click inside the selection without dragging places the cursor there. Dropping onto the selection itself does nothing. The move is one undo step. CodeMirror relies on the browser's native drag and drop for this, which didn't work in the app's WebView2 host in testing: the drag never took over, and CodeMirror fell back to starting a new selection. `dragMove.js` therefore moves text with mouse events. The distance the pointer must move before a drag starts is `Editor:DragThresholdPixels` in the environment file (4, matching Windows' default). Near the editor's top or bottom edge, within `Editor:DragScrollMarginPixels` (24 by default), the editor scrolls, faster the further the pointer goes into the margin or past the editor. Dragging text in from other apps still uses native drag and drop. |
| Alt + Up / Alt + Down (move block) | Applies to the selection if there is one, otherwise the current line. A partial selection moves every line it touches. CodeMirror's own `moveLineUp` and `moveLineDown` do exactly this. |
| Edit > Sort | Sorts the selected lines, or the whole document if nothing is selected. List items keep their nested children. Undoable like any edit. |
| Edit > Clear Formatting | Strips Markdown formatting from the selection. |

### Keyboard shortcuts

- **One registry.** `Shortcuts` in `Bugadillo.Core/Keyboard` lists every command shortcut: the command name, its scope, and its keys. The first key is the one shown in menus (for example, Redo is labeled Ctrl+Y and also bound to Ctrl+Shift+Z). The toolbar task will take menu labels from the same list.
- **Scopes:**
  - `Editor`: bound in CodeMirror's keymap, so they work while the editor has focus. The editor receives the list from C# when it's created and maps each command name to a handler in `keymap.js`.
  - `Application`: work wherever focus is. `shortcuts.js` listens for key presses before any element sees them and calls `Shell.RunCommand`, which passes the command to `ApplicationCommands`. Zoom is the only one so far; tabs, saving, and the explorer will add more.
  - `Native`: cut, copy, and paste, which the web view handles itself. They're in the registry only for their labels.
- **Explicit keymap.** CodeMirror's `defaultKeymap` isn't used, because it binds keys the app will need: Alt+L, Alt+A, and Alt+U would block Alt + letter menu access, and Ctrl+I, Ctrl+[ and Ctrl+], Ctrl+Shift+K, and Ctrl+M are taken too. `keymap.js` instead lists the movement and editing keys the spec asks for (arrows, Ctrl + arrows, Home and End, Ctrl+Home and Ctrl+End, Page Up and Page Down, Backspace and Delete, Ctrl+Backspace and Ctrl+Delete, Enter, and Tab). Updating CodeMirror can't add bindings silently.
- **Home** goes to the start of the line's text, then to the start of the line, as the spec requires. With word wrap, it goes to the start of the visual line first.
- **Single-character keys and Shift.** For keys such as `+` or `/`, the character typed already reflects Shift (Shift + `=` types `+`), so Shift isn't compared for them, as in CodeMirror. Ctrl+Plus therefore works with or without Shift, and on the number pad. It's also bound to Ctrl+= so that it works without Shift.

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

### Find and replace

Ctrl + F opens a find bar at the top of the editor; Ctrl + H opens it with the replace row showing. A button expands or collapses the replace row. The search engine, match highlighting, and the next, previous, replace, and replace-all commands come from `@codemirror/search`. Its default panel always shows the replace field, so `findPanel.js` provides its own panel through the package's `createPanel` option. Find in the preview isn't supported yet; project-wide find is its own task.

- **Options:** match case (`Aa`), whole word (`ab`, underlined), regular expression (`.*`), and find in selection (`≡`) on the find row; preserve case (`AB`) on the replace row. The bar shows the match count: "3 of 12" when a match is selected, "12 matches" otherwise, or "No matches" or "Invalid pattern". Counting stops at `Editor:FindMatchCountLimit` in the environment file (10,000 by default) and shows "10000+" beyond it, so that a common word in a long note can't slow typing.
- **Keys:** Enter and F3 go to the next match, Shift + Enter and Shift + F3 to the previous one, Enter in the replace field replaces the current match, and Esc closes the bar.
- **Opening and refocusing:** Ctrl + F and Ctrl + H also refocus the bar when it's already open. Both focus the find field; Ctrl + H also expands the replace row. Text the user selected, on a single line, replaces the find text. A match that find or replace selected doesn't, so pressing Ctrl + F after finding keeps the query (`selectedBySearch` tracks this). A multi-line selection doesn't either, because it's more likely meant for find in selection. With the regular expression option on, the selected text is escaped.
- **Find in selection:** turning the option on fixes the search area to the selection at that moment, or the cursor's line if nothing is selected. Unlike VS Code, turning it on or off never changes the editor's selection, so a large selection doesn't have to be made again. Selecting other text afterwards, including by finding matches, doesn't move the area; to change it, turn the option off, select, and turn it on again. The area has its own background color (`--search-area`), separate from the selection's. It follows edits, and text typed at its edges joins it. Closing the bar turns the option off. It's implemented in `searchArea.js` as a state field and a match filter on the query.
- **Preserve case:** each replacement copies the matched text's case pattern: all capitals, all lowercase, or a capital first letter. Matches with any other pattern, such as `iPhone`, or with no letters, are replaced as typed. The rule is `PreservedCase` in C#, following the text operations rule. `replace.js` runs the package's replace command without applying it, sends the matched and replacement text to C#, and applies the adjusted result if the note hasn't changed meanwhile.
- **Undo in the bar:** after Replace or Replace All, Ctrl + Z and Ctrl + Y in the bar undo and redo in the note. After typing in a field, they act on that field, as in any text box. Undo and redo therefore have two bindings each in `keymap.js`: one for the editor, and one scoped to the find bar that doesn't prevent the browser's default, so a field's own undo still works when the bar hasn't changed the note.
- **Tab order:** the expand button, the find field, the replace field (when showing), the find options, previous and next, the replace row's buttons, and the close button last. The close button sits at the far right of the bar.

### Zoom

Ctrl + Plus, Ctrl + Minus, and Ctrl + 0 zoom the document pane's text (the editor and the preview), not the rest of the window. Steps and limits are in the environment file's `Zoom` section: 10% steps from 50% to 300% by default. Invalid values (a step that isn't positive, or a range that doesn't include 100%) are logged, and the defaults are used. The zoom level belongs to the window (`DocumentZoom` is a scoped service) and isn't saved yet. The project explorer will get its own scale, as the spec describes.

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
- Links are updated automatically when a file is renamed or moved.
- While a link is being typed, the editor suggests titles and filenames. Words are never detected and linked automatically.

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

- Delete sends items to the recycle bin. Shift + Delete deletes them permanently, after a confirmation dialog. The dialog has a "Do not ask again" checkbox that takes effect only if the user confirms the delete.
- The tags section lists tags like files. The `tags/` folder itself is hidden from the file tree.
- YAML files are hidden by default, because they are changed through views and menus rather than by hand. **Show All Files**, a toggle in the View menu and in the explorer's "..." menu, shows them along with `tags/`. The full visibility rules are in [file-structure.md](file-structure.md#visibility).
- The bookmarks section's context menu has **Import Bookmarks**, which asks whether to replace the current bookmarks or add to them. **Export Bookmarks** appears only when bookmarks are stored per user. When they're stored in the project, `bookmarks.yaml` can simply be copied.
- The indexes are grouped together at the bottom. The file index lists files alphabetically by title. The tag index lists tags alphabetically, each with the files that contain it.

## Tabs

- Pinned tabs move to the front of the tab list and can be closed like any other tab.
- The tab context menu includes **Close Unpinned**.
- **Select All Tabs** is deferred until tab grouping is added (see [plan.md](../plan.md)).

## Status Bar

The footer shows:

- cursor line and column
- file size
- word count and line count
- zoom level
- a Caps Lock indicator
- `OVER` when Insert mode is off
- warnings, such as conflicting folder stylesheets

## Exports

In addition to the formats in concept.md, files, folders, and projects can be exported as portable Markdown:

- Table formulas are replaced with their calculated values.
- Page breaks become `<div style="page-break-after: always"></div>`.
- Highlight, subscript, and superscript become `<mark>`, `<sub>`, and `<sup>`.
- Templated notes are filled in, and the template reference is removed from the front matter.
- Footnotes and task lists are kept as they are.

## Licensing

The project is released under the MIT license. Permissive dependencies (MIT, BSD, Apache) are preferred. LGPL dependencies are acceptable if they are used unmodified and dynamically linked, so that users can replace them. They must not be merged into a single-file executable. The licenses and notices of all dependencies are distributed with the application.
