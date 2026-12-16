# WCIP implementation notes

- Use the persisted per-provider JSON history; there is no SQL database in this application.
- `Start queue` scans automatically. `Scan folder` is optional and does not submit requests.
- Preserve browser behavior and service safeguards during unrelated local performance changes.
- The legacy migration and single-instance mutex protect existing installations. Never reset history silently.
- CI is Windows; static-only checks elsewhere do not establish WinForms correctness.
