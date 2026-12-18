# Bugadillo

A lightweight, feature-rich desktop program for taking notes and organizing ideas. Notes are plain Markdown files in a folder structure you choose. The program adds:

- tags and automatic link suggestions
- templates with properties
- multiple views of a folder or tag: list, cards, table, and a "conspiracy board" of links between notes
- lightweight tables with sorting, filtering, and footer calculations
- exports to HTML, PDF, Word, and portable Markdown

The full product specification is [concept.md](concept.md).

## Status

Early development. The app edits and previews one Markdown note at a time, with the editor's keyboard shortcuts, find and replace, zoom, a toolbar with File, Edit, Insert, and View menus, and a right-click menu in the editor. Edit and Insert work, including sort (with shallow, deep, and custom sorts for lists), clear formatting, and inserting tables, footnotes, and quotes. Notes can be created, opened, and saved, with recent files, Auto Save, recovery copies after a crash, and a Project Settings page for the note's project. Notes open in tabs, split groups, and several windows, which reopen at the next launch. A window can open a folder as its project, browsed in the project explorer, which can create, rename, move, copy, and delete files, with undo. Typing a link suggests notes and headings, and broken links are underlined. The other File items come in later tasks. Progress is tracked in [tasks.md](tasks.md).

## Tech Stack

- [.NET 10](https://dotnet.microsoft.com/) and C#
- [Blazor Hybrid](https://learn.microsoft.com/en-us/aspnet/core/blazor/hybrid/) hosted in [.NET MAUI](https://learn.microsoft.com/en-us/dotnet/maui/), rendering in WebView2
- [CodeMirror 6](https://codemirror.net/) for the editor and [Markdig](https://github.com/xoofx/markdig) for Markdown
- xUnit, bUnit, and coverlet for tests and coverage

Windows is the only platform built for now. The full rationale, the fallback (native WPF), and the libraries are in [docs/design.md](docs/design.md#tech-stack).

## Running Locally

Prerequisites, on Windows 10 (1809) or later:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- The MAUI Windows workload. Install it from a terminal running as administrator: `dotnet workload install maui-windows`
- WebView2 Runtime. It is included with Windows 11; on Windows 10, install the [Evergreen Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/).
- [Node.js](https://nodejs.org/) 24.15 or later, with npm. The build uses it to bundle the editor's JavaScript (see [The editor bundle](#the-editor-bundle)). The JavaScript tests need 24.15 because jsdom does.

Build and run:

```
dotnet build Bugadillo.slnx
dotnet run --project src/Bugadillo.App/Bugadillo.App.csproj
```

The app is unpackaged (`WindowsPackageType=None`), so it runs directly from the build output without Developer Mode or an installer.

**Smart App Control:** on Windows 11 machines where [Smart App Control](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview) is on, builds are blocked unpredictably. It judges each unsigned file by its contents using Microsoft's cloud reputation service, and every rebuild produces new files, so the app, the tests, or coverage runs fail to load at random. Blocked files are listed in Event Viewer under Applications and Services Logs → Microsoft → Windows → CodeIntegrity → Operational (event 3077). Self-signed certificates don't help: Smart App Control only accepts certificates from Microsoft's Trusted Root Program, and it has no per-app exceptions. The options are to turn Smart App Control off on the development machine (the current choice), develop in a virtual machine where it's off, or pay for a trusted signing certificate. Signing will be needed for distribution anyway (see the installer item in [plan.md](plan.md)).

### Debugging in VS Code

With the [C# Dev Kit](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csdevkit) extension installed, press F5 or choose **Bugadillo (Windows)** in the Run and Debug view. It builds the solution (the `build` task in `.vscode/tasks.json`), then launches the app under the .NET debugger, so breakpoints in C# code work. **Terminal > Run Task > test** runs the tests.

To inspect the web view's HTML, CSS, and JavaScript in a Debug build, right-click in the window and choose **Inspect**. Browser shortcuts such as F12 are turned off, even in Debug builds.

### The editor bundle

The editor is [CodeMirror 6](https://codemirror.net/), written as a small JavaScript module in `src/Bugadillo.UI/Editor/src/`. Building `Bugadillo.UI` runs two steps automatically:

1. `npm ci` in `src/Bugadillo.UI/Editor/`, only when `package-lock.json` has changed since the last install
2. `npm run build`, which uses esbuild to bundle the module into `src/Bugadillo.UI/wwwroot/editor.js`, only when the editor's source or packages have changed

`editor.js` is generated and ignored by git. To add or update an editor package, run `npm install --save-exact <package>` in `src/Bugadillo.UI/Editor/` and commit both `package.json` and `package-lock.json`.

### Environment settings and logging

Tunable constants live in `src/Bugadillo.App/Environment/`. Both files are compiled into the app:

- `environment.json`: production defaults.
- `environment.Debug.json`: overrides for Debug builds only. It turns on logging at Debug level, with stack traces.

Any setting can be overridden with an environment variable that has the `BUGADILLO_` prefix and uses `__` between section and key. Names are not case-sensitive.

| Variable | Effect | Default |
|---|---|---|
| `BUGADILLO_LOGGING__ENABLED` | Turns file logging on or off | `false` (Release), `true` (Debug) |
| `BUGADILLO_LOGGING__MINIMUMLEVEL` | Lowest level written: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None` | `Warning` (Release), `Debug` (Debug) |
| `BUGADILLO_LOGGING__INCLUDEEXCEPTIONDETAIL` | Writes full stack traces instead of only the exception type and message | `false` (Release), `true` (Debug) |
| `BUGADILLO_LOGGING__MAXFILESIZEBYTES` | Size at which a log file rolls over to a new file | `1048576` |
| `BUGADILLO_LOGGING__RETAINEDFILECOUNT` | Number of log files kept before the oldest is deleted | `5` |

The `Saving` section holds the built-in defaults for the saving settings (Auto Save, its delay and maximum interval, saving on focus loss, recovery copies, and line endings), which a user's `settings.yaml` and a project's `project.bdproj` override. It also sets how many recent files are kept (`RecentItemLimit`) and the ranges the settings page accepts for the two times (`ShortestDelayMilliseconds` and so on).

The `Editor` section also sets the project explorer's starting width (`ExplorerWidthPixels`, 256), the narrowest it can be dragged (`MinimumExplorerWidthPixels`, 120), and the widest, as a fraction of the window (`MaximumExplorerWidthFraction`, 0.6). It sets how long after typing stops a note's links are checked for broken ones (`BrokenLinkCheckDelayMilliseconds`, 1000).

The `Session` section sets whether the open windows reopen at launch by default (`ReopenFiles`, `true`; a user's `settings.yaml` overrides it with `startup.reopenFiles`), how long after a change the session is recorded (`SaveDelayMilliseconds`, 1000), and how often it's recorded while the app runs, to keep cursor and scroll positions (`CaptureIntervalSeconds`, 30).

The `Spelling` section sets how long after typing stops the note is checked again (`CheckDelayMilliseconds`, 500) and how many suggestions the right-click menu shows for a misspelled word (`SuggestionLimit`, 6).

Logs are written to `%LOCALAPPDATA%\Carter Edge\com.carteredge.bugadillo\Data\logs\`. The folder name comes from the publisher display name in `Platforms/Windows/Package.appxmanifest` and the `ApplicationId` in `Bugadillo.App.csproj`. Changing either one moves the app's data folder. After changing them, rebuild with `dotnet build --no-incremental`; an incremental build can keep the old values in the generated assembly info.

The app's own files for a user (`settings.yaml`, `state.yaml`, `session.json`, recovery copies, and logs) are in `%LOCALAPPDATA%\Carter Edge\com.carteredge.bugadillo\Data\` on Windows; see [docs/file-structure.md](docs/file-structure.md#user-application-data). Delete `settings.yaml` and `state.yaml` to start from the defaults, and `session.json` to start without reopening anything. Testing the app against this folder changes the developer's own session and recovery copies; back the folder up first.

## Running Tests

```
dotnet test Bugadillo.slnx
```

With coverage:

```
dotnet test Bugadillo.slnx --collect:"XPlat Code Coverage"
```

This writes a Cobertura report (`coverage.cobertura.xml`) under each test project's `TestResults` folder. The settings in `coverage.runsettings` (used automatically by the test projects) leave compiler-generated code, such as generated regular expressions, out of the figures. The target is 85% line coverage of both the non-UI code (`Bugadillo.Core`) and the Razor components (`Bugadillo.UI`).

There are two .NET test projects:

- `tests/Bugadillo.Core.Tests`: xUnit tests for the logic in `Bugadillo.Core`.
- `tests/Bugadillo.UI.Tests`: [bUnit](https://bunit.dev/) tests for the Razor components. They render a component, click and type into it, and check the markup and the commands it sends. JavaScript runs in bUnit's loose mode: calls nobody set up return defaults, and calls that return JavaScript objects return stand-ins. `UiTestContext` registers the services the components need, with fakes for the clipboard and for exiting the app. The coverage report for this project also lists `Bugadillo.Core` classes the components happen to call; those numbers aren't meaningful, so read the Core figures from the Core test project and only the `Bugadillo.UI` figures from this one.

### Editor JavaScript tests

The editor's JavaScript has its own tests, run with [Vitest](https://vitest.dev/) in a simulated browser ([jsdom](https://github.com/jsdom/jsdom)). From `src/Bugadillo.UI/Editor/`:

```
npm test
npm run coverage
```

The coverage run prints a summary and writes an HTML report to `src/Bugadillo.UI/Editor/coverage/` (ignored by git). It fails if line, branch, function, or statement coverage drops below 85%. It covers the editor's modules and the hand-written scripts in `src/Bugadillo.UI/wwwroot/` (menus, focus, shortcuts, file-drop handling, preview links, and the tab strip), but not the generated `editor.js`. `dotnet test` doesn't run these tests, so run both before submitting a change to the UI.

On Windows, run them from a path whose drive letter is uppercase (`C:\...`). From a lowercase one (`c:\...`, which some editors' terminals open in), Vitest loads itself twice and every test file fails with "Vitest failed to find the current suite".

Tests live in `src/Bugadillo.UI/Editor/test/`, one file per source module. `test/helpers.js` creates editors and a stand-in for the C# object (`fakeDotnet`) whose methods return canned results. jsdom has no layout engine: CodeMirror can't turn screen coordinates into text positions there, so tests that need pointer positions stub the view's `posAtCoords`, `coordsAtPos`, or `lineBlockAtHeight`. Visual behavior, such as how the find bar looks, still needs a manual check in the app.

## File Structure

```
/
├── Bugadillo.slnx                  Solution
├── Directory.Build.props           Build settings shared by every project (nullable on, warnings as errors)
├── coverage.runsettings            Code coverage settings used by the test project
├── .editorconfig                   Formatting rules (UTF-8, LF, 4-space indents)
├── src/
│   ├── Bugadillo.Core/             Application logic. Plain .NET with no UI or MAUI references.
│   │   ├── Configuration/          Loading environment files and binding settings
│   │   ├── Dialogs/                The dialog service and the dialogs editing, file, and explorer commands ask
│   │   ├── Display/                Document zoom and which parts of the window are shown
│   │   ├── Documents/              Open notes: NoteDocument (a note's text, file, Auto Save, recovery copies,
│   │   │                           outside changes, and settings), SharedText (the central copy every editor syncs
│   │   │                           with), ChangeSetJson, and OpenNotes (one shared note per file, for every window)
│   │   ├── Files/                  File helpers: line endings, text files, titles, recent files, recovery copies
│   │   │                           (RecoveryStore, and RecoveryList for the recovery tab), watching files and
│   │   │                           folders, dropped-file links, following links (NoteLinks, LinkFollower,
│   │   │                           LocalImages), rewriting links after files move (LinkRewriter), suggesting links
│   │   │                           (LinkSuggestions), finding broken links (BrokenLinks), a folder's notes (NoteFiles),
│   │   │                           and a note's current text (NoteTexts)
│   │   ├── Hosting/                Interfaces for services the host app provides (clipboard, exiting, the window and
│   │   │                           where it is, opening windows, file dialogs, file watching, dropped files, opening
│   │   │                           links with Windows, the Recycle Bin, and files on the clipboard), and
│   │   │                           WindowConnection, which ties a web view's services to its window
│   │   ├── Keyboard/               The shortcut registry and application commands
│   │   ├── Logging/                File logging and unhandled-exception logging
│   │   ├── Markdown/               Preview rendering (sanitized HTML), the page-break extension, and the text
│   │   │                           operations: footnotes, comments, sort, clear formatting, quotes, and tables
│   │   ├── Menus/                  Menu and toolbar definitions, keyboard navigation, and command availability
│   │   ├── Projects/               Open projects: the explorer's tree (ExplorerTree) and what it hides
│   │   │                           (ExplorerVisibility), the project open in each window (OpenProjects), project paths
│   │   │                           and IDs (ProjectPaths), project.bdproj's name and start (ProjectFile), what kind of
│   │   │                           item each row is, for its icon (ExplorerItemKinds), and the file operations
│   │   │                           (ExplorerOperations), with their names (ExplorerNames) and undo (ProjectHistory)
│   │   ├── Search/                 Find and replace rules, such as preserving case
│   │   ├── Sessions/               Session restore: the saved windows and tabs (SavedSession), session.json and each
│   │   │                           project's state.json (SessionFile.cs), recording them (SessionRecorder), and
│   │   │                           reopening the session (SessionRestore)
│   │   ├── Tabs/                   A window's tab groups and tabs (Workspace, GroupLayout, TabGroup, Tab): opening,
│   │   │                           closing, switching, pinning, duplicating, splitting, moving, and the window-wide
│   │   │                           file commands, recording and reopening a window for the session
│   │   │                           (WorkspaceSession.cs), and the window's project (WorkspaceProject.cs); OpenWindows
│   │   │                           (every window's Workspace), MovedTab (a tab on its way to a new window), and
│   │   │                           TitleDetails (what tells apart tabs with the same title)
│   │   ├── Spelling/               Spellcheck: which words are checked (SpellingScanner), the checker (SpellChecker),
│   │   │                           added-word lists, a note's own setting in its front matter, and the bundled
│   │   │                           Hunspell dictionaries with their licenses (Dictionaries/)
│   │   └── Settings/               settings.yaml, state.yaml, and project.bdproj (read as YAML trees), the settings
│   │                               catalog, how project, program, and built-in values combine, and remembered
│   │                               preferences (zoom, Word Wrap, Status Bar)
│   ├── Bugadillo.UI/               Razor components shared by every host
│   │   ├── Editor/                 CodeMirror editor source and npm packages (bundled at build time)
│   │   │   ├── src/                editor.js (setup), commands.js (every editor command by name), keymap.js (editor keys),
│   │   │   │                       textCommands.js (edits C# computes), clipboard.js (menu cut, copy, paste),
│   │   │   │                       wordWrap.js, markdownSyntax.js (extra syntax highlighting), footnotes.js,
│   │   │   │                       findPanel.js (find and replace bar), searchArea.js (find in selection),
│   │   │   │                       replace.js (replace with preserve case), lineSelection.js (selecting lines from the
│   │   │   │                       left margin), dragMove.js (moving dragged text), contextMenu.js (right-click
│   │   │   │                       menu), sync.js (keeping editors on one note in step), fileDrop.js (dropped files),
│   │   │                       linkFollow.js (Ctrl + click on links), linkSuggest.js (link suggestions),
│   │   │                       spellcheck.js and brokenLinks.js (underlines, drawn by checkedRanges.js)
│   │   │   ├── test/               Vitest tests for the editor's JavaScript and the scripts in wwwroot
│   │   │   └── vitest.config.js    Test settings: jsdom, coverage thresholds
│   │   ├── Shell.razor             Root component: the window layout, command routing, and application shortcuts
│   │   ├── ExplorerPanel.razor     The project explorer: Open Project/Folder, the tree, the name search, its edge, its
│   │   │                           menus and file commands, and ExplorerNameBox.razor (the inline name box)
│   │   ├── AppMenuBar.razor        The menu bar, with MenuList.razor (one open menu) and MenuLabel.razor (access keys)
│   │   ├── ContextMenu.razor       A right-click menu, drawn with MenuList.razor
│   │   ├── ToolbarButtons.razor    The toolbar's center buttons, with TablePicker.razor (table size grid)
│   │   ├── DialogHost.razor        Shows the dialog requested through DialogService
│   │   ├── GroupArea.razor         The tab groups: each group's strip and panes, the dividers, and dropping dragged tabs
│   │   ├── TabStrip.razor          One group's tab strip and the tab menu
│   │   ├── DocumentPane.razor      One tab's content: a note with its edit/preview modes and zoom, the new-tab page
│   │   │                           (NewTabPage.razor), the recovery tab (RecoveryPage.razor), or the Project Settings page
│   │   ├── StartPage.razor         The centered layout the new-tab page and the recovery tab share; StartPageSection.razor
│   │   │                           is a titled part of it that collapses with a chevron when the page is narrow
│   │   ├── FileList.razor          A list of files with a ✕ on each (recent files, recovery copies)
│   │   ├── ProjectSettingsPage.razor The settings page for the note's project file
│   │   ├── MarkdownEditor.razor    Hosts the CodeMirror editor and the C# methods its JavaScript calls
│   │   ├── Icon.razor              An icon from wwwroot/icons, drawn in the text color
│   │   └── wwwroot/                Static assets served to the web view: the generated editor.js; shortcuts.js,
│   │                               menus.js, focus.js (dialog focus), layout.js, preview.js (links in the preview, and
│   │                               its scroll position), tabs.js (tab strips, dragging tabs and dividers, focus
│   │                               moving between panes), and explorer.js (the explorer's edge, keys, and dragging), which
│   │                               aren't bundled; and icons/ (Lucide icons and their license)
│   └── Bugadillo.App/              MAUI host. The only project allowed to use MAUI APIs.
│       ├── Environment/            Environment settings files
│       ├── Hosting/                The host services, built on MAUI's cross-platform APIs (clipboard, exiting,
│       │                           AppWindows (creating windows, and reopening the session's), each window's host and
│       │                           dropped files, file watching), plus the Windows shell launcher and the server for
│       │                           local images
│       ├── Platforms/Windows/      Windows entry point, WebView2 settings, the open, save, and folder dialogs,
│       │                           NativeWindows (window placement, virtual desktops, the end of the Windows session,
│       │                           and restart registration), the Recycle Bin, and files on the clipboard
│       ├── Resources/              App icon and splash screen
│       └── wwwroot/                Host page (index.html) and global CSS, including the color variables
├── tests/
│   ├── Bugadillo.Core.Tests/       xUnit tests for Bugadillo.Core; Fakes/ holds stand-ins for the host services, also
│   └── Bugadillo.UI.Tests/         bUnit tests for the Razor components
├── docs/
│   ├── design.md                   Design and architecture decisions
│   └── file-structure.md           Files in a notes project and in user application data
├── concept.md                      Product specification
├── tasks.md                        Ordered task list
├── plan.md                         Workflow, open questions, deferred work
├── retro.md                        Retrospective log for each task
├── claude.md                       Working agreement for the AI developer
└── skills.md                       Project review checklist
```

## Adding New Components

- **Logic** goes in `Bugadillo.Core`, in a folder named for its area, such as `Configuration/` or `Logging/`. Tests go in `tests/Bugadillo.Core.Tests`, in a folder with the same name.
- **UI components** go in `Bugadillo.UI` as `.razor` files, with styles in a matching `.razor.css` file. Scoped styles are bundled into the app automatically. Use the color variables from `Bugadillo.App/wwwroot/app.css` (`var(--text)`, `var(--border)`, and so on) rather than literal colors, so the planned dark theme only needs to redefine the variables.
- **Editor features** (CodeMirror extensions and commands) go in `Bugadillo.UI/Editor/src/`. Keep text-processing logic in C# in `Bugadillo.Core` where possible, and call it from the editor, so it can be unit tested.
- **Commands**: add the name to `Commands` in `Bugadillo.Core/Keyboard/Shortcuts.cs`. An editor command also needs a function with the same name in `editorCommands` in `Editor/src/commands.js`; a window command is handled in `ApplicationCommands`. If it should be disabled in some states, add that to `CommandAvailability`.
- **Keyboard shortcuts**: add the command's keys to `Shortcuts.All`, with a scope (`Editor` or `Application`). A test checks that no key is bound twice. See [docs/design.md](docs/design.md#keyboard-shortcuts).
- **Menu items and toolbar buttons**: add them to `MenuBar.Menus`, `ContextMenus`, or `Toolbar.Buttons` in `Bugadillo.Core/Menus/`. Mark the access key with `&` before its letter, and write `&&` for a literal `&`; tests check that every item has one and that none repeats within a menu, apart from the shared keys the engineer approved in the File menu (listed in the test). An item without a command is shown disabled as a placeholder. Shortcut labels come from the shortcut registry automatically. Toolbar icons are SVG files in `Bugadillo.UI/wwwroot/icons/`; to add one, copy it from the same [Lucide](https://lucide.dev/) release (see `icons/LICENSE.txt`) or draw it in the same style (24 × 24, 2-pixel strokes).
- **Dialogs**: describe the dialog as a `DialogRequest` (in `Bugadillo.Core/Dialogs/`, next to `EditingDialogs` and `FileDialogs`) and `await DialogService.ShowAsync(...)`. The window's `DialogHost` shows it; a null answer means it was canceled. In Core tests, `DialogAnswers` (in `tests/Bugadillo.Core.Tests/Fakes/`) answers dialogs as they open.
- **Host services** (file dialogs, clipboard, the window): define the interface in `Bugadillo.Core/Hosting/`, then implement it in `Bugadillo.App/Hosting/` if MAUI's cross-platform APIs cover it, or in `Bugadillo.App/Platforms/<Platform>/` if it needs platform code. Register it in `MauiProgram.cs`. Add a fake to `tests/Bugadillo.Core.Tests/Fakes/FileHandlingFakes.cs` (shared with the UI tests) and register it in `UiTestContext`.
- **Tunable constants**: create a settings class in `Bugadillo.Core` with a `SectionName` constant and default values. Add its section to `environment.json`, then read it in `MauiProgram.cs` with `SettingsReader.Read<T>`.

## Project Settings Reference

The full `project.bdproj` schema is in [docs/file-structure.md](docs/file-structure.md#project-file). This section explains the settings whose behavior needs more than a one-line comment.

### `footnotes.onDelete`

What happens to the rest of a footnote when an edit deletes its last reference, or its definition. It runs once editing pauses after the deletion, and only affects footnotes that deletion changed.

| Value | Effect |
|---|---|
| `comment` (default) | The remaining part is wrapped in an HTML comment, `<!-- [^1]: text -->` for a definition or `<!--[^1]-->` for a reference. It stays in the file but is ignored. |
| `delete` | The remaining part is deleted. |
| `nothing` | The remaining part is left as it is. |

The remaining footnotes are then renumbered, and their definitions reordered, in the same undo step. Commented-out footnotes are left as they are, keeping their old number.

Commenting out a whole reference or definition (for example with Ctrl + /) counts as removing it. Unless the setting is `nothing`, the other part is then commented out too. This happens with `delete` as well, so commenting never deletes anything.

To move a footnote reference, cut it and paste it somewhere else. As long as the paste is the next edit after the cut, the footnote keeps its definition. Its number changes only if the move changes the footnotes' order.

Known limitation: if you make any other edit between the cut and the paste, the cut is treated as a deletion. The footnote's definition is then handled by `footnotes.onDelete`, and the pasted reference doesn't get its definition back.

To bring back a commented definition:
1. Type `[^` where its reference was.
2. Undo once to remove the generated definition.
3. Uncomment the old definition.

The new reference gets the commented definition's old number when it's back in its original position. If the numbers don't match, change the reference's number to match the definition.

When a label is reused, only the reference or definition that was actually removed counts. Its own partner is affected, and other footnotes with the same label aren't. See [design.md](docs/design.md#atypical-markdown-syntax) for how reused labels pair up.

### `spellcheck.*`

| Key | Effect | Default |
|---|---|---|
| `spellcheck.enabled` | Underlines misspelled words in the editor. A note's own `spellcheck: true` or `spellcheck: false` front matter, written by View > Spellcheck, wins over this. | `true` |
| `spellcheck.language` | The dictionary used. Only `en-US` (English, United States) is bundled. | `en-US` |
| `spellcheck.skipWordsWithDigits` | Skips words containing digits, such as `v2` or `3rd`. Plain numbers are always skipped. | `true` |
| `spellcheck.skipAllCaps` | Skips words in all capitals, such as acronyms. | `false` |
| `spellcheck.skipComments` | Skips text inside `<!-- -->` comments. | `false` |
| `spellcheck.skipFrontMatter` | Skips the YAML front matter at the top of a note. | `false` |
| `spellcheck.skipAddresses` | Skips web addresses, `www.` addresses, and email addresses written as plain text. | `false` |

Code, link and image targets and titles, reference labels and definitions, `<…>` autolinks, HTML tags, and footnote labels are never checked.

Words added from the right-click menu go to `dictionary.txt` in the user application data folder (Add to Dictionary) or `.bdproj/dictionary.txt` in the note's project, the open project it's in (Add to Project Dictionary). Both are plain UTF-8 files with one word per line; edit them by hand to remove a word, and the change is picked up without restarting. Ignore All lasts until Bugadillo closes.

### `clearFormatting.tableCellSeparator`

How Edit > Clear Formatting separates a table's cells when it turns the table into plain lines (one line per row).

| Value | Effect |
|---|---|
| `space` (default) | Single Space: cells are separated by one space, as the text reads in the preview. |
| `aligned` | Spaces (Aligned): each cell is padded with spaces to its column's widest cell, with two spaces between columns, so the rows still line up as columns in a monospaced font. Columns follow the table's alignment markers (`--:` right, `:-:` centered, otherwise left). East Asian wide characters and emoji count as two columns. Trailing spaces are trimmed. |
| `tab` | Cells are separated by a tab, so pasting the lines into a spreadsheet keeps the columns. |

### `exports.restartFootnoteNumbering`

For paged exports (Word, PDF): when `true`, footnote numbers restart at 1 on each page. The numbers shown are worked out at export time, so the note's own labels don't need to change. When `false`, footnotes are numbered continuously through the document. Default: `false`.

If a label appears more than once, its references and definitions pair in order: the first `[^1]` reference with the first `[^1]` definition, and so on. The preview shows each pair as a separate footnote, and the editor gives each pair its own number when it next renumbers. Exports and the preview number footnotes by their position, not their label, so this setting is what decides whether the numbers shown restart.

### `preview.keepFootnotesBeforePageBreaks`

Only used when `exports.footnotePlacement` is `page`. When it's `true`, the preview, which isn't paginated, shows each footnote's definition before the next `\\\` page break after its reference, the way the footnotes will fall in a paged export. When it's `false`, or footnotes are placed at the end, the preview lists all footnotes at the end of the note. Default: `true`.

## Notes Projects Under Version Control

A notes project (a folder of notes opened in the program, not this source code) can be kept in version control. Teams usually shouldn't share one person's bookmarks, so this is the suggested `.gitignore` for a notes project. It will grow as features are added:

```gitignore
# Personal bookmarks and kept dog-ears.
# Alternatively, set bookmarks.location to "user" in the project file to keep them outside the project.
bookmarks.yaml
```

The file formats are described in [docs/file-structure.md](docs/file-structure.md).

## Updating Links After a Move

When a note or folder is renamed or moved in the project explorer, the app asks "Update Links to "notes.md"?" every time, before it knows whether any link would change. Finding the links means reading every note in the project, which can take a while in a large project or on a slow machine, so the question lets the user decide whether to do that now. Answering Update looks through the notes and changes only the links that point to what moved; if none do, nothing changes. Don't Update skips the search. "Do not ask again" remembers either answer for the project. The rules for what's updated are in [docs/design.md](docs/design.md#project-explorer).

## Version Control

The project uses [GitFlow](https://nvie.com/posts/a-successful-git-branching-model/):

- `main` holds released versions only. Each release is tagged with its version.
- `develop` is the integration branch.
- `feature/<name>` branches come from `develop` and merge back into it.
- `release/<version>` branches come from `develop`, take only stabilization fixes, and merge into both `main` and `develop`.
- `hotfix/<name>` branches come from `main` for urgent production fixes and merge into both `main` and `develop`.

## Code Review

All changes go through a pull request reviewed by the lead engineer before merging. Reviewers check the change against:

- the working agreement in [claude.md](claude.md): security, error handling, readability, modularity, tests, and documentation
- the project review checklist in [skills.md](skills.md): consistency, potential bugs and performance issues, redundant code, all tests passing, coverage at target, and documentation up to date

## Documentation

| Document | Audience | Purpose |
|---|---|---|
| [concept.md](concept.md) | Developers | Product specification |
| [docs/design.md](docs/design.md) | Developers | Tech stack, architecture, design decisions and their rationale |
| [docs/file-structure.md](docs/file-structure.md) | Developers | Files in a notes project and in user application data, and their formats |
| [plan.md](plan.md) | Developers | Workflow, open questions, deferred work |
| [retro.md](retro.md) | Developers | Retrospective log for each task |
| [tasks.md](tasks.md) | Developers | Ordered task list |

Planned documents, to be added when there is something to describe: deployment, maintenance, emergency response, and a user guide.
