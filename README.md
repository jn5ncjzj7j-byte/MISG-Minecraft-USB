<details>
<summary>MISG Minecraft Server USB</summary>

> **Language:** [English](README.md) · [ภาษาไทย](README.th.md)

A portable Windows application for hosting Minecraft Java Edition, Bedrock Edition, or both from a USB drive.

<details>
<summary>Current status</summary>

The Windows download contains a single-file bootstrap installer named `MISG.Setup.exe`. Run it, choose a USB destination, and select Download and Install. The installer downloads the latest published MISG package in the background, verifies its SHA-256 checksum, extracts it temporarily, and installs the complete MISG application to the USB. Users do not need to download or extract the ZIP manually. The USB contains `MISG.Host.exe` and all required application assets after installation.

The installed `MISG.Host.exe` manages Minecraft servers. The setup application can also copy an existing MISG USB to another USB, repair or update an installation, and create Desktop, Start Menu, and USB shortcuts. Desktop and Start Menu launchers search removable drive letters for the MISG marker, so they can find the installation after Windows changes its drive letter.

On first setup, MISG asks where to store server profiles, worlds, backups, downloads, and Java runtimes. Java setup downloads supported Vanilla, Paper, or Fabric server files and the matching portable Java runtime. Both editions creates a Java Paper or Fabric profile and downloads Geyser and Floodgate. Standalone Bedrock server setup currently imports an already extracted official Bedrock Dedicated Server folder; automatic standalone Bedrock package downloads are not implemented. The Java setup requires explicit EULA acceptance. The optional automation system lets users right-click one server profile and set it as the single automatic server. The Settings window can enable or disable automatic server startup and install a small Windows USB monitor in the current user's Local AppData folder. When Windows starts, that monitor waits for a MISG USB drive, reads its automation settings, and launches MISG with the selected server when the USB is connected. MISG's server profiles, worlds, runtimes, mods, plugins, and backups remain on the USB; only the small drive-detection monitor and its Startup shortcut are stored on the PC. Disabling Windows startup removes the shortcut.

</details>

<details>
<summary>Platform scope and repository architecture</summary>

MISG is maintained in one repository. The current release target is **Windows only**. All Windows application source projects are grouped under `Windows/`: `MISG.Host`, `MISG.Agent`, and `MISG.Setup`. The build workflow and documentation remain at the repository root.

Linux is a possible future target. When Linux support is started, it should be added inside this repository as a separate platform implementation. Shared server-management logic should be extracted or reused where it is genuinely platform-independent, while installers, process management, file-system integration, and desktop integration remain platform-specific. Do not add placeholder Linux binaries or claim Linux support before they are implemented and tested.

macOS is not currently planned. iOS and iPadOS are separate app platforms and are not part of the current Windows USB application.

</details>

<details>
<summary>Requirements</summary>

<details>
<summary>USB drive space</summary>

| USB capacity | Recommendation |
|---|---|
| 2 GB free space | Minimum starting point for the app and a small, fresh server. Larger worlds or extra software may need more. |
| 8 GB free space or more | Recommended for normal use with a server and some world data. |
| 16 GB free space or more | Best choice for Java and Bedrock, multiple profiles, larger worlds, plugins, mods, or backups. |

The installer displays this requirement before installation. These are free-space guidelines, not a guarantee that every server configuration will fit.

Use a USB 3.0 or faster drive. A portable SSD is preferable for large worlds and frequent writes.

</details>

<details>
<summary>Host PC specifications</summary>

| Component | Minimum | Recommended |
|---|---|---|
| Operating system | Windows 10/11, 64-bit | Windows 11, 64-bit |
| CPU | Modern 2-core CPU | Modern 4-core CPU or better |
| RAM | 4 GB | 8–16 GB |
| Storage | USB drive with free space | USB 3.0 or portable SSD |
| Network | Stable internet or local network | Wired Ethernet |

</details>

</details>

<details>
<summary>Download and install</summary>

1. Download only `MISG.Setup.exe` from the latest GitHub Actions build artifact or versioned GitHub Release.
2. Run `MISG.Setup.exe` on a Windows x64 PC.
3. Choose the USB drive and press **Download and Install**.
4. The setup downloads and verifies the application package automatically. It uses a temporary folder on the PC and removes it after installation.
5. Open MISG from the USB or use the shortcut you selected.

A versioned GitHub Release must be published for the bootstrap installer to find the latest package. The installer requires an internet connection for the initial download. It does not need administrator access for a normal user-writable USB folder.

</details>

<details>
<summary>Portable USB layout</summary>

The application and its data are stored on the USB:

```
MISG/
  MISG.Host.exe
  MISG-PORTABLE.ID
  data/
    profiles/
    runtimes/
    backups/
    logs/
    config/
```

Stop the server and wait for it to exit before ejecting the USB.

</details>

<details>
<summary>Server software</summary>

- Java: downloads supported Vanilla, Paper, or Fabric server files and a matching USB-local Java runtime.
- Bedrock: imports an extracted official Bedrock Dedicated Server folder.
- Both: creates a Java Paper or Fabric profile and installs Geyser and Floodgate for Bedrock crossplay.

MISG does not bundle Minecraft server binaries. Obtain server software from its official publisher and comply with its terms.

</details>

<details>
<summary>Networking and Playit</summary>

A server may be reachable by other devices on the local network. Router port forwarding is not configured automatically. The optional Playit onboarding explains how to use the third-party service; users still need to sign in and configure their own tunnel. Windows Firewall may ask for permission when a server starts.

</details>

<details>
<summary>Build</summary>

Run these commands from the repository root in PowerShell:

```powershell
dotnet publish Windows/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Agent/MISG.Agent.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Setup/MISG.Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o setup-publish
```

</details>

<details>
<summary>Roadmap</summary>

**Progress: 67% (10/15 items complete)**

- [x] Single-file Windows bootstrap installer
- [x] Automatic package download and SHA-256 verification
- [x] Install complete application to USB
- [x] USB-to-USB copy
- [x] Desktop, Start Menu, and USB launchers with drive-letter discovery
- [x] Tagged release package publishing
- [x] One selected automatic server profile
- [x] In-app automation settings and background tray mode
- [x] Windows sign-in startup shortcut
- [x] USB detection while MISG is running
- [ ] Automatic official Bedrock server downloads
- [ ] Additional Java server software installers
- [ ] Server properties editor
- [ ] Scheduled world backups
- [ ] Linux platform implementation (future; not currently supported)

</details>

<details>
<summary>Disclaimer</summary>

MISG Minecraft Server USB is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.

</details>

</details>
