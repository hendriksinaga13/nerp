# Anti-False-Confidence Audit Checklist (10 Forbidden Traps)

Before declaring ANY module, PR, or release "Verified" or "Green", explicitly verify that none of these 10 false-confidence anti-patterns are hiding real defects:

1. **InMemory-Only Database Claim (`TRAP-01`)**
   - *Symptom*: All tests pass via `InMemory*Repository`, while `NERP.Persistence.Postgres` has never executed those flows against a live `postgres:16-alpine` instance under `nerp_app` (`NOBYPASSRLS`).
   - *Rule*: Never claim PostgreSQL readiness until real login, refresh, first-run setup, CRUD updates, outbox writes, and fail-closed RLS pass against live PostgreSQL 16.

2. **String-Grep Test Disguised as Integration Test (`TRAP-02`)**
   - *Symptom*: A check asserts `File.ReadAllText(file).Contains("FOR UPDATE")` or `Contains("EncryptedSharedPreferences")` and claims DB/Android compliance.
   - *Rule*: Label static file greps strictly as *static contract checks*, never as runtime/compilation proofs.

3. **Test-Only ViewModel Wiring (`TRAP-03`)**
   - *Symptom*: Tests directly call `vm.LoadLookupsAsync()` or `vm.IssueAndPreviewFakturPajakAsync()`, while production `ShellViewModel` and `*.xaml` never invoke those methods or bind buttons to `ICommand`.
   - *Rule*: Trace every user workflow starting from `MainWindow.xaml` -> `ShellViewModel.OpenOrFocusTab` -> `View.xaml` bindings.

4. **Unchecked Persisted Field Round-Trip (`TRAP-04`)**
   - *Symptom*: Test sets `vm.NewProductBarcode = "899..."` or `vm.NewCustomerCreditLimit = 10_000_000m`, asserts `CreateAsync() == true`, but NEVER asserts that the subsequent `GET` returned the persisted `Barcode`, `StandardPrice`, `CreditLimit`, `UomId`, or `AvgUnitCost`.
   - *Rule*: Every CRUD test MUST assert exact round-tripped field values after a fresh `GET`.

5. **DTO Property Name & Enum/Object Shape Drift (`TRAP-05`)**
   - *Symptom*: Client sends `creditLimit` while API expects `creditLimitAmount`, reads `averageUnitCost` while API sends `avgUnitCost`, parses `Money` object as primitive, or maps C# integer enum (`0..4`) with string switch falling into `else -> APPLIED`.
   - *Rule*: Inspect serializer options (`JsonStringEnumConverter`?) and verify exact JSON property names & value types across API, Desktop Core, and Android Kotlin.

6. **Fake/Synthetic UI or Worker Stubs (`TRAP-06`)**
   - *Symptom*: `NERP.Worker` runs `Task.Delay(10_000)` with a comment, `WmsView`/`DistributionView` render static text, or `ExecutiveBi` fabricates aging buckets (`salesRevenue * 0.2m`) instead of reading live ledger data.
   - *Rule*: Any stub or synthetic placeholder MUST be logged as `P0`/`P1` in the audit register and never counted as a completed feature.

7. **Shallow `/ready` Probe (`TRAP-07`)**
   - *Symptom*: `/ready` returns `200 Healthy` by checking `!string.IsNullOrWhiteSpace(connectionString)` without actually opening a PostgreSQL connection (`SELECT 1`).
   - *Rule*: Readiness probes in DB mode MUST probe database connectivity.

8. **Dead CI Workflow Ignored Because Another Workflow Passed (`TRAP-08`)**
   - *Symptom*: `dotnet-v3-ci.yml` is green while `.github/workflows/ci-cd.yml` fails red on every push because it still invokes a moved `./gradlew`.
   - *Rule*: Audit ALL files under `.github/workflows/*.yml`; zero broken workflows may remain active.

9. **Silent Catch & Process-Locking Installer (`TRAP-09`)**
   - *Symptom*: `$ErrorActionPreference = "SilentlyContinue"`, empty `catch {}`, or upgrade script skips starting the new `NERP.Api.exe` because an older `NERP.Api.exe` still answers `/ready`.
   - *Rule*: Audit upgrade/reinstall/uninstall paths explicitly, never just fresh clean installs.

10. **Outdated Audit Documentation (`TRAP-10`)**
    - *Symptom*: `docs/audit/PROJECT_AUDIT.md` still reports a previous generation's architecture or stale HEAD commit.
    - *Rule*: Update `docs/audit/` and `references/master-bug-register-p0-to-p3.md` at every audit milestone with exact `HEAD` commit hash.
