<img src="docs/lantern.png" alt="" width="90" align="right">

# Lantern

**2.0 Beta 6 · Windows 11 x64**

Lantern is a local gallery for images, video, and audio. Search a folder by filename or embedded generation metadata, inspect a saved workflow, and drag the original file straight into ComfyUI.

## [⬇ Download Lantern 2.0 Beta 6 for Windows (64-bit)](https://github.com/Arkeld/Lantern/releases/download/v2.0.0-beta.6/Lantern-Windows-x64.zip)

1. Click the download link above.
2. Right-click **Lantern-Windows-x64.zip** and choose **Extract All**.
3. Open the extracted folder and double-click **Lantern.exe**.

No installer, browser or build tools needed. This beta is unsigned.

[Release notes and SHA-256 checksum](https://github.com/Arkeld/Lantern/releases/tag/v2.0.0-beta.6)

## Build from source (optional)

1. [Download the source ZIP](https://github.com/Arkeld/Lantern/archive/refs/heads/main.zip) and extract it to a writable folder.
2. Double-click **Build Lantern.cmd**. The script uses the Windows .NET Framework compiler, runs self-tests, and opens the gallery. No NuGet packages or downloads are required.
3. Launch **Lantern.exe** directly on subsequent runs. Optionally run **Create Native Shortcut.cmd**.

Close Lantern before rebuilding. If the build fails, check `Build-log.txt`. The self-tests write `Test-results.txt`.

## Find a generation

Open a folder or paste its path into the address bar. Lantern starts in **Prompts only** mode. Press **Ctrl+F** and try `cat girl`. Both terms must occur in the recognized prompt text. A workflow key such as `category`, a filename, or a model name alone won’t qualify.

| Scope | Searches |
| --- | --- |
| Prompts only | Recognized positive generation text |
| All fields | Filenames and full metadata, including technical workflow data |
| Metadata | Full metadata only |
| Filename | Filenames only |

Search is case-insensitive and covers the current folder. Spaces between terms mean AND. Double quotes require whole words or phrases in every search mode.

| Search | Matches |
| --- | --- |
| `cat` | Partial matches including `cathedral` and `catgirl` |
| `"cat"` | The word `cat`, including `Cat` and `cat,` |
| `"cat" "girl"` | Both whole words anywhere, in either order |
| `"cat girl"` | The exact phrase with a space between the words |

Open a file and select **Indexed prompt** in the **Details** panel to see the lowercase text used by **Prompts only**. Switch back to **File metadata** to compare it with the original.

Lantern follows the selected branch of ComfySwitchNode when the switch is a literal boolean or a linked PrimitiveBoolean. It follows common ComfyUI positive conditioning and linked text inputs and reads Automatic1111 parameters before the negative prompt or settings. Workflow-only files, unusual custom nodes and missing metadata can produce incomplete results. Try **Metadata** if you need to search the raw workflow.

**Upgrading to Beta 6?** Quoted search works with your existing Beta 5 index. Wait for Ready when opening each folder. When upgrading from Beta 4, Lantern retries empty prompt entries from cached metadata and keeps successful entries. Keep your existing index.

Click a tile to view the file. **Save workflow JSON** becomes available when Lantern recognizes an embedded workflow with a nodes array. Only load workflows you trust. Right-click a tile to locate the original in Explorer.

| Control | Action |
| --- | --- |
| Double-click a subfolder | Browse that folder |
| F5 | Check for changed files |
| Left / Right | Previous or next file in the viewer |
| Space | Play or pause |
| Esc | Close the viewer or clear search |

## Local storage and compatibility

Lantern uses WPF and Windows SQLite. It remembers the last folder and stores a searchable copy of metadata, including prompts, in plain form under `%LOCALAPPDATA%\\LanternNative`. Close Lantern and delete that directory to reset the index and preferences. Windows manages its own thumbnail cache.

The app watches for folder changes and checks file sizes and timestamps to reuse cached entries. The progress indicators show scan activity, search activity, and thumbnail requests for the current view.

PNG text chunks are the primary metadata format. Support for other containers is partial, and preview or playback depends on installed Windows codecs. See [the usage notes](Read%20me.txt) for format limits and troubleshooting.

## Licence

[Zero-Clause BSD (0BSD)](LICENSE). You can use, modify, sell and redistribute Lantern without an attribution requirement.
