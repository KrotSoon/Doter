# Security and privacy

Doter is an independent, unofficial presentation layer for the user's own selected ChatGPT Dot. Do not copy any account's Data directory, WebView2 profile, configuration, logs, or personal pet art into a release or issue.

## Release safeguards

- Build from the reviewed source list; the project does not download and execute dependencies in one command.
- Restore the pinned Microsoft WebView2 SDK separately using the official NuGet client. The build verifies the Microsoft Authenticode signatures before redistribution and retains its license and notice.
- The installer is unsigned. Check the published SHA-256, inspect the source, and use your existing security software. If Microsoft Defender or another security product reports an alert, stop and investigate it; do not make an exclusion or disable protection to install Doter.
- Codex usage and Windows notification suppression are opt-in. The usage account must match the Dot account; notification suppression temporarily affects all banners/sound from the official ChatGPT app on that Windows profile.
- The installer does not grant remote PC access. Keep the official ChatGPT Desktop connection running if you want your Dot to operate your computer.

## Reporting problems

Please report suspected vulnerabilities privately through GitHub's repository security advisory feature if available, or open a minimal issue without private information. Never post credentials, session tokens, Dot IDs, chat contents, or screenshots containing personal information.

This is an early preview. A fresh account sign-in, live calls, and all notification paths have not yet been exhaustively tested on different computers.
