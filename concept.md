I want to create a lightweight but feature-rich program for taking notes and organizing ideas. The motivation for this program comes from a lot of sources:
- A sticky-note program (whose name I have forgotten) that I used on a school Linux machine which had convenient, auto-linking keywords.
- Wanting to be able to use a spreadsheet-like, grid/table-based interface without all the bloat of spreadsheet programs. (I'm not trying to replace spreadsheet programs. They're very useful and I rely on them often. However, sometimes I just want to be able to put things in a table format quickly and without all the unnecessary clutter.)
- A desire to convert notes into lots of different forms and views, e.g. notes, table entries, cards, wikis, etc.
- More flexibility and modularity than OneNote, which has very limited levels of organization and favors choices for visual-richness over functionality, e.g. the ability to drop images, lists, etc. anywhere on the page. This, like spreadsheets, has its uses, but is not our use-case here.
- Functionality missing from other text editors, like quick alphabetization.

To begin, we need to decide what tech stack we want to use. I prefer C# but am comfortable with python or JS if there is an argument for one of those.

Our goals are:
- Keeping the project lightweight, both for performance and UX. We want more features than, e.g., Notepad, but want to keep the interface clean and the program responsive. VS Code (with minimal extension) is a good example of this. However, VS Code obfuscated many of its options and settings, relying on user expertise over transparent UX, so we want to avoid this extreme.
- Flexibility and adaptability. We want the ability to add features without cluttering the codebase or creating performance issues.
- The program should be file and directory driven. Instead of a single file containing all of the notes like a OneNote notebook, notes should be Markdown files with a user-defined directory structure. We should aim to keep at most one file for overall project settings and metadata in the project's root directory. If we add features later that complicate this (e.g. search indexing), we can visit creating a hidden project directory.
- We will eventually want to integrate a back-end for cloud storage and remote access which will itself be a precursor to creating a web app version of this program. If this lends itself to a particular tech stack so that we can generate a desktop and web app from a shared code base, that should be a consideration.



Being a notes app, the note(s) should be the bulk of the UI. A collapsible panel will exist on the left to contain things like a project file navigator and search all files functionality. The window header will contain a toolbar. At the top of the main part of the window, there will be tabs for different open files/views and a header atop the file that will display breadcrumbs (defined further in a future task). The footer with some useful information be kept at the bottom.



# Text Editor

The text editor should be clean. It should allow Markdown syntax, but for now we will assume that users know how to write Markdown and not provide unnecessary controls for things like bold/italics and bulleted lists. Instead, there should be a button in the header to switch between preview and edit modes. We will likely add common keyboard shortcuts later, e.g. Ctrl + B to add bold formatting, but at this point the user will handle such formatting.

## Keyboard shortcuts

The text editor does, however, need to allow other common shortcuts besides formatting:
- Home and End should go to the beginning or ends of lines, respectively. Where the beginning of a line is ambiguous, as in with indentation, Home should go to the indented beginning if not there and the absolute beginning of the line if already at the indented beginning.
- Ctrl + Home or Ctrl + End should go to the beginning or end of the document.
- Ctrl + Left Key and Ctrl + Right Key should navigate by whole word.
- Holding down Shift and navigating with the keyboard or clicking with the mouse should select text between wherever the cursor started and where it currently is.
- Ctrl + X, Ctrl + C, and Ctrl + V should cut, copy, and paste, respectively.
- Ctrl + Backspace and Ctrl + Delete should remove entire words.
- Ctrl + Z should undo, and both Ctrl + Y and Ctrl + Shift + Z should redo.
- Ctrl + T and Ctrl + N should open a new tab. This will have two options for now: New File and New View. In some contexts, creating a new file or view may have some boilerplate, like when adding a note that's part of a table.
- Ctrl + Shift + N should open a new window. By default, no project should be loaded in the new window.
- Ctrl + Shift + E should focus the project explorer panel.
- Alt should access the top toolbar and highlight the letter shortcuts for the parts of the toolbar, e.g. `F` for the `File` menu. Pressing Alt + a letter for a shortcut (e.g. Alt + F) should access that shortcut directly.
- Ctrl + W or Ctrl+F4 should close a tab.
- Ctrl + Shift + T should reopen the last closed tab.
- Ctrl + A should select all text.
- Ctrl + S should save the current file.
- Ctrl + Shift + S should save all open files.
- Ctrl + / should wrap a section in a comment (`<!-- ... -->`) or, if the section is already commented, uncomment it. The section will either be the selected text, if nothing is selected, or the line the cursor is currently on.
- Ctrl + F should open a find dialog in the top of the view or editor that can be expanded to a find/replace dialog. Ctrl + H should open the  find/replace version of the dialog directly.
- Ctrl + Shift + F should open the project-wide find panel, and Ctrl + Shift + H should open the project-wide find/replace version of the same panel.
- Ctrl + Plus and Ctrl + Minus should zoom in and out, respectively. Ctrl + 0 should reset the view to 100%.
- Alt + Up Key or Alt + Down Key should move a section as a block up and down. The section will either be the selected text, if nothing is selected, or the line the cursor is currently on.

The text editor should have spellcheck. We should find an open, free version of a spellcheck library. We will need to be able to support multiple languages, but only need an American English dictionary for now. We should consider the availability of other languages when selecting a dictionary, however, although it will not be the most important factor.


## Bread Crumbs

At the top of the text editor should be a list of breadcrumbs. The breadcrumbs will be a trail of folders to get to the file. When the breadcrumb is clicked, it will open the default view of that folder, which is a list at preset. If the folder has a file with the same name as it within it or has an index.md file, that file will be displayed above the folder view, allowing for, e.g., a summary of what is in the folder.

The default folder view for the project can be set in project settings.


## Tags

A file can be given tags. We will use the pound sign for these tags. To differentiate between Markdown headers and these tags, the `#` denotes a header if both at the beginning of a line and followed by a space. Tags will always be a single `#` followed by a word with no space. A project setting will allow underscores in tags to be displayed as spaces in the file preview, allowing for clean, multi-word tags.

Clicking on a tag will give a view of all files with that tag, which will have the same view types as folders, but will have its own default view setting for projects.

These tags and links (discussed below) will allow for other views of how files relate to each other (also discussed below).


## Templates and Properties

A template file can be created that can be used to quickly generate other files. For example, a character sheet with spaces for name, class, and stats could generate a file. To keep the file lightweight, the template will be contained in another file, and the properties in the template with their fields will be listed as `property: value` in the file. So that both the templates and files can still be read by anything that can read Markdown files, it will use files that end in `.tmp.md`. When exporting files using templates, they will export the filled-out template. The properties of the templates can be used to generate columns for viewing files as a table.

We will need to add other features to the templates later, like data types, dropdowns, and fields that can have lists of values.


## Links

Links can be used in files like in any Markdown. However, we want the program to suggest the titles (top level header, if existent) or file names of other files, or sections in documents, with the ability to press `Enter` or `Tab` to insert the full link of the suggestion with the title as the text and the relative path to the file.

We will need to be able to export the whole project with working links as a site. Additionally, we want views to be able to explore how files are linked together, similarly to how we can visualize tags.


## Table of Contents

A user should be able to generate a Table of Contents from the Insert menu or right clicking in a file. This should bring up a dialog that asks for the lowest heading level the table of contents should include. When selected and confirmed, the program insert a list of headings as links. When exporting to a Word doc, page number should be added.


## Index

A project should have two index options: The first should be an index of files, listed alphabetically by title (when it exists, or filename otherwise). The second should be an index of tags, also listed alphabetically. The files and tags should be clickable to link to their respective file or views. Indexes should be accessible as items below all the other items in the project explorer.


## Exports

A file, folder, or project should be exportable in various forms:
- HTML
- PDF
- DOCX

When exporting a project, the user should be given the options to include or exclude the following features:
- Breadcrumbs
- Folder views
- Indexes
- Tables of Contents

Exporting a folder of exclusively templated files should be exportable as a CSV or XSLX file. In any case, a folder can be exported to the same filetypes as a file, outputting the generated folder view.

When exporting HTML, we should have an option to add a basic stylesheet if none has been defined for the project. This should allow the user at the least to define fonts, colors, body width, and margins. These setting should be saved in `/styles/export.css`.

When exporting the project as a Word doc, the user should have the option to export a single Word doc. In that case, folder view pages should act as tables of contents with page numbers as well as links to the files in the folder. The user should have the option, though, of whether they want to generate a Table of Contents at the beginning with everything, or if they want them scattered throughout with the generated folder views. If the user wants the Table of Contents at the beginning, and the folder does not have a defined view, the folder page should just be its name or title and nothing else.


## Image support

Files should be able to use images, as in dropdown. Moreover, a user should be able to drag an image into the program to add it. The project settings should allow the user to define an images subdirectory and whether that subdirectory path will be for the whole project or if each folder will have its own images subdirectory.


## Bookmarks / Dog-ears

A user should be able to bookmark files for quick access. These files should appear in a collapsible part of the project explorer above the rest of the project structure. (They should also appear in their actual path locations as normal.) Additionally, a small triangle should appear in the upper right corner of the editor when hovered over with the mouse. (A feint line should be visible in the corner otherwise.) When clicked, this will dog-ear the page. Dog-ears are exactly like bookmarks, except they will be cleared when the program is closed. A `Clear all dog-ears` context menu option should also be accessible by right clicking the dog-ear section in the project explorer or any file within that section. Both a user setting and project setting should exist to not clear dog-ears when the program closes. Additionally, the context menu of the dog-ear section should have an `Open all dog-eared files` option.


## Atypical Markdown Syntax

The program should support atypical markdown syntax, namely:

- Footnotes
- Task lists
- Highlighted text
- Subscript
- Superscript

When typing a footnote, the footnote should be auto-inserted and the editor cursor placed within the footnote. `Esc` should return the cursor to the main body of the text at the position just following the footnote.

I would also like a simpler way to add a page break than a div with a style property. I would like this to be three backslashes:

`\\\`


## Styles

A user should be able to define styles. For now, I want to support css files, but may expand to something more layperson friendly in the future. These can be defined in either `/styles.css` or `/styles/styles.css`. Additionally, these will by default take effect in the directory they are placed in as well as all subdirectories, but the project settings needs the option to toggle that off, thus only applying to the immediate directory the style definitions are in. As such, the project will support either `project.css` or `/styles/project.css` in the root directory that will apply to the entire project even if the option to apply to subdirectories is off. The user can also have a project setting to define a different file for this, e.g. if a user prefers the name `global.css`.

We should also support `<style>` sections in files. Files defining views for things like folders should apply to the whole view, not just the contents of that file. Additionally, the file preview should support basic styling, e.g. heights, widths, flex displays, colors, margins, padding, alignment, fonts, borders etc., but does not need to include anything like animations or calculations unless we can piggyback on an existing browser-like document renderer for our previews.



# Header Toolbars

There will be left-justified menus and center-justified buttons. Menu items that have keyboard shortcuts should display those shortcuts along the right of the menu, e.g. Cut  Ctrl+X. Functionality where not obvious will just be placeholders for now and will be added when contextually appropriate.

The menus will be (options with `[ ]` denote a toggleable option):
- File
  - New Note
  - New from Template...
  - New View
  - New Folder
  - New Window
  - Open File
  - Open Folder
  - Open Recent > [Recent file/folder list submenu]
  - Save
  - Save As
  - Save All
  - [ ] Auto Save
  - Export File / Folder / View >
    - HTML
    - PDF
    - Word (docx)
    - CSV
    - Excel (xlsx)
  - Export Project >
    - HTML
    - PDF
    - Word (docx)
  - Print
  - Settings
  - Close File/View
  - Close Folder
  - Exit
- Edit
  - Undo
  - Redo
  - Cut
  - Copy
  - Paste
  - Clear Formatting
  - Comment
  - Uncomment
  - Find
  - Fine Next
  - Find Previous
  - Replace
  - Select All
  - Sort >
    - A-Z
    - Z-A
- Insert
  - Table
  - Footnote
  - Blockquote
- View
  - Zoom In
  - Zoom Out
  - Zoom 100%
  - [ ] Status Bar
  - [ ] Word Wrap

The `Export File` menu option will change depending on what is focused in the editor/preview. The `Export Folder > CSV` and `Excel` options should only be displayed if applicable (if the folder contains templated files that can be parsed into columns).

The buttons will be :
- Tooltip: `View`, icon: eye
  - Tooltip: `List`, icon: list
  - Tooltip: `Table`, icon: table
  - Tooltip: `Cards`, icon: card
  - Tooltip: `Board`, icon: connected nodes
  - Tooltip: `Timeline`, icon: calendar
- Tooltip: `Toggle Preview`, icon: document
- Tooltip: `Insert Table`, icon: table
  - (table submenu to choose the size of a table)
- Tooltip: `Insert Footnote`, icon: letter `a` with a superscript `1`
- Tooltip: `Bookmark`, icon: star

The `View` menu will show views relative to the current item opened in the editor, e.g. a file, folder, or tag.



# Tabs

Open items will open in new tabs. The title or filename will be displayed in the tab. An `X` to close the tab will appear on hover. Right clicking a tab should give a context menu for:
- New Tab
- Close All Tabs
- Close Other Tabs
- Close Tabs to the Right
- Close Tabs to the Left
- Pin Tab
- Duplicate Tab
- Select All Tabs
- Split Right
- Split Left
- Split Up
- Split Down
- Move to New Window 



# Project Explorer

The project should be displayable in the left panel like a directory tree with files, views, etc. Directories should be collapsible. At the very bottom should be a section for tags. Clicking on a directory should open its view. Clicking on a file should open it in the editor. When opening a view or file with a single click, we will soft-open it (similar to the behavior of VSCode). It will display in italics. The only difference between soft-opened and hard-opened files is that the soft-opened tab will be reused for the next soft-opened item. If the file or tab is double-clicked of if the item is edited, it will convert the tab to a hard-opened tab.

The Project Explorer should have a search option at the top to quickly find files. This will allow a user to search only file and folder names instead of doing a global text search across all files via Ctrl+Shift+F. It should be displayed as a magnifying glass, and should be collapsed to just the icon when not in use.

The Project Explorer should support keyboard shortcuts:
- Ctrl + N to create a new file.
- F2 to edit a file name.
- Ctrl + F to go to the toolbar for searching file and folder names.
- Ctrl + C, Ctrl + X, and Ctrl + V to copy, cut, and paste, respectively.
- Ctrl + Z to undo and both Ctrl + Shift + Z and Ctrl + Y to redo.
- Ctrl + A to select all.
- Delete to soft delete a file (send to recycling bin).
- Shift Delete to hard delete a file.
- Items should be navigable with Up and Down arrows when the project explorer is focused.
- Left Key, if on a folder, should collapse it if it is not collapsed, otherwise it should move the selection from the current item to the folder containing it.
- Right Key, if on a folder, should expand it if it is not expanded, otherwise it should go to the next item.
- Enter should open the selected item.
- Home and End should focus the first and last items in the project explorer, respectively.
- Ctrl + Right Arrow should expand all folders and expandable items, and Ctrl + Left Arrow should collapse all folders and items.
- A user should be able to select multiple items by holding Shift with keyboard navigation, selecting a range with Shift + Click, or selecting multiple individual items with Ctrl + Click.
- Ctrl + Plus and Ctrl + Minus should change the scale of the project explorer text and icons.



# Folder and Tag Views

Content for a folder view can be provided in a file with either the same name as the folder or `index.md`. This content will be displayed at the top of the view, but will also be collapsible when clicking on the title (or filename) below the breadcrumbs. Tags can have such a view in a `/tags/<tag name>.md` file. The rest of the folder view will be displayed below the contents of that file.

Folder contents should be foldable, sortable, and filterable. By default, it will use title, filename, created date, modified date, and full text, but any templated files can have any of their other properties used as well.

Folders will be viewable in a variety of ways. The views are defined further in their own sections.

## List
The default view of files in a folder or with a chosen tag will be a list of files by title (if available) or file name (minus the extension). The first text of the file will be displayed subtly below the title for a number of characters, cut off with an ellipsis if necessary. Subdirectories will be displayed at the top with any descriptions from their same-named or index files displayed in the list item, or displaying titles/filenames of contents in a comma-separated list otherwise.

## Cards
Files in a folder or with a chosen tag can also be displayed as cards in a grid, displaying condensed file contents. Subdirectories will be displayed at the top with contents from their same-named or index files displayed on their card, or displaying a bulleted list of titles/filenames of contents otherwise.

## Table
If a directory contains templated files with common properties, we can display the files as a table.

## Conspiracy Board
A tag or folder can be displayed as a conspiracy board. The items in the tag or folder are displayed on the board. Links between items on the board will be displayed as red lines between the items, and (other) tags shared by files will be displayed as blue. The items should be manually rearrangeable, but a simple, default arrangement algorithm should be available to try to balance minimizing distances and intersections. Links to items outside of the current view should go to labels at the edge of the board.



# Cards

The cards should by default be playing-card sized (2.5 x 3.5). There should be an option to change this when in card view in a setting in the top toolbar that only appears when the Card view is set. Default options should include 2x3, 3x5, 5x3, and 6x4. There should also be a `Custom` option that opens a small dialog to set the card sizes.



# Conspiracy Board

An item can be displayed as a conspiracy board. The items in the tag or folder are displayed on the board. Links between items on the board will be displayed as red lines between the items, and (other) tags shared by files will be displayed as blue. The items should be manually rearrangeable, but a simple, default arrangement algorithm should be available to try to balance minimizing distances and intersections. Links to items outside of the current view should go to labels at the edge of the board.



# Tables

Folders that can be viewed as tables and tables within files should have some basic functionality.

Columns should be sortable with a right-click context menu. The user should be able to sort either just the selected column or whole rows by the selected column. As such, there should be a `Sort` option with a submenu containing:
- Sort Column (Ascending)
- Sort Column (Descending)
- Sort Table by Column (Ascending)
- Sort Table by Column (Descending)

Tables should be filterable by values. This should also be accessible via a context menu. It should be listed as `Filter...` and bring up a small dialog to enter the filtered value as well as to select what type of filter. Filter types should allow:
- Contains
- Does Not Contain
- Exact
- Greater Than
- Greater Than or Equal to
- Less Than
- Less Than or Equal to

Non-numerical values in columns filtered with numerical comparators should simply be excluded.

I also want the option to add a footer row with some basic calculations. We want to keep things light and not duplicate Excel. As such, I only want to enable:
- Sum
- Max
- Min
- Mean
- Median



# Search

When searching or finding/replacing in any context, we need the options of:
- Match whole word
- Match case
- Regular expressions



# File Formats

Content files will be contained in Markdown. Styles will be in CSS. Other data will be contained in YAML files.



# Licensing

I intend to release the program as open source under either a Creative Commons or MIT license. As such, we need to be careful of any libraries we use, including for graphics, styling, etc., so that they have similarly liberal licensing.