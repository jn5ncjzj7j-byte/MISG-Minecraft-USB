# MISG Blood Edition

This is an experimental native Windows interface prototype built with Blood. It is separate from the production C#/.NET application and does not yet control real Minecraft servers.

## Current interface

- Opens a persistent native desktop window instead of printing to a console and exiting.
- Includes Home, Servers and Settings navigation.
- Shows the current experimental integration status.
- Uses Blood's native UI package.

## Build

The GitHub Actions workflow downloads and verifies the pinned Blood compiler, installs the native UI dependency, checks and tests the project, and builds `misg-blood-smoke.exe`.

The CI runner compiles the application but does not launch its interactive window. Each successful workflow run uploads `misg-blood-edition-windows-x64` as a 14-day Actions artifact so the executable can be downloaded for Windows desktop checks. Actual window behavior must be verified on a Windows desktop.

## Toolchain

The experiment pins Blood v0.0.30. Blood is early pre-alpha and Windows x86-64 support is experimental.

## Scope

This prototype verifies the native Blood UI runtime and provides an initial MISG interface shell. Server discovery, server start/stop, downloads, console, backups and other production management features are not connected yet.
