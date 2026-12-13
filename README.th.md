# MISG Minecraft Server USB

> **ภาษา / Language:** [English](README.md) · [ภาษาไทย](README.th.md)

โปรแกรม Windows แบบพกพาสำหรับเปิดเซิร์ฟเวอร์ Minecraft Java Edition, Bedrock Edition หรือทั้งสองแบบจาก USB

## สถานะปัจจุบัน

ไฟล์ติดตั้ง Windows ใช้ไฟล์เดียวชื่อ `MISG.Setup.exe` เปิดโปรแกรม เลือก USB แล้วกดดาวน์โหลดและติดตั้ง ตัวติดตั้งจะดาวน์โหลดแพ็กเกจ MISG รุ่นล่าสุด ตรวจสอบค่า SHA-256 แตกไฟล์ไว้ในโฟลเดอร์ชั่วคราว แล้วติดตั้งโปรแกรมทั้งหมดลง USB โดยอัตโนมัติ ผู้ใช้ไม่จำเป็นต้องดาวน์โหลดหรือแตก ZIP เอง

หลังติดตั้ง USB จะมี `MISG.Host.exe` และไฟล์ที่จำเป็นสำหรับแอป ตัวติดตั้งยังสามารถคัดลอก MISG จาก USB หนึ่งไปยังอีก USB หนึ่ง ซ่อมแซมหรืออัปเดตการติดตั้ง และสร้างทางลัดบน Desktop, Start Menu และ USB ได้ ทางลัดบน Desktop และ Start Menu จะค้นหาไดรฟ์ USB ใหม่ได้ แม้ Windows จะเปลี่ยนอักษรไดรฟ์

เมื่อเริ่มตั้งค่าครั้งแรก MISG จะถามตำแหน่งจัดเก็บโปรไฟล์เซิร์ฟเวอร์ โลกเกม สำรองข้อมูล ไฟล์ดาวน์โหลด และ Java Runtime โดยข้อมูลเหล่านี้จะอยู่บน USB

- Java: ดาวน์โหลดเซิร์ฟเวอร์ Vanilla, Paper หรือ Fabric และ Java Runtime ที่ตรงกับเวอร์ชัน
- ทั้ง Java และ Bedrock: สร้างเซิร์ฟเวอร์ Java แบบ Paper หรือ Fabric พร้อมติดตั้ง Geyser และ Floodgate เพื่อให้ Bedrock เข้าเล่นได้
- Bedrock อย่างเดียว: ปัจจุบันต้องนำเข้าโฟลเดอร์ Bedrock Dedicated Server ที่แตกไฟล์แล้ว ยังไม่มีระบบดาวน์โหลดแพ็กเกจ Bedrock อัตโนมัติ

การตั้งค่าเซิร์ฟเวอร์ Java ต้องให้ผู้ใช้ยอมรับ EULA ด้วยตนเอง ระบบอัตโนมัติแบบเลือกเซิร์ฟเวอร์หนึ่งรายการสามารถตั้งค่าได้จากเมนูคลิกขวาที่โปรไฟล์ และเปิดหรือปิดได้ใน Settings โปรแกรมตรวจจับ USB ขนาดเล็กสำหรับ Windows จะอยู่ในโฟลเดอร์ Local AppData ของคอมพิวเตอร์ เพื่อรอเปิด MISG เมื่อพบ USB ที่ตั้งค่าไว้ ส่วนข้อมูลเซิร์ฟเวอร์ โลกเกม Runtime ม็อด ปลั๊กอิน และข้อมูลสำรองจะอยู่บน USB การปิดการเริ่มพร้อม Windows จะลบทางลัดเริ่มต้นระบบออก

## ความต้องการของระบบ

### พื้นที่ USB

| ความจุ USB | คำแนะนำ |
|---|---|
| พื้นที่ว่าง 2 GB | ขั้นต่ำเบื้องต้นสำหรับตัวแอปและเซิร์ฟเวอร์ใหม่ขนาดเล็กหนึ่งเซิร์ฟเวอร์ การตั้งค่าที่ใหญ่กว่านี้อาจต้องใช้พื้นที่เพิ่ม |
| พื้นที่ว่าง 8 GB ขึ้นไป | แนะนำสำหรับใช้งานทั่วไปและเก็บข้อมูลโลกเกม |
| พื้นที่ว่าง 16 GB ขึ้นไป | เหมาะที่สุดสำหรับ Java และ Bedrock หลายโปรไฟล์ โลกขนาดใหญ่ ม็อด ปลั๊กอิน และข้อมูลสำรอง |

ตัวติดตั้งจะแสดงคำแนะนำเรื่องพื้นที่ก่อนติดตั้ง ตัวเลขนี้เป็นแนวทางของพื้นที่ว่าง ไม่ได้รับประกันว่าเซิร์ฟเวอร์ทุกรูปแบบจะใช้พื้นที่เพียงเท่านี้

แนะนำ USB 3.0 หรือเร็วกว่า หากมีโลกเกมขนาดใหญ่และมีการเขียนข้อมูลบ่อย ควรใช้ Portable SSD

### คอมพิวเตอร์ที่ใช้เปิดเซิร์ฟเวอร์

| อุปกรณ์ | ขั้นต่ำ | แนะนำ |
|---|---|---|
| ระบบปฏิบัติการ | Windows 10/11 แบบ 64-bit | Windows 11 แบบ 64-bit |
| CPU | 2 คอร์รุ่นใหม่ | 4 คอร์หรือดีกว่า |
| RAM | 4 GB | 8–16 GB |
| พื้นที่จัดเก็บ | USB ที่มีพื้นที่ว่าง | USB 3.0 หรือ Portable SSD |
| เครือข่าย | อินเทอร์เน็ตหรือเครือข่ายภายในที่เสถียร | Ethernet แบบสาย |

## ดาวน์โหลดและติดตั้ง

1. ดาวน์โหลดเฉพาะไฟล์ `MISG.Setup.exe` จาก GitHub Actions Artifact รุ่นล่าสุด หรือ GitHub Release ที่เผยแพร่แล้ว
2. เปิด `MISG.Setup.exe` บนคอมพิวเตอร์ Windows x64
3. เลือก USB แล้วกด **Download and Install**
4. โปรแกรมจะดาวน์โหลดและตรวจสอบแพ็กเกจโดยอัตโนมัติ โดยใช้โฟลเดอร์ชั่วคราวบนคอมพิวเตอร์และลบออกหลังติดตั้ง
5. เปิด MISG จาก USB หรือใช้ทางลัดที่เลือกไว้

ตัวติดตั้งแบบเริ่มต้นต้องมี GitHub Release ที่เผยแพร่แล้ว เพื่อให้ค้นหาแพ็กเกจรุ่นล่าสุดได้ และต้องเชื่อมต่ออินเทอร์เน็ตในระหว่างดาวน์โหลดครั้งแรก โดยปกติไม่ต้องใช้สิทธิ์ Administrator หาก USB อนุญาตให้เขียนไฟล์ได้

## ตั้งค่า Certificate ให้ Windows รู้จักผู้พัฒนา

ส่วนนี้อธิบายการเซ็นชื่อไฟล์ `MISG.Setup.exe`, `MISG.Host.exe` และ `MISG.Agent.exe` ด้วย Self-signed Certificate ของ MISG วิธีนี้ไม่เสียค่าใช้จ่าย แต่ Windows เครื่องอื่นจะยังไม่เชื่อถือโดยอัตโนมัติ และอาจยังแสดงคำเตือน SmartScreen ได้

### สิ่งที่ต้องเตรียม

- คอมพิวเตอร์ Windows ที่เชื่อถือได้และมี PowerShell
- สิทธิ์เข้าถึง Repository นี้บน GitHub
- รหัสผ่านที่คาดเดายากสำหรับไฟล์ PFX

**หมายเหตุ:** การสร้าง Certificate และแปลง PFX เป็น Base64 ต้องทำบนคอมพิวเตอร์ Windows ที่มีไฟล์โปรเจกต์อยู่ ไม่สามารถทำขั้นตอนนี้โดยตรงในแอป iPad ได้

### ขั้นตอนที่ 1: ดาวน์โหลดโปรเจกต์ลง Windows

1. เปิด Repository นี้บน GitHub
2. กด **Code → Download ZIP**
3. แตกไฟล์ ZIP ลงในโฟลเดอร์บนคอมพิวเตอร์
4. เปิด PowerShell ในโฟลเดอร์หลักของโปรเจกต์

### ขั้นตอนที่ 2: สร้าง Certificate

รันคำสั่งนี้:

```powershell
.\scripts\New-MisgSigningCertificate.ps1
```

หาก Windows ป้องกันการรันสคริปต์ ให้เปิด PowerShell สำหรับผู้ใช้ปัจจุบันและรันคำสั่งนี้ก่อน จากนั้นลองคำสั่งด้านบนอีกครั้ง:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

สคริปต์จะขอให้ตั้งรหัสผ่านสำหรับไฟล์ PFX และสร้างไฟล์ไว้ที่:

```text
%USERPROFILE%\MISG-CodeSigning\
```

จะได้ไฟล์ 2 ไฟล์:

- `MISG-CodeSigning.pfx` — มี Private Key สำหรับเซ็นไฟล์ ต้องเก็บเป็นความลับ ห้าม Commit ลง Repository ห้ามแนบใน Release และห้ามส่งให้ผู้อื่น
- `MISG-CodeSigning.cer` — Public Certificate สำหรับนำไปตั้งค่าความเชื่อถือบน Windows

### ขั้นตอนที่ 3: แปลง PFX เป็น Base64

เปิด PowerShell แล้ววางคำสั่งนี้:

```powershell
$path = "$env:USERPROFILE\MISG-CodeSigning\MISG-CodeSigning.pfx"
[Convert]::ToBase64String([IO.File]::ReadAllBytes($path)) | Set-Clipboard
```

กด Enter แล้วข้อความ Base64 จะถูกคัดลอกไว้ใน Clipboard โดยอัตโนมัติ อย่าเผยแพร่ข้อความนี้ เพราะเป็นข้อมูลของ Private Key

### ขั้นตอนที่ 4: เพิ่ม GitHub Actions Secrets

1. เปิดหน้า Repository บน GitHub
2. เข้า **Settings → Secrets and variables → Actions**
3. กด **New repository secret**
4. เพิ่ม Secret ตัวแรก:
   - **Name:** `MISG_SIGNING_CERTIFICATE_BASE64`
   - **Secret:** วางข้อความ Base64 ที่คัดลอกไว้
5. เพิ่ม Secret ตัวที่สอง:
   - **Name:** `MISG_SIGNING_CERTIFICATE_PASSWORD`
   - **Secret:** ใส่รหัสผ่านที่ตั้งไว้ตอนสร้าง PFX

ห้ามใส่ค่าเหล่านี้ลงในไฟล์โค้ด README, Issue หรือ Pull Request

### ขั้นตอนที่ 5: ให้ GitHub Actions เซ็นไฟล์

เมื่อเพิ่ม Secrets ทั้งสองตัวแล้ว Workflow ที่ทำงานครั้งถัดไปจะนำ PFX มาเซ็นไฟล์ Setup, Host และ Agent พร้อมตรวจสอบลายเซ็น และแนบไฟล์ Public Certificate (`MISG-CodeSigning.cer`) ไปกับ Release ที่สร้างจาก Tag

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
- ผู้ใช้ต้องติดตั้ง Public Certificate ด้วยตนเองในแต่ละบัญชี Windows ที่ต้องการให้เชื่อถือผู้พัฒนา
- SmartScreen ใช้ระบบชื่อเสียงของไฟล์แยกจากการตรวจสอบลายเซ็น จึงอาจยังมีคำเตือนได้
- เก็บ PFX และรหัสผ่านไว้ให้ปลอดภัย และใช้ PFX เดิมสำหรับ Release ในอนาคต
- การเซ็นชื่อยืนยันว่าไฟล์ถูกเซ็นด้วย Private Key ที่ตรงกันและไม่มีการเปลี่ยนแปลงหลังเซ็น ไม่ได้ยืนยันว่าโปรแกรมปลอดภัยหรือได้รับการรับรองจาก Microsoft

## โครงสร้าง USB

โปรแกรมและข้อมูลจะถูกเก็บไว้บน USB:

```text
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

หยุดเซิร์ฟเวอร์และรอให้โปรแกรมปิดการทำงานก่อนถอด USB ทุกครั้ง

## ซอฟต์แวร์เซิร์ฟเวอร์

- **Java:** ดาวน์โหลด Vanilla, Paper หรือ Fabric พร้อม Java Runtime ที่ตรงกับเวอร์ชัน
- **Bedrock:** นำเข้าโฟลเดอร์ Bedrock Dedicated Server ที่แตกไฟล์แล้ว
- **ทั้งสองแบบ:** สร้างโปรไฟล์ Java แบบ Paper หรือ Fabric และติดตั้ง Geyser กับ Floodgate เพื่อรองรับผู้เล่น Bedrock

MISG ไม่ได้รวมไฟล์เซิร์ฟเวอร์ Minecraft ไว้ในตัว ผู้ใช้ต้องดาวน์โหลดซอฟต์แวร์เซิร์ฟเวอร์จากผู้เผยแพร่อย่างเป็นทางการและปฏิบัติตามเงื่อนไขการใช้งาน

## เครือข่ายและ Playit

เซิร์ฟเวอร์สามารถเปิดให้เครื่องอื่นในเครือข่ายเดียวกันเชื่อมต่อได้ การตั้งค่า Port Forwarding ของเราเตอร์ไม่ได้ทำโดยอัตโนมัติ ส่วนการแนะนำ Playit เป็นบริการจากบุคคลที่สาม ผู้ใช้ยังต้องลงชื่อเข้าใช้และตั้งค่า Tunnel ของตนเอง Windows Firewall อาจถามสิทธิ์เมื่อเริ่มเซิร์ฟเวอร์

## การ Build

```powershell
dotnet publish src/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish src/MISG.Agent/MISG.Agent.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish src/MISG.Setup/MISG.Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o setup-publish
```

## แผนพัฒนาต่อ

- [x] ตัวติดตั้งแบบไฟล์เดียว
- [x] ดาวน์โหลดแพ็กเกจและตรวจสอบ SHA-256 อัตโนมัติ
- [x] ติดตั้งแอปทั้งหมดลง USB
- [x] คัดลอกข้อมูลจาก USB ไป USB
- [x] ทางลัด Desktop, Start Menu และ USB ที่ค้นหาอักษรไดรฟ์ใหม่ได้
- [x] เผยแพร่แพ็กเกจผ่าน GitHub Release
- [x] เลือกโปรไฟล์เซิร์ฟเวอร์อัตโนมัติได้หนึ่งรายการ
- [x] ตั้งค่าระบบอัตโนมัติและทำงานเบื้องหลังจากในแอป
- [x] ทางลัดเริ่มพร้อม Windows
- [x] ตรวจจับ USB ขณะ MISG ทำงาน
- [ ] ดาวน์โหลดเซิร์ฟเวอร์ Bedrock จากแหล่งทางการอัตโนมัติ
- [ ] เพิ่มตัวติดตั้งซอฟต์แวร์เซิร์ฟเวอร์ Java
- [ ] เครื่องมือแก้ไข server.properties
- [ ] สำรองข้อมูลโลกเกมตามกำหนดเวลา

## ข้อจำกัดความรับผิดชอบ

MISG Minecraft Server USB เป็นโปรเจกต์ชุมชนอิสระ ไม่ได้เป็นพันธมิตรหรือได้รับการรับรองจาก Mojang หรือ Microsoft ชื่อ Minecraft เป็นเครื่องหมายการค้าของ Microsoft
