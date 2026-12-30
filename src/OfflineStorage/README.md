# Experimental offline Discord setup for the pinned stable client

The Doter beta uses one "Set up Discord" action in the dictation settings.
The restart path supports the observed stable Discord 1.0.9275 installation
only and refuses unknown formats or installations. Unavailable or unsupported
setup reveals an existing-key fallback; the old experimental UI Automation and
countdown controls are no longer in the user-facing settings.
A live call or stream will disconnect: closing/restarting Discord requires
explicit confirmation. Saved data readback before restart is not proof
that Discord is actively muting; confirm the binding after it opens,
leave the keybind settings, and confirm Voice Activity. On that explicit
confirmation Doter saves and enables auto-mute immediately, without a second
Save button. A canceled or failed reconfiguration leaves auto-mute off. Test
actual mute/restore behavior in a voice call.

## Evidence and bounds

- The observed stable client contains Electron 44.13.2 and Chromium
  152.0.7977.169. A real synthetic F13 capture in that exact version saved
  schema version 5, a single enabled unmanaged PUSH_TO_MUTE row with empty
  params and shortcut triple [0,124,"0:0"]. The third member is a device ID;
  this neutral observed tuple is not extrapolated to other keys/versions.
  No physical hardware identifier is hardcoded or shipped.
- The same-day public renderer archive
  [Discord-Datamining/Discord-Datamining at 255e675480918a2f39662fb2639b841971d03456](https://github.com/Discord-Datamining/Discord-Datamining/blob/255e675480918a2f39662fb2639b841971d03456/current.js)
  shows KeybindsStore with five migrations, numeric ID allocation by
  incrementing the maximum canonical numeric ID, a six-field unmanaged row
  and a reserved managed overlay ID 1001. This is a Canary archive,
  not the exact Stable renderer source. Doter inserts one max+1 ID only in an
  initialized, fully validated matching schema with canonical numeric ID
  keys (id equals key, all existing IDs below 999). Empty/uninitialized,
  ambiguous, near-reserved and unknown maps are refused. A unique empty,
  unmanaged UNASSIGNED row is only eligible for explicit opt-in in the
  underlying storage contract; the simplified settings use allocation and
  do not repurpose blank rows by default. Existing row members, including legitimate extra managed metadata, are
  preserved verbatim. Existing nonneutral/conflicting F13 is never repurposed.
- User intent covers only the exact keybind setting. Product storage gets are
  restricted to the byte key _https://discord.com\0\x01keybinds, exact
  META:https://discord.com and VERSION. No enumeration or export of unrelated
  database values. Chromium Local Storage VERSION must be ASCII 1.
- META is Chromium's proto2 origin record; update field 1 (signed 64-bit time
  in microseconds since Windows epoch 1601) and field 2 (unsigned byte count)
  using the raw old/new value length delta. Preserve unknown protobuf fields.
  Reject inconsistent sizes and over-quota growth. Never mutate the separate
  access metadata. Write the two values together in a single sync LevelDB
  batch and read both back under the same exclusive lock.
- Exact before/after record backup uses Windows DPAPI for the current user,
  one durable verified backup per transaction. An uncertain write is rolled
  back only when both current records exactly match the known after-image
  while the lock is held. If integrity remains uncertain, do not restart
  automatically. Never force shutdown, delete LOCK, repair or replace a
  browser database, restore a whole profile, or read credentials.
- Before shutdown, verify exact stable-version executable, user/session,
  one main-window process and Restart Manager ownership of the fixed
  standard-profile LOCK resource by the verified Discord process set.
  The installed stable 1.0.9275 Windows application menu (core.asar SHA256
  3e843e5eb5e6071f616136e2164e004cdb435d13117831544260376b08bf33d1)
  declares Alt+F4 for Exit / app.quit; a normal window close may hide to tray.
  After explicit consent and exact active-profile ownership proof, attempt
  the paired accelerator once only in the verified main foreground HWND,
  with no physical modifiers/F4 held. If activation or delivery is refused,
  a separate non-force Restart Manager session may register only those exact
  PID/start-time records. No broad process kill or guessed CLI flags. If the
  client remains alive, request manual Quit Discord from the tray and wait
  for up to 60 seconds while checking that the original installation and exact
  process lineage have not changed. Unconfirmed key release or replacement
  process prevents both storage access and automatic restart. No database access until every verified
  client has stopped. A blocked or unsupported preflight makes no keybind
  edit and does not request shutdown.

Primary Chromium references:
- [local_storage_database.proto](https://chromium.googlesource.com/chromium/src/+/main/components/services/storage/dom_storage/leveldb/local_storage_database.proto)
- [local_storage_leveldb.cc](https://chromium.googlesource.com/chromium/src/+/main/components/services/storage/dom_storage/leveldb/local_storage_leveldb.cc)
- [storage_area_impl.cc](https://chromium.googlesource.com/chromium/src/+/main/components/services/storage/dom_storage/storage_area_impl.cc)
- [Chromium LevelDB Snappy port](https://chromium.googlesource.com/chromium/src/+/main/third_party/leveldatabase/port/port_chromium.h)
- [base::Time](https://chromium.googlesource.com/chromium/src/+/main/base/time/time.h)

## Reproduce the isolated test and optional preview dependency

Install VS 2022 C++ BuildTools (CMake and x64 compiler) and restore the
existing pinned WebView2 package. Explicitly obtain the two BSD-licensed
dependencies in a separate build directory:

- [Google LevelDB 1.23](https://github.com/google/leveldb/tree/99b3c03b3284f5886f9ef9a4ef703d57373e61be)
  into a folder named leveldb
- [Google Snappy 1.2.2](https://github.com/google/snappy/tree/6af9287fbdb913f0794d0148c6aa43b58e63c8e3)
  into a folder named snappy

The build script refuses dirty or different source checkouts, requires Snappy,
builds in a fresh x64 build directory and includes both license notices. It
does not download anything or open a Discord profile. For an ordinary Doter
build without this optional dependency the offline restart button is disabled.
To include the module set DOTER_STORAGE_DEPS to the verified dependency
directory and run the existing scripts/build.ps1. The native DLL and both
BSD license texts are included in the existing explicit payload manifest.

Run from the Doter checkout:

    .\tests\test-offline-storage.ps1 -DependenciesDir 'absolute\path\to\dependency-directory'

The test creates a uniquely named disposable WebView2 profile, mapping its
synthetic fixture to a virtual https://discord.com/index.html host without
connecting to Discord or signing in. The separate tests/electron-offline-fixture.cjs
harness does the same on the exact official Electron 44.13.2 release, including
large unrelated synthetic data to exercise SST/WAL compatibility. Neither test
uses an actual Discord account or copies a real profile. The separate
`tests/electron-quit-fixture.cjs` uses this same Electron version to verify
that ordinary window close is retained/hidden, while the registered Exit
menu handler calls app.quit and exits. It invokes the fixture menu callback,
not global keyboard input. The actual Windows accelerator in Discord must
still be tested interactively with the user's consent.

The native Windows shutdown adapter is not executed against a real Discord
profile by those fixture tests: the restart lifecycle and keyboard injection
boundaries use mocks. One real pinned Stable installation passed the restart and independent
post-restart exact keybind readback. The actual Discord mute/restore behavior
in a voice call remains a live preview/release gate for this version. Retain the manual fallback for unsupported
versions, storage, active profile proof or keybind schema.
