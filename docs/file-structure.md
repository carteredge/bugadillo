# Project File Structure

**Status: planned.** This document plans the files the program reads and writes: inside a user's notes project, and in the user's application data directory. It will be finalized in the "Finalize project file structure" task. Decisions it builds on are in [design.md](design.md).

## Principles

- **Plain files first.** Everything a user writes is Markdown, YAML, or CSS that other tools can read and edit.
- **Settings in the project root, per-folder state next to its content.** Project-wide settings live in the project file. Per-folder and per-tag state lives in view files next to the content it describes.
- **YAML files are managed by the program.** Users change them through views and menus, not by hand, so they are hidden by default (see [Visibility](#visibility)).
- **Nothing security-related in the project.** Trust decisions live in the user's application data directory, where a shared project can't change them.
- **Every YAML file has a `version` field,** so the format can change later with an automatic migration.
- **Unknown keys are kept.** When the program rewrites a YAML file, keys it doesn't recognize are preserved, so a file written by a newer version isn't damaged by an older one.
- **UTF-8 everywhere.** New files use the configured line ending (LF by default).

## Layout of a Project

```
my-project/
├── project.bdproj            Project settings (YAML)
├── .bdproj/                  The project's other data files
│   └── dictionary.txt        Words added with Add to Project Dictionary, one per line
├── bookmarks.yaml            Bookmarks and kept dog-ears (unless stored per user)
├── index.md                  Content for the project root's view (optional)
├── index.yaml                View settings for the project root (optional)
├── project.css               Project-wide styles (optional; or styles/project.css)
├── styles.css                Styles for the root folder and its subfolders (optional; or styles/styles.css)
├── styles/
│   ├── project.css           Alternative location for project-wide styles
│   ├── styles.css            Alternative location for the root folder's styles
│   └── export.css            Styles applied only to exports
├── tags/
│   ├── worldbuilding.md      Content for the #worldbuilding tag view (optional)
│   └── worldbuilding.yaml    View settings for the #worldbuilding tag (optional)
├── media/                    Media folder, if set to project-wide (name configurable)
├── templates/                Suggested location for templates (not required)
│   └── character.tmpl.md
└── characters/
    ├── index.md              Content for this folder's view (or characters.md)
    ├── index.yaml            View settings for this folder (or characters.yaml)
    ├── styles.css            Styles for this folder (optional)
    ├── map.png               An image: shown in this folder's view
    ├── media/                Media folder, if set to per-folder: hidden from this folder's view
    ├── aria.md               A templated note
    └── borin.md
```

### Visibility

| Item | Explorer tree | Folder views |
|---|---|---|
| Notes (`*.md`) | Shown | Shown |
| Images directly in a folder | Shown | Shown |
| Media folder (configurable name, default `media`) | Shown | Hidden. Expected to contain only images, but this isn't enforced. |
| `styles/` folders and stylesheets | Shown | Hidden |
| Templates (`*.tmpl.md`) | Shown | Hidden. Listed in "New from Template...". |
| Folder content files (`index.md` / `<folder>.md`) | Shown | Shown as the view's header, not as an item |
| `tags/` | Hidden: tags have their own section in the explorer | Not applicable |
| YAML files (the project file, `bookmarks.yaml`, view files) | Hidden | Hidden |

**Show All Files** is a toggle in the View menu and in the explorer's "..." menu. When it's on, the explorer tree also shows `tags/` and the YAML files.

### Special files

| Name | Where | Role |
|---|---|---|
| `project.bdproj` | Root only | Project settings |
| `.bdproj/` | Root only | The project's data files other than its settings (decided by the engineer in task 11). `project.bdproj` stays in the root so it can be double-clicked. |
| `.bdproj/dictionary.txt` | Root only | The project's added spellcheck words: UTF-8, one word per line, edited by hand to remove words |
| `bookmarks.yaml` | Root only | Bookmarks and kept dog-ears |
| `index.md` / `<folder>.md` | Any folder | The folder view's header content. `index.md` wins if both exist. |
| `index.yaml` / `<folder>.yaml` | Any folder | The folder's view settings. `index.yaml` wins if both exist. |
| `styles.css` / `styles/styles.css` | Any folder | Folder styles. `styles.css` wins, and the footer shows a warning. |
| `project.css` / `styles/project.css` | Root only | Project-wide styles. The name is configurable. |
| `styles/export.css` | Root only | Export-only styles |
| `tags/<tag>.md`, `tags/<tag>.yaml` | Root only | Tag view content and settings |
| `*.tmpl.md` | Anywhere | Templates, found by extension |

A YAML file whose name doesn't match one of these is an ordinary file. It is hidden like other YAML files, and otherwise ignored.

## Project File

The project file is `project.bdproj` in the project root. Its content is YAML. It has its own extension so that Windows can open the whole project in Bugadillo when the file is double-clicked.

```yaml
version: 1
title: My Project                    # Display name. Defaults to the folder name.

views:
  defaultFolderView: list            # list | cards | table | board
  defaultTagView: list

tags:
  underscoresAsSpaces: true          # #magic_items displays as "magic items" in the preview

styles:
  applyToSubfolders: true            # Folder styles also apply to subfolders
  projectStylesheet: project.css     # Name of the project-wide stylesheet

media:
  folder: media                      # Name of the media folder
  scope: project                     # project: one folder at the root | folder: one in each folder

bookmarks:
  location: project                  # project: bookmarks.yaml in the project | user: application data

dogEars:
  keepOnClose: false                 # Project override of the program setting

notes:
  lowestTitleHeadingLevel: 6         # 1-6: a note's title is its first heading at this level or higher, otherwise its file name

saving:                              # Project overrides of program settings. Omit a key to use the program value.
  autoSave: true
  delayMilliseconds: 1000            # Pause in typing before Auto Save saves or a recovery copy is written
  maximumIntervalSeconds: 60         # Save even during uninterrupted typing after this long
  saveOnFocusLoss: true              # With Auto Save, save when the window loses focus
  saveOnTabSwitch: true              # With Auto Save, save a note when another tab becomes active
  recoveryCopies: true
  lineEnding: lf                     # lf | crlf

footnotes:
  onDelete: comment                  # comment | delete | nothing (see the README)

clearFormatting:
  tableCellSeparator: space          # space | aligned | tab: how Clear Formatting separates a table's cells (see the README)

spellcheck:                          # See the README. A note's own "spellcheck: true|false" front matter wins over enabled.
  enabled: true
  language: en-US                    # Only en-US is bundled
  skipWordsWithDigits: true
  skipAllCaps: false
  skipComments: false
  skipFrontMatter: false
  skipAddresses: false               # Web, www., and email addresses written as plain text

preview:
  keepFootnotesBeforePageBreaks: true  # Only used when exports.footnotePlacement is page (see the README)

exports:
  footnotePlacement: page            # page | end: for paged formats (Word, PDF), footnotes at the bottom of their page or at the end of the document
  restartFootnoteNumbering: false    # For paged formats, restart footnote numbers at 1 on each page (see the README)
```

- Every key is optional. A missing key uses the program setting or the built-in default.
- **When it's created:** opening a project writes nothing to its folder. The project file is created with `version: 1` the first time a note in the open project is saved, or a project setting is changed from its default, if there's none.

## Bookmarks

`bookmarks.yaml` in the project root holds bookmarks, and dog-ears if they're kept on close:

```yaml
version: 1
bookmarks:
  - characters/aria.md
  - locations/harbor.md
dogEars:
  - characters/borin.md
```

- It is a separate file so that it can sync with the project across cloud drives, while a team using version control can ignore it (see the sample `.gitignore` in the [README](../README.md)).
- With `bookmarks.location: user`, the same content is stored per user in application data instead (see [User Application Data](#user-application-data)).
- Paths are project-relative, and are updated when files are renamed or moved.
- The context menu of the explorer's bookmarks section has **Import Bookmarks** and, when bookmarks are stored per user, **Export Bookmarks**. When they're stored in the project, `bookmarks.yaml` can simply be copied, so Export is hidden. Both use this file format. Import asks whether to replace the current bookmarks or add to them.

## Notes

A note is a `.md` file with optional front matter:

```markdown
---
created: 2026-11-30T14:05:00-05:00
---
# Aria Vance

Text of the note. #worldbuilding #npc
```

| Front matter key | Meaning |
|---|---|
| `created` | Creation timestamp (ISO 8601 with offset) |
| `template` | Relative path to the note's template. Only templated notes have it. |
| `tables` | Filter state for tables in the note (see below) |
| `spellcheck` | `true` or `false`: the note's own spellcheck setting, written by View > Spellcheck. It wins over the project and program settings. |
| Any other key | A template property value |

### The `created` timestamp

- A note the program creates gets `created` immediately.
- A note created elsewhere gets `created` the first time it is saved in the program, never just because it was opened. The value is the earlier of the file's creation time and its last-modified time, as reported by the file system. Copying a file on Windows resets its creation time but keeps its modified time, so the earlier of the two is the best available estimate. If the storage doesn't report either time, the time of the save is used.
- Once written, `created` is never changed by the program.

### Table state

A table in a note is identified by, in order:

1. a name comment immediately before it: `<!-- table: inventory -->`
2. a heading of any level immediately before it, with only whitespace between the heading and the table. This only applies if no other table in the note uses the same heading.
3. otherwise, a name comment that the program adds the first time the table's state is saved

```yaml
tables:
  inventory:
    filters:
      - column: Cost
        type: lessThan
        value: 100
```

Only filters are stored. Sorting rewrites the Markdown, so there is no sort state to keep. An automatic "keep sorted" option is deferred (see [plan.md](../plan.md)); it would add a stored sort.

## Templates

A template is a `*.tmpl.md` file. Its front matter declares the properties. Its body is the layout: placeholders mixed with fixed text, such as a form header, field descriptions, or tags.

```markdown
---
version: 1
properties:
  - name: name
  - name: class
  - name: level
---
# {{name}}

Character sheet #npc

**Class:** {{class}}
**Level:** {{level}}
```

A note made from it:

```markdown
---
created: 2026-11-30T14:05:00-05:00
template: ../templates/character.tmpl.md
name: Aria Vance
class: Ranger #archer
level: 4
---
```

- The preview and exports render the template body with the note's values filled in.
- The title is the first property used in a heading at or above `notes.lowestTitleHeadingLevel` (`name` here), the same rule as other notes.
- **Tags** come from both the template's fixed text (`#npc`, which applies to every note made from it) and the note's property values (`#archer`).
- Properties become table columns in the table view.
- Placeholders use `{{property}}`, a common convention that is unlikely in normal Markdown.
- The template design is provisional. Data types, dropdowns, and list fields will be added to `properties` later, and details may change when templates are built.

## View Files

```yaml
version: 1
activeView: cards

list:
  sort: { by: title, direction: ascending }
  filters: []

cards:
  size: 2.5x3.5
  orientation: portrait
  sort: { by: modified, direction: descending }
  filters: []

table:
  columns: [title, class, level]
  sort: { by: level, direction: descending }
  filters:
    - { column: class, type: exact, value: Ranger }

board:
  positions:
    aria.md: { x: 120, y: 80 }
    borin.md: { x: 340, y: 60 }
  outsideLabels:
    ../locations/harbor.md: { edge: right, offset: 200 }
```

- Each view type has its own section, so changing one can't affect another.
- A section is written only after the user changes that view. A folder that has only been looked at gets no view file.
- Paths in `positions` are relative to the folder. They are updated when files are renamed or moved, the same way links are.
- Sort keys: `title`, `filename`, `created`, `modified`, or any template property. Filter types use the names from the table filter dialog (`contains`, `notContains`, `exact`, `greaterThan`, `greaterThanOrEqual`, `lessThan`, `lessThanOrEqual`).

## User Application Data

These are stored in `%LOCALAPPDATA%\Carter Edge\com.carteredge.bugadillo\Data\` on Windows, never in the project:

```
Data/
├── settings.yaml          Program settings (Auto Save, line endings, zoom, keep dog-ears, ...)
├── state.yaml             Recent files and folders, window layout, "do not ask again" answers
├── session.json           The open windows and their tabs, for reopening at launch
├── dictionary.txt         Words added with Add to Dictionary, for every note (UTF-8, one per line)
├── trust.yaml             Files and projects trusted to run scripts
├── projects/
│   └── <project-id>/
│       ├── state.json     Per-user state for the project: its window's tabs and expanded folders
│       └── bookmarks.yaml Bookmarks and dog-ears, when the project uses bookmarks.location: user
├── recovery/
│   └── <project-id>/      Recovery copies, mirroring project-relative paths
└── logs/                  Log files
```

- `<project-id>` is a hash of the project's full path. That gives each project a stable folder without writing an ID into the project.
- **`projects/<project-id>/state.json`** is how a project's window was left when it was last open: the same JSON as one window of `session.json`, without the window's place on the desktop or unsaved notes. Opening the project again reads it. It's JSON, like `session.json`, rather than the YAML this plan first named. Unkept dog-ears will join it with the bookmarks task.
- **`recovery/` is still flat**, though projects can now be opened: every copy names its note's full path and has its own ID, so per-project folders aren't needed yet. Each copy is `<id>.md`, with `<id>.yaml` beside it giving the note's `path` (empty for an untitled note), when it was `saved`, and `unedited: true` for the copy of a note whose file is gone but which has no unsaved edits (kept only so its crossed-out tab comes back; an unclaimed one is deleted at the next launch). `<id>` is a random ID made each time a note is opened or created, so two copies of one file can be kept side by side (copies from before the recovery tab named a saved note's copy by a hash of its path, and an untitled one's `untitled-` and a random ID; they're still read).
- **`settings.yaml`** uses the same keys as the settings on the Project Settings page (such as `saving` and `notes.lowestTitleHeadingLevel`), plus `editor.wordWrap`, `zoom.percent`, and `startup.reopenFiles` ("Reopen files on start", `true` or `false`). File > App Settings will edit it; until then it's edited by hand, except for Auto Save, Word Wrap, and zoom, which the app writes when they change.
- **`state.yaml`** holds `recentFiles`, `recentProjects`, `window.statusBar`, `window.explorer` (whether the project explorer is shown), `window.explorerWidth` (its width in pixels; 0 is the default), `explorer.showAllFiles`, the remembered line-ending answers `doNotAsk.lineEndings` (`convert` or `keep`) and `doNotAsk.mixedLineEndings` (`lf`, `crlf`, or `default`), `doNotAsk.moveToRecycleBin` and `doNotAsk.deletePermanently` (`true` once the explorer's delete stops asking), and `doNotAsk.updateLinks.<project-id>` (`update` or `leave`, the remembered answer to updating links in that project).
- **`session.json`** is written by the app while it runs and when it closes (see design.md, "Session restore"). Each window has its `layout` (a tree of `split` and `group` parts, each group with its `tabs` and `activeTab`), its `activeGroup`, its `frame` (physical pixels, with `isMaximized`), and its `desktopId`. A window with a project open also has its `project` (the project folder's path) and `expandedFolders` (relative to it). A note tab has its `path`, its `placement`, whether it `isPinned` and `isSoft` (soft-opened from the explorer), and, while the app runs, the `recoveryId` of its unsaved changes' copy; a crossed-out note (its file gone) keeps its `recoveryId` after the app closes too. A Project Settings tab has the `path` of its project's file (older sessions gave the path of the note it was opened from; either reopens it while the project is open). Deleting it only means nothing reopens at the next launch.
- The app rewrites these files in LF, keeping keys it doesn't know. A file it can't parse is ignored, with a warning in the log, and isn't written over.
- Program settings (`settings.yaml`) are kept separate from changing state (`state.yaml`), so a user can back up or copy their settings without their recent-files list.
- `trust.yaml` is separate so it's easy to review or clear. Trust is keyed by full path.
