# Entra ID identity lifecycle

At Innovasjon Norge (via Centric, 2022–2024) I worked on a dedicated servicedesk team for about 900 employees. The work covered Azure, Autopilot and security, including the move from SMS 2FA to Microsoft Authenticator MFA, and activatable security admin roles. Joiner and leaver handling is where access leaks and audit gaps show up: a leaver can keep a session, a group or a licence after the last working day, and nobody can reconstruct who changed what.

I built this .NET 8 application to automate that lifecycle against Microsoft Entra ID. The default configuration is a demo: seeded users, an in-memory mock of Microsoft Graph, and a labelled persona picker. No tenant and no API keys are required. Real Entra ID sign-in and real Graph calls are in the code and turn on with configuration.

## How I built this

I designed and directed this work. The architecture and the joiner, mover and leaver flows come from my servicedesk and IAM experience at Innovasjon Norge. I used AI as a pair programmer to speed up the implementation. I reviewed and approved every change myself.

## What is mocked and what is real

| Piece | Demo (default) | Real mode |
| --- | --- | --- |
| Sign-in | Cookie after picking Sigrid Haugen (ITAdmin), Henrik Dahl (HRManager) or Nora Vik (Employee) | OAuth 2.0 / OpenID Connect via `Microsoft.Identity.Web` |
| Directory | `MockGraphDirectory`, in-memory, seeded `@nordlys.example` users | `GraphDirectory`, Microsoft Graph SDK v5, client credentials |
| Roles | Same `ClaimTypes.Role` values the Entra app roles use | App roles `ITAdmin`, `HRManager`, `Employee` on the app registration |
| Audit and run history | SQLite via EF Core | Same SQLite store |
| Temporary joiner password | Generated, shown once after onboarding, not stored | Same; Graph still receives the password at create time |

The demo identities are fictional. They are not Innovasjon Norge staff.

## What the app does

- Joiner: create the user, assign groups for the job function, assign a Microsoft 365 licence.
- Mover: update title and department, reconcile groups and licences with the new function. I reject a mover on a disabled account so a leaver cannot get access back through a job change.
- Leaver: disable the account, revoke sign-in sessions, remove group memberships, remove licences.
- Audit: append-only record of who did what, to whom, when, and whether it succeeded. ITAdmin only. I added filters and an ITAdmin-only CSV export for access reviews.
- Authorization: Employee can read the directory. HRManager and ITAdmin can run lifecycle. Only ITAdmin can read or export the audit log.

I run leaver steps in that order on purpose. Disable first so a new sign-in fails. Revoke sessions next so existing refresh tokens die. Then strip groups and licences. If one step fails, the remaining leaver steps still run, and the run is marked Partial.

I seed Privileged Access on the IT admin persona and do not assign it automatically on joiner. Standing privileged groups need extra approval, preferably PIM, not a default package.

## Architecture

```mermaid
flowchart LR
  Browser --> Web[ASP.NET Core]
  Web --> Auth{Auth:Mode}
  Auth -->|Demo| Cookie[Persona cookie]
  Auth -->|EntraId| OIDC[Entra ID OIDC]
  Web --> Orchestrator[Lifecycle orchestrator]
  Orchestrator --> Dir{Directory:Mode}
  Dir -->|Mock| Mock[MockGraphDirectory]
  Dir -->|Graph| Graph[Graph SDK]
  Orchestrator --> Db[(SQLite)]
```

I split the solution so Domain holds users, the access catalog, lifecycle runs and audit records. Application owns `LifecycleOrchestrator` and the `IIdentityDirectory` / `IAuditLog` abstractions. Infrastructure implements mock Graph, real Graph, and SQLite. Web is Razor Pages plus a small JSON API.

## Run the demo

.NET 8 SDK required.

```bash
dotnet restore
dotnet run --project src/IdentityAutomation.Web
```

Open http://localhost:5080 and pick a persona. Suggested path: Henrik Dahl → Leaver → Lars Berg → confirm the four steps → sign out → Sigrid Haugen → Audit log.

```bash
docker build -t entra-identity-automation .
docker run --rm -p 8080:8080 entra-identity-automation
```

```bash
dotnet test
```

Leaver dry-run (no Graph call):

```bash
pwsh ./scripts/Invoke-Leaver.ps1 -UserPrincipalName lars.berg@nordlys.example -WhatIf
```

## Configuration

| Key | Environment variable | Default | Meaning |
| --- | --- | --- | --- |
| `Auth:Mode` | `Auth__Mode` or `AUTH_MODE` | `Demo` | `Demo` or `EntraId` |
| `Directory:Mode` | `Directory__Mode` | `Mock` | `Mock` or `Graph` |
| `AzureAd:*` | `AzureAd__TenantId`, `AzureAd__ClientId`, `AzureAd__ClientSecret` | empty | Used when `Auth:Mode=EntraId` |
| `Graph:*` | `Graph__TenantId`, `Graph__ClientId`, `Graph__ClientSecret` | empty | Used when `Directory:Mode=Graph` |

Do not commit secrets.

## Running against a real Entra ID tenant (free)

A Microsoft 365 Developer Program tenant, or a free Entra ID tenant created at https://entra.microsoft.com, is enough. Nothing in this path needs a paid Azure subscription.

1. Create the tenant and sign in as the tenant admin.
2. App registrations → New registration. Name it. Supported account type: this organisational directory only.
3. Authentication → Add a platform → Web. Redirect URI: `https://localhost:5080/signin-oidc` for local HTTPS, or `http://localhost:5080/signin-oidc` if you run HTTP locally. Add the matching logout URL `/signout-callback-oidc`. For a hosted demo, use that host instead of localhost.
4. Certificates & secrets → New client secret. Copy the value once. Store it outside git.
5. App roles → Create `ITAdmin`, `HRManager` and `Employee`. Allowed member types: Users/Groups. Value must match those strings exactly.
6. Enterprise applications → the app → Users and groups → assign each test user one role.
7. API permissions → Microsoft Graph → Application permissions. Admin consent:
   - `User.ReadWrite.All` — create users, update profile on mover, disable the account on leaver. `User.Read.All` is not enough for writes.
   - `GroupMember.ReadWrite.All` — add and remove security group membership.
   - `User.RevokeSessions.All` — invalidate refresh tokens so a disabled leaver cannot keep using an existing session.
   - `LicenseAssignment.ReadWrite.All` — assign a licence on joiner and remove it on leaver.
8. Create security groups that match the IDs in `AccessCatalog`, or change those IDs to the tenant’s group object IDs. Licence SKU IDs in the catalog are the public Microsoft 365 E3 and E5 SKUs; confirm they exist in the tenant.
9. Run with:

```bash
export AUTH_MODE=EntraId
export Directory__Mode=Graph
export AzureAd__TenantId=<tenant-id>
export AzureAd__ClientId=<app-client-id>
export AzureAd__ClientSecret=<secret>
export Graph__TenantId=<tenant-id>
export Graph__ClientId=<app-client-id>
export Graph__ClientSecret=<secret>
dotnet run --project src/IdentityAutomation.Web
```

Interactive sign-in uses the delegated OIDC flow. Graph calls use the application client-credentials flow (`https://graph.microsoft.com/.default`). I do not use the signed-in user’s token to change other users.

## Design decisions

- I chose clean architecture so Graph and cookie details stay out of the lifecycle rules. I can test the orchestrator without HTTP or a tenant.
- I put `IIdentityDirectory` between demo and production. The UI and orchestrator do not know which implementation is registered.
- I made demo sign-in write the same role claims Entra ID app roles produce. I did not duplicate authorization policies for demo.
- I made the audit log append-only in application code: insert and query, no update or delete.
- I do not write temporary passwords to SQLite, and I strip them from API responses. The joiner page shows the password once, on the redirect after create.
- I used SQLite because it is enough for a single-instance demo. It is not a shared audit store for multiple replicas.

## Limitations / next steps

This is a working MVP, not a production IAM platform.

- Ticket triage is not built. A later page could classify access, password/MFA, hardware, software and other, with an offline classifier in demo mode and Azure OpenAI behind config.
- There is no Bicep under `/infra` yet (Container Apps or App Service, Key Vault, managed identity, Log Analytics).
- There is no deploy workflow. A later `workflow_dispatch` job can use `azure/login` with OIDC federated credentials and no stored client secret.
- I added a PowerShell leaver dry-run in `scripts/Invoke-Leaver.ps1`. A matching joiner script and Bash versions are not built yet.
- The portal uses OIDC. SAML 2.0 is a separate Entra federation option for other apps; it is not implemented here.
- Graph group IDs in the demo catalog are placeholders until they are pointed at a real tenant.
- SQLite on a hosted demo resets when the process restarts.

Interview notes for the design are in [docs/ARCHITECTURE-WALKTHROUGH.md](docs/ARCHITECTURE-WALKTHROUGH.md).

## Licence

MIT.
