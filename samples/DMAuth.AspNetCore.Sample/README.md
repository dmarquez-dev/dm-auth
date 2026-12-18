# DMAuth.AspNetCore sample

A minimal ASP.NET Core app that signs its users in through [`DMAuth.AspNetCore`](../../src/DMAuth.AspNetCore/README.md) against a local DM Auth. It references the package project, registers it with one `AddDmAuth` call, maps the package's `/auth/login` and `/auth/logout` endpoints, and serves one page at `http://localhost:5080`:

- signed in, the page shows the user's name, when the saved access token expires, and a **Sign out** button;
- signed out, it shows `Signed out` and a **Sign in** link.

## Prerequisites

Run these from the repository root.

1. **The local database is migrated.** A local database that lags the migrations breaks sign-in, so apply any pending one first:

   ```bash
   dotnet ef database update --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web
   ```

2. **The DM Auth API runs on `https://localhost:7259`.**

   ```bash
   dotnet run --project src/DMAuth.Web --launch-profile https
   ```

   To see the session refresh within a minute, start it with a one-minute access token instead:

   ```bash
   dotnet run --project src/DMAuth.Web --launch-profile https -- --Jwt:AccessTokenExpiryMinutes=1
   ```

3. **The SPA dev server runs**, because DM Auth's login and consent pages are served by it:

   ```bash
   npm --prefix src/DMAuth.Client run dev
   ```

## Register the client at DM Auth

Sign in to the DM Auth SPA, open the **Clients** page (`/clients`), and register a **Confidential** client with:

- redirect URI `http://localhost:5080/signin-oidc`
- scopes `openid profile email offline_access`

DM Auth shows the client secret once, when the client is created; keep it for the next step.

## Set the client id and secret

The sample's `appsettings.json` holds the authority, an empty client id and a `null` client secret. Supply the client's id and secret as user secrets of the sample project, never in a committed file:

```bash
dotnet user-secrets set "DmAuth:ClientId" "<client id>" --project samples/DMAuth.AspNetCore.Sample
dotnet user-secrets set "DmAuth:ClientSecret" "<client secret>" --project samples/DMAuth.AspNetCore.Sample
```

Without them the app fails at startup, naming the missing setting.

## Run

```bash
dotnet run --project samples/DMAuth.AspNetCore.Sample
```

Open `http://localhost:5080` and choose **Sign in**. DM Auth's login and consent pages appear, and then the sample shows your name. With the one-minute access token, reload after more than a minute: the name is still there and the expiry time has moved on, because the package refreshed the session. **Sign out** returns the page to `Signed out`; signing in again goes back to DM Auth, which may not ask for the password, because DM Auth's own session survives the sign-out.
