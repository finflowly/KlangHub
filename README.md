# KlangHub

**One music. Every room.**

*[Deutsche Fassung](README.de.md)*

A native Windows hub for desktop audio. It casts to every room in the house today, and its
architecture is built so that further protocols arrive as providers rather than as rewrites.

`Version 0.0.2` · Windows 10/11 · .NET 11 · Chromecast

![The rooms view of KlangHub: three of six devices play the same track, each with its own volume](docs/assets/app-shell.png)

*Drawn by the test suite with invented rooms, devices and music.*

An early release, not a 1.0. What it does is listed below; what it does not do, and what has not been
measured yet, is named as well.

## Why it exists

- Windows has no serious native multiroom hub. Casting the desktop is either a browser tab or a
  utility that forgets what is playing.
- Casting from a desktop should keep metadata, zones and quality — not reduce a lossless library to
  an anonymous stream with no title on the screen.
- Protocols must be replaceable without rewriting the application.

## What it does

**Playing**

- **Cast the sound of the PC** to one or several rooms, including Google Cast groups — or only the
  sound of **one app**, so that notification sounds stay on the PC (Windows 11).
- **The audio source finds itself**: KlangHub follows the output that carries sound and shows the level of
  each one. A microphone is only transmitted when you pick it.
- **Every room gets its own stream**: its own format, its own delay, its own position in the music.
  KlangHub asks each speaker where it is, works out the difference and steers the rooms back towards
  each other in small steps.
- **Short interruptions.** When a speaker falls behind, KlangHub reloads its stream before the speaker
  gives up. Each room shows how often it dropped out per hour.
- **This PC can play along** on a second sound output.
- **Formats**: WAV 16/24/32-bit, FLAC 16 and 24-bit (lossless), MP3 128/320. A fresh installation uses
  FLAC 16-bit with a ten-second buffer.

**Living with it**

- **Scenes** remember which rooms play and how loud. Start them by click, by `Ctrl+Alt+F1` to `F9`, or
  at a set time on set days.
- **Sleep timer** that fades out before it stops.
- **Control by phone** in the home network, off by default. No app and no account: open the address
  shown on the PC and enter the code.
- **A volume ceiling per room** that scenes, the phone and the REST interface respect too, and a room
  fader that keeps the balance between speakers.
- **24 languages** — every official EU language, each fully translated.

**Showing what is playing**

- Title, artist and cover come from the Windows now-playing session, Clementine's network remote, file
  tags, the window title of the player or the file name, and travel with the stream.
- On a television, KlangHub's own [stage](#tv-stage) shows them.

The multi-provider seam is already in place: AirPlay and Snapcast endpoints are **discovered and
classified**, and are deliberately not playable — see the roadmap.

## Architecture

```
KlangHub (WinForms shell, Orchestrator)
   │
   ├─► ICastProvider ── CompositeCastProvider
   │                       ├─ ChromecastProvider   full session
   │                       ├─ SnapcastProvider     discovery only
   │                       └─ AirPlayProvider      discovery only
   │
   ├─► IAudioCaptureEngine → IAudioSink[] → IAudioEncoder → local HTTP
   │
   └─◄ IPlaybackSession    play · pause · stop · volume · mute · status

KlangHub.Core       contracts and rules — no Windows, no UI, no protocol
KlangHub.Platform   Chromecast, audio capture and encoding, Windows services
```

Core references nothing, Platform references Core, the app references both, and there is no path
back. A second protocol costs a class and one line in the composition root.

The full picture, including what it deliberately does *not* abstract:
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).

## TV stage

`receiver/` holds a custom CAF v3 web receiver: a cinematic now-playing screen with the track, the
cover and the format, in place of Google's default receiver. It is a separate web page served over
HTTPS, not part of the application binary — audio stays on the native CAF player and never passes
through it.

It shows the position in the track, passes pause, next and previous from the television's remote to
the player on the PC, and after a while lets the cover fill the screen. Track, cover and radio titles
have run on real televisions. Position, remote and the full-screen cover are new in 0.0.2 and so far
only tested in the browser lab (`node tools/stage-lab.mjs`).

The stage needs a registered Cast application id. Without one, Google's default receiver is used.
Setup and current status are in [`receiver/README.md`](receiver/README.md).

## Requirements

- Windows 10 or 11, 64-bit
- A Chromecast / Google Cast device on the same network
- Windows Firewall access for your home network, granted at first start — without it playback
  cannot begin

The shipped build is self-contained; the .NET runtime comes with the installer. Only building from
source needs the SDK.

> Desktop picture and cast audio are never in sync — buffering makes a delay unavoidable. KlangHub is
> a music hub, not a way to put a film's soundtrack on the speakers.

## Install

Download the setup from the **[latest release](https://github.com/finflowly/KlangHub/releases/latest)**
— the file is `KlangHub-0.0.2-Setup.exe`. It installs per user and needs no administrator rights.

**Windows will warn, and that is expected.** The setup is not code-signed; a certificate costs money
this project does not spend. SmartScreen shows *"Windows protected your PC"* — the way through is
**More info → Run anyway**. Anyone who would rather not do that can build from source.

## Build and test

Requires the **.NET 11 SDK**. All projects target `net11.0` or `net11.0-windows10.0.19041.0`; the
Windows SDK target is needed for the Windows now-playing API.

```
dotnet build Source/KlangHub.sln -c Release
dotnet test --project Source/KlangHub.Tests/KlangHub.Tests.csproj
```

The installer is a self-contained publish plus Inno Setup:

```
dotnet publish Source/KlangHub/KlangHub.csproj -c Release -r win-x64 --self-contained true -o publish/KlangHub-0.0.2-win-x64
ISCC.exe installer/KlangHub.iss
```

First cast, network requirements and the errors that show up first:
[`docs/GETTING-STARTED.md`](docs/GETTING-STARTED.md).

## Project layout

| Path | What is in it |
|---|---|
| `Source/KlangHub.Core` | Contracts and rules. No Windows, no UI, no protocol. |
| `Source/KlangHub.Platform` | Chromecast, audio capture and encoding, Windows services. |
| `Source/KlangHub` | The WinForms shell, orchestration and the composition root. |
| `Source/KlangHub.Tests` | More than 1,200 tests across all three, including a privacy check over everything git tracks. |
| `receiver/` | The custom CAF v3 web receiver for the television. |
| `installer/` | The Inno Setup script and its wizard images. |
| `docs/` | Architecture, getting started, casting, and the hard-won notes. |
| `tools/` | PowerShell helpers, including the pre-commit privacy check. |

## Roadmap

- **Now** — measure with a microphone how closely the rooms keep together, and tune from there.
- **Next** — AirPlay 2. Discovery and classification exist; a session needs HomeKit pairing and an
  ALAC/RTP sender.
- **Then** — Snapcast. Discovery exists; a session needs a snapserver feed and JSON-RPC control.
- **Not planned** — Spotify Connect and Tidal Connect.

## Status

Early. Interfaces can still move. Issues about architecture and bugs are welcome; requests for
protocols that are not on the roadmap are not.

**How closely do the rooms play together?** On its first evening with a speaker, a soundbar and a
television, the reported positions stayed within about 30 ms of each other once the rooms had settled. That
is what the devices report, not what a microphone heard, and every amplifier adds a delay of its own. So each
room also has a delay you can set yourself, with quiet clicks to compare rooms. If you need rooms that are
perfectly together today, a speaker group from the Google Home app is still the best choice, and
KlangHub casts to it like to any speaker.

## Contributing

How this project works — test first, new text in all 24 languages, and the rule that matters most in
a public repository — is in [CONTRIBUTING.md](CONTRIBUTING.md).

Security issues: please do not open a public issue. [SECURITY.md](SECURITY.md) explains the way.

## License

MIT — see [LICENSE](LICENSE) for the full text and attribution. The codebase began as a fork of a
Chromecast audio streamer by **SamDel** (MIT). Bundled third-party components and their licenses are
listed in [`docs/THIRD-PARTY-LICENSES.md`](docs/THIRD-PARTY-LICENSES.md).

## Trademarks and independence

KlangHub is an independent open-source project with **no connection to Google, Apple, Spotify,
Samsung or Harman**, and is neither endorsed nor certified by any of them. Product and protocol names
are used descriptively, to say which devices the application works with.

- **Chromecast**, **Google Cast** and **Google Home** are trademarks of Google LLC.
- **AirPlay** is a trademark of Apple Inc. KlangHub **discovers** AirPlay devices from their open
  mDNS announcements and sends **no** AirPlay audio stream. Doing so would require Apple's pairing
  scheme and MFi licensing — neither is implemented here, and neither is circumvented.
- **Spotify** and **Spotify Connect** are trademarks of Spotify AB. KlangHub does **not** support
  Spotify Connect.
- **Snapcast** is a project by Johannes Pohl (GPL-3.0). KlangHub discovers Snapcast endpoints;
  control is not implemented. No Snapcast code is used or linked.
