# MISG Minecraft Server USB

A portable Windows application for hosting Minecraft Java Edition, Bedrock Edition, or both from a USB drive.

## Current status

The first development build provides a portable Windows dashboard, edition selection, profile creation, local server-file import, server start/stop controls, live console output, and USB-local configuration storage.

This is an early development build. It does not silently execute when a USB is inserted. Windows requires the user to open the launcher. Keep the USB connected while a server is running.

## Requirements

- Windows 10 or Windows 11 (x64)
- .NET 8 Desktop Runtime for framework-dependent builds; the release workflow publishes a self-contained build
- Java Edition: a compatible Java runtime installed on Windows and a server JAR you are permitted to use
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
    backups/
    logs/
    config/
```

Stop the server and wait for it to exit before ejecting the USB.

## Supported server types

- Java: imports a server JAR and launches it with Java.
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
- [ ] Version-aware server downloads from official sources
- [ ] Server properties editor
- [ ] Scheduled and one-click world backups
- [ ] Resource usage and player status
- [ ] Automated USB safe-eject workflow

## Disclaimer

MISG Minecraft Server USB is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.
