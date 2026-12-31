# LSP and AI features

X-Pad works fully offline as a plain editor. Two optional layers add language
smarts on top — a stdio **language server** (LSP) per language, and optional
**AI ghost-text** completions from any OpenAI-compatible provider. Both fail
soft: a missing server or unreachable provider never blocks editing.

## Language servers (LSP)

Configure servers in **Preferences → Language servers** (`Ctrl+,`). Commands
are stored in `settings.json` under `LanguageServers`, mapping a language id
to a command line. Built-in defaults:

| Language     | Default command                      |
| ------------ | ------------------------------------ |
| `typescript` | `typescript-language-server --stdio` |
| `javascript` | `typescript-language-server --stdio` |
| `python`     | `pyright-langserver --stdio`         |

The server executable must be on your `PATH` (install e.g.
`typescript-language-server` or `pyright` yourself); X-Pad only speaks the
protocol. The LSP `rootUri` follows the folder opened with **Open Folder**
when one is set, otherwise the file's parent directory.

| Feature                     | Keys                           | Notes                                                                                                                                    |
| --------------------------- | ------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------- |
| Hover                       | (hover the mouse)              | Docs/type info from the server                                                                                                           |
| Completions + docs          | `Ctrl+Space`                   | `completionItem/resolve` docs, snippets, `textEdit` + `additionalTextEdits` when returned                                                |
| Word completion (no server) | (as you type)                  | Built-in; Preferences → Editor can toggle it                                                                                             |
| Signature help              | `Ctrl+Shift+Space`             | Also automatic after typing `(` or `,`                                                                                                   |
| Diagnostics + Problems      | `Ctrl+Shift+M` (Problems dock) | Squiggles in the editor, list in the dock                                                                                                |
| Go to definition            | `F12`                          | Opens target file/caret in the same window                                                                                               |
| Find references             | `Shift+F12`                    |                                                                                                                                          |
| Go to symbol in workspace   | `Ctrl+T`                       | `workspaceSymbol/resolve` for URI-only hits                                                                                              |
| Document outline            | `Ctrl+Shift+.`                 | `textDocument/documentSymbol`                                                                                                            |
| Code actions                | `Ctrl+.`                       | Quick fixes/refactors: text edits, file create/rename/delete, and `workspace/executeCommand` commands; `codeAction/resolve` when offered |
| Rename symbol               | `Ctrl+Shift+R`                 |                                                                                                                                          |
| Format document             | `Shift+Alt+F`                  | External `FormatCommand` wins when set; otherwise LSP `textDocument/formatting` when advertised                                          |
| Folding                     | View → Fold/Unfold all         | LSP `foldingRange` when advertised, otherwise brace folds                                                                                |
| Occurrence highlight        | (caret)                        | LSP `documentHighlight` when advertised, otherwise whole-word scan                                                                       |
| Expand / shrink selection   | `Shift+Alt+Right` / `Left`     | LSP `selectionRange` when advertised, otherwise word → line → document                                                                   |

Capability gates: formatting, completion resolve, folding ranges, document
highlight, and selection ranges are only requested when the server advertises
the matching provider (`documentFormattingProvider`, etc.). Files over 8 MB
skip full-text LSP entirely (plain open).

### Formatting without LSP

Preferences → Formatter accepts an external command with a `$FILE`
placeholder (for example a Prettier wrapper). When set, it wins over LSP
formatting for Format Document and optional format-on-save, and can be
restricted to chosen file extensions.

## AI ghost-text completions

Off by default. Enable it in **Preferences → AI** by setting a base URL and
model (and an API key when your provider needs one). Any OpenAI-compatible
`chat/completions` endpoint works. Presets fill in the common cases:

| Preset    | Base URL                          | Model                | Key                                                                                                                               |
| --------- | --------------------------------- | -------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| Kilo Free | `https://api.kilo.ai/api/gateway` | `kilo-auto/free`     | Gateway API key from app.kilo.ai → Profile (not a Kilo Code IDE/session token). `kilo-auto/free` is free with a valid Gateway key |
| Ollama    | `http://127.0.0.1:11434/v1`       | `qwen2.5-coder:1.5b` | None (local)                                                                                                                      |

Usage:

- Press `Ctrl+Alt+Space` (remappable in Preferences → Shortcuts) to request a
  suggestion; **Tab** accepts the ghost text, **Esc** dismisses it.
- Optional **automatic** mode requests a suggestion after you pause typing
  (~500 ms).
- Optional **AI debug mode** (`Ctrl+Shift+D` dock) logs redacted request/response
  traffic for troubleshooting provider errors.

Privacy: code context is sent only to the endpoint you configured, only when
a completion is triggered (manually or via automatic mode). With AI disabled
— the default — nothing leaves the machine. See the
[privacy policy](https://involvex.github.io/x-pad/privacy.html).
