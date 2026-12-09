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
- **Select All Tabs:** add when tab grouping is added.
- **Tab grouping.**
- **Timeline view:** add when properties have data types, so that it can use a chosen date property.
- **Property data types, dropdowns, and list fields for templates.**
- **Free text in templated notes:** templated notes currently hold only properties.
- **Encoding and save options:** add file saving options and a default encoding to project settings. Everything is UTF-8 for now.
- **Additional spellcheck languages:** only US English is needed now.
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
- **Menu placeholders:** the File menu (file handling task), the export menus and Print (exports task), Settings (program settings), the View button's views (view tasks), and Bookmark (bookmarks task) are disabled placeholders. Each task wires its own items; the File menu items with shortcuts (Ctrl + S and so on) get them in the shortcut registry then.
- **Other context menus:** only the editor has its own right-click menu. The preview and the find panel's text boxes still show WebView2's menu, which includes developer items such as Inspect. Decide whether the preview gets its own menu (Copy, Select All), and turn off WebView2's default menu and developer tools in release builds, before the first deployment. The tab, table, and explorer context menus in concept.md will reuse `ContextMenu`.
- **Enforcing .NET coverage:** the .NET test runs report coverage but don't fail below 85%, unlike `npm run coverage`. The engineer declined enforcing it for now (after task 9).
- **Keep tables sorted:** an option to keep a Markdown table sorted automatically as rows are added. It would need the sort to be stored in the note's `tables` front matter, which currently stores only filters.

## Test Debt

- **Test runs were partly blocked by Windows Smart App Control.** At different times it blocked coverlet's instrumented `Bugadillo.Core.dll`, newly built test DLLs, a third-party library in the test output (`AngleSharp.Css.dll`), and finally the app's own `Bugadillo.App.dll`. It judges each new unsigned build file separately, so the blocks came and went. After the task 8 follow-ups, the engineer reluctantly turned Smart App Control off on the development machine, because the alternatives (a paid signing certificate or a separate virtual machine) weren't worth it at this stage. Self-signed certificates were ruled out, since Smart App Control doesn't accept them. See the README's Running Locally section. The last full run had all 260 tests passing, with 99.7% line and 98.0% branch coverage. If a test fails to load again, check the CodeIntegrity event log first.

## Performance Checks

Revisit these once real projects exist. Target project sizes are unknown, so limits will be set from observed problems.

- **Baseline:** passed in the scaffolding task (see [docs/design.md](docs/design.md#performance-baseline)). Re-measure memory and startup as features are added. Try publish trimming to reduce install size.

- Speed of link suggestions in large projects. Suggestions are offered only while a link is being typed; automatically detecting links in any text was rejected, and this is the case to measure if it is ever reconsidered.
