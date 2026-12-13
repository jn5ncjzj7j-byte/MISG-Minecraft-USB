# MISG code signing

MISG supports optional Authenticode signing with a self-signed code-signing certificate. This is free, but it does not make Windows on other computers trust MISG automatically. Each computer must deliberately trust the public certificate, and SmartScreen reputation warnings may still appear.

## Create the certificate

Run this script on a trusted Windows computer:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\New-MisgSigningCertificate.ps1
```

The script creates:

- `MISG-CodeSigning.pfx`: private certificate and key. Keep it secret. Never commit it or upload it as a release asset.
- `MISG-CodeSigning.cer`: public certificate. This is the file that can be shared with people who want to trust this publisher.

Choose a strong PFX password and keep it safe. The private key should remain under the project owner's control.

## Configure GitHub Actions

In the repository, open **Settings → Secrets and variables → Actions** and add these repository secrets:

| Secret | Value |
|---|---|
| `MISG_SIGNING_CERTIFICATE_BASE64` | Base64 text of the PFX file |
| `MISG_SIGNING_CERTIFICATE_PASSWORD` | The password chosen when exporting the PFX |

To copy the PFX as Base64 on Windows PowerShell:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $env:USERPROFILE 'MISG-CodeSigning\MISG-CodeSigning.pfx'))) | Set-Clipboard
```

Paste the clipboard contents into `MISG_SIGNING_CERTIFICATE_BASE64`. Enter the PFX password into `MISG_SIGNING_CERTIFICATE_PASSWORD`.

When both secrets are configured, GitHub Actions signs `MISG.Setup.exe`, `MISG.Host.exe`, and `MISG.Agent.exe`, checks that each signature contains the expected certificate, and publishes the public `.cer` file with tagged releases. The private PFX is written only to the temporary runner directory and removed after signing.

If the secrets are not configured, builds continue without signing. The workflow reports that the output is unsigned.

## Trust the publisher on a Windows computer

Only install the public `.cer` file if you intentionally trust the MISG publisher and obtained the certificate from the project's trusted release source.

1. Open `MISG-CodeSigning.cer`.
2. Choose **Install Certificate**.
3. Select **Current User**.
4. Choose **Place all certificates in the following store**.
5. Select **Trusted Root Certification Authorities** and finish the wizard.
6. Repeat the import and select **Trusted Publishers**.

Installing a self-signed certificate changes the trust settings for that Windows user. Do not install certificates from unknown publishers. Do not distribute the `.pfx` or its password.

## Important limitations

- Self-signed certificates are not trusted by Windows by default.
- Users must install the matching public certificate on each Windows account that should trust the publisher.
- SmartScreen reputation is separate from Authenticode signature validity; a warning can still appear.
- Keep the same PFX for future releases. Replacing it creates a different publisher identity, and users must trust the new public certificate.
- A signature proves that a file was signed by the holder of this private key and has not changed since signing. It does not prove that the program is safe or endorsed by Microsoft.