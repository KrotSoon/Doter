# Doter for Windows

An independent, unofficial desktop companion for your own ChatGPT Dot: a compact chat window, a floating animated pet, a small call panel, and optional usage indicators. This is a community project, not an OpenAI product. It does not provide free access to ChatGPT, a remote-control service, or a way around account limits.

## Preview status

This is an early Windows release. The native binaries, installer extraction/update self-test, route-isolation self-test and mascot tests pass. A fresh account sign-in, Dot selection on the live service, actual calls and notification recovery have not yet been exhaustively tested in the portable distribution. Report problems without sharing personal data.

## Install

1. Download the Windows x64 setup from the latest GitHub release. Compare its SHA-256 with the published checksum. The binary is not code-signed; review the source if you are unsure.
2. Run the setup. It installs per-user to `%LOCALAPPDATA%\\DoterPortable` without administrator privileges. Microsoft Edge WebView2 Runtime and Windows .NET Framework 4.8 are required.
3. Choose English or Russian in the installer. On first launch, sign in directly on the official ChatGPT page if required, select **your own Dot**, and confirm the selection in Doter. You can also paste your Dot URL manually. Subsequent launches reuse the local Doter browser profile. Doter does not import sessions from other apps or browsers, collect passwords, or copy cookies.
4. Use the launcher shortcut to open or hide the window. To bind a Logitech mouse button, in Logi Options+ choose **Open application** and select `%LOCALAPPDATA%\\DoterPortable\\DoterLauncher.exe`. The app does not change Logitech settings automatically.
5. Use the Doter menu → Pet to open the bundled neutral mascot, which works without extra assets. You may import your own authorized pet atlas with the documented `DoterPet.exe --import` command (see [Pet documentation](src/Pet/README.md)). No personal or third-party pet artwork is distributed.

## Dictate into the selected Dot (Windows)

In the chat window, open **… → Settings → Dictation shortcut and Discord**. Enable the
global shortcut and save (default suggestion: **Ctrl+Alt+D**). The shortcut works while
Doter is running, including when minimized. In Logi Options+, assign the same keystroke
to your thumb button. Press once to open the selected Dot and use its **Dictate**
microphone; press again to transcribe. Review or edit the draft and send it yourself.
This does not start a live voice call and does not use Windows dictation. If the
microphone is unavailable, the page layout is unrecognized, or another application
owns the shortcut, Doter won't guess which button to press. Use the normal microphone
permission prompt in Doter if required. Grant and test microphone access manually once before relying on Discord auto-mute; a first-time permission dialog can outlast the short start confirmation window.

**Optional Discord mute** is off by default. In Discord Desktop, select **Voice Activity**
and configure [Push to Mute](https://support.discord.com/hc/en-us/articles/217083547-How-do-I-add-different-Keybinds)
(not Toggle Mute). In Doter open **Dictation and Discord**, then choose **Set up Discord automatically**.
The experimental Windows accessibility wizard opens the visible Discord settings, checks the
existing bindings, selects an unused function key and sends it immediately when the recording
control is ready. It checks the resulting action and key; unrecognized or ambiguous layouts
stop with a clear fallback rather than changing unrelated bindings. Live compatibility with
all Discord versions is not yet verified. The wizard never accesses account tokens.
For manual setup, use the Advanced option with the countdown:
After confirming, switch to Discord within 10 seconds and click Record Keybind for
Push to Mute. Doter sends one press of the selected key only to a supported foreground
Discord Desktop installation. It will not press the key if a modifier is held, the key
is already down, the countdown is cancelled, or Discord is not foreground. Check the
recorded key in Discord before saving Doter's settings; the default is F13, with F13-F24
available under Advanced. You do not need a physical F13 key or a keyboard remap.
Close Discord keybind settings before testing. Reserve that
key for this purpose; don't physically hold it during dictation. Doter holds it only for
dictation started by its own shortcut. The temporary hold expires if the host stops
responding or exits; it does not change Discord settings or deliberately unmute anyone.
Windows accepting a key event is not confirmation from Discord: test the binding first.
Discord in a browser and Discord Push to Talk mode are not supported.

Dictation and Discord settings apply as soon as you press Save, with the current
Doter chat and unsent draft unchanged. Open them directly using the three-dot
menu → Dictation and Discord; the general Settings dialog is also supported.
Changing the Codex usage option applies immediately (disabling it clears displayed
usage numbers and stops scheduling new reads; an already-started refresh may finish).
Changing the selected Dot or notification-control mode requires explicitly
confirming a close and reopening Doter. Finish active dictation before opening settings.

## What it does

- A compact, freely resizable chat window with Windows minimize/restore transitions, pinning and theme adaptation.
- A floating local animated pet, with quick access to chat, calls and Activity.
- The separate call window shows the actual call-control card rather than a duplicate chat. If the site layout changes and the card cannot be identified, the degraded view exposes a stop/close control instead of conversation content.
- Optional work/Codex usage meter: reads supported account rate-limit information using the installed Codex CLI's app-server after explicit opt-in. Only enable it if the local Codex account matches the Dot account. No model is invoked by a refresh. The native helper invokes only the installed signed official Codex CLI, without a shell or additional model call. If the required trusted CLI or quota data are unavailable, the meter shows unavailable/missing values rather than fabricated percentages.
- Optional features remain disabled after first-run Dot selection. Use the Doter menu → Settings to configure them. Only changing the selected Dot or notification-control mode requires reopening Doter.
- Optional notification suppression for the official ChatGPT app while this chat window is open. This affects the app's banners/sound, not just one Dot, so it is off by default. The original settings are restored on minimize/exit.

## Important: computer access

**Doter is an interface, not a local computer-control connection.** For your Dot to keep working on your actual PC, leave the official ChatGPT Desktop app running in the background with the computer connection enabled. Hiding or minimizing its main window is fine; fully quitting the official application can disconnect the computer. Doter itself does not grant remote access or replace the official desktop client.

## Privacy and limitations

All account authentication belongs to the official ChatGPT page. WebView2 stores its own local sign-in state under the installing user's profile. The release includes no account credentials, chat transcripts, user's Dot IDs, private pet assets, or personal settings. The app applies presentation changes only to the configured Dot route. The site UI and CLI protocol may change; unsupported features may temporarily be unavailable. No telemetry service is added by Doter. The official ChatGPT and Codex services continue to have their own normal processing and terms.

## Build from source

Requirements: Windows x64, PowerShell, .NET Framework 4.8 developer tools, Visual Studio 2019 or 2022 Build Tools with Desktop development with C++ (for the small native launcher), and the official Microsoft WebView2 SDK package, pinned to 1.0.2903.40, restored with the official NuGet client before running the build. The build does not download and execute dependencies. Before building, restore the pinned SDK using the official NuGet client: `dotnet restore src/Core/WebView2Dependencies.csproj --source https://api.nuget.org/v3/index.json`. Once the package exists in the global cache, run `powershell -NoProfile -File scripts/build.ps1` from the repository. The build makes a fresh staging directory and produces a distribution ZIP and `DoterSetup.exe`.

The project's own source files are separate from personal user data and official runtime dependencies. The Microsoft WebView2 SDK/runtime components retain their own licenses. The installer does not bundle WebView2's browser runtime itself.

---

## Для русскоязычных пользователей

Doter — неофициальная оболочка для **своего** Дота в ChatGPT. Выберите русский или английский в установщике. При первом запуске войдите в свой аккаунт на официальной странице ChatGPT, если потребуется, выберите своего Дота и подтвердите выбор. Можно также вставить ссылку вручную. При следующих запусках используется собственная сохранённая сессия Doter. Программа не переносит авторизацию из других приложений или браузеров. Настройте удобную кнопку мыши в Logi Options+, выбрав `DoterLauncher.exe`. Питомец и компактный чат работают независимо от основного окна ChatGPT.

**Важно:** чтобы Дот мог управлять вашим ПК, официальное приложение ChatGPT Desktop должно оставаться запущенным в фоне, а подключение компьютера должно быть включено. Полностью закрывать процесс ChatGPT, рассчитывая на удалённую работу через Doter, не стоит.

Данные авторизации, чужие чаты и личный вид питомца не входят в дистрибутив. Индикаторы лимитов показывают остаток, если доступна штатная информация Codex. Подавление уведомлений необязательно и по умолчанию выключено.
