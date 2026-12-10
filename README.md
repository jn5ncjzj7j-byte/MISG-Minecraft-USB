# MISG Minecraft Server USB

A portable Windows application for hosting Minecraft Java Edition, Bedrock Edition, or both from a USB drive.

## Current status

The development build provides a portable Windows dashboard, edition selection, profile creation, local server-file import, server start/stop controls, live console output, and USB-local configuration storage.

For Java Edition, MISG is designed to download a matching Eclipse Temurin Java runtime and keep it inside the USB drive. The host PC does not need a separate Java installation. Java runtimes are stored in `data/runtimes` and reused by compatible server profiles.

This is an early development build. It does not silently execute when a USB is inserted. Windows requires the user to open the launcher. Keep the USB connected while a server is running.

## Requirements

- Windows 10 or Windows 11 (x64)
- Internet connection for the first Java runtime download
- Java Edition: a server JAR you are permitted to use; MISG downloads the required Java runtime to the USB
- Bedrock Edition: the official Bedrock Dedicated Server package for Windows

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
- Both: creates separate Java and Bedrock profiles. They run as separate processes and use separate ports/configurations.

MISG does not bundle Minecraft server binaries. Obtain server software from its official publisher and comply with its terms.

## Security and networking

A server may be reachable by other devices on your local network. Only share your address with people you trust. Router port forwarding is not configured automatically. Windows Firewall may ask for permission when a server starts.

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
- [ ] Official version-aware server downloads
- [ ] Server properties editor
- [ ] Scheduled and one-click world backups
- [ ] Resource usage and player status
- [ ] Automated USB safe-eject workflow

## Disclaimer

MISG Minecraft Server USB is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.
