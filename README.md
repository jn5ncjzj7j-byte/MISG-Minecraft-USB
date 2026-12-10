# MISG Minecraft Server USB

A portable Windows application for hosting Minecraft Java Edition, Bedrock Edition, or both from a USB drive.

## Current status

The development build provides a portable Windows dashboard and a graphical installation wizard. The wizard changes its software choices based on the selected edition: Java shows the Java server software catalog; Bedrock shows Bedrock server engines; Both creates one Java server profile and limits the Java software choices to Paper or Fabric for the planned Geyser crossplay setup. It also collects a profile name and Minecraft version, estimates required USB space, checks available drive space, copies server files to the USB, and installs the matching Java runtime. The dashboard provides server start/stop controls and live console output. After installation, MISG displays an optional Playit onboarding screen with buttons explaining Playit, opening setup instructions, and opening the official download page. Installation never starts the Minecraft server automatically; the user must start it from the dashboard. Playit is a separate third-party service and is not installed or configured automatically by MISG. Automatic downloads and Geyser/Floodgate provisioning are not yet available in this build.

For Java Edition, MISG is designed to download a matching Eclipse Temurin Java runtime and keep it inside the USB drive. The host PC does not need a separate Java installation. Java runtimes are stored in `data/runtimes` and reused by compatible server profiles.

This is an early development build. It does not silently execute when a USB is inserted. Windows requires the user to open the launcher. Keep the USB connected while a server is running.

## Requirements

### USB drive space

These are planning estimates, not hard limits. Actual usage depends on the Minecraft version, server software, world size, plugins, mods, and backups.

| USB capacity | Recommendation |
|---|---|
| 2 GB | Bare minimum for the launcher, one edition, and a small fresh server. Very little room for worlds or backups. |
| 8 GB | Recommended minimum for normal use with one server and some world data. |
| 16 GB or more | Best choice if you want Java and Bedrock, multiple server profiles, larger worlds, plugins, or backups. |

Use a USB 3.0 or faster drive for better loading and world-save performance. A quality USB flash drive or portable SSD is preferable to a very slow drive. Leave free space for world growth; worlds and backups can become much larger over time. If you host both editions, allow extra space for each server and its world.

### Host PC specifications

| Component | Minimum for a small server | Recommended |
|---|---|---|
| Operating system | Windows 10/11, 64-bit | Windows 11, 64-bit |
| CPU | Modern 2-core CPU | Modern 4-core CPU or better |
| RAM | 4 GB system RAM | 8–16 GB system RAM |
| Storage | USB drive with free space | USB 3.0 or portable SSD |
| Network | Stable internet or local network | Wired Ethernet connection |

These are general starting points for a small server, not guarantees. More players, view distance, mods, plugins, and world generation need more CPU and memory. Hosting Java and Bedrock at the same time needs additional resources. The PC must stay powered on and connected to the network while people play.

The current Java launcher settings allocate 1 GB minimum and 2 GB maximum heap to the Java server. The operating system and other apps need additional RAM. A PC with only 4 GB total RAM may struggle, so 8 GB or more is strongly recommended.

### Software and setup

- Windows 10 or Windows 11 (x64)
- Internet connection for the first Java runtime download and server-file acquisition
- Java Edition: a server JAR you are permitted to use; MISG downloads the required Java runtime to the USB
- Bedrock Edition: the official Bedrock Dedicated Server package for Windows
- Windows Firewall permission for the server network connection, when prompted

After the required files and Java runtime are on the USB, Java hosting can run without a separate Java installation on the PC. The first download still requires internet access.

## Run from source

1. Install the .NET 8 SDK.
2. Open a terminal in the repository.
3. Run `dotnet run --project src/MISG.Host/MISG.Host.csproj`.

## Portable USB layout

The application stores its data beside the executable:

```
MISG-MINECRAFT/
  MISG.Host.exe
  data/
    profiles/
    runtimes/
    backups/
    logs/
    config/
```

Stop the server and wait for it to exit before ejecting the USB.

## Java runtime compatibility

MISG chooses a Java runtime major version from the Minecraft version entered for the Java profile:

- Minecraft 1.20.5 and newer: Java 21
- Minecraft 1.18 through 1.20.4: Java 17
- Minecraft 1.17: Java 16
- Older versions: Java 8

The runtime is downloaded from the Eclipse Adoptium API for Windows x64. The first download requires internet access. After it is stored on the USB, that runtime can be reused offline on compatible Windows x64 computers.

## Supported server types

- Java: imports a server JAR and launches it with the USB-local Java runtime.
- Bedrock: imports the Windows dedicated-server executable and launches it.
- Both: creates one Java server profile, with Paper or Fabric selected for the intended Geyser-based Bedrock crossplay configuration. This build records the crossplay preference but does not yet download or install Geyser/Floodgate, so crossplay is not ready until that integration is implemented.

MISG does not bundle Minecraft server binaries. Obtain server software from its official publisher and comply with its terms.

## Security and networking

A server may be reachable by other devices on your local network. Only share your address with people you trust. Router port forwarding is not configured automatically. An optional Playit onboarding screen explains how Playit can provide a public connection address without router port forwarding. Playit must be installed and configured separately. Windows Firewall may ask for permission when a server starts.

## Build

```powershell
dotnet publish src/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

## Roadmap

- [x] Portable data directory
- [x] Java / Bedrock / Both selection
- [x] Import local server files
- [x] Start and stop server processes
- [x] Live console output
- [x] USB-local Java runtime manager
- [ ] Geyser and Floodgate installation/configuration for Paper and Fabric crossplay\n- [ ] Official version-aware server downloads
- [ ] Server properties editor
- [ ] Scheduled and one-click world backups
- [ ] Resource usage and player status
- [ ] Automated USB safe-eject workflow

## Disclaimer

MISG Minecraft Server USB is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.
