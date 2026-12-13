# MISG Minecraft Server USB

A portable Windows application for hosting Minecraft Java Edition, Bedrock Edition, or both from a USB drive.

## Current status

The Windows download contains a single-file bootstrap installer named `MISG.Setup.exe`. Run it, choose a USB destination, and select Download and Install. The installer downloads the latest published MISG package in the background, verifies its SHA-256 checksum, extracts it temporarily, and installs the complete MISG application to the USB. Users do not need to download or extract the ZIP manually. The USB contains `MISG.Host.exe` and all required application assets after installation.

The installed `MISG.Host.exe` manages Minecraft servers. The setup application can also copy an existing MISG USB to another USB, repair or update an installation, and create Desktop, Start Menu, and USB shortcuts. Desktop and Start Menu launchers search removable drive letters for the MISG marker, so they can find the installation after Windows changes its drive letter.

On first setup, MISG asks where to store server profiles, worlds, backups, downloads, and Java runtimes. Java setup downloads supported Vanilla, Paper, or Fabric server files and the matching portable Java runtime. Both editions creates a Java Paper or Fabric profile and downloads Geyser and Floodgate. Standalone Bedrock server setup currently imports an already extracted official Bedrock Dedicated Server folder; automatic standalone Bedrock package downloads are not implemented. The Java setup requires explicit EULA acceptance. The optional automation system lets users right-click one server profile and set it as the single automatic server. The Settings window can enable or disable automatic server startup and install a small Windows USB monitor in the current user's Local AppData folder. When Windows starts, that monitor waits for a MISG USB drive, reads its automation settings, and launches MISG with the selected server when the USB is connected. MISG's server profiles, worlds, runtimes, mods, plugins, and backups remain on the USB; only the small drive-detection monitor and its Startup shortcut are stored on the PC. Disabling Windows startup removes the shortcut.

## Requirements

### USB drive space

| USB capacity | Recommendation |
|---|---|
| 2 GB | Bare minimum for one small fresh server. |
| 8 GB | Recommended minimum for normal use with one server and some world data. |
| 16 GB or more | Best choice for Java and Bedrock, multiple profiles, larger worlds, plugins, mods, or backups. |

Use a USB 3.0 or faster drive. A portable SSD is preferable for large worlds and frequent writes.

### Host PC specifications

| Component | Minimum | Recommended |
|---|---|---|
| Operating system | Windows 10/11, 64-bit | Windows 11, 64-bit |
| CPU | Modern 2-core CPU | Modern 4-core CPU or better |
| RAM | 4 GB | 8–16 GB |
| Storage | USB drive with free space | USB 3.0 or portable SSD |
| Network | Stable internet or local network | Wired Ethernet |

## Download and install

1. Download only `MISG.Setup.exe` from the latest GitHub Actions build artifact or versioned GitHub Release.
2. Run `MISG.Setup.exe` on a Windows x64 PC.
3. Choose the USB drive and press **Download and Install**.
4. The setup downloads and verifies the application package automatically. It uses a temporary folder on the PC and removes it after installation.
5. Open MISG from the USB or use the shortcut you selected.

A versioned GitHub Release must be published for the bootstrap installer to find the latest package. The installer requires an internet connection for the initial download. It does not need administrator access for a normal user-writable USB folder.

## Windows publisher trust and code signing

MISG supports optional free self-signed Authenticode signing. The build workflow signs `MISG.Setup.exe`, `MISG.Host.exe`, and `MISG.Agent.exe` when the repository's `MISG_SIGNING_CERTIFICATE_BASE64` and `MISG_SIGNING_CERTIFICATE_PASSWORD` Actions secrets are configured. It also publishes the public `MISG-CodeSigning.cer` certificate with tagged releases. Without those secrets, builds remain unsigned. A self-signed certificate is not trusted by Windows automatically: each user must deliberately install the matching public certificate into the Current User Trusted Root Certification Authorities and Trusted Publishers stores. SmartScreen reputation warnings may still appear. See [Code signing setup](docs/CODE-SIGNING.md) for certificate creation and configuration. Never upload the private PFX file or its password to the repository.

## วิธีตั้งค่า Certificate ให้ Windows รู้จักผู้พัฒนา (ภาษาไทย)

ส่วนนี้เป็นคู่มือสำหรับผู้ที่ต้องการเซ็นชื่อไฟล์ `MISG.Setup.exe`, `MISG.Host.exe` และ `MISG.Agent.exe` ด้วย Certificate ของโปรเจกต์ MISG วิธีนี้ไม่เสียค่าใช้จ่าย แต่เป็น Self-signed Certificate ซึ่ง Windows เครื่องอื่นจะยังไม่เชื่อถือโดยอัตโนมัติ และอาจยังแสดงคำเตือน SmartScreen ได้

### สิ่งที่ต้องเตรียม

- คอมพิวเตอร์ Windows ที่เชื่อถือได้สำหรับสร้าง Certificate
- สิทธิ์เข้าถึง Repository นี้บน GitHub
- รหัสผ่านที่คาดเดายากสำหรับป้องกันไฟล์ PFX

**หมายเหตุ:** ขั้นตอนสร้าง Certificate และแปลงไฟล์ PFX เป็น Base64 ต้องทำบน Windows ที่มี PowerShell และไฟล์โปรเจกต์อยู่ ไม่สามารถทำขั้นตอนนี้โดยตรงในแอป iPad ได้

### ขั้นตอนที่ 1: ดาวน์โหลดโปรเจกต์ลง Windows

1. เปิด Repository นี้บน GitHub
2. กด **Code → Download ZIP**
3. แตกไฟล์ ZIP ลงในโฟลเดอร์บนคอมพิวเตอร์
4. เปิด PowerShell ในโฟลเดอร์หลักของโปรเจกต์

### ขั้นตอนที่ 2: สร้าง Certificate

รันคำสั่งนี้ใน PowerShell:

```powershell
.\scripts\New-MisgSigningCertificate.ps1
```

หาก Windows ป้องกันการรันสคริปต์ ให้เปิด PowerShell สำหรับผู้ใช้ปัจจุบันและรันคำสั่งนี้ก่อน แล้วจึงลองคำสั่งด้านบนอีกครั้ง:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

สคริปต์จะขอให้ตั้งรหัสผ่านสำหรับไฟล์ PFX จากนั้นจะสร้างไฟล์ไว้ที่:

```text
%USERPROFILE%\MISG-CodeSigning\
```

จะได้ไฟล์ 2 ไฟล์:

- `MISG-CodeSigning.pfx` — มี Private Key ใช้สำหรับเซ็นไฟล์ ต้องเก็บเป็นความลับ ห้ามใส่ใน GitHub Repository, Release หรือส่งให้ผู้อื่น
- `MISG-CodeSigning.cer` — Public Certificate ใช้ให้ Windows นำไปตั้งค่าความเชื่อถือได้

### ขั้นตอนที่ 3: แปลง PFX เป็น Base64

เปิด PowerShell แล้ววางคำสั่งนี้:

```powershell
$path = "$env:USERPROFILE\MISG-CodeSigning\MISG-CodeSigning.pfx"
[Convert]::ToBase64String([IO.File]::ReadAllBytes($path)) | Set-Clipboard
```

กด Enter แล้วข้อความ Base64 จะถูกคัดลอกไว้ใน Clipboard โดยอัตโนมัติ อย่าส่งข้อความนี้ให้ผู้อื่น เพราะเป็นข้อมูลของ Private Key

### ขั้นตอนที่ 4: เพิ่ม GitHub Actions Secrets

1. เปิดหน้า Repository บน GitHub
2. เข้า **Settings → Secrets and variables → Actions**
3. กด **New repository secret**
4. สร้าง Secret ตัวแรก:
   - **Name:** `MISG_SIGNING_CERTIFICATE_BASE64`
   - **Secret:** วางข้อความ Base64 ที่คัดลอกไว้
5. สร้าง Secret ตัวที่สอง:
   - **Name:** `MISG_SIGNING_CERTIFICATE_PASSWORD`
   - **Secret:** ใส่รหัสผ่านที่ตั้งไว้ตอนสร้าง PFX

ห้ามใส่ค่าเหล่านี้ลงในไฟล์โค้ด, README, Issue หรือ Pull Request

### ขั้นตอนที่ 5: ให้ GitHub Actions เซ็นไฟล์

เมื่อมีการรัน Workflow หลังจากตั้ง Secrets ทั้งสองตัวแล้ว ระบบจะนำ PFX มาเซ็นไฟล์ Setup, Host และ Agent พร้อมตรวจสอบลายเซ็น และแนบไฟล์ Public Certificate (`MISG-CodeSigning.cer`) ไปกับ Release ที่สร้างจาก Tag

หากยังไม่ได้ตั้ง Secrets ทั้งสองตัว Workflow จะสร้างไฟล์แบบไม่เซ็นชื่อ ซึ่งไม่ได้หมายความว่าการ Build ล้มเหลว

### ขั้นตอนที่ 6: ตั้งค่าให้ Windows เชื่อถือ Certificate

ทำขั้นตอนนี้เฉพาะเมื่อคุณตรวจสอบแล้วว่าไฟล์ `MISG-CodeSigning.cer` มาจาก Release ที่เชื่อถือได้ของโปรเจกต์:

1. ดาวน์โหลด `MISG-CodeSigning.cer` จาก Release
2. เปิดไฟล์ แล้วกด **Install Certificate**
3. เลือก **Current User**
4. เลือก **Place all certificates in the following store**
5. เลือก **Trusted Root Certification Authorities** แล้วทำตามขั้นตอนจนเสร็จ
6. เปิดไฟล์ CER และติดตั้งซ้ำอีกครั้ง โดยเลือก Store เป็น **Trusted Publishers**

การตั้งค่านี้มีผลกับบัญชี Windows ที่ติดตั้ง Certificate เท่านั้น เครื่องอื่นและบัญชีผู้ใช้อื่นต้องตั้งค่าแยกกัน อย่าติดตั้ง Certificate จากผู้เผยแพร่ที่ไม่รู้จัก

### ข้อจำกัดที่ควรรู้

- Self-signed Certificate ไม่ทำให้ Windows ทุกเครื่องเชื่อถือ MISG โดยอัตโนมัติ
- การติดตั้ง Public Certificate เป็นการเปลี่ยนการตั้งค่าความเชื่อถือของ Windows ผู้ใช้ต้องตัดสินใจเอง
- SmartScreen ใช้ระบบชื่อเสียงของไฟล์แยกจากการตรวจสอบลายเซ็น ดังนั้นอาจยังมีคำเตือนได้
- เก็บ PFX และรหัสผ่านไว้ให้ปลอดภัย และใช้ PFX เดิมสำหรับ Release ในอนาคต
- การเซ็นชื่อยืนยันว่าไฟล์ถูกเซ็นด้วย Private Key ที่ตรงกันและไม่มีการเปลี่ยนแปลงหลังเซ็น ไม่ได้ยืนยันว่าโปรแกรมปลอดภัยหรือได้รับการรับรองจาก Microsoft

## Portable USB layout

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

## Server software

- Java: downloads supported Vanilla, Paper, or Fabric server files and a matching USB-local Java runtime.
- Bedrock: imports an extracted official Bedrock Dedicated Server folder.
- Both: creates a Java Paper or Fabric profile and installs Geyser and Floodgate for Bedrock crossplay.

MISG does not bundle Minecraft server binaries. Obtain server software from its official publisher and comply with its terms.

## Networking and Playit

A server may be reachable by other devices on the local network. Router port forwarding is not configured automatically. The optional Playit onboarding explains how to use the third-party service; users still need to sign in and configure their own tunnel. Windows Firewall may ask for permission when a server starts.

## Build

```powershell
dotnet publish src/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish src/MISG.Agent/MISG.Agent.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish src/MISG.Setup/MISG.Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o setup-publish
```

## Roadmap

- [x] Single-file bootstrap installer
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

## Disclaimer

MISG Minecraft Server USB is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.
