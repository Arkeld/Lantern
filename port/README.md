# Lantern Blood experiment

Windows x64 prototype. Run LanternBlood.exe with no arguments. Use Open folder, type into the search field and click a thumbnail. Right-click reveals the file in Explorer. Drag a tile to copy the file to another app. In the viewer, use Left and Right to navigate, Escape to return, O to open externally and F to reveal. For media use Space to pause or resume and Up or Down to change volume.

This experiment has its own unencrypted prompt cache under %LOCALAPPDATA%\LanternBlood. It does not modify the stable index. Closing the program and deleting that folder clears the prototype cache. Use trusted local files. The executable is unsigned.

## What is implemented

- Blood 0.0.30 handles folder traversal, media classification, file timestamps, per-folder prompt caching, recursive search, filtering, sorting, quoted word/phrase boundaries and ComfyUI graph traversal. Manual mode skips new and changed files until Refresh or F5. The Windows host watches for changes in automatic mode.
- Prompt extraction reads PNG tEXt, zTXt and iTXt chunks, including Automatic1111 parameters and common ComfyUI positive links and switches. The MP4/MOV/M4A reader checks embedded movie metadata. All fields and Metadata read supported tags from source files on each search. Filename searches also work on other listed media formats.
- The C adapter uses Windows controls, shell thumbnails, Explorer and Windows Media Foundation (MFPlay). File operations stay local. The thumbnail grid keeps up to 192 thumbnails. Image previews use the Windows shell at up to 2048 pixels. Audio and video depend on the codecs available to Windows.

## Experimental limitations

This is a parallel implementation for evaluation. Keep your stable installation. Large scans and full metadata searches are synchronous and can block the window. Subfolders appear as a list. The expandable tree, full-size image zoom, workflow export, metadata inspector, playback timeline, and full format and custom-node coverage from Lantern are still pending. Search uses the saved prompt graph, with limited support for nested or workflow-only formats. The alternate media player can still fail on some files. Settings for manual mode and recursion are stored in options.txt. The last folder is stored in folder.txt. No changes to the existing C# index are required.

## Build and test

Install Blood 0.0.30 following https://github.com/anomalyco/blood/tree/v0.0.30 and run the following commands in the port directory. Windows builds require Clang 16+, lld-link, Visual Studio C++ Build Tools and a Windows SDK. Linux builds provide command-line search only.

    blood check
    blood lint
    blood test
    blood build -o LanternBlood.exe

Run with no arguments on Windows for the desktop gallery. Passing a folder selects command-line mode. An optional second argument is a search query. The flags --recursive, --manual and one of --all, --metadata or --filename are supported. The default scope is positive prompts. Example in PowerShell

    .\LanternBlood.exe 'D:\Generations' '"pine" "forest"' --recursive

Source and tests are on the blood-experiment branch of Arkeld/Lantern. See the parent LICENSE for 0BSD terms. The Windows artifact includes the executable, these notes and the license.
