# Keyboard shortcuts

Defaults follow VS Code where X-Pad has the same command. This table is
verified against `Services/KeyBindingCatalog.cs` — the single source of truth
for window shortcuts.

Every shortcut below can be remapped in **Preferences → Shortcuts**
(`Ctrl+,`). Overrides are stored in `settings.json` under `KeyBindings`,
keyed by the catalog id; a blank entry means "use the default". The
**VS Code preset** applies the catalog defaults listed here. Print sits on
`Ctrl+Alt+P` so that `Ctrl+P` can stay Quick Open.

Notation: `Ctrl+OemComma` in code is shown as `Ctrl+,`, `OemPeriod` as `.`,
`OemQuestion` as `/`, `OemTilde` as <code>`</code>, `OemPipe`as`\`.

## Tabs and windows

| Action                           | Keys                                        |
| -------------------------------- | ------------------------------------------- |
| New tab                          | `Ctrl+N`                                    |
| New window                       | `Ctrl+Shift+N`                              |
| Close tab                        | `Ctrl+W`                                    |
| Reopen closed tab                | `Ctrl+Shift+T`                              |
| Next / previous tab              | `Ctrl+Tab` / `Ctrl+Shift+Tab`               |
| Move tab left / right            | `Ctrl+Shift+PageUp` / `Ctrl+Shift+PageDown` |
| Pin / unpin tab                  | `Alt+P`                                     |
| Command palette                  | `Ctrl+Shift+P`                              |
| Quick Open (tabs + recent files) | `Ctrl+P`                                    |
| Preferences                      | `Ctrl+,`                                    |

Mouse: middle-click a tab to close it; double-click the empty tab strip for a
new blank tab.

## File

| Action           | Keys           |
| ---------------- | -------------- |
| Open file        | `Ctrl+O`       |
| Open folder      | `Ctrl+Shift+O` |
| Save             | `Ctrl+S`       |
| Save As          | `Ctrl+Shift+S` |
| Print            | `Ctrl+Alt+P`   |
| Insert date/time | `F5`           |
| Join lines       | `Ctrl+J`       |

## Find and replace

| Action                      | Keys              |
| --------------------------- | ----------------- |
| Find                        | `Ctrl+F`          |
| Replace                     | `Ctrl+H`          |
| Find next / previous        | `F3` / `Shift+F3` |
| Find next of selection      | `Ctrl+F3`         |
| Find previous of selection  | `Ctrl+Shift+F3`   |
| Find / replace in selection | `Alt+L`           |
| Find / replace in open tabs | `Ctrl+Shift+F`    |
| Find / replace in folder    | `Ctrl+Shift+H`    |
| Go to line                  | `Ctrl+G`          |

## Editing

| Action                    | Keys                                 |
| ------------------------- | ------------------------------------ |
| Duplicate line            | `Shift+Alt+Down`                     |
| Move line up / down       | `Alt+Up` / `Alt+Down`                |
| Toggle line comment       | `Ctrl+/` (also `Ctrl+Divide`)        |
| Format document           | `Shift+Alt+F`                        |
| Uppercase selection       | `Ctrl+U`                             |
| Lowercase selection       | `Ctrl+Shift+U`                       |
| Jump to matching bracket  | `Ctrl+Shift+\`                       |
| Select current line       | `Ctrl+L`                             |
| Expand / shrink selection | `Shift+Alt+Right` / `Shift+Alt+Left` |

Line comments follow the language override (HTML/XML use `<!-- -->`).

## Multi-cursor and occurrences

True multi-cursor is enabled by default (Preferences → Editor can turn it off
so `Ctrl+D` is occurrence-only; large files skip multi-cursor either way).

| Action                  | Keys                            |
| ----------------------- | ------------------------------- |
| Add next occurrence     | `Ctrl+D`                        |
| Select all occurrences  | `Ctrl+Shift+L`                  |
| Add caret above / below | `Ctrl+Alt+Up` / `Ctrl+Alt+Down` |
| Column insert carets    | `Shift+Alt+Insert`              |

Mouse: `Alt+click` adds a caret; `Alt+drag` makes a rectangular selection.

## Bookmarks

| Action                   | Keys              |
| ------------------------ | ----------------- |
| Toggle bookmark          | `Ctrl+F2`         |
| Next / previous bookmark | `F2` / `Shift+F2` |

## View and panels

| Action                     | Keys                                                          |
| -------------------------- | ------------------------------------------------------------- |
| Toggle Explorer            | `Ctrl+B`                                                      |
| Toggle terminal            | <code>Ctrl+`</code>                                           |
| Toggle Problems dock       | `Ctrl+Shift+M`                                                |
| Toggle AI debug dock       | `Ctrl+Shift+D`                                                |
| Toggle word wrap (per tab) | `Alt+Z`                                                       |
| Zoom in / out / reset      | `Ctrl++` / `Ctrl+-` / `Ctrl+0` (numpad equivalents also work) |

## Language tools (LSP) and AI

See [LSP and AI](lsp-and-ai.md) for setup.

| Action                    | Keys                                          |
| ------------------------- | --------------------------------------------- |
| Completions               | `Ctrl+Space`                                  |
| Signature help            | `Ctrl+Shift+Space` (auto on `(` and `,`)      |
| Go to definition          | `F12`                                         |
| Find references           | `Shift+F12`                                   |
| Go to symbol in workspace | `Ctrl+T`                                      |
| Document outline          | `Ctrl+Shift+.`                                |
| Code actions              | `Ctrl+.`                                      |
| Rename symbol             | `Ctrl+Shift+R`                                |
| AI ghost-text completion  | `Ctrl+Alt+Space` (Tab accepts, Esc dismisses) |

## Editor built-ins (not remappable here)

Standard AvaloniaEdit editing keys apply inside the editor and are not part
of the catalog: `Ctrl+Z` / `Ctrl+Y` undo/redo, `Ctrl+X` / `Ctrl+C` /
`Ctrl+V` cut/copy/paste, `Ctrl+A` select all, and the usual caret movement
keys. Word completion also triggers automatically as you type when enabled
in Preferences → Editor.
