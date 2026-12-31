# Nordlys Identity — Entra ID lifecycle automation

Manual IT onboarding and offboarding is slow and risky: leavers keep access after their last day, joiners wait for accounts and licences, and there is no reliable audit trail. Service desk ticket intake is equally manual. This project automates the identity lifecycle (joiner / mover / leaver) on Azure and Microsoft Entra ID, with a path to support-ticket triage.

It is a portfolio application by [Mustafa Buga](https://github.com/mubu002), a .NET developer and former service desk engineer. The default configuration runs fully offline: seeded demo users, a mock Microsoft Graph directory, and labelled persona sign-in. No Azure tenant and no API keys are required.

## Features

- ASP.NET Core (.NET 8) Razor Pages UI and JSON API
- Clean architecture: Domain, Application, Infrastructure, Web
- SSO with OAuth 2.0 / OpenID Connect against Entra ID (`Microsoft.Identity.Web`), plus a demo sign-in that issues the same role claims
- App roles `ITAdmin`, `HRManager`, `Employee` and role-based authorization policies
- `IIdentityDirectory` with `MockGraphDirectory` (in-memory, seeded) and `GraphDirectory` (Microsoft Graph SDK v5)
- Joiner, mover and leaver flows. Leaver disables the account, revokes sign-in sessions, removes group memberships and removes licences
- Immutable audit log (who, what, target, when, result) stored in SQLite via EF Core, visible to IT admins
- xUnit unit tests and `WebApplicationFactory` integration tests, including “Employee cannot offboard”
- Dockerfile and GitHub Actions CI (restore, build, test, format, Docker image)

## Architecture

```mermaid
flowchart LR
  Browser[Browser] --> Web[ASP.NET Core Web]
  Web --> Auth{Auth:Mode}
  Auth -->|Demo| Cookie[Demo cookie + persona roles]
  Auth -->|EntraId| OIDC[OAuth 2.0 / OIDC Entra ID]
  Web --> App[Application lifecycle orchestrator]
  App --> Dir{Directory:Mode}
  Dir -->|Mock| Mock[MockGraphDirectory]
  Dir -->|Graph| Graph[Microsoft Graph SDK]
  App --> Audit[(SQLite audit + runs)]
```

| Layer | Responsibility |
| --- | --- |
| Domain | Users, access catalog, lifecycle runs, audit records, app role names |
| Application | `LifecycleOrchestrator`, directory and audit abstractions |
| Infrastructure | Mock Graph, real Graph client, EF Core SQLite stores |
| Web | Razor Pages, API, demo cookie auth, Entra ID OIDC |

## Tech stack

- .NET 8, ASP.NET Core Razor Pages
- Microsoft.Identity.Web (OIDC)
- Microsoft Graph SDK v5, Azure.Identity
- EF Core + SQLite
- xUnit, FluentAssertions, Microsoft.AspNetCore.Mvc.Testing
- Docker, GitHub Actions

## Run locally (demo mode)

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet restore
dotnet run --project src/IdentityAutomation.Web
```

Open [http://localhost:5080](http://localhost:5080). You are redirected to **Demo sign-in**. Pick a persona:

| Persona | Role | What you can do |
| --- | --- | --- |
| Sigrid Haugen | ITAdmin | Joiner, mover, leaver, audit log |
| Henrik Dahl | HRManager | Joiner, mover, leaver |
| Nora Vik | Employee | Read-only directory |

Suggested click-through: sign in as Henrik Dahl → **Leaver** → offboard Lars Berg → confirm the run steps → sign in as Sigrid Haugen → **Audit log**.

### Docker

```bash
docker build -t entra-identity-automation .
docker run --rm -p 8080:8080 entra-identity-automation
```

Open [http://localhost:8080](http://localhost:8080). Demo mode is the container default.

### Tests

```bash
dotnet test
```

## Switch to real Entra ID and Microsoft Graph

Keep secrets out of source control. Use environment variables or a secret store.

1. Set `Auth:Mode` to `EntraId` and `Directory:Mode` to `Graph`.
2. Register an application in Entra ID.
3. Add a client secret (or, in Azure, a managed identity) and store it as `AzureAd__ClientSecret` / `Graph__ClientSecret`.
4. Set redirect URI `https://<host>/signin-oidc` and front-channel logout `/signout-callback-oidc`.
5. Create app roles `ITAdmin`, `HRManager` and `Employee` on the app registration and assign them to users or groups.
6. Grant **application** Microsoft Graph permissions (admin consent) with least privilege for this workload:

| Permission | Why it is required |
| --- | --- |
| `User.ReadWrite.All` | Create users, update profile on mover, disable accounts on leaver |
| `GroupMember.ReadWrite.All` | Add and remove security group memberships for joiner, mover and leaver |
| `User.RevokeSessions.All` | Invalidate refresh tokens so a leaver cannot keep using existing sessions |
| `LicenseAssignment.ReadWrite.All` | Assign licences on joiner and remove them on leaver so paid seats are recovered |

`User.Read.All` is included in the write permission above for listing users. Prefer Privileged Identity Management and access reviews for any standing privileged group; this sample maps job function to groups and does **not** auto-assign the Privileged Access group.

Example environment (do not commit values):

```bash
export Auth__Mode=EntraId
export Directory__Mode=Graph
export AzureAd__TenantId=<tenant-id>
export AzureAd__ClientId=<app-client-id>
export AzureAd__ClientSecret=<from-secret-store>
export Graph__TenantId=<tenant-id>
export Graph__ClientId=<app-client-id>
export Graph__ClientSecret=<from-secret-store>
```

`GraphDirectory` uses the client credentials flow (`https://graph.microsoft.com/.default`). Interactive user tokens are used only for signing in to the web app.

## Mapping to service desk and IAM work

These are standard enterprise scenarios the design supports. They describe the product, not a claim that every control was operated in production by the author.

- **Leaver / access removal.** Disabling the account, revoking sessions, stripping groups and licences is the same control set a service desk uses when HR reports a last working day. The audit log is the evidence pack for access reviews.
- **Joiner / Autopilot onboarding.** Creating the user, assigning the baseline “All Employees” group and a Microsoft 365 licence is the identity half of Autopilot: the device cannot enrol a productive user until the cloud identity, groups and licence exist.
- **Mover.** Changing department and reconciling groups/licences is how access stays aligned when someone moves from a regional advisor role into Finance or IT.
- **MFA rollout.** After a joiner exists, Conditional Access can require Microsoft Authenticator instead of SMS. Session revocation on leaver (and after a compromised-account ticket) forces re-authentication with the current MFA method.
- **Privileged and security admin roles.** The Privileged Access group is seeded for the IT admin persona and is excluded from automatic joiner assignment. Production tenants should use PIM eligible assignments, approval and time-bound activation rather than standing membership.
- **Role-based access to the tool itself.** Employees cannot start offboarding; HR can run lifecycle; only IT admins read the audit log. That mirrors separation of duties on a service desk.

## Configuration

| Key | Default | Meaning |
| --- | --- | --- |
| `Auth:Mode` | `Demo` | `Demo` or `EntraId` |
| `Directory:Mode` | `Mock` | `Mock` or `Graph` |
| `ConnectionStrings:Audit` | `Data Source=App_Data/identity-automation.db` | SQLite path |

Environment variables use double underscores, for example `Auth__Mode=Demo`.

## Roadmap (priority 2)

- AI support-ticket triage: category (access request, password/MFA, hardware, software, other), priority and suggested reply; offline classifier in demo mode; Azure OpenAI optional via config; UI page and tests
- Bicep IaC under `/infra` (Container Apps or App Service, Key Vault, user-assigned managed identity, Log Analytics, app registration notes), `az bicep build` in CI, what-if
- Manual deploy workflow (`workflow_dispatch`) using `azure/login` with OIDC federated credentials (no stored secrets)
- PowerShell (Microsoft.Graph) and Bash (`az` / Graph REST) joiner and leaver scripts with `-WhatIf` / dry-run, plus Pester tests
- Optional SAML note: Entra ID can also federate SAML 2.0 applications; this sample uses OIDC for the portal itself

## Licence

MIT. Demo identities use the fictional `@nordlys.example` domain.
