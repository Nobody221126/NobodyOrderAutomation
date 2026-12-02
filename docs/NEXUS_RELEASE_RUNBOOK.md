# Nexus release runbook

This runbook records the verified release path for Nobody Order Automation.
Use the Nexus API directly. Browser automation is not part of the release
workflow; the browser is needed only to create and later revoke a personal API
key.

## Stable identifiers

- Game domain: `nobodytheturnaround`
- Public mod ID: `2`
- Nexus v3 mod-file ID: `8451474`
- Nexus files page:
  <https://www.nexusmods.com/nobodytheturnaround/mods/2?tab=files>

Do not substitute either of these values for the v3 mod-file ID:

- `vjBwDwsyP` is the short unique file ID shown by the website.
- IDs such as `47876000448515` identify individual file versions.

The verified endpoint is therefore:

`https://api.nexusmods.com/v3/mod-files/8451474`

A `404` from `/v3/mod-files/{id}` is the signal to re-check the identifier. It
does not mean the encrypted credential could not be read.

## Before uploading

1. Close the game and run the full local test plan.
2. Update the plugin, package, and changelog versions together.
3. Run `package.ps1` with the intended version.
4. Confirm all 49 tests pass and the release build has zero warnings/errors.
5. Inspect the ZIP contents. Nexus receives only the release ZIP, never source
   archives, game files, BepInEx binaries, or generated interop assemblies.
6. Record the ZIP byte size, SHA-256, MD5 hex, and MD5 base64.
7. Publish the matching GitHub tag and release first.

For `1.1.0`, the verified archive was:

- File: `NobodyOrderAutomation-1.1.0.zip`
- Size: `21632` bytes
- SHA-256:
  `8FBEB2003B3097E5B640562C932B27572B2F44FE41A0ECC30B5EFBF08BC692C7`
- MD5: `75A9B2AB43A1C880CAC027955D6053C5`

## Credential handling

Create a narrowly named personal key at:
<https://www.nexusmods.com/settings/api-keys>

Never paste the key into chat, a repository file, a command argument, or a
GitHub workflow log. A local Windows DPAPI file can be created with:

```powershell
$credentialPath = Join-Path $env:TEMP 'nexus-nobodyorderautomation.xml'
Get-Credential -UserName nexus -Message 'Paste the Nexus API key into Password' |
    Export-Clixml -LiteralPath $credentialPath
```

Read the key only inside the process making the API calls:

```powershell
$credential = Import-Clixml -LiteralPath $credentialPath
$apiKey = $credential.GetNetworkCredential().Password
```

Clear the in-memory value, delete the DPAPI file after verification, and revoke
the personal key on Nexus if it was created only for the release.

## Direct API sequence

Use `apikey: <key>` for Nexus API requests. Do not send this header to the
presigned storage URL.

1. Authenticate with a read-only request:
   `GET /v3/mod-files/8451474`.
2. Read existing versions:
   `GET /v3/mod-files/8451474/versions`.
3. Create an upload session:
   `POST /v3/uploads` with `size_bytes`, the exact ZIP `filename`, and the
   lowercase or uppercase MD5 hex digest.
4. `PUT` the raw ZIP bytes to the returned `presigned_url`.
5. Finalise with `POST /v3/uploads/{upload_id}/finalise`.
6. Poll `GET /v3/uploads/{upload_id}` until `state` is `available`.
7. Create the version with
   `POST /v3/mod-files/8451474/versions`.
8. Poll the version until `security_scan_status` is `cleared`.
9. Verify the public mod version and file list through the API and the Nexus
   files page.

### Required storage headers

The presigned `PUT` is sensitive to exact header values. Use:

```text
Content-Disposition: attachment; filename="<exact ZIP filename>"
Content-MD5: <base64 MD5 digest>
Content-Type: application/octet-stream
```

Important lessons from the `1.1.0` release:

- `Content-Type: application/octet-stream` is part of the presigned signature.
  Omitting it causes `SignatureDoesNotMatch`.
- Do not include literal backslashes before the quotes in
  `Content-Disposition`. In PowerShell, constructing the value with `[char]34`
  avoids ambiguous escaping.
- A failed storage `PUT` does not create a Nexus file version. Abandoned upload
  sessions expire automatically.
- Never finalise an upload unless the storage `PUT` returned success.

### Version creation body

Use these fields for an ordinary main release:

```json
{
  "upload_id": "<available upload UUID>",
  "name": "Nobody Order Automation <version>",
  "description": "<the preserved file description>",
  "version": "<version>",
  "file_category": "main",
  "primary_mod_manager_download": true,
  "allow_mod_manager_download": true,
  "show_requirements_pop_up": false,
  "update_mod_version": true,
  "archive_existing_file": true
}
```

Observed behavior: `archive_existing_file: true` moved the previous Main
version to the API category `ARCHIVED`, not `OLD_VERSION`. Decide this behavior
explicitly before future releases; do not assume both categories are the same.

The file description must remain:

```text
Extract the file context into the game directory (using WinRar/7zip). The DLL needs to be installed at <Your game folder>/BepInEx/plugins/NobodyOrderAutomation.dll.

Source:
https://github.com/Nobody221126/NobodyOrderAutomation
```

Nexus stores this as HTML-escaped text with `<br />` tags. For exact automated
comparison, remove source-formatting CR/LF characters from the returned HTML,
decode HTML entities, convert `<br />` tags back to `\n`, and compare that
canonical text with the expected description.

## Final verification gates

Do not call the release complete unless all of these are true:

- The new version name and semantic version match.
- Category is `main` and `is_primary` is true.
- Mod-manager downloads are enabled.
- The uploaded byte size matches the local ZIP.
- The canonical file description matches exactly.
- The public mod version matches the new version.
- `security_scan_status` is `cleared`.
- The GitHub source and release links work.
- Local credential files have been deleted.

## Quota and time discipline

Future releases should take a small, bounded set of API calls. To avoid another
high-context release session:

- Do not use browser/computer automation to upload the ZIP.
- Do not dump full accessibility trees, full OpenAPI documents, or full API
  responses. Project responses to the fields needed for the next decision.
- Read the relevant OpenAPI operation/schema once, then execute the known flow.
- Use the official `Nexus-Mods/upload-action` source only to resolve a concrete
  ambiguity. For `1.1.0`, it established the required
  `application/octet-stream` content type.
- Keep credentials, upload, version creation, verification, and cleanup in one
  direct API workflow.
- Stop immediately on authentication failure, an unexpected file ID, failed
  checksum/signature validation, or a false final verification gate.

