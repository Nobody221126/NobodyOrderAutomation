# Release checklist

- [ ] Unit tests report 49/49 passed.
- [ ] Release build completes with zero warnings and zero errors.
- [ ] Repository scan contains no saves, logs, credentials, absolute local paths, game assemblies, generated interop assemblies, or BepInEx binaries.
- [ ] GitHub displays the root Source-Available License and current user-facing pages use source-available terminology.
- [ ] Third-party notices still match the dependencies actually used by the mod.
- [ ] Nexus ZIP contains only the plugin DLL, README, changelog, Source-Available License, and third-party notices.
- [ ] Install the ZIP contents into the clean test copy.
- [ ] Confirm the plugin loads automatically.
- [ ] Confirm Ship All is visible beside ESC QUIT.
- [ ] Confirm a large batch ships fulfillable orders and preserves insufficient-stock orders.
- [ ] Confirm inventory and the order list refresh immediately.
- [ ] Confirm packing animation and in-game time advancement are skipped.
- [ ] Confirm online-shop revenue is recorded after day rollover.
- [ ] Confirm the GitHub repository is public and the source link in the Nexus description works.
- [ ] Follow [NEXUS_RELEASE_RUNBOOK.md](NEXUS_RELEASE_RUNBOOK.md) and upload only the verified release ZIP.
- [ ] Confirm the Nexus file is Main/Primary, the mod version is current, and the security scan is cleared.
- [ ] Delete local credential files and revoke any one-use Nexus API key.

