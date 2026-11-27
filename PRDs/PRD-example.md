---
id: PRD-7c1e9a52
title: Users API and admin form
maxRounds: 3
repos:
  - { name: api, path: ~/src/acme-web-api, base: main }
  - { name: web, path: ~/src/acme-web-ui, base: main }
conditions:
  - id: C1
    repo: api
    text: "POST /api/users {email, name, role} creates a row and returns 201 with the new id. A duplicate email returns 409. Emails are case-insensitive and stored lowercase."
    check: "dotnet test --filter 'FullyQualifiedName~UsersApiTests.Create'"
  - id: C2
    repo: api
    text: "GET /api/users returns only rows where deleted_at IS NULL, newest first."
    check: "dotnet test --filter 'FullyQualifiedName~UsersApiTests.List'"
  - id: C3
    repo: api
    text: "DELETE /api/users/:id sets deleted_at and returns 204. The row stays in the table. Deleting an already deleted user returns 404."
    check: "dotnet test --filter 'FullyQualifiedName~UsersApiTests.Delete'"
  - id: C4
    repo: web
    text: "The Users page shows a table and a New user form. Submitting calls POST and the new row appears without a reload."
    check: "npx playwright test users-page.spec.ts -g 'create adds row'"
  - id: C5
    repo: web
    text: "Delete asks for confirmation, calls DELETE and the row disappears. After a reload it is still gone."
    check: "npx playwright test users-page.spec.ts -g 'delete'"
---

## Goal

Admins can create, list and soft delete users from a new Users page backed by a new REST endpoint.

## Data source

Table `users`: `id uuid, email text unique, name text, role text, deleted_at timestamptz null, created_at, updated_at`.

## Rules

- Soft delete only. No hard delete anywhere.
- Parameterized queries only.
- Follow the existing controller, service and repository layering.
- `role` is one of admin, member, viewer. Default is member.

## Out of scope

- Authentication and permissions
- Pagination
- Restore (undelete)
