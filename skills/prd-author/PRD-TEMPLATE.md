---
id: PRD-00000000-0000-0000-0000-000000000000
title: Short imperative title of the feature
maxRounds: 3
repos:
  # name: letters, digits, - or _. path: local path on the developer machine. base: target branch of the MR.
  - { name: api, path: ~/src/acme-web-api, base: main }
  - { name: web, path: ~/src/acme-web-ui, base: main }
conditions:
  # One observable result per condition. check = command run from the repo root. Exit code 0 means pass.
  - id: C1
    repo: api
    text: "POST /api/users with a valid body returns 201 and the new id. A duplicate email returns 409."
    check: "dotnet test --filter 'FullyQualifiedName~UsersApiTests.Create'"
  - id: C2
    repo: web
    text: "Submitting the New user form calls POST /api/users and the new row appears in the table without a reload."
    check: "npx playwright test tests/users-page.spec.ts -g 'create adds row'"
---

## Goal

One paragraph: who can do what after this ships, and why it matters.

## Background

What exists today, with `path:line` references. What triggered this work (ticket, incident, request).

## Data source

| Table or source | Columns or fields used | Notes |
|---|---|---|
| `users` | `id uuid pk, email text unique, name text, role text, deleted_at timestamptz null` | new column `deleted_at`, see migration in api manifest |

## Repo: api

**Stack:** .NET 8, ASP.NET Core, EF Core 8 (Postgres), xUnit + WebApplicationFactory.
**Build:** `dotnet build`. **Test:** `dotnet test`.
**Conventions:** read `AGENTS.md` at repo root. Controllers only validate and delegate (`src/Features/Orders/OrdersController.cs:12-60`).
**Pattern to copy:** `src/Features/Orders/` is the closest feature. Mirror its handler, request/response and repository split.

### File manifest (build order)

| # | File | Action | What |
|---|---|---|---|
| 1 | `src/Infrastructure/Migrations/2026xxxx_AddUsers.cs` | create | table `users` as in Data source, unique index on `lower(email)` |
| 2 | `src/Domain/Users/User.cs` | create | entity, no EF attributes |
| 3 | `src/Features/Users/Create/CreateUserHandler.cs` | create | `Task<Result<Guid>> HandleAsync(CreateUserRequest r, CancellationToken ct)` |
| 4 | `src/Program.cs:40` | edit | register `IUserRepository` next to `IOrderRepository` |

### Contract (produced here, consumed by web)

```http
POST /api/users
{ "email": "a@b.com", "name": "Ann", "role": "member" }
201 { "id": "3f2a..." }
409 { "error": "email_taken" }
422 { "errors": { "email": ["invalid"] } }
```

### Tests

| Condition | Test file | Test name | Arrange / Act / Assert |
|---|---|---|---|
| C1 | `tests/Features/Users/UsersApiTests.cs` | `Create_returns_201`, `Create_duplicate_returns_409` | empty db / POST twice / 201 then 409 |

## Repo: web

Same structure as the api section: stack, build, test, conventions, pattern to copy, file manifest, consumed contract (reference the api section, don't repeat it), visible states (empty, loading, error, success), tests.

## Cross-repo order

1. api: migration, endpoint, contract tests (producer)
2. web: page and Playwright tests against the api contract (consumer)

## Rules

- Parameterized queries only.
- Follow the existing layering. No business logic in controllers or components.
- Do not add packages unless listed here.

## Non-functional

Limits that the checks enforce or that reviewers check: response time, page size, accessibility, logging. Write "none" if there are none.

## Out of scope

- Authentication and permissions
- Pagination

## Open questions

None. (Any open item here blocks approval of the PRD MR.)
