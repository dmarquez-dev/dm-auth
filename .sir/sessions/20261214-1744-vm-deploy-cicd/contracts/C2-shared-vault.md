<!-- frozen: 20261214-1744-vm-deploy-cicd, Gate 2 -->

# C2 Shared Key Vault for the VM administrator password

Declarations only. Owner: T2. Consumer: T7 (runbook adoption order and section 3).

## C2.1 Deployable unit

| Item | Value |
|---|---|
| Template | `infra/shared-vault.bicep`, `targetScope = 'subscription'` |
| Module | `infra/modules/shared-keyvault.bicep`, deployed into the resource group |
| Parameters (all with defaults, no parameter file) | `location` = `'westus2'`, `resourceGroupName` = `'rg-shared'`, `keyVaultName` = `'kv-dm-shared'` |
| Resource group | declares `rg-shared` (the same name and region `infra/shared.bicep` declares; both deployments are idempotent over it) |
| Deployment command | `az deployment sub create --name dm-shared-vault --location westus2 --template-file infra/shared-vault.bicep` |
| Outputs | `keyVaultName` (string) |

The vault is a separate template because `infra/shared.bicepparam` reads it: the reference is resolved when the
`dm-shared` deployment runs, so the vault must exist before that deployment, including the first one on a new subscription.

`kv-dm-shared` answered `nameAvailable: true` to `az keyvault check-name` on 2026-12-14. `kv-shared`, the name the
discussion used, answered `nameAvailable: false, reason: AlreadyExists` and is not in this subscription or its
deleted-vault list, so it cannot be created.

## C2.2 Vault properties

| Property | Value |
|---|---|
| `sku` | family `A`, name `standard` |
| `tenantId` | `tenant().tenantId` |
| `enableRbacAuthorization` | `true` |
| `enabledForTemplateDeployment` | `true` |
| `enableSoftDelete` / `softDeleteRetentionInDays` | `true` / `90` |
| Secrets created by the template | none |
| Role assignments created by the template | none |

## C2.3 Secret

`vm-admin-password`: the VM administrator password, seeded once by the operator with the VM's existing password. Never
created by Bicep, never on a command line.

## C2.4 `infra/shared.bicepparam`

- `param adminPassword = az.getSecret(readEnvironmentVariable('SHARED_SUBSCRIPTION_ID'), 'rg-shared', 'kv-dm-shared', 'vm-admin-password')`.
- The environment variable `SHARED_VM_ADMIN_PASSWORD` is no longer read anywhere.
- `SHARED_ADMIN_SOURCE_PREFIX` is still read for `adminSourceAddressPrefix`; `adminUsername` and `publicIpDnsLabel` are unchanged.
- Compiling the file without `SHARED_SUBSCRIPTION_ID` set fails; there is no literal subscription id in the repository.

## C2.5 Permissions the runbook states (Microsoft Learn, "Use Azure Key Vault to pass a secret as a parameter during Bicep deployment", permission boundaries)

| Action | Needs |
|---|---|
| Deploy `infra/shared-vault.bicep` | management rights on `rg-shared` (the runbook's Owner, or Contributor with User Access Administrator) |
| Seed `vm-admin-password` with `az keyvault secret set` | the data-plane role Key Vault Secrets Officer on the vault |
| Let the `dm-shared` deployment read the secret | the RBAC action `Microsoft.KeyVault/vaults/deploy/action` on the vault, which Owner and Contributor include; Key Vault Secrets User alone does not authorize it |
