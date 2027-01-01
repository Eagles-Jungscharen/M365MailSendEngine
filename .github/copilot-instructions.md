# Copilot Instructions for M365MailSendEngine

## Project context
- This repository is a .NET Azure Functions (isolated worker) app targeting `net10.0`.
- Core flow: timer-triggered processing of SharePoint list items, optional QR-code generation, and mail delivery via Microsoft Graph.
- Infrastructure is managed with Bicep (`main.bicep`, `keyvault.bicep`, `keyvaultAddPolicy.bicep`).

## Coding conventions
- Keep namespaces consistent with `EaglesJungscharen.Azure.Mailsender.*`.
- Prefer constructor injection via DI and keep services in `services/`.
- Use `builder.Configuration["..."] ?? throw new InvalidOperationException("Missing ...")` for required configuration values in `Program.cs`.
- Preserve existing SharePoint internal field names exactly (including `additinonalinfos` typo, which is intentionally mapped).
- Avoid reflection-based access for `Result<T>` members; use public members directly (for example `result.Exception`).
- Language conventions:
  - Code in English.
  - Comments in German.
  - Error messages in German.
  - Documentation in German.

## Reliability expectations
- Keep per-mail processing resilient: one failing request should not silently hide root cause information.
- For external HTTP calls, validate responses explicitly (for example `EnsureSuccessStatusCode` where appropriate).
- Log structured errors with request identifiers when available.

## Validation
- After code changes, run:
  - `dotnet build --no-restore`
- Keep changes surgical and avoid unrelated refactors.
