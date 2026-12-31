# Troubleshooting and recovery

Most X-Pad problems are explained by three files in the data folder. Find
yours first:

| Install type         | Data folder                                                                                  |
| -------------------- | -------------------------------------------------------------------------------------------- |
| Microsoft Store/MSIX | `%APPDATA%\XPad\`                                                                            |
| Release ZIP / source | `%APPDATA%\XPad\`, or `XPad-data\` beside `xpad.exe` when that folder exists (portable mode) |

| File/folder     | Purpose                                                        |
| --------------- | -------------------------------------------------------------- |
| `settings.json` | Preferences, LSP/AI config, recent files, shortcut overrides   |
| `session.json`  | Open tabs + caret positions; unsaved buffer text on clean exit |
| `layout.json`   | Dock splitter positions and tool visibility (not open tabs)    |
| `recovery\`     | Crash snapshots of dirty/untitled buffers                      |
| `themes\`       | Imported themes                                                |
| `crash.log`     | Unexpected UI exceptions (the process stays up)                |

## "X-Pad crashed / was killed — is my text gone?"

Dirty and untitled buffers are snapshotted under `recovery\`, and unsaved
buffers round-trip through `session.json` on clean exit. A clean exit clears
the crash snapshots after saving the session. After a crash, just relaunch
X-Pad: pending recovery entries are picked up again. If text is still
missing, check `recovery\` in the data folder above before reporting — the
snapshot files are plain JSON you can read.

## Reporting a bug

Attach (or quote) the tail of `crash.log` from the data folder, your X-Pad
version (About panel / `xpad --help` build), and the steps that triggered it.
`crash.log` only ever receives UI exception details; it is never uploaded
automatically.

## File changed on disk behind X-Pad's back

X-Pad watches open files. Clean tabs reload automatically when the file
changes on disk (also checked on focus/tab switch); dirty tabs prompt instead
of clobbering your edits. If a file seems stale, use **Reload from disk**
(it prompts when the buffer is dirty).

## Encoding and line endings look wrong

X-Pad preserves encoding, BOM, and CRLF/LF/CR on save and re-decodes from the
kept source bytes (UTF-8, BOM-marked UTF-16 LE/BE, Latin-1). The status bar
shows the buffer's encoding/EOL and lets you cycle them for the next save.
Files without BOM are assumed UTF-8/Latin-1 — save once with the desired
encoding from the status bar to make it stick.

## Huge files are sluggish / features missing

Files over 8 MB open plain: no folding, no word completion, no full-text LSP,
no multi-cursor. That is the large-file guard, not a bug — split or trim the
file if you need those features.

## A second `xpad` launch opened in the running window

By design (Windows single-instance handoff): launching `xpad.exe file.txt`
while X-Pad is running opens the file in the existing window. Use
**File → New Window** (`Ctrl+Shift+N`) for a separate window. The handoff
does not apply across different installs (e.g. portable copy vs. Store).

## Read-only tabs

Files with the read-only attribute open read-only (status-bar `RO`), as does
anything you toggle read-only from the File menu. Saving prompts or fails
accordingly — clear the file attribute in Explorer to edit it.

## "Send to → X-Pad" / "Open with" disappeared

Re-run the registration (per-user, no admin):

```powershell
pwsh scripts/install-open-with.ps1 -ExePath .\publish\win-x64\xpad.exe
```

Store installs register their own shell integration; uninstalling the Store
app removes it.

## LSP features do nothing

1. The language server executable must be installed and on `PATH`
   (X-Pad ships no servers).
2. Check the command under Preferences → Language servers (stored in
   `settings.json` → `LanguageServers`).
3. Features appear only when the server advertises the capability — hover
   and completions are effectively universal; formatting/folding need the
   matching provider (see [LSP and AI](lsp-and-ai.md)).
4. Files over 8 MB skip LSP (see above).

Missing servers degrade to a status message; editing always continues.

## AI completion returns 401 (Kilo)

Kilo Free needs a **Gateway API key** from app.kilo.ai → Profile. A Kilo Code
IDE/session token is not accepted. Paste the Gateway key into
Preferences → AI; `kilo-auto/free` is free with a valid Gateway key. The AI
Debug dock (`Ctrl+Shift+D`) shows the redacted traffic.

## Updates never offered

Microsoft Store / MSIX installs skip the GitHub updater entirely — update
from the Store app instead. ZIP/source builds check GitHub Releases
(**Help → Check for Updates**); startup checks run at most every 12 hours and
never download without your confirmation.

## Embedded terminal misbehaves

The terminal (`` Ctrl+` ``) runs on ConPTY. If it fails to appear or scrolls
wrong, restart X-Pad first; the known upstream `MaxScrollback` failure mode
is handled defensively but a stale ConPTY host can wedge a session.

## Portable mode ignored existing settings

Creating `XPad-data` beside `xpad.exe` starts a fresh profile — it
intentionally does not copy `%APPDATA%\XPad\`. Copy the files over by hand if
you want your settings in the portable folder. Store/MSIX installs always use
`%APPDATA%\XPad\` and ignore `XPad-data\`.
