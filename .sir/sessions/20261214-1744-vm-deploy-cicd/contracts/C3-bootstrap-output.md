<!-- frozen: 20261214-1744-vm-deploy-cicd, Gate 2 -->

# C3 Bootstrap output lines the runbook names

Declarations only. Owner: T3. Consumer: T7 (runbook sections 4.1 and 7.1).

## C3.1 `infra/scripts/bootstrap-host.ps1`, a good run

The Run Command output of a good run is exactly these lines, in this order, each optionally followed by ` (<detail>)`
where the script already adds one, then `REBOOT-REQUIRED` when an installer asked for a restart:

1. `[OK] IIS`
2. `[OK] Default Web Site`
3. `[OK] Server header`
4. `[OK] Admin Approval Mode`
5. `[OK] URL Rewrite`
6. `[OK] Hosting Bundle (<version>)`
7. `[OK] SQL Server Express (.\SQLEXPRESS)`

A failed step writes one `[FAIL] <step>: <reason>` line with one of the step names above, or `Startup`, and the script exits 1.

| Step | Effect |
|---|---|
| `Default Web Site` | when IIS's `Default Web Site` exists: sets its `serverAutoStart` to false in `applicationHost.config` and stops it; when it does not exist: changes nothing and writes `[OK] Default Web Site (absent)` |
| `Server header` | sets `removeServerHeader` to true on `system.webServer/security/requestFiltering` at server level (no location path) in `applicationHost.config` |
| `Admin Approval Mode` | sets the `REG_DWORD` value `FilterAdministratorToken` to `1` under `HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System` |

Installer standard output and standard error go to files under `C:\ProgramData\DMBootstrap`, never to the Run Command output.

## C3.2 `infra/scripts/bootstrap-dmauth.ps1`, missing bootstrap folder

When `C:\ProgramData\DMBootstrap` does not exist, the script writes
`[FAIL] log: C:\ProgramData\DMBootstrap does not exist; run the shared deployment (bootstrap-host) first`
and exits 1, without creating the folder and before changing anything on the VM. Its good-run lines are unchanged
(the ten `[OK]` names runbook section 7.1 lists).
