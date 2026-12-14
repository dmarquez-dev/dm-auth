# Azure infrastructure as Bicep

Codify DM Auth's Azure environment as Bicep so it can be rebuilt from the repository: a shared
Windows VM running IIS and SQL Server in a generic `rg-shared` resource group, and DM Auth's own
resources in a fresh `rg-dmauth`. Record the hosting decision as an ADR and write the runbook that
replaces the hand-built App Service environment. This is the first of two sessions; the second
retools CI/CD for IIS deployment.

## Context

- The user opened this session believing no production environment exists. The repository says
  otherwise: `.github/workflows/main_app-dmauth-api.yml` deploys to App Service `app-dmauth-api`,
  and its last run succeeded at 2026-12-10T18:34Z (`gh run list --repo dmarquez-dev/dm-auth`),
  as did the Static Web Apps workflow. Project memory (218 days old, unverified) lists the live
  environment in `rg-dmauth`, West US 2: B1 Linux App Service, Static Web Apps Free, `sql-dmauth` /
  `db-dmauth` on the free serverless tier, a Key Vault, `appi-dmauth` with a Log Analytics
  workspace, and user-assigned identity `id-dmauth-github-actions` for GitHub OIDC.
- None of it is codified: `Glob **/*.{bicep,bicepparam,tf}` over the repository found no file.
- The user wants the existing components codified and the current `rg-dmauth` cleared in favour
  of a fresh one deployed from Bicep.
- Hosting: the user chose a single shared VM over App Service, to centralise SQL and the IIS sites
  of DM Auth and DM Fitness (the two main applications) while keeping Azure services such as Key
  Vault. DM Fitness previously paid about $50/month for App Service with a custom domain (user's
  figure). The VM is meant to get custom domains later.
- The presented comparison (shared Linux App Service plan plus Azure SQL free databases versus
  one VM) used Microsoft Learn for features: App Service Basic and above support custom domains
  and free managed certificates; the Azure SQL free offer allows 10 free databases per
  subscription with 100,000 vCore-seconds a month each and no SLA. Dollar figures were from
  memory and are unverified; the spec phase looks up prices before the ADR states any.
- Ops: `az` is installed; the Bicep CLI is not (`az bicep version` reported it missing).
- PR mode, `gh` ready (preflight). No CLAUDE.md or auto-memory line overrides the PR closeout.

## Decisions

- D1 Track: Standard (Gate 1). The CI/CD retooling is a separate, later session.
- D2 Branch `feat/azure-infra-bicep`, type `feat`.
- D3 Resource groups: shared hosting in `rg-shared` (VNet and subnet, NSG with 80/443 open and RDP
  limited to an admin-IP parameter, static public IP with a DNS label, the Windows VM with a
  system-assigned identity, a shared Log Analytics workspace); DM Auth's own resources in a fresh
  `rg-dmauth` (Key Vault with RBAC, workspace-based Application Insights on the shared workspace,
  the GitHub OIDC user-assigned identity and its federated credential, and the VM identity's Key
  Vault Secrets User role on the vault).
- D4 VM image: SQL Server 2022 Express on Windows Server 2022 from the Marketplace (free SQL
  license, 10 GB per database); size `Standard_B2s` as a parameter. Region West US 2.
- D5 Layout: subscription-scope templates `infra/shared.bicep` and `infra/dmauth.bicep`, modules
  under `infra/modules/`, `.bicepparam` parameter files. No secret is committed; the VM admin
  password is a secure parameter.
- D6 VM bootstrap through the Custom Script Extension: IIS, the ASP.NET Core Hosting Bundle for
  .NET 10, the DM Auth API site and app pool, the SPA site per D9, and the DM Auth database and
  its login on the local SQL Server.
- D7 Not codified: the App Service, its plan, Azure SQL and Static Web Apps (dropped by the target
  layout). Carried over: Key Vault, Application Insights, Log Analytics, the GitHub OIDC identity.
- D8 This session writes code and docs only. It runs no `az deployment`, creates and deletes no
  Azure resource. The user runs what-if, deployment and the teardown of the current `rg-dmauth`
  from the runbook after merge; because the fresh group reuses the name `rg-dmauth`, the old group
  is deleted first and the runbook sequences the outage. Those post-merge steps cannot be Gate 3
  checks under PR mode (lesson 2026-12-09, 20261209-2014-ci-test-gate) and go to the backlog.
- D9 E1 answered: the SPA is served from IIS on the shared VM, not Static Web Apps. The security
  headers now in `src/DMAuth.Client/staticwebapp.config.json` move to IIS configuration
  (`web.config` or the site's bootstrap), including the SPA fallback route. Retiring the SWA
  workflow belongs to the CI/CD session. How the SPA and API share the VM — one hostname with
  path routing, or two hostnames — is for the spec phase to settle from evidence (the
  `SameSite=None` cookie design, `Client:BaseUrl`, CORS, `VITE_API_BASE_URL`); if it needs an
  application code change, that is an escalation, since this session changes no app code.
- D10 E2 answered: start empty. No data is exported from `db-dmauth`; users re-register and clients
  are registered again. The runbook says so before the teardown step. New Key Vault means new
  JWT signing and Data Protection keys, so existing tokens and cookies stop working.
- D11 ADR-011 in `docs/architecture-decisions.md` records the VM hosting decision, the
  comparison with App Service and the per-app/shared resource-group split, and supersedes the
  App Service + Azure SQL layout.
- D12 The runbook (in `docs/` or a README deployment section, spec's choice) covers deploy order,
  Key Vault secret seeding (connection string, `Jwt--RsaPrivateKeyPem`, Application Insights
  connection string), App settings the API needs (`ConnectionStrings__KeyVault`, `Jwt__Issuer`,
  `Jwt__Audience`, `Cors__AllowedOrigins__0`, `Client__BaseUrl`) as IIS environment variables,
  the teardown, and post-deploy checks.
- D13 Deferred to the CI/CD session: IIS deployment workflows, GitHub environments and
  concurrency (backlog line 104), pinning actions to SHAs (backlog line 12), retiring the App
  Service and SWA workflows. DM Fitness gets no resources here, only room in `rg-shared`.
- D14 `az bicep install` runs once at spec (writes under `~/.azure/bin`), authorised as a Gate 1
  default, so templates are built and linted locally; that build/lint is the session's automated
  check.
- D15 Backlog rows likely affected once the VM is live, for the spec to weigh: line 129
  (forwarded headers behind App Service) and line 130 (scale-out counters) assume App Service;
  line 119 (`Client__BaseUrl` on App Service) moves to the runbook's IIS settings.
