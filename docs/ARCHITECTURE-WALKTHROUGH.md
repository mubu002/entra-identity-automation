# Architecture walkthrough

Interview notes for this repository. The goal is to explain why the code is shaped this way, not to recite file names.

## Layers

**Domain** has no dependency on ASP.NET, Graph or EF. It defines `DirectoryUser`, `AccessCatalog`, `LifecycleRun`, `AuditRecord` and the app role names. `AccessCatalog.For(jobFunction)` is the joiner package: baseline group plus function group and licence. Privileged Access is not in that package.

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

## Why these decisions

**Clean architecture.** Lifecycle rules are the part a reviewer should be able to test without Kestrel. If Graph types leaked into the orchestrator, every test would need a tenant or a heavy fake of `GraphServiceClient`.

**`IIdentityDirectory`.** Demo and production share one orchestrator. Switching `Directory:Mode` from `Mock` to `Graph` changes the implementation, not the leaver sequence.

**Demo auth sharing the role-claims pipeline.** The persona picker writes `ClaimTypes.Role` with `ITAdmin`, `HRManager` or `Employee`. Entra ID app roles arrive as `roles` and `AppRoleClaimsTransformation` copies them onto `ClaimTypes.Role`. Policies call `RequireRole`. There is one authorization model.

**Append-only audit.** `IAuditLog` has `AppendAsync` and `QueryAsync`. There is no update or delete. SQLite is the store, not the policy. A later move to Azure SQL or Log Analytics can keep the same interface. ITAdmin is the only role that can read it, which matches separation of duties: HR can offboard, IT can inspect the trail.

**Session revocation order.** Disable, then revoke, then strip access. Disable stops new logons. Revoke kills tokens already issued. Group and licence removal then close the remaining authorization and cost. Doing licences first would leave a still-valid session with less access, but the account could still authenticate.

**Temporary passwords are not persisted.** The orchestrator returns the password on the in-memory run so the joiner redirect can show it once via TempData. `SqliteLifecycleStore` writes `null`. The API clears the field before serializing. A password sitting in SQLite or in `GET /api/lifecycle/runs/{id}` is a credential leak.

**Graph permissions.** Application permissions, not delegated, because offboarding must work when the actor is an HR user who is not a Graph admin. Least privilege for this workload:
- `User.ReadWrite.All` for create, update, disable.
- `GroupMember.ReadWrite.All` for membership.
- `User.RevokeSessions.All` because disable does not revoke tokens.
- `LicenseAssignment.ReadWrite.All` for assign and remove.

Broader roles such as Global Administrator are not required and should not be granted to the app.

## Trade-offs

- SQLite is simple and local. It is not replicated, and a hosted demo loses history on restart.
- Mock Graph is process memory. Restart restores the seed. That is acceptable for a demo and wrong for production.
- Leaver continues after a failed step. That can leave a Partial run that an operator must finish by hand. Stopping at the first failure would leave more access in place.
- Inferring `JobFunction` from department in `GraphDirectory` is a shortcut. A real tenant should store the function in an extension attribute or a source HR system.
- Demo persona sign-in has no password. It exists so a reviewer can try the app. It must stay off when `Auth:Mode=EntraId`.
- The catalog uses fixed group GUIDs. A real tenant needs those IDs replaced or looked up by name.

## Likely questions

**Why not call Graph from the Razor Page?**  
The page would own retries, audit and ordering. The orchestrator is the one place those rules live, and the API uses the same path.

**Why application permissions instead of delegated?**  
Delegated Graph would require the signed-in HR user to hold directory write rights. That collapses the HR / IT split. The app identity does the directory work; the user’s app role decides whether they may start the run.

**Why revoke sessions if the account is disabled?**  
Access tokens and refresh tokens issued before disable can remain valid until expiry. `revokeSignInSessions` forces re-authentication, which then fails because the account is disabled.

**How do you know Employee cannot offboard?**  
Integration tests sign in as Nora Vik and call both `/Lifecycle/Offboard` and `POST /api/lifecycle/offboard`. The page redirects to Access Denied. The API returns 403. Fallback authorization also rejects anonymous callers.

**What happens if Graph remove-group fails halfway?**  
The step is marked Failed, an audit Failure row is written, later steps still run, and the run is Partial. The audit correlation id is the run id, so the trail can be filtered to that offboarding.

**How would you take this to production?**  
Turn on Entra ID and Graph, put the client secret in Key Vault, replace SQLite with a durable store, map real group IDs, put privileged access behind PIM, and add a deploy pipeline with federated credentials. Those items are listed as next steps, not as finished work.

**What did you mock?**  
The directory and, in demo mode, the identity provider. Lifecycle ordering, authorization, audit writes and the UI are real application code.
