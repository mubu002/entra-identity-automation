# Architecture walkthrough

These are my interview notes for this repository. I explain why I shaped the code this way, not just where the files sit.

PRs #2, #3 and #4 add the mover guard, audit filters and CSV export, and the PowerShell leaver dry-run. I describe those choices here even if they are not merged yet.

## Layers

**Domain** has no dependency on ASP.NET, Graph or EF. I put `DirectoryUser`, `AccessCatalog`, `LifecycleRun`, `AuditRecord` and the app role names here. `AccessCatalog.For(jobFunction)` is the joiner package: baseline group plus function group and licence. I left Privileged Access out of that package.

**Application** owns the use cases. `LifecycleOrchestrator` talks to `IIdentityDirectory`, `IAuditLog`, `ILifecycleStore` and `IClock`. It does not know whether the directory is a dictionary or Microsoft Graph.

**Infrastructure** implements those abstractions. `MockGraphDirectory` is a concurrent in-memory store seeded with demo users. `GraphDirectory` uses Graph SDK v5 and client credentials. `SqliteAuditLog` inserts rows and never updates them. `SqliteLifecycleStore` persists run status so the UI can show step results after a redirect.

**Web** is the composition root. `Program.cs` reads `AUTH_MODE` or `Auth:Mode` and `Directory:Mode`, registers cookie auth or Microsoft.Identity.Web, and maps Razor Pages plus `/api`.

## Request flow: offboarding

1. HR or IT opens `/Lifecycle/Offboard` or `POST /api/lifecycle/offboard`. Authorization requires `HRManager` or `ITAdmin`. An Employee gets Access Denied or HTTP 403.
2. The page builds an `Actor` from the current claims (`NameIdentifier`, name, role).
3. `OffboardAsync` loads the target. It refuses unknown users and refuses self-offboarding.
4. A `LifecycleRun` is stored as Running, and a `LeaverStarted` audit row is written.
5. Steps run in order:
   - `DisableAccount` — `accountEnabled = false`. New sign-ins fail.
   - `RevokeSessions` — refresh tokens and current sessions are invalidated. Disable alone is not enough; a token issued minutes earlier can still work until it expires.
   - `RemoveGroups` — every group membership is removed, including Privileged Access.
   - `RemoveLicenses` — SKUs are removed so the seat is freed.
6. Each step writes Success or Failure to the audit log. A failed leaver step does not skip the rest: leaving a licence behind because session revoke failed is worse than recording Partial.
7. The run is marked Succeeded, Partial or Failed. The UI shows each step.

Joiner is stricter on the first step: if create fails, later steps are skipped. There is no user to license.

## Design choices

### Clean architecture

**What I chose.** Four projects: Domain, Application, Infrastructure, Web.

**Why.** I wanted the lifecycle rules testable without Kestrel or a tenant.

**Alternative I rejected.** One ASP.NET project with Graph calls in the Razor Pages.

**Trade-off.** More projects and mapping code. The gain is that `LifecycleOrchestrator` tests do not need HTTP.

**Follow-up.** Why not call Graph from the page?  
The page would own retries, audit and ordering. I keep those rules in the orchestrator, and the API uses the same path.

### `IIdentityDirectory`

**What I chose.** One interface, two implementations: `MockGraphDirectory` and `GraphDirectory`.

**Why.** Demo and production must share the same leaver sequence.

**Alternative I rejected.** `#if DEMO` branches inside the orchestrator.

**Trade-off.** The mock cannot prove Graph error shapes. I still get the same step order and audit writes.

**Follow-up.** How do you switch modes?  
`Directory:Mode=Mock` or `Graph`. Graph mode fails fast if tenant, client id or secret is missing.

### Demo auth sharing the role-claims pipeline

**What I chose.** Demo cookie sign-in writes `ClaimTypes.Role`. Entra ID `roles` claims are copied onto the same claim type. Policies call `RequireRole`.

**Why.** A reviewer can try the app without a tenant, and authorization stays one model.

**Alternative I rejected.** A separate demo authorization path, or skipping auth in demo.

**Trade-off.** Demo sign-in has no password. It must stay off when `Auth:Mode=EntraId`.

**Follow-up.** How do you know Employee cannot offboard?  
Integration tests sign in as Nora Vik and call `/Lifecycle/Offboard` and `POST /api/lifecycle/offboard`. The page redirects to Access Denied. The API returns 403.

### Append-only audit

**What I chose.** `IAuditLog` has `AppendAsync` and `QueryAsync` only. SQLite inserts; it never updates or deletes.

**Why.** An access review is worthless if HR can rewrite the trail.

**Alternative I rejected.** Mutable run notes, or logging only to the console.

**Trade-off.** SQLite is local and resets on a hosted demo restart. The interface can move to Azure SQL or Log Analytics later.

**Follow-up.** Who can read it?  
Only ITAdmin. HR can offboard. IT inspects the trail. That is separation of duties.

### Leaver step order and session revocation

**What I chose.** Disable, revoke sessions, remove groups, remove licences. Continue after a failed step.

**Why.** Disable stops new logons. Revoke kills tokens already issued. Then I close remaining authorization and cost.

**Alternative I rejected.** Delete the user immediately, or stop at the first failure.

**Trade-off.** A Partial run needs an operator to finish leftover work. Stopping early would leave more access in place. Immediate delete would destroy the mailbox and the audit target.

**Follow-up.** Why revoke sessions if the account is disabled?  
Access tokens and refresh tokens issued before disable can remain valid until expiry. `revokeSignInSessions` forces re-authentication, which then fails.

### Temporary passwords are not persisted

**What I chose.** Show the password once via TempData. Store `null` in SQLite. Strip it from API responses.

**Why.** A password in the run table or in `GET /api/lifecycle/runs/{id}` is a credential leak.

**Alternative I rejected.** Keep the password on the run so HR can look it up later.

**Trade-off.** If the operator misses the one-time page, they must reset the password. That is the correct failure mode.

**Follow-up.** Does Graph still receive the password?  
Yes, at create time, with force-change at next sign-in. The app just does not keep a copy.

### Graph permissions

**What I chose.** Application permissions: `User.ReadWrite.All`, `GroupMember.ReadWrite.All`, `User.RevokeSessions.All`, `LicenseAssignment.ReadWrite.All`.

**Why.** Offboarding must work when the actor is an HR user who is not a Graph admin.

**Alternative I rejected.** Delegated permissions, or Global Administrator on the app.

**Trade-off.** Application permissions are powerful. I still keep them to the four operations this workload needs.

**Follow-up.** Why application instead of delegated?  
Delegated Graph would require the signed-in HR user to hold directory write rights. That collapses the HR / IT split.

### Mover guard on a disabled account (PR #2)

**What I chose.** `MoveAsync` throws if `AccountEnabled` is false. The Move page hides the form. Tests include `Mover_rejects_disabled_account`.

**Why.** A mover reconciles groups and licences. On a leaver, that would restore access after offboarding.

**Alternative I rejected.** Allow the mover and hope the operator notices the account is disabled.

**Trade-off.** Re-enable is a separate controlled step. I did not build re-enable in this MVP.

**Follow-up.** What if someone posts the form anyway?  
The page model and the orchestrator both reject it. Groups and licences stay empty.

### Audit filters and ITAdmin-only CSV export (PR #3)

**What I chose.** Filter by actor, target, action, result and date. `GET /api/audit/export` returns CSV for ITAdmin only. Writes stay append-only.

**Why.** An access review needs “what happened to this user” and a file a reviewer can keep.

**Alternative I rejected.** An unfiltered page only, or letting HR export the trail.

**Trade-off.** CSV is easy to open and easy to abuse. I escape formula-like cells and keep export ITAdmin-only.

**Follow-up.** Does filtering change stored rows?  
No. Filters are read-path only. Duplicate audit ids are still rejected.

### PowerShell leaver dry-run (PR #4)

**What I chose.** `scripts/Invoke-Leaver.ps1` with `-UserPrincipalName` and `SupportsShouldProcess`. `-WhatIf` prints the same four steps and does not call Graph. Live mode uses Microsoft.Graph and least-privilege scopes. Pester runs in CI.

**Why.** Servicedesk work often starts as a checked script. Dry-run lets an operator confirm the target before touching a directory.

**Alternative I rejected.** A script that always calls Graph, or one that stores a client secret.

**Trade-off.** The script does not write the app audit log. It is an operator tool, not a second source of truth.

**Follow-up.** What happens with `-WhatIf`?  
`ShouldProcess` returns false. The script prints `DisableAccount`, `RevokeSessions`, `RemoveGroups`, `RemoveLicenses` and exits. Pester asserts that order.

## Other trade-offs

- Mock Graph is process memory. Restart restores the seed. That is acceptable for a demo and wrong for production.
- I infer `JobFunction` from department in `GraphDirectory`. A real tenant should store the function in an extension attribute or a source HR system.
- The catalog uses fixed group GUIDs. A real tenant needs those IDs replaced or looked up by name.

## How I would take this to production

1. Point `AUTH_MODE=EntraId` and `Directory:Mode=Graph` at a real tenant. Use a free Entra ID or Microsoft 365 Developer tenant for a lab; production would be the organisation tenant.
2. Replace the client secret with a managed identity or a Key Vault reference. Keep secrets out of git.
3. Add Bicep for the host, Key Vault, user-assigned identity and Log Analytics.
4. Deploy with GitHub Actions `workflow_dispatch` and `azure/login` using OIDC federated credentials, no stored client secret.
5. Replace SQLite with a durable store. Ship audit and app logs to Log Analytics. Alert on Partial leaver runs and on Graph 403s.
6. Map real group IDs. Put privileged access behind PIM. Add access reviews on the Privileged Access group.
7. Keep the PowerShell dry-run for break-glass operator work, and write those runs to the same audit trail.

Those items are the production path. They are not all built yet.

## What I mocked

The directory, and in demo mode the identity provider. Lifecycle ordering, authorization, audit writes and the UI are real application code.
