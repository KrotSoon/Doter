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

In the chat window, open **⋯ → Dictation and Discord**. Enable the
global shortcut if you want one (default suggestion: **Ctrl+Alt+D**).
Click the shortcut button to change it. Settings are saved immediately,
without reopening Doter or losing the unsent draft. The global shortcut works
while Doter is running, including when minimized. In Logi Options+,
assign the same keystroke to your thumb button.

Press once to open the selected Dot and use its **Dictate** microphone;
press again to transcribe. By default, review or edit the draft and send it yourself.
This does not start a live voice call and does not use Windows dictation.
If the microphone is unavailable, the page layout is unrecognized, or
another application owns the shortcut, Doter won't guess which button
to press. Grant and test microphone access manually once before relying
on Discord auto-mute; a first-time permission dialog can outlast the
short start confirmation window.

**Optional Discord auto-mute** is an independent setting, off by default.
It works with the global dictation shortcut and with a recognized manual
Dictate microphone click in the selected Dot. In **Dictation and Discord**,
you see whether auto-mute is ON or OFF. Turn it off any time. It does not
require the global shortcut to be enabled.

For first-time Discord setup, select **Set up Discord**. The supported stable
Discord 1.0.9275 client restarts once (calls/streams disconnect); startup,
profile ownership, graceful exit and exclusive storage lock are checked.
Doter verifies or adds one conflict-free neutral F13
[Push to Mute](https://support.discord.com/hc/en-us/articles/217083547-How-do-I-add-different-Keybinds)
binding rather than a mute toggle. Existing assigned shortcuts are not
overwritten. If Discord stays in the tray, choose Quit Discord there within
60 seconds; Doter continues the same transaction automatically.
After restart confirm Voice Activity, the enabled matching binding and
closed Discord keybind settings. A successful confirmation immediately
enables and saves auto-mute; there is no second Save step. Declining final
activation or an unsuccessful confirmed reconfiguration leaves auto-mute off. A stored binding is not proof of actual
in-call microphone state, so test it in a call. A live restart and
post-restart binding readback passed on the pinned Stable version; actual
in-call mute/restore in this R8 preview is not yet confirmed.

Unsupported versions and unavailable native storage show an existing-key
fallback instead of trying an unverified edit. Assign a dedicated F13–F24
key to Push to Mute in Discord, select that key in Doter, then confirm the
binding and Voice Activity. A programmable keyboard may be needed for manual
assignment. Reserve the key for this purpose; don't physically hold it during
dictation. The temporary hold expires if the host stops responding or exits.
Doter does not toggle Discord's mute state and does not deliberately unmute anyone.
Windows accepting a key event is not confirmation from Discord. Discord
in a browser and Discord Push to Talk mode are unsupported. See [offline setup and
optional build dependency](src/OfflineStorage/README.md).

Finish active dictation before opening settings. The general Settings dialog
also offers Dictation and Discord. Changing the Codex usage option applies
immediately (disabling it clears displayed usage numbers and stops scheduling
new reads; an already-started refresh may finish). Changing the selected Dot
or notification-control mode requires explicitly confirming a close and reopening
Doter.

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

### Dictation safety / Безопасность диктовки
Windows accepting a key press does **not** confirm mute in Discord. Test both mute and release in a real call with a consenting listener before relying on it; check the Discord microphone indicator. A lost key lease triggers a best-effort recording stop, not an indefinite key hold. When the stop is uncertain Doter keeps its recorder visible for manual verification. An external hide that cannot be reversed closes Doter; the unfinished draft may be lost. Offline LevelDB setup is experimental, optional and excluded from the standard package.

Принятое Windows нажатие **не подтверждает**, что Discord выключил микрофон. Перед использованием проверьте отключение и восстановление звука в звонке с согласным собеседником. При потере удержания Doter пытается остановить диктовку; если остановка не подтверждена, окно остаётся доступным для проверки. Если скрытое системой окно не удаётся вернуть, Doter закрывается; незавершённый черновик может потеряться. Настройка через LevelDB экспериментальная, необязательная и не входит в стандартный пакет.

If a clipped Push-to-Mute sound is audible when dictation starts, you can separately disable `Activate PTT` and `Deactivate PTT` in Discord → Voice & Video → Sounds. The ordinary mute/unmute notifications can remain on. Doter does not change these sound settings.

Если при начале диктовки слышен обрывок звука Push-to-Mute, можно отдельно отключить `Activate PTT` и `Deactivate PTT` в Discord → Голос и видео → Звуки. Обычные звуки выключения и включения микрофона можно оставить. Doter не меняет эти настройки.

Optional Auto-send (off by default) sends the new draft after a second dictation shortcut press only when the composer was empty initially, the same page shows recording and transcription processing, and the new text settles with an enabled Send button. Observed edits, navigation, cancellation, timeout, hidden windows or ambiguity leave the draft for manual sending. The website does not expose a reliable transcript operation identity; a hypothetical automatically restored draft can be indistinguishable from a transcript. Enable only if you accept this residual risk, and disable it anytime in Dictation settings.

Автоотправка (по умолчанию выключена) отправляет новый черновик после второго нажатия горячей клавиши только если поле изначально пустое, та же страница показывает запись и обработку, а новый текст стабилен и кнопка отправки доступна. При обнаруженном вводе, переходе, отмене, таймауте, скрытии или неоднозначности черновик остаётся. Сайт не предоставляет достоверный идентификатор транскрипта; автоматически восстановленный черновик гипотетически может выглядеть как транскрипт. Включайте только с пониманием этого риска; настройку можно отключить в любой момент.

Auto-send uses a read-only preparation followed by a separate one-shot commit. A close/settings/repeated-shortcut request invalidates pending preparation; a cancellation cannot undo a Send that has already synchronously executed. The commit window is short, and the page rechecks its token, focus, route, editor, stable sample and Send control immediately before clicking. DOM mutations invalidate the stable sample. Browser state does not expose all programmatic editor changes or transcript provenance.

Автоотправка сначала проверяет готовность без отправки, затем выполняет отдельное одноразовое подтверждение. Запрос скрытия, настроек или повторное нажатие отменяет ожидающую проверку; уже выполненную синхронную отправку отменить невозможно. Перед отправкой страница повторно проверяет токен, фокус, маршрут, поле и стабильность текста. Изменения DOM отменяют готовность. Веб-интерфейс не позволяет наблюдать все программные изменения поля или подтвердить происхождение транскрипта.

For auto-send troubleshooting, open the Doter menu → Dictation diagnostics (or read the bounded local file `%LOCALAPPDATA%\DoterPortable\Data\dictation-auto-diagnostics.log`). Only the most recent 96 distinct metadata stages are retained, with elapsed milliseconds and fixed reason codes; no draft text, URL, DOM data or tokens are written.

При проблемах с автоотправкой откройте меню Doter → Диагностика диктовки (или локальный файл `%LOCALAPPDATA%\DoterPortable\Data\dictation-auto-diagnostics.log`). Хранятся последние 96 этапов с временем и фиксированными кодами причин, без текста черновика, URL, DOM и токенов.

### Personal pet sync / Синхронизация питомца
At first setup, review the exact request and choose Confirm and sync to ask your own selected Dot once to obtain an authorized pet atlas using supported Pets capabilities and import it on the connected PC. The checked box can be turned off before confirming. This is not a standalone authenticated Pets service: the Dot must have the required access, and an unavailable export leaves the neutral mascot. For a populated composer or any uncertain UI state the request is not automatically sent; no retry is attempted. Pet artwork also provides Copy sync request, manual PNG import and confirmed reset. Imported assets remain local; the icon is derived from the actual idle frame.

При первом входе проверьте точный запрос и выберите «Подтвердить и синхронизировать»: Doter один раз попросит выбранного Дота получить разрешённый атлас через поддерживаемую возможность Pets и импортировать его на подключённом ПК. Галочку можно снять до подтверждения. Это не отдельный сервис авторизации Pets: Доту нужен соответствующий доступ, иначе останется нейтральный питомец. При заполненном черновике или неоднозначном состоянии запрос не отправляется автоматически и не повторяется. В меню «Питомец» доступны копирование запроса, ручной импорт PNG и подтверждённый сброс. Импортированные файлы остаются локально, иконка создаётся из фактического idle-кадра.

### Voice call conflicts / Конфликты звонков
Doter uses its own authorized WebView2 session. It cannot reliably inspect a simultaneous call in the separate official ChatGPT client. When the current public Dot UI explicitly shows an active call or a recognized call-conflict/error state, Doter does not dispatch a second start. Each explicit pet call click authorizes at most one start attempt, even if acknowledgement is missing. On failure, close the panel, finish the other call if one exists, then click Call again. No automatic retry and no access to another client's session. Closing a failed or unowned panel closes only that local WebView.

Doter использует собственную авторизованную сессию WebView2 и не может достоверно увидеть одновременно открытый звонок в отдельном официальном клиенте ChatGPT. Если текущий интерфейс Дота явно показывает активный звонок или распознанный конфликт/ошибку, Doter не запускает второй звонок. Каждое явное нажатие разрешает максимум одну попытку, даже если подтверждение не пришло. При ошибке закройте панель, завершите другой звонок, если он открыт, затем снова нажмите «Звонок». Автоповторов и доступа к чужой сессии нет. Закрытие ошибочной или неинициированной панели завершает только её локальный WebView.

Before a new pet call, a bounded local helper checks only exact accessible call-button metadata in verified official ChatGPT Desktop windows. A visible End/Mute pair blocks the attempt; one visible enabled Start button with no conflicting evidence permits it. When ChatGPT Desktop is running but the status is unavailable or ambiguous, the user must explicitly choose Start anyway (Cancel is the default); a newly confirmed active call still blocks. This is a local preflight, not a guarantee: browser tabs, other devices, hidden/inaccessible controls and a call that starts immediately afterward cannot all be detected. No chat text or credentials are read.

Перед новым звонком отдельная ограниченная по времени проверка считывает только точные доступные метаданные кнопок звонка в проверенном официальном ChatGPT Desktop. Видимая пара «Завершить звонок»/микрофон блокирует запуск; одна доступная кнопка «Начать звонок» без противоречивых признаков разрешает. Если клиент запущен, но состояние неизвестно, пользователь явно выбирает «Начать всё равно» (по умолчанию «Отмена»); вновь подтверждённый активный звонок всё равно блокирует запуск. Это локальная предварительная проверка, не гарантия обнаружения звонков в браузере, на других устройствах, в недоступных окнах или начавшихся сразу после неё. Текст переписок и данные входа не считываются.
