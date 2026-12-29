# Portable geometric pet

The pet is an independent WinForms overlay with a small original programmatically drawn mascot. No platform graphics, animations, user IDs, authentication, cookies, or local account assets are bundled. Right-click for appearance/size/opacity/speed/quick-button settings; drag to move; hover for chat, voice and activity. It faces inward on each monitor and hides during fullscreen usage. These actions signal the installed native host; call functionality and remote computer work depend on access to official ChatGPT Desktop and the user's own authorized Dot. This package does not provide or bypass that access.

## Build and installation

On Windows x64 with .NET Framework 4.x, run `powershell -NoProfile -File .\Build-Pet.ps1 -OutputDirectory <staging-root>\Native\Pet`. The script compiles one executable and runs standalone synthetic self-tests, without launching the overlay, ChatGPT, browser or calls. Native host must be at `Native\DoterNative.exe`; pet at `Native\Pet\DoterPet.exe`. Installer and host own the full installation; no portable source assets are required.

## Optional personal atlas

Use only a sprite sheet you created or have permission to use. Supply a transparent PNG atlas, 8 columns of 192x208 px cells; v1 is 1536x1872 px (9 rows), v2 1536x2288 px (11 rows). Required cells per row: 6,8,8,4,5,8,6,6,6[,8,8]. Every used cell must have transparent corners and visible pixels; max 32 MiB. The import does not fetch files, inspect an account, or export proprietary art.

Run `DoterPet.exe --import "C:\path\to\my-authorized-atlas.png"` from the installed Pet directory. Exit 0 means validated/installed; 2 means rejected. The copy is staged and atomically replaced only after complete validation; a named local event reloads a running pet. Remove `%LOCALAPPDATA%\DoterPortable\Data\pet-atlas.png` and restart the overlay to restore the neutral mascot. Optionally create a UTF-8 `pet-label.txt` (one line, up to 36 characters) in this same Data directory to customize the tray label. Restart or reload after changing it. Never distribute the user's Data directory.

The named events are `Local\DoterPortableV1Show`, `Voice`, `Activity`, `Toggle`, `Exit` (same prefix) and `Local\DoterPortablePetV1Toggle`, `Reload`, `Show`. Live preferences and anchor/status/reload result files are only stored under `%LOCALAPPDATA%\DoterPortable\Data`.
