<img src="docs/lantern.png" alt="" width="90" align="right">

# Lantern

**2.1 · Windows 11 x64**

Lantern is a local gallery for images, video, and audio. Search a folder by filename or embedded generation metadata, inspect a saved workflow, and drag the original file straight into ComfyUI.

## [⬇ Download Lantern 2.1 for Windows (64-bit)](https://github.com/Arkeld/Lantern/releases/download/v2.1.0/Lantern-Windows-x64.zip)

1. Click the download link above.
2. Right-click **Lantern-Windows-x64.zip** and choose **Extract All**.
3. Open the extracted folder and double-click **Lantern.exe**.

No installer, browser or build tools needed. The Windows executable is unsigned.

[Release notes and SHA-256 checksum](https://github.com/Arkeld/Lantern/releases/tag/v2.1.0)

## [Download Lantern 2.2 Beta 2 for Windows (64-bit)](https://github.com/Arkeld/Lantern/releases/download/v2.2.0-beta.2/Lantern-Windows-x64.zip)

The stable download above is 2.1. To try the beta, close Lantern and extract the beta ZIP into a separate folder. Both versions use the same local index. The beta adds the following controls.

- **Settings → Automatic indexing** is the default. Opening a folder checks for changes, and new files trigger updates.
- **Settings → Manual indexing** searches the saved index. Click **Refresh** or press **F5** to index a new folder or update an existing one. Until then, new files may be missing and deleted files may still appear.
- **Folder tree** lets you expand branches with the arrows and select a folder by clicking its name. Use **Parent** to move above the current folder.
- **Include subfolders** applies to browsing, indexing and search under the selected folder. In manual mode use **F5** to index the whole selection. Large trees can take time. Lantern skips directory links and junctions. Hover over a result to see its full path.

Lantern remembers your last sort order across folders and restarts, along with your indexing mode and the Include subfolders checkbox. Switching back to 2.1 restores automatic indexing.

**Video playback is experimental.** The beta retries failed videos once without the startup preview. For MP4 files up to 512 MiB with movie-level user data, it can use a temporary local copy that marks that data as unused. The original stays unchanged. If playback still fails, use **Open externally** and include the displayed Windows error code in any bug report.

## Build from source (optional)

1. [Download the source ZIP](https://github.com/Arkeld/Lantern/archive/refs/heads/main.zip) and extract it to a writable folder.
2. Double-click **Build Lantern.cmd**. The script uses the Windows .NET Framework compiler, runs self-tests, and opens the gallery. No NuGet packages or downloads are required.
3. Launch **Lantern.exe** directly on subsequent runs. Optionally run **Create Native Shortcut.cmd**.

Close Lantern before rebuilding. If the build fails, check `Build-log.txt`. The self-tests write `Test-results.txt`.

## How to search

Open a folder and type `"pine" "forest" "sunset"` in the search bar to find prompts containing all three words in any order. Search ignores capitalization and covers the current folder by default. Use the media dropdown to limit results to **Images**, **Video**, or **Audio**.

### Choose where Lantern looks

Use the dropdown that says **Prompts only** when Lantern opens. You can switch modes without retyping your search.

| Mode | Where Lantern looks | When to use it |
| --- | --- | --- |
| **Prompts only** (default) | Recognized positive prompt text | Find a scene without matching filenames, model names or workflow keys like `category`. |
| **All fields** | Filename and embedded metadata | Search both at once. One term can match the filename and another can match the prompt. |
| **Metadata** | Embedded metadata, including the full saved workflow when available | Find a model, LoRA, negative prompt or custom node. |
| **Filename** | The file’s name, including its extension | Find files by a naming prefix or sequence number. |

**Large folders can take a moment to update.** Lantern refreshes the results when you change the search mode, media filter or sort order. For example, switching from **Prompts only** to **All fields**, **All media** to **Images**, or **Newest first** to **Oldest first** can take time even after indexing has finished. Watch the activity indicator at the bottom of the window.

### Use double quotes for whole words and phrases

**Without quotes**, Lantern finds the typed text anywhere, even inside a longer word. **With double quotes**, Lantern matches a whole word or an exact phrase.

These rules work in all four modes. Spaces between terms mean **AND**. You don’t need a plus sign.

| Type this | What matches |
| --- | --- |
| `pine` | Any text containing those letters, including `pinecone` and `alpine`. |
| `"pine"` | The whole word `pine`, including `Pine` or `pine,`. Longer words like `pines` and `alpine` are excluded. |
| `"pine" "forest"` | Both whole words in any order, as in *a forest of pine trees*. |
| `"pine forest"` | The exact phrase *pine forest*, with the words together in that order. |
| `"pine" forest` | The whole word *pine* plus any text containing *forest*, including *forests*. |

### Missing a result?

Wait for **Ready**, then try **Metadata**. If the file appears, open it and choose **Details → Indexed prompt** to see exactly what **Prompts only** searched. Switch to **File metadata** to compare it with the original.

Lantern follows the selected branch of ComfySwitchNode when the switch is a literal boolean or a linked PrimitiveBoolean. It follows common ComfyUI positive conditioning and linked text inputs and reads Automatic1111 parameters before the negative prompt or settings. Workflow-only files, unusual custom nodes and missing metadata can produce incomplete results. Try **Metadata** if you need to search the raw workflow.

**Upgrading to 2.1?** Keep your existing index. Wait for Ready when opening each folder. When upgrading from Beta 4, Lantern retries empty prompt entries from cached metadata and keeps successful entries.

## Browsing and shortcuts

In 2.1, the left pane shows the current folder above its subfolders. Hover over the current folder name to see its full path. Double-click a subfolder to open it.

### Audio and video

Use the **Volume** slider to adjust audio and video from 0% (muted) to 100%. Lantern starts at 80% and remembers your setting across files and sessions.

**In-app video playback is a work in progress.** If the picture freezes, only the audio plays, or the video fails to open, choose **Open externally** to use your default player.

Videos start muted while Lantern checks for changing frames, then rewind. If the opening is still or sampling is unavailable, Lantern waits about seven seconds after the file opens. Press Play or Space while loading to queue playback. Press again to cancel.

### Viewer controls

Click a tile to view the file. **Save workflow JSON** becomes available when Lantern recognizes an embedded workflow with a nodes array. Only load workflows you trust. Right-click a tile to locate the original in Explorer.

| Control | Action |
| --- | --- |
| Double-click a subfolder in 2.1 or select it in 2.2 | Browse that folder |
| F5 | Check for changed files |
| Left / Right | Previous or next file in the viewer |
| Space | Play or pause |
| Esc | Close the viewer or clear search |

## Where Lantern stores its data

Paste `%LOCALAPPDATA%\LanternNative\` into the File Explorer address bar and press **Enter** to open Lantern’s data folder for your Windows account.

| File | What it contains |
| --- | --- |
| `Library.db` | The SQLite search index, including folder paths, filenames, metadata and extracted prompts. The indexed text is stored unencrypted. |
| `Folder.txt` | The last folder you opened. |
| `Settings.txt` | Sort order, indexing mode and subfolder preference in 2.2 Beta 2. |
| `Preview-*.mp4` | Temporary video retry copies in 2.2. These can contain private media and metadata. Lantern attempts to delete them when the viewer closes or changes files. Close Lantern before removing any leftovers. |
| `Volume.txt` | Your saved playback volume, once you change it and close the viewer. |
| `Library.db-wal` and `Library.db-shm` | SQLite working files that may appear alongside the database. Leave them with the database. |

Windows manages its own thumbnail cache separately.

### Reset the index and preferences

Close Lantern, then delete the `LanternNative` folder at the path above. This removes the search index and resets the last folder and volume settings. **Your original media files are unaffected.** Lantern recreates its data folder on the next launch and rebuilds the index as you open each media folder.

## Indexing and compatibility

Lantern uses WPF and Windows SQLite. In automatic mode the app watches for folder changes and checks file sizes and timestamps to reuse cached entries. The progress indicators show scan activity, search activity, and thumbnail requests for the current view.

PNG text chunks are the primary metadata format. Support for other containers is partial, and preview or playback depends on installed Windows codecs. See [the usage notes](Read%20me.txt) for format limits and troubleshooting.

## Licence

[Zero-Clause BSD (0BSD)](LICENSE). You can use, modify, sell and redistribute Lantern without an attribution requirement.
