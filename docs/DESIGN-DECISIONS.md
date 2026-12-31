# Design decisions

This note records the main design choices in the identity lifecycle app. Each entry states the decision, the context, the alternatives I considered, and the trade-off I accepted.

## Clean architecture

**Decision.** Split the solution into Domain, Application, Infrastructure and Web.

**Context.** Lifecycle rules — joiner, mover, leaver, audit — need to stay stable when the directory or the sign-in method changes. I also need to test those rules without a tenant or a running web host.

**Alternatives considered.** A single ASP.NET project with Graph calls in the Razor Pages. That is faster to start, but the pages then own ordering, retries and audit.

**Trade-off.** More projects and mapping. The orchestrator tests run without HTTP.

## Directory abstraction

**Decision.** `IIdentityDirectory` with `MockGraphDirectory` for demo and `GraphDirectory` for a real tenant.

**Context.** The default run must work with no Azure tenant. Production still needs the same leaver sequence against Microsoft Graph.

**Alternatives considered.** Compile-time demo flags inside the orchestrator, or a mock HTTP handler in front of the Graph SDK.

**Trade-off.** The in-memory mock cannot reproduce every Graph error. Step order, authorization and audit writes stay the same in both modes. `Directory:Mode` selects the implementation. Graph mode fails at startup if tenant, client id or secret is missing.

## Shared role claims for demo and Entra ID

**Decision.** Demo sign-in writes `ClaimTypes.Role`. Entra ID `roles` claims are copied onto the same claim type. Policies use `RequireRole`.

**Context.** A public demo must be usable without an account. Authorization must not fork into a demo path and a production path.

**Alternatives considered.** Skip authentication in demo, or keep a separate demo policy set.

**Trade-off.** Demo sign-in has no password. It is labelled on every page and must stay off when `Auth:Mode` or `AUTH_MODE` is `EntraId`.

## Append-only audit

**Decision.** `IAuditLog` exposes append and query only. SQLite inserts rows and never updates or deletes them. Only ITAdmin can read or export the log.

**Context.** An access review needs who did what, to whom, when, and whether the step succeeded. HR can start offboarding; IT inspects the trail.

**Alternatives considered.** Console logs, or mutable notes on the lifecycle run.

**Trade-off.** SQLite is local and resets if a hosted process restarts. The interface can move to a durable store later without changing the write policy.

## Leaver order and partial failure

**Decision.** Disable the account, revoke sign-in sessions, remove group memberships, then remove licences. If one step fails, the remaining steps still run and the run is marked Partial.

**Context.** Disable stops new sign-ins. Tokens issued before disable can remain valid until they expire, so sessions must be revoked. Groups and licences are remaining authorization and cost.

**Alternatives considered.** Delete the user immediately, or stop at the first failed step.

**Trade-off.** A Partial run needs an operator to finish leftover work. Stopping early would leave more access in place. Immediate delete would remove the mailbox and the audit target.

## Temporary passwords

**Decision.** Generate a temporary password at joiner create time, show it once after the redirect, and do not persist it. API responses omit the value.

**Context.** Graph needs a password to create the user, with force-change at next sign-in. A stored password is a credential.

**Alternatives considered.** Keep the password on the lifecycle run so it can be looked up later.

**Trade-off.** If the operator misses the one-time page, the password must be reset. That is the intended failure mode.

## Graph permissions

**Decision.** Application permissions: `User.ReadWrite.All`, `GroupMember.ReadWrite.All`, `User.RevokeSessions.All`, `LicenseAssignment.ReadWrite.All`.

**Context.** Offboarding must work when the signed-in actor is an HR user who is not a directory administrator. The app identity performs the Graph writes. The user’s app role decides whether the run may start.

**Alternatives considered.** Delegated permissions on the signed-in user, or a directory admin role on the app.

**Trade-off.** Application permissions are broad. I limited them to the four operations this workload needs. Global Administrator is not required.

## Mover guard on a disabled account

**Decision.** `MoveAsync` rejects a disabled account. The Move page hides the form. A posted form is rejected as well.

**Context.** A mover reconciles groups and licences. On a leaver, that would restore access after offboarding.

**Alternatives considered.** Allow the mover and rely on the operator to notice the account is disabled.

**Trade-off.** Re-enable is a separate controlled step. This MVP does not re-enable accounts.

## Audit filters and CSV export

**Decision.** Filter the audit log by actor, target, action, result and date. `GET /api/audit/export` returns CSV for ITAdmin only. Writes stay append-only. Formula-like CSV cells are escaped.

**Context.** An access review needs a bounded query and a file a reviewer can keep.

**Alternatives considered.** An unfiltered page only, or export for any lifecycle role.

**Trade-off.** CSV is easy to open. Export stays ITAdmin-only, and filters never rewrite stored rows.

## PowerShell leaver dry-run

**Decision.** `scripts/Invoke-Leaver.ps1` takes `-UserPrincipalName` and supports `-WhatIf` through `SupportsShouldProcess`. Dry-run prints the same four steps as the app and does not call Graph. A live run uses the Microsoft.Graph module. Secrets come from the environment. Pester runs in CI.

**Context.** Servicedesk offboarding is often checked as a script before a directory change. The operator needs to confirm the target and the step order.

**Alternatives considered.** A script that always calls Graph, or a script that stores a client secret.

**Trade-off.** The script does not write the application audit log. It is an operator tool, not a second source of truth.

## Production path

A production deployment would point `AUTH_MODE=EntraId` and `Directory:Mode=Graph` at the organisation tenant, replace the client secret with a managed identity or Key Vault reference, add Bicep for the host and monitoring, deploy with GitHub Actions and OIDC federated credentials, replace SQLite with a durable store, and send logs to Log Analytics. Privileged access would sit behind PIM and access reviews. Those items are not all built yet.
