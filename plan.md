# Plan

Tracks the working plan for the project. [tasks.md](tasks.md) is the ordered task list; this file holds the workflow, open questions, and deferred work so nothing decided in passing is lost.

## Workflow

For each task in [tasks.md](tasks.md):

1. Review [concept.md](concept.md), this file, and [retro.md](retro.md).
2. Complete the task. When a requirement leaves a behavior open (for example, how nested list items sort), ask the engineer instead of choosing one.
3. Add unit test coverage for any new code:
   - non-UI code: xUnit, in `tests/Bugadillo.Core.Tests`, with an 85% target;
   - the Razor components: bUnit, in `tests/Bugadillo.UI.Tests` (added in task 9), with an 85% target;
   - the editor's JavaScript: Vitest, 85% target, enforced by `npm run coverage` in `src/Bugadillo.UI/Editor/`.
4. Record every decision everywhere it applies:
   - [README.md](README.md) and [docs/design.md](docs/design.md) for how things work and why;
   - this file for workflow, open questions, and deferred work;
   - [retro.md](retro.md) for what happened.

   A decision that changes how work is done, such as adding a test tool, belongs in this file as well as design.md.
5. Leave the task unchecked in [tasks.md](tasks.md) while the engineer reviews it, and check it off only after the engineer accepts it.

## Open Questions

None at the moment. "Bugadillo" is a working title; if the final name differs, rename the solution, projects, namespaces, `BUGADILLO_` environment variables, log file names, and the `.bdproj` extension.

## Deferred Work

Items decided against for now, or postponed to a later stage:

- **Light/dark mode toggle (styling task):** a toggle in the app to switch between light and dark themes. Proposed: three choices, Light, Dark, and Follow System, with Follow System as the default, saved in program settings. Until then, write all UI colors as CSS custom properties, so the dark theme only redefines the variables.
- **Tabs, splits, and windows (task 12, decided by the engineer):** built in three reviewed stages:
  1. shared documents and tabs in one window;
  2. split groups and dragging between them;
  3. multiple windows: New Window, Move to New Window, one dialog listing unsaved notes, and Exit closing every window.

  Stage 1 was accepted, and task 12 checked off, by the engineer. Stages 2 and 3 became their own tasks in tasks.md, right after it. Stage 2 (split groups) was accepted, and its task checked off, by the engineer. Stage 3 (multiple windows) was accepted, and its task checked off, by the engineer; its decisions are below and in design.md ("Windows"). Stage 2's decisions are below and in design.md ("Split groups"). From the engineer's first review: a dragged tab shows a copy at the pointer and a line where it will land; the new-tab page is centered, scrolls when the window is small, and cuts long folders at the start so their end shows. From the second: each recent file on the new-tab page has a ✕ that removes it, from the File menu's list too, and both places offer Clear Recent Files (at the end of File > Open Recent File, and below the page's list), without asking. A removed file is added back when it's opened again. Also from the second: an empty File > Open Recent File opens to "No recent files" instead of being a placeholder, and File > Auto Save changes the project's value when the project sets it, instead of being disabled, and the project keeps that value even when it matches the program setting. From the third: double-clicking the tab strip's empty space opens a new-tab page at the end of the strip. Its known limits: a Project Settings tab belongs to the note it was opened from until projects can be opened (the project explorer task), and each note keeps every accepted edit for as long as it's open.

  The decisions:
  - **New Tab (Ctrl + T, Ctrl + N)** opens a new-tab page with New Note, New View (disabled until views exist), Open File, and recent files. A window whose last tab closes shows it too.
  - **Opening and closing:** closing the active tab activates the most recently used tab in its group. Project Settings opens in its own tab. Note links open in a new tab, or switch to one already open in the group.
  - **Duplicate Tab, Split, and a note open in several windows** share one document: the same text and unsaved state, with each tab's own cursor, scroll, and edit or preview mode. Ctrl + Z undoes that tab's own edits. The editors stay in sync through a central copy in C#, with `@codemirror/collab` (installed in task 12).
  - **Splits:** groups like VS Code's, each with its own tab strip, nesting rows and columns. Split Right/Left/Up/Down opens a duplicate of the tab in a new group on that side; on a new-tab page it opens another new-tab page, and Project Settings can't be split. The splits are in the tab menu and under View > Split.
  - **Groups (decided in the split-groups task):**
    - a dragged tab can drop into any strip, onto a group's middle (moving it into that group), or onto a group's edge (a new split on that side), with a shaded area showing where;
    - a group closes when its last tab closes or is dragged out, unless it's the only group, which shows a new-tab page;
    - dividers drag to resize, show the double-headed resize arrow, and double-clicking one evens out the two groups beside it;
    - middle-clicking a tab closes it, except a pinned tab;
    - opening a note shown in another group opens it as another tab in the active group;
    - Ctrl + \ splits right, Ctrl + 1 to 8 focus a group, and Ctrl + K then an arrow focuses the group on that side;
    - only the active group's active tab is underlined.
  - **Windows (decided in the multiple-windows task):**
    - a new window opens the size of the window it came from, shifted down and right;
    - Move to New Window takes the tab's cursor, selection, scroll position, edit or preview mode, and pin with it (its undo history stays behind, since it belongs to the editor), and is disabled for a window's only tab;
    - session restore is its own task, right after this one in tasks.md.
  - **The tab strip:** tabs scroll sideways when they don't fit. Pinned tabs keep their title, show a pin in place of the ✕, and sit at the front. An unsaved tab shows ● in place of the ✕, and hovering shows the ✕.
  - **Keys:** Ctrl + Tab and Ctrl + Shift + Tab go through tabs in most-recently-used order; Ctrl + Page Up and Ctrl + Page Down go in strip order. Ctrl + W or Ctrl + F4 closes, and Ctrl + Shift + T reopens.
  - **Dragging** reorders tabs within a strip and moves them between groups.
  - **Unsaved changes:** closing a window or exiting shows one dialog listing every unsaved note, with Save All, Don't Save, and Cancel.
- **Dragging tabs between windows (task 12):** dragging a tab to another window, or out of a window to make a new one, is future work. The engineer chose not to build it in task 12, and noted again after the multiple-windows task that it would be welcome. Moving the tab is already solved: Move to New Window carries a tab, its note, and its placement to a new window. The drag should use Windows' native drag and drop, which follows the pointer, finds the window under it, and draws the drag image over the desktop; the window under the pointer gets ordinary `dragenter`, `dragover`, and `drop` events (as files from Explorer already do), so its own `tabs.js` shows the drop marks. What's left:
  - **Starting the drag natively.** Check first, in a small experiment, whether a browser drag started on a tab in one WebView2 window completes when dropped on another. In-window drags use pointer events because the browser's drag didn't complete inside one web view (see `dragMove.js`), but that was for text within one editor. If it doesn't complete, the app host starts a native drag (`DoDragDrop`) once the pointer leaves the window.
  - **Handing a tab to a window that's already open.** Today a moved tab can only start a new window.
  - **Dropping outside every window.** Nothing accepts the drop, as when Esc cancels the drag; whether the pointer is over one of the app's windows at the end tells them apart. Outside them, the tab opens in a new window at the pointer.
  - **Keeping the in-window drag.** The pointer-event drag within a window stays as it is. When it leaves the window, the in-page copy of the tab is removed and a native drag takes over until the drop, including if it comes back into the window it started in. Each window then has both paths, sharing the code that finds the drop target and shows the marks (`dropTarget` and `showTarget` in `tabs.js`, which take plain coordinates); `tabs.js` adds `dragenter`, `dragover`, `drop`, and `dragleave` handlers for a tab drag.
  - **Avoiding conflicts.** The file drop (`fileDrop.js`) only responds to drags carrying files, so it ignores a tab drag. CodeMirror inserts a native drag's plain text into a note, so a tab drag carries only a custom data type (the tab's ID), never plain text.
  - **Not switching every drag to native.** It would remove the second path, but native drags didn't complete inside one web view, and it would lose the custom drag copy and the drag threshold. Reconsider only if the experiment shows native drags work reliably within one window.
- **Command-line arguments:** the app doesn't open a file passed on the command line. The engineer has not planned it; it may be future work but isn't intended now.
- **Select All Tabs:** add when tab grouping is added.
- **Tab grouping.**
- **Timeline view:** add when properties have data types, so that it can use a chosen date property.
- **Property data types, dropdowns, and list fields for templates.**
- **Free text in templated notes:** templated notes currently hold only properties.
- **HTML files:** Save As > HTML (.html), opening `.html` files in the editor, and HTML editing features such as tag completion and rendering. Decided against for now (after the project explorer task); Save As offers only Markdown and Text.
- **Encoding and save options:** add file saving options and a default encoding to project settings. Everything is UTF-8 for now.
- **Additional spellcheck languages:** only US English is needed now. Adding one means bundling its Hunspell `.aff` and `.dic` (checking the dictionary's license) and adding it to `SpellingLanguages`; the language setting then offers it.
- **Managing added spellcheck words (task 11):** the program and project word lists (`dictionary.txt` and `.bdproj/dictionary.txt`) are edited by hand to remove words, as the engineer chose. A page to review and remove them waits for App Settings.
- **Installer and distribution:** decide on installer options before the first distribution. The editor's JavaScript bundle is currently built during the .NET build, so releases must be built on a machine with Node.js.
- **Android app.** Development focuses on Windows until the Windows build is far enough along.
- **Cloud backend and web app.**
- **Linux:** desired eventually, and preferred over macOS. No mature Blazor host for Linux existed in November 2026: Photino forks and several MAUI Linux backends were all experimental. Evaluate the options again when Linux is taken up. It can be tested on WSL with WSLg.
- **macOS:** not planned.
- **Move to the next MAUI release** before MAUI 10 support ends on May 11, 2027.
- **A more beginner-friendly alternative to CSS for styles.**
- **Hidden project directory:** only if a feature such as search indexing outgrows the project file.
- **Footnotes before page breaks in the preview:** implement `preview.keepFootnotesBeforePageBreaks` (see the README) once project settings can be read in the file handling task. The renderer will need to split the note at page breaks and render each section's footnotes before its break.
- **Footnote styles and paging (own task, after exports):** covers the two items below.
  - **Paging:** the editor currently numbers footnotes continuously through the note, and splits any reused labels into separate numbers. Decide how restarting per `\\\` page break should work in the editor's own renumbering, and how it relates to `exports.restartFootnoteNumbering` and `preview.keepFootnotesBeforePageBreaks`. Raised by the engineer during the task 7 follow-ups and postponed so the current footnote fixes could be finished first. The preview side, `preview.keepFootnotesBeforePageBreaks`, is listed separately above because it can be done as soon as project settings exist.
  - **Styles:** a setting for how footnote numbers are displayed in the preview and exports. Source labels stay numeric, and only the display changes. The styles are:
    - numbers
    - Roman numerals
    - letters
    - multiple asterisks (`*`, `**`, `***`, ...)
    - UN style
    - traditional symbols: `*`, `†`, `‡`, `§`, `‖`, `¶`, then doubled (`**`, `††`, ...), and so on

    It was postponed because it isn't small:
    - The preview needs its own Markdig renderers for footnote references and the footnote list, because Markdig writes plain numbers.
    - It needs project settings, which arrive with file handling.
    - It should be built alongside exports, which display the same numbers.

    To settle before starting: the exact UN-style sequence (described as "starts with multiple asterisks, then uses the other traditional symbols"), and whether the style should apply per document or per export format.
- **Focus management across components:** once focus leaves the find bar (for example, by tabbing past its close button), it isn't clear where it goes. Raised by the engineer after task 8. Address it once the rest of the app is in place, and define focus movement for all components together. Task 9 added two related cases:
  - Dialogs don't yet keep Tab inside the dialog while it's open.
  - The menu bar isn't a Tab stop, following Windows: it's reached with Alt or the mouse. Decide whether it should be.
- **Find in selection shortcut:** VS Code uses Alt + L, which the app keeps free for menus. The menus now use Alt + F, E, I, and V; Alt + L is free, but later menus may want it. Decide when the menus are complete.
- **Clear Formatting inside `markdown` HTML blocks:** the formatting inside such a block isn't cleared, only its tags are removed (see design.md, "Clear formatting"). Fix by having Clear Formatting parse the expanded text, as `LiteralRegions` does, and map the edits back.
- **Menu placeholders:** these are disabled placeholders, and each task wires its own items:
  - in File: New from Template, New View, New Folder (the explorer's file operations task), the export menus, Print, and App Settings;
  - the View button's views and Bookmark.

  Task 10 wired New Note, Open File, Open Recent File, Save, Save As, Save All, Auto Save, and Project Settings. The tabs task wired Close File, the multiple-windows task New Window, and the project explorer task Open Project/Folder, Open Recent Project, and Close Project.
- **Other context menus:** only the editor has its own right-click menu. The preview and the find panel's text boxes still show WebView2's menu, which includes developer items such as Inspect. Decide whether the preview gets its own menu (Copy, Select All), and turn off WebView2's default menu and developer tools in release builds, before the first deployment. The tab, table, and explorer context menus in concept.md will reuse `ContextMenu`.
- **File handling until projects exist (decided in task 10):** notes open in tabs (task 12), but there's no explorer yet. These parts wait for later tasks:
  - **Finding the project, creating the project file, and Open Recent Project** were done in the project explorer task: a note uses the root of the open project it's in, Project Settings is disabled for a note outside every open project (its save-first prompt is gone), saving a note in an open project creates the project file, and Open Recent Project works.
  - **Recovery copies (decided by the engineer after the multiple-windows task):** after a crash, the first window opens on a recovery tab listing every copy, like the new-tab page's recent files, with Restore All, a ✕ per copy that discards it without asking, and the tab closing itself once empty. Closing it with copies left asks "What do you want to do with recovered files?" with Keep for Next Time or Delete Them (✕ cancels), the engineer's wording; closing the window or Exit keeps them silently. A copy of a file already open restores as an untitled note; one restored before its file is opened becomes that file's open note. The engineer accepted that difference as not worth changing. Opening a listed file another way opens the file and keeps the copy, and saving it alerts while the copy has other text (Save or Save As..., once per note); saving a restored copy whose file was saved after the copy alerts the same way, until its first save. Details in design.md ("Opening and saving").
  - **The `created` timestamp** isn't written yet; it comes with the metadata task.
  - **"Show Recent Files" program setting (requested during task 12):** turns the recent files on the new-tab page and in File > Open Recent File on or off. It belongs on the App Settings page.
  - **Program settings page:** File > App Settings (renamed from Settings in task 10) stays a placeholder. Program settings can be changed only by editing `settings.yaml` until it's built.
  - **Program-wide defaults for project settings (requested after task 10):** the user will need to change the defaults that projects inherit, for every project, from inside the app. The layering already supports it: a project setting that isn't set falls back to `settings.yaml`, and the Project Settings page's "Default (…)" labels already show that value. What's missing is the page to edit them, probably as part of App Settings, reusing the Project Settings controls.
- **Web addresses dropped from a browser (added after task 10):** they become `[title](address)` links, or `![alt](address)` web images, instead of links to the browser's temporary file (see design.md, "Web addresses dropped from a browser"). Checked with Edge; Firefox still needs a manual check.
- **Following links (added after task 10):** links can be followed (see design.md, "Following links"). Since task 12, a linked note opens in a new tab.
- **Project data folder (decided in task 11):** project data files other than `project.bdproj` go in a `.bdproj/` folder at the project root, starting with the spellcheck word list. `project.bdproj` stays in the root. Later project files (such as ones from task 24, "Finalize project file structure and decide on file type") should follow this.
- **Absolute links in exports:** a file dropped from another drive than the note's gets an absolute `file:///` link (task 10). Project exports will likely need to handle these separately, probably by asking the user what to do with them.
- **Enforcing .NET coverage:** the .NET test runs report coverage but don't fail below 85%, unlike `npm run coverage`. The engineer declined enforcing it for now (after task 9).
- **Popups and dialogs in small windows (decided after task 10):** everything the app draws is HTML inside one window, so nothing can extend past the window. The engineer chose VS Code's approach over native Windows menus: menus fit the window and scroll when they must (done after task 10, see design.md, "Staying in the window"). The same rule applies as the rest arrive: dialogs scroll inside themselves when the window is too small for them, and suggestion popups (link hints, spellcheck) open above the cursor when there's no room below. Interaction between separate instances of the program (for example, dragging a tab to another window) may run into the same limit and is deferred.
- **Project explorer and Open Project/Folder (decided by the engineer at the start of the project explorer task):**
  - **Two reviewed stages:** first the panel, Open Project/Folder, Close Project, Open Recent Project, the project's settings from its root, the tree with live updates, keyboard navigation, the name search box, and per-project state; then soft-opened tabs and every file operation (create, rename, delete, undo, multi-select, clipboard, dragging, link updating), as its own task in tasks.md.
  - **In this task:** the panel with the project's tree, Open Project/Folder, Close Project, Open Recent Project, and the project's settings from its root; keyboard navigation (Ctrl + Shift + E, arrows, Home/End, Enter, Ctrl + Left/Right); soft-opened tabs; the name search box; and file operations (new file and folder, rename, cut/copy/paste, delete, undo/redo, multi-select). Tags, bookmarks, indexes, folder views, and text scaling wait for their own tasks.
  - **The panel:** View > Project Explorer and Ctrl + Shift + B show or hide it (not Ctrl + B, kept for Bold, as concept.md expects), and its edge drags to resize it; both are remembered. With no project open it holds only an Open Project/Folder link.
  - **One project per window.** Open Project/Folder or a recent project in a window that has a project replaces it, as in VS Code. A project already open in another window isn't opened again: that window comes to the front, and this one is left as it was. Opening or closing a project closes the window's tabs first, asking about unsaved notes (Cancel stops it).
  - **Notes outside every open project** (opened with Open File) use program settings only, ignoring any `project.bdproj` beside them; Project Settings and Add to Project Dictionary are disabled for them. A note in an open project uses the project root's `project.bdproj` and `.bdproj/`.
  - **Reopening a project** later (Open Project/Folder or Open Recent Project) brings back its last tabs, split groups, and expanded folders, kept per project and per user (`projects/<project-id>/state.json` in file-structure.md).
  - **The tree** lists every file, folders first, then files, each A–Z with numbers in order, every extension shown. `.md` and `.txt` files open in the editor; anything else opens in its Windows app, except that a program or script (the extensions links treat as programs) asks "Run a Program?" first, as a link to one does, with Cancel as the default. The visibility rules in file-structure.md still apply, and files and folders whose names start with a dot (such as `.git` and `.bdproj`) are hidden like YAML files, shown only with Show All Files.
  - **Clicking a folder** only selects it (a single click will open its folder view once views exist); a chevron beside it expands or collapses it, so the mouse can do it too.
  - **The name search box** filters the tree by text in the name, case-insensitively, showing matches and the folders leading to them. Fuzzy matching (letters in order anywhere in the name) is possible future work.
  - **New file:** an inline name box in the tree; a name without an extension gets `.md`; then the note opens.
  - **Delete** asks "Move to Recycle Bin?" with "Do not ask again"; Shift + Delete asks as design.md says. Ctrl + Z undoes create, rename, move, paste, and delete to the recycle bin (restoring from the bin); a permanent delete can't be undone.
  - **Renaming or moving a note** asks whether to update other notes' links to it, with "Do not ask again", remembered per project.
  - **Dragging:** items move within the tree (Ctrl copies), and files dropped from Windows Explorer are copied in.
  - **Clipboard:** cut, copy, and paste work with Windows Explorer's clipboard both ways.
  - **Stage 1 was accepted, and its task checked off, by the engineer** (design.md, "Project Explorer"). Chosen while building it, and confirmed in review:
    - The project's state is `projects/<project-id>/state.json`, the same JSON as a window in `session.json`, rather than the `state.yaml` file-structure.md first planned (the engineer kept JSON for both, since the nested layout reads straight back into records). Only notes saved to files are kept in it.
    - `recovery/` stays flat rather than per project, since every copy names its note's full path.
    - The panel's header shows the project's title (or the folder's name), a search button, and a "..." menu holding only Show All Files, as design.md planned. With no matches, the search shows an empty tree, with no message.
    - `.markdown` files open in the editor, along with `.md` and `.txt`.
    - The "Run a Program?" message for the explorer reads "This runs "name" (path). Run it only if you trust where this project came from."
    - A message when a recent project no longer exists, as for a recent file.
  - **From the engineer's review of stage 1:**
    - Say "project", not "folder", except for Open Project/Folder: one project per window (a folder view, to come, is something else). File > Open Folder is now **Open Project/Folder**, Close Folder is **Close Project**, the missing-project message is **Project Not Found**, and code names follow.
    - Recent projects are on the new-tab page, under the recent files (headed Recent Files and Recent Projects), each with a ✕ and with Clear Recent Projects, and Open Project/Folder joins New Note and Open File there.
    - Save As offers Text (.txt), saving the note's text as it is, since `.txt` files open in the editor.
    - Opening and closing a project doesn't change the window's title.
  - **From the engineer's second review of stage 1:**
    - The new-tab page, when at least 720 pixels wide, gives its actions (New Note and the rest) more space around them, at the same text size, and puts Recent Files and Recent Projects side by side below. Narrower, they stack, and each has a chevron to collapse it, expanded on every new-tab page and not remembered. Narrow, the page sits at the top instead of in the middle, so collapsing a list doesn't move the rest.
    - Explorer icons: a gear for project data (`project.bdproj`, YAML files, and anything in `.bdproj/`, such as `dictionary.txt`); a picture for images; a page with lines for notes and text files; a plain page for anything else that opens in Windows. Folders are filled, and the `.bdproj` folder is an outline, so it's more subtle.
  - **Stage 2 (file operations and soft-opened tabs), decided by the engineer at its start:**
    - **Where the commands are:** a right-click menu on rows and on the tree's empty space, and New File and New Folder buttons in the panel header beside search, as well as the keys in concept.md.
    - **Enter** opens the selected file in a normal tab; only a single click soft-opens.
    - **Soft-opened tabs** come back soft (italic, and reused by the next single click) after session restore and when a project is reopened.
    - **A note whose file is gone** (deleted in the explorer or outside the app) stays open with its tab title crossed out. It's unsaved only if it was edited: closing it without edits doesn't ask. The "file is gone" message stays.
    - **Tabs follow tracked renames and moves:** a rename or move in the explorer, or a rename outside the app that the watcher reports as one, moves the open note to the new path instead of treating the file as gone.
    - **Name clashes** on paste, copy-drag, or a drop from Windows Explorer ask each time: Replace, Skip, Keep Both, or Cancel, with "Apply to all" when more items clash.
    - **Link updating**, when the user agrees, changes both directions: other notes' links to the moved note, and the moved note's own relative links. Open notes change in the editor as unsaved edits; closed ones are rewritten on disk.
    - **Undo and redo** are per project, for the session only, shared by whatever window shows the project. Nothing more is needed for a deleted note still open in a tab: saving it recreates the file.
    - **A crossed-out tab after a restart** comes back crossed out, even with no unsaved edits: its text is kept in a recovery copy at exit, so it can still be saved to recreate the file.
    - **Dialogs** (the engineer's choice of the proposed wording):
      - Delete asks "Move "notes.md" to the Recycle Bin?" (or "Move 3 Items to the Recycle Bin?") with "Do not ask again", Move to Recycle Bin, and Cancel.
      - Shift + Delete asks "Permanently Delete "notes.md"?" with "Do not ask again", Delete, and Cancel, Cancel the default (design.md already has the checkbox).
      - A name clash asks ""notes.md" Already Exists" with Replace, Skip, Keep Both, and Cancel. The link prompt asks "Update Links to "notes.md"?" with Update and Don't Update and "Do not ask again", which remembers the choice per project.
    - **The right-click menu** on a file or folder: New File... (Ctrl + N), New Folder...; Cut, Copy, Paste; Rename (F2), Delete, Delete Permanently (Shift + Delete). On empty space: New File..., New Folder..., Paste. Undo and redo are on the keys only, while the tree has focus.
    - **New File and New Folder** put the item in the selected folder (expanding it), beside the selected file, or in the project's top folder when nothing is selected. A new note opens in a normal tab.
    - **The inline name box** (new items and Rename): Enter or clicking elsewhere keeps the name, Esc cancels. A name that can't be used (taken, or with characters Windows forbids) gets a red outline and isn't kept; clicking away then cancels. Rename starts with the name selected up to its extension.
  - **Stage 2 was accepted, and its task checked off, by the engineer** (design.md, "Project Explorer" and "Tabs"). Chosen while building it, and confirmed in review:
    - A single click leaves focus in the explorer, as in VS Code, so the keys keep working in the tree; Enter and double-click move focus to the note.
    - Keep Both is the default button of the name-clash question, since it loses nothing.
    - The "File Not Found" message still says the file "was deleted or moved by another program" when the delete was made in the explorer.
    - Dragging within the tree uses pointer events, like tab dragging, since native drag and drop doesn't complete in the WebView2 host; dragged rows fade and the target is outlined, with no copy following the pointer.
    - Ctrl + A selects every row drawn (expanded folders' contents included); Ctrl + Z and Ctrl + Y in the tree are the explorer's undo and redo, not the note's.
    - Device names (CON, NUL, COM1, and so on) and names ending in a space or dot are refused in the name box, as Windows would refuse or change them.
    - **Changed after review:** the link question is asked after every rename or move, before looking for links, so a user on a slow machine decides whether the project-wide search runs; the wording stays the same, and the README explains the distinction (the engineer's choice).
    - **From the engineer's review of stage 2:**
      - No "File Not Found" message when the file was deleted in the explorer, since the user knows what they did. A file removed by another program still shows it.
      - Dragging shows a label beside the pointer with the item's name, or "3 items", and a + when Ctrl would copy.
      - Esc (while the tree has focus) and clicking the tree's empty space deselect. A cursor stays where the last item was selected, outlined rather than highlighted, while the tree has focus: it's where new files and folders go and where new selections start. Clicking empty space also moves it to the project's top folder, so New File and Paste go there. Space selects the item at the cursor (and soft-opens a file). Ctrl + Up and Down move the cursor without changing the selection, and Ctrl + Space adds the cursor's item to the selection or takes it out.
      - A name clash's Keep Both, and a copy into its own folder, number the name ("notes (2).md") instead of adding " - Copy", since it may be a different file with the same name.
      - Tabs whose notes have the same title, anywhere in the window, show what tells them apart in subtler text after the title: the part of their folders that differs (just the differing folder names when the paths are long), or the file name when they're in the same folder.
      - System files (the project file, YAML files, and anything in `.bdproj/`) aren't soft-opened: a single click only selects them. Double-click or Enter opens the screen that changes them (the project file opens Project Settings); a text file with no screen of its own opens for plain text editing.
      - Plain text editing is a plain mode of the editor, without Markdown coloring, preview, formatting, or spellcheck, for those files and for `.txt` files.
      - **Edit As Plain Text** (added by the engineer after the review): system files that open a screen of their own (the project file) have it at the top of their right-click menu, opening the file as plain text.
      - **Tab strip scrolling** (added by the engineer after the review): tabs that don't fit were squeezed by the strip's scroll bar. Tabs keep their full size, and the scroll bar shows only while the strip is hovered, covering the bottom of the tabs.
      - **Built after that review**, all with tests, and checked in the app once the engineer stopped their own session. Project Settings now holds its own document for the project's file, so it can open from the explorer and stays open when the project's notes close.
      - For the links task: broken links get a highlight, perhaps a yellow squiggly underline like spelling's but in another color. VS Code's Markdown link checking marks broken links with yellow warning squiggles; Obsidian dims unresolved links instead. Built in the link hint text task, with the yellow underline.
    - Updating links skips notes that aren't valid UTF-8, and folders whose names start with a dot (such as `.git`), as the tree hides them.
- **Link hint text (decided by the engineer at the start of the task; accepted, and its task checked off, by the engineer):** see design.md, "Link suggestions" and "Broken links".
  - Typing `[` lists notes by title, with their path in muted text, filtered fuzzily; Enter or Tab writes `[Title](relative/path.md)`.
  - Sections: `#` after a note's name (`[Meeting Notes#`) lists that note's headings, `[#` the note's own, and `](path.md#` the linked note's.
  - Notes only (`.md` and `.markdown`), not other files, which can still be linked by typing a path or dropping them.
  - Outside an open project, suggestions come from the note's own folder and its subfolders.
  - Broken links are built in this task, with a yellow wavy underline: links to missing files or folders, and to missing headings. Web links aren't checked.
  - `@codemirror/autocomplete` is a direct dependency, at the version `lang-markdown` already installed (6.20.4), so nothing new was downloaded.
  - Chosen while building it, and confirmed in review: the note is in a project if any window has that project open; headings list in note order; the whole link is underlined, or the address in a reference definition; an untitled note is offered only its own headings; `Editor:BrokenLinkCheckDelayMilliseconds` (1 second) sets the check's delay, and the check also runs when the editor gets focus.
- **Restoring windows to their virtual desktops (with tabs and New Window):** Windows doesn't put a reopened window back on its virtual desktop; each program has to, which is why Notepad gathers its windows on one desktop after a restart while Edge and Chrome don't. Built in the session-restore task, which the engineer accepted after checking it with several virtual desktops and a Windows restart (design.md, "Session restore"). Planned:
  - Register with `RegisterApplicationRestart`, so Windows relaunches the app after a restart for users with "Automatically save my restartable apps" turned on.
  - Session restore: remember the open windows and their tabs, and reopen them at launch. The engineer made it its own task, after the multiple-windows task, along with the rest of this section.
  - **"Reopen files on start" program setting (requested after task 10):** when on, whatever was open when Bugadillo last closed reopens at launch. It's the user-facing switch for session restore and belongs on the App Settings page.
  - **File > Exit closes every window (requested after task 10)**, so the whole session can reopen. Built in the multiple-windows task (design.md, "Windows"): the window services are per window, and Exit asks once about every window's unsaved notes before quitting.
  - **Decided by the engineer at the start of the session-restore task:**
    - "Reopen files on start" is on by default, and is changed only in `settings.yaml` until the App Settings page exists (no menu item).
    - Closing a window with its ✕ drops it from the session, unless it's the last window; closing the last window or Exit keeps the session as it was.
    - Exit and closing the last window still ask about unsaved notes, as now. Saved files reopen; untitled notes and changes the user chose not to save don't come back.
    - When Windows restarts or shuts down, the app closes without asking, keeps its recovery copies, and the next launch reopens the session.
    - Everything comes back: window position, size, and maximized state; split groups and their sizes; each tab's note, pin, cursor, scroll, and edit or preview mode; the active tab of each group. A window whose screen is gone opens on the main screen.
    - A note that no longer exists is skipped, and one message, "Some Files Couldn't Be Reopened", lists the paths, with OK.
    - After a crash or a Windows restart, a tab whose note has a recovery copy from that session comes back with its unsaved changes in place (untitled notes too), and that copy leaves the recovery list. The recovery tab lists only the remaining copies, in the first window, at the end of its active group, and active.
    - Restart registration relaunches the app after a Windows restart only, not after a crash or hang.
  - **Chosen while building it, for the engineer to confirm:**
    - Reopening notes doesn't change the recent files.
    - An untitled note with no recovery copy (nothing unsaved) isn't reopened after a crash.
    - When Windows ends the session, the cursor and scroll positions saved are the ones last read, up to 30 seconds old (`Session:CaptureIntervalSeconds`), since the app may be stopped before the editors could answer.
    - A window off every screen opens at the top left of the main screen, keeping its size unless that doesn't fit.
    - The session is `session.json`, app-wide, until projects can be opened.
    - "Some Files Couldn't Be Reopened" shows after the recovery tab is added, so the tab is already behind it.
    - While a dialog is open, nothing else can take focus (found in the app check, where a restored editor took the keyboard from that message).
  - Save each window's virtual desktop with its session (`IVirtualDesktopManager.GetWindowDesktopId`) and move the window back when it reopens (`MoveWindowToDesktop`). A desktop that no longer exists leaves the window on the current one.
  - All three are calls from the MAUI host, which already has each window's handle; the web view isn't involved. See [IVirtualDesktopManager](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ivirtualdesktopmanager) and [RegisterApplicationRestart](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-registerapplicationrestart).
- **Tab and Shift + Tab (decided by the engineer during the link hint text task, to build later):** today `keymap.js` binds Tab to CodeMirror's `indentMore`, which indents the whole line wherever the cursor is.
  - **Tab with a selection** indents the selected lines.
  - **Tab with no selection** inserts a tab or the set number of spaces at the cursor, and doesn't indent the line. At the start of a line this indents it anyway, as plain insertion, not as a separate behavior.
  - **Shift + Tab with a selection** outdents the selected lines. **With no selection**, it outdents the line only when the cursor is at the line's start, not counting leading whitespace (that is, within or right after the indentation); otherwise it does nothing.
  - **A new setting** chooses tabs or a number of spaces, defaulting to 4 spaces. It can be set in program settings (`settings.yaml`) and project settings (`project.bdproj`), not in a note's front matter.
- **Keep tables sorted:** an option to keep a Markdown table sorted automatically as rows are added. It would need the sort to be stored in the note's `tables` front matter, which currently stores only filters.

## Test Debt

- **Test runs were partly blocked by Windows Smart App Control.** At different times it blocked coverlet's instrumented `Bugadillo.Core.dll`, newly built test DLLs, a third-party library in the test output (`AngleSharp.Css.dll`), and finally the app's own `Bugadillo.App.dll`. It judges each new unsigned build file separately, so the blocks came and went. After the task 8 follow-ups, the engineer reluctantly turned Smart App Control off on the development machine, because the alternatives (a paid signing certificate or a separate virtual machine) weren't worth it at this stage. Self-signed certificates were ruled out, since Smart App Control doesn't accept them. See the README's Running Locally section. The last full run had all 260 tests passing, with 99.7% line and 98.0% branch coverage. If a test fails to load again, check the CodeIntegrity event log first.

## Performance Checks

Revisit these once real projects exist. Target project sizes are unknown, so limits will be set from observed problems.

- **Baseline:** passed in the scaffolding task (see [docs/design.md](docs/design.md#performance-baseline)). Re-measure memory and startup as features are added. Try publish trimming to reduce install size.

- Speed of link suggestions in large projects. Suggestions are offered only while a link is being typed; automatically detecting links in any text was rejected, and this is the case to measure if it is ever reconsidered. Opening the list reads every note in the project for its title (link hint text task); if that's slow, cache titles by file time and size.
