# MISG Minecraft Server USB

> **ภาษา / Language:** [English](README.md) · [ภาษาไทย](README.th.md)

โปรแกรม Windows แบบพกพาสำหรับเปิดเซิร์ฟเวอร์ Minecraft Java Edition, Bedrock Edition หรือทั้งสองแบบจาก USB

<details>
<summary>สถานะปัจจุบัน</summary>

ซอร์สโค้ด Windows ปัจจุบันมีแอป Host, โปรแกรม USB Automation Agent และแอป Setup แบบไฟล์เดียว ตัว Setup ดาวน์โหลดแพ็กเกจที่เผยแพร่แล้ว ตรวจสอบค่า SHA-256 และติดตั้งลง USB ที่เลือกได้ นอกจากนี้ยังมีโค้ดสำหรับคัดลอก USB ซ่อมแซม/อัปเดตการติดตั้ง และสร้างทางลัดที่ค้นหาไดรฟ์ USB ได้

ฟีเจอร์เซิร์ฟเวอร์ที่มีโค้ดอยู่ในโปรเจกต์ปัจจุบัน:

- ตั้งค่า Java Server: Vanilla, Paper, Fabric, Purpur, Forge, NeoForge และ Spigot BuildTools พร้อมระบบติดตั้ง Java Runtime แบบพกพา
- ดาวน์โหลดและนำเข้า Official Windows Bedrock Dedicated Server
- ตั้งค่า Java และ Bedrock ร่วมกัน โดยใช้ Java Paper หรือ Fabric พร้อม Geyser และ Floodgate
- ให้ผู้ใช้ยอมรับ Minecraft EULA ด้วยตนเองก่อนสร้าง Java Server
- จัดการโปรไฟล์เซิร์ฟเวอร์ คำสั่ง Console การเริ่ม/หยุด และเปลี่ยนซอฟต์แวร์เซิร์ฟเวอร์
- ค้นหาโปรเจกต์ Modrinth ติดตั้งม็อด/ปลั๊กอิน และตรวจสอบอัปเดตของไฟล์ที่ MISG ติดตามไว้
- สำรองโลกเกม กู้คืน นำเข้า/ส่งออก ZIP และจัดการจำนวนไฟล์สำรอง
- เครื่องมือจัดการ server.properties, ผู้เล่น, Datapack, Resource Pack และหน่วยความจำ Java
- แสดงข้อมูลการทำงาน ตรวจสุขภาพ USB ตรวจสอบพอร์ต กู้คืนหลังเซิร์ฟเวอร์แครช และตั้งเวลา Restart
- ตั้งค่า Playit และระบบอัตโนมัติสำหรับตรวจจับ USB เริ่มพร้อม Windows และเปิดเซิร์ฟเวอร์ที่เลือกโดยอัตโนมัติ
- ลองดาวน์โหลดซ้ำ ตรวจสอบ Mojang SHA-1 สำหรับ Vanilla Server JAR และบันทึกข้อผิดพลาดจากการถอนการติดตั้ง

รายการข้างต้นหมายถึงมีโค้ดฟีเจอร์อยู่ในซอร์สโค้ด ไม่ได้หมายความว่าทุกฟีเจอร์ผ่านการทดสอบจริงบน Windows แล้ว ปัจจุบัน Bedrock Downloader คำนวณและบันทึกค่า SHA-256 แต่ยังไม่ได้ตรวจเทียบกับ Checksum ที่เชื่อถือได้ซึ่งผู้เผยแพร่ประกาศไว้ และยังไม่มีระบบดาวน์โหลดต่อจากจุดที่หยุดไว้ การตั้งค่า Geyser/Floodgate รองรับ Paper และ Fabric ในขณะนี้

**สถานะ Build:** GitHub Actions หมายเลข #164 ของ Branch สำหรับ PR ปัจจุบันทำงานสำเร็จ รวมถึงขั้นตอน Publish สำหรับ Windows และจัดทำแพ็กเกจ Artifact นี่เป็นการยืนยันว่า Build/Publish ใน CI ผ่านเท่านั้น ไม่ได้ยืนยันว่าแอปทำงานได้จริงบนคอมพิวเตอร์หรือ USB

**การทดสอบการทำงานจริง:** ยังต้องทดสอบบน Windows ด้วยเครื่องจริง ได้แก่ การติดตั้ง การสร้างและเปิดเซิร์ฟเวอร์ ตัวติดตั้งซอฟต์แวร์ Bedrock Downloader การกู้คืน Backup, Playit, การ Restart อัตโนมัติ การถอด/เสียบ USB ใหม่ และการถอนการติดตั้ง ยังไม่นับว่าการทดสอบ Windows Runtime เสร็จแล้ว

**สถานะ Release:** Workflow เตรียมไว้ให้เผยแพร่ GitHub Release เมื่อ Push Version Tag แล้ว การ Build ผ่านใน PR ไม่ได้หมายความว่ามีการเผยแพร่ Release แล้ว

</details>>

<details>
<summary>ขอบเขตแพลตฟอร์มและโครงสร้าง Repository</summary>

MISG จะพัฒนาและเก็บโค้ดทั้งหมดไว้ใน Repository เดียว โดยรุ่นปัจจุบันรองรับ **Windows เท่านั้น** โค้ดแอป Windows ทั้งหมดจะอยู่ในโฟลเดอร์ `Windows/` ได้แก่ `MISG.Host`, `MISG.Agent` และ `MISG.Setup` ส่วน Build Workflow และเอกสารยังอยู่ที่โฟลเดอร์หลักของ Repository

Linux เป็นแพลตฟอร์มที่อาจเพิ่มในอนาคต เมื่อเริ่มพัฒนา Linux ให้เพิ่มเป็นส่วนแยกภายใน Repository เดิม นำโค้ดจัดการเซิร์ฟเวอร์ที่ไม่ขึ้นกับระบบปฏิบัติการมาใช้ร่วมกันหรือแยกเป็นส่วนกลางเท่าที่เหมาะสม ส่วนตัวติดตั้ง การจัดการ Process ระบบไฟล์ และการเชื่อมต่อกับ Desktop ให้แยกตามแพลตฟอร์ม อย่าสร้างไฟล์ Linux เปล่า ๆ หรือระบุว่ารองรับ Linux จนกว่าจะพัฒนาและทดสอบจริง

ขณะนี้ยังไม่มีแผนรองรับ macOS ส่วน iOS และ iPadOS เป็นแพลตฟอร์มแอปแยกต่างหาก ไม่ได้อยู่ในขอบเขตของแอป Windows USB รุ่นปัจจุบัน

</details>

<details>
<summary>ความต้องการของระบบ</summary>

<details>
<summary>พื้นที่ USB</summary>

| ความจุ USB | คำแนะนำ |
|---|---|
| พื้นที่ว่าง 2 GB | ขั้นต่ำเบื้องต้นสำหรับตัวแอปและเซิร์ฟเวอร์ใหม่ขนาดเล็กหนึ่งเซิร์ฟเวอร์ การตั้งค่าที่ใหญ่กว่านี้อาจต้องใช้พื้นที่เพิ่ม |
| พื้นที่ว่าง 8 GB ขึ้นไป | แนะนำสำหรับใช้งานทั่วไปและเก็บข้อมูลโลกเกม |
| พื้นที่ว่าง 16 GB ขึ้นไป | เหมาะที่สุดสำหรับ Java และ Bedrock หลายโปรไฟล์ โลกขนาดใหญ่ ม็อด ปลั๊กอิน และข้อมูลสำรอง |

ตัวติดตั้งจะแสดงคำแนะนำเรื่องพื้นที่ก่อนติดตั้ง ตัวเลขนี้เป็นแนวทางของพื้นที่ว่าง ไม่ได้รับประกันว่าเซิร์ฟเวอร์ทุกรูปแบบจะใช้พื้นที่เพียงเท่านี้

แนะนำ USB 3.0 หรือเร็วกว่า หากมีโลกเกมขนาดใหญ่และมีการเขียนข้อมูลบ่อย ควรใช้ Portable SSD

</details>

<details>
<summary>คอมพิวเตอร์ที่ใช้เปิดเซิร์ฟเวอร์</summary>

| อุปกรณ์ | ขั้นต่ำ | แนะนำ |
|---|---|---|
| ระบบปฏิบัติการ | Windows 10/11 แบบ 64-bit | Windows 11 แบบ 64-bit |
| CPU | 2 คอร์รุ่นใหม่ | 4 คอร์หรือดีกว่า |
| RAM | 4 GB | 8–16 GB |
| พื้นที่จัดเก็บ | USB ที่มีพื้นที่ว่าง | USB 3.0 หรือ Portable SSD |
| เครือข่าย | อินเทอร์เน็ตหรือเครือข่ายภายในที่เสถียร | Ethernet แบบสาย |

</details>

</details>

<details>
<summary>ดาวน์โหลดและติดตั้ง</summary>

1. ดาวน์โหลดเฉพาะไฟล์ `MISG.Setup.exe` จาก GitHub Actions Artifact รุ่นล่าสุด หรือ GitHub Release ที่เผยแพร่แล้ว
2. เปิด `MISG.Setup.exe` บนคอมพิวเตอร์ Windows x64
3. เลือก USB แล้วกด **Download and Install**
4. โปรแกรมจะดาวน์โหลดและตรวจสอบแพ็กเกจโดยอัตโนมัติ โดยใช้โฟลเดอร์ชั่วคราวบนคอมพิวเตอร์และลบออกหลังติดตั้ง
5. เปิด MISG จาก USB หรือใช้ทางลัดที่เลือกไว้

ตัวติดตั้งแบบเริ่มต้นต้องมี GitHub Release ที่เผยแพร่แล้ว เพื่อให้ค้นหาแพ็กเกจรุ่นล่าสุดได้ และต้องเชื่อมต่ออินเทอร์เน็ตในระหว่างดาวน์โหลดครั้งแรก โดยปกติไม่ต้องใช้สิทธิ์ Administrator หาก USB อนุญาตให้เขียนไฟล์ได้

</details>

<details>
<summary>โครงสร้าง USB</summary>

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

</details>

<details>
<summary>ซอฟต์แวร์เซิร์ฟเวอร์</summary>

- **Java:** ดาวน์โหลด Vanilla, Paper หรือ Fabric พร้อม Java Runtime ที่ตรงกับเวอร์ชัน
- **Bedrock:** นำเข้าโฟลเดอร์ Bedrock Dedicated Server ที่แตกไฟล์แล้ว
- **ทั้งสองแบบ:** สร้างโปรไฟล์ Java แบบ Paper หรือ Fabric และติดตั้ง Geyser กับ Floodgate เพื่อรองรับผู้เล่น Bedrock

MISG ไม่ได้รวมไฟล์เซิร์ฟเวอร์ Minecraft ไว้ในตัว ผู้ใช้ต้องดาวน์โหลดซอฟต์แวร์เซิร์ฟเวอร์จากผู้เผยแพร่อย่างเป็นทางการและปฏิบัติตามเงื่อนไขการใช้งาน

</details>

<details>
<summary>เครือข่ายและ Playit</summary>

เซิร์ฟเวอร์สามารถเปิดให้เครื่องอื่นในเครือข่ายเดียวกันเชื่อมต่อได้ การตั้งค่า Port Forwarding ของเราเตอร์ไม่ได้ทำโดยอัตโนมัติ ส่วนการแนะนำ Playit เป็นบริการจากบุคคลที่สาม ผู้ใช้ยังต้องลงชื่อเข้าใช้และตั้งค่า Tunnel ของตนเอง Windows Firewall อาจถามสิทธิ์เมื่อเริ่มเซิร์ฟเวอร์

</details>

<details>
<summary>การ Build</summary>

รันคำสั่งเหล่านี้จากโฟลเดอร์หลักของ Repository ด้วย PowerShell:

```powershell
dotnet publish Windows/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Agent/MISG.Agent.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Setup/MISG.Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o setup-publish
```

</details>

<details>
<summary>แผนพัฒนาต่อ</summary>

**ความคืบหน้าด้านการพัฒนา: 86% (มีโค้ดแล้ว 24 จาก 28 รายการ)**

เปอร์เซ็นต์นี้นับเฉพาะรายการที่มีการพัฒนาโค้ดแล้ว ไม่ใช่อัตราการทดสอบผ่านหรือคะแนนความพร้อมสำหรับเผยแพร่ รายการที่ทำเครื่องหมายว่าเสร็จแล้วยังต้องทดสอบการทำงานจริงบน Windows

- [x] โครงสร้างแอป Windows Host, Automation Agent และ Setup
- [x] โครงสร้างจัดเก็บข้อมูลแบบ Portable บน USB และระบบโปรไฟล์เซิร์ฟเวอร์
- [x] ตัวติดตั้ง Bootstrap ไฟล์เดียว พร้อมตรวจสอบ SHA-256 ของแพ็กเกจ
- [x] คัดลอก USB ไป USB ซ่อมแซม/อัปเดต และทางลัดที่ค้นหาอักษรไดรฟ์ใหม่ได้
- [x] ตั้งค่า Java Vanilla, Paper และ Fabric พร้อม Java Runtime แบบพกพา
- [x] เส้นทางติดตั้ง Purpur, Forge, NeoForge และ Spigot
- [x] ระบบดาวน์โหลด/นำเข้า Official Windows Bedrock Dedicated Server
- [x] ตั้งค่า Java และ Bedrock ร่วมกันด้วย Geyser และ Floodgate สำหรับ Paper/Fabric
- [x] ให้ยอมรับ EULA ก่อนสร้าง Java Server
- [x] เริ่ม/หยุดเซิร์ฟเวอร์ Console และจัดการโปรไฟล์ รวมถึง Software Manager
- [x] ค้นหา Modrinth ติดตั้ง Add-on และตรวจสอบอัปเดตของ Add-on ที่ติดตามไว้
- [x] สำรองโลกเกม กู้คืน นำเข้า/ส่งออก ZIP และจัดการจำนวน Backup
- [x] เครื่องมือแก้ไข server.properties
- [x] Player Manager และเครื่องมือจัดการ Datapack/Resource Pack สำหรับ Java
- [x] ตั้งค่าหน่วยความจำ Java และแสดงข้อมูลการทำงานของเซิร์ฟเวอร์
- [x] ตัวเลือกกู้คืนหลังเซิร์ฟเวอร์แครชและตั้งเวลา Restart
- [x] ตั้งค่า Playit และเชื่อมต่ออัตโนมัติได้ตามตัวเลือก
- [x] ตรวจจับ USB และเริ่มทำงานพร้อม Windows
- [x] ตรวจสุขภาพ USB และตรวจสอบพอร์ตของเซิร์ฟเวอร์
- [x] ลองดาวน์โหลดซ้ำและตรวจสอบ Mojang SHA-1 สำหรับ Vanilla Server JAR
- [x] บันทึกข้อผิดพลาดจากการถอนการติดตั้ง
- [x] Windows CI Build, Publish, สร้าง Artifact และ Workflow สำหรับ Release จาก Tag
- [x] เอกสารภาษาอังกฤษและภาษาไทยแยกกัน พร้อมหัวข้อพับ/ขยายได้
- [ ] ดาวน์โหลดต่อจากจุดที่หยุดไว้ สำหรับแหล่งดาวน์โหลดที่รองรับ HTTP Range
- [ ] ตรวจสอบ Bedrock และไฟล์เซิร์ฟเวอร์จากผู้พัฒนาภายนอกด้วย Checksum/Signature ที่เชื่อถือได้เมื่อมีให้
- [ ] ทดสอบ Windows จริงให้ครบทั้งติดตั้ง สร้างเซิร์ฟเวอร์ เปิดใช้งาน เปลี่ยนซอฟต์แวร์ Backup, Playit และระบบอัตโนมัติ
- [ ] ทดสอบการพกพา USB ระหว่างคอมพิวเตอร์หลายเครื่อง การเปลี่ยนอักษรไดรฟ์ การถอด/เสียบใหม่ และการถอนการติดตั้ง

</details>>

<details>
<summary>ข้อจำกัดความรับผิดชอบ</summary>

MISG Minecraft Server USB เป็นโปรเจกต์ชุมชนอิสระ ไม่ได้เป็นพันธมิตรหรือได้รับการรับรองจาก Mojang หรือ Microsoft ชื่อ Minecraft เป็นเครื่องหมายการค้าของ Microsoft

</details>

