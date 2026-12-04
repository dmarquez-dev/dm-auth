# Contract: `eng/dev/setup.ps1` command-line surface

Defined by T1 (owns `eng/dev/setup.ps1`). Consumed by T2, which documents it in `README.md` § 3 and
in `docs/architecture-decisions.md`. Declarations only.

## Version requirement

The script's first non-comment line is:

    #Requires -Version 7.1

Reason the README may state: the script PEM-encodes the signing key with
`System.Security.Cryptography.PemEncoding.Write`, a .NET 5 API, and PowerShell 7.1 is the first
release built on .NET 5. [Amended A2 by E3: the key is generated as
`PemEncoding.Write('RSA PRIVATE KEY', $rsa.ExportRSAPrivateKey())`; `RSA.ExportRSAPrivateKeyPem`
is a .NET 7 API and is not used, here or in the README's manual step.]

## Parameters

Exactly these three, in this order, and no others:

| Name        | Type       | Default          |
|-------------|------------|------------------|
| `-Server`   | `[string]` | `'localhost\Dev'` |
| `-Database` | `[string]` | `'DMAuth'`       |
| `-Seed`     | `[switch]` | not set          |

## Connection string

The script uses, for every database step:

    Server=<Server>;Database=<Database>;Trusted_Connection=True;TrustServerCertificate=True

With the defaults this equals `ConnectionStrings:DmAuth` in `src/DMAuth.Web/appsettings.Development.json`.

## Invocation forms the README quotes

Run from the repository root in PowerShell 7.1+:

    .\eng\dev\setup.ps1 -Seed
    .\eng\dev\setup.ps1

## Steps, in this order

1. **Migrate.** `dotnet ef database update --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web --connection <connection string>`. Creates the database when it does not exist.
2. **Signing key.** Ensures the .NET user secret `Jwt:RsaPrivateKeyPem` on `src/DMAuth.Web`
   (UserSecretsId `c83e5f06-f255-46ce-b556-7c878ca5e5ae`). When no value is set, generates a
   2048-bit RSA private key, PEM-encoded, and stores it. When a value is set, leaves it unchanged.
   The key's value is never written to the console or any output stream.
3. **Seed — only when `-Seed` is passed.** Runs `eng/dev/seed-data.sql` through `Invoke-Sqlcmd`
   with the connection string above. Installs the `SqlServer` module for the current user first
   when it is not available. Without `-Seed`, nothing is seeded and the module is not touched.

The script reads no Key Vault, calls no `az` command, and requires no Azure sign-in.
