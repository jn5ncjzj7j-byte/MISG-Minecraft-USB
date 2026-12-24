# MISG Minecraft Server USB

> **Language:** [English](README.md) · [ภาษาไทย](README.th.md)

A portable Windows application for hosting Minecraft Java Edition, Bedrock Edition, or both from a USB drive.

<details>
<summary>Current status</summary>

The current Windows source includes the Host app, USB automation Agent, and single-file Setup app. The Setup app downloads the published package, checks its SHA-256 checksum, and installs it to a selected USB drive. USB copy, repair/update, and removable-drive-aware shortcuts are also implemented in the source.

Server features currently present in the source:

- Java server setup for Vanilla, Paper, Fabric, Purpur, Forge, NeoForge, and Spigot BuildTools, with portable Java runtime setup.
- Official Windows Bedrock Dedicated Server download and import support.
- Both-editions setup using Java Paper or Fabric with Geyser and Floodgate.
- Explicit Minecraft EULA acceptance before creating a Java server.
- Server profile management, console commands, start/stop, and software switching.
- Modrinth project search, mod/plugin installation, and update checks for tracked add-ons.
- Manual world backup, restore, ZIP import/export, and backup retention.
- Server properties, player, datapack, resource-pack, and Java memory settings managers.
- Runtime metrics, USB health checks, port availability checks, crash recovery, and scheduled restarts.
- Playit setup and optional automation for USB detection, Windows sign-in startup, and automatic server startup.
- Download retries, Mojang SHA-1 verification for Vanilla server JARs, and uninstall error logging.

These are source-code implementation claims, not a claim that every feature has passed Windows runtime testing. Bedrock downloads currently calculate and record a SHA-256 value; they do not verify it against a separately published trusted checksum. Download resume is not implemented. Geyser/Floodgate crossplay setup currently supports Paper and Fabric.

**Build status:** GitHub Actions run #164 for the current PR branch completed successfully, including Windows publish and artifact packaging. This confirms that the CI build/publish steps passed; it does not prove the app works on a real PC or USB drive.

**Runtime verification:** Windows installation, server creation/startup, software installers, Bedrock download, backup restore, Playit, automatic restart, USB removal/reconnection, and uninstall still need hands-on Windows testing. No Windows runtime test is claimed as completed.

**Release status:** The workflow is configured to publish a GitHub Release when a version tag is pushed. A successful PR build is not itself a published release.

</details>>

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

**Implementation roadmap: 86% (24 of 28 milestones have source-code implementations).**

The percentage tracks implementation milestones only. It is not a test-pass rate or a release-readiness score. Items marked complete still require Windows runtime verification.

- [x] Windows Host, automation Agent, and Setup application structure
- [x] Portable USB data layout and server profile management
- [x] Single-file bootstrap installer with package SHA-256 verification
- [x] USB-to-USB copy, repair/update, and removable-drive-aware shortcuts
- [x] Java Vanilla, Paper, and Fabric setup with portable Java runtimes
- [x] Purpur, Forge, NeoForge, and Spigot installer paths
- [x] Official Windows Bedrock Dedicated Server download/import path
- [x] Both-editions setup with Geyser and Floodgate for Paper/Fabric
- [x] Explicit EULA acceptance for Java server creation
- [x] Server start/stop, console, profile rename/duplicate/delete, and software manager
- [x] Modrinth search, add-on installation, and tracked add-on update checks
- [x] Manual world backup, restore, ZIP import/export, and retention
- [x] Server properties editor
- [x] Player manager and Java datapack/resource-pack managers
- [x] Java memory settings and runtime metrics display
- [x] Crash recovery and scheduled server restart options
- [x] Playit setup and optional auto-connect
- [x] USB detection and Windows sign-in automation
- [x] USB health and server port availability checks
- [x] Download retries and Mojang SHA-1 verification for Vanilla server JARs
- [x] Uninstall failure logging
- [x] Windows CI build, publish, artifact packaging, and tag-triggered release workflow
- [x] Separate English and Thai documentation with collapsible sections
- [ ] Resume interrupted server/package downloads where the source supports HTTP range requests
- [ ] Verify Bedrock and third-party server downloads against trusted publisher-provided checksums/signatures where available
- [ ] Complete hands-on Windows tests for install, server creation, startup, software switching, backups, Playit, and automation
- [ ] Complete USB portability tests across different PCs, drive letters, reconnects, and uninstall scenarios

</details>>

<details>
<summary>Disclaimer</summary>

MISG Minecraft Server USB is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.

</details>

