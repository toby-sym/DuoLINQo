# Local development and production split

## Local development

Use .NET 10, Node.js 24, and Docker Compose. The local database is an isolated `duolinqo` Postgres service with its own Compose volume and host port 5434. It does not connect to or reuse LIFT's database.

```sh
docker compose up -d db
dotnet run --project src/DuoLINQo.Api --urls http://localhost:5142
```

In another terminal:

```sh
npm ci --prefix client
npm run dev --prefix client -- --host 0.0.0.0 --port 3000
```

Vite proxies `/api` to the local ASP.NET API. The API uses the `duolinqo` development database and applies EF Core migrations on startup. To stop only this local database, run `docker compose down`; add `-v` only if you intend to delete its local practice data.

## Production deployment shape

`main` is for local development and reviewed changes. `release` is for production promotion and carries a release-only version at `client/release-version.txt`; `main` intentionally has no version file, so local builds display `Development`. The Dockerfile embeds the release file's version in the frontend; no Coolify build argument is required. DuoLINQo's first production version is `0.1.0`. GitHub Actions runs the same validation, reference tests, Docker build, and disposable Postgres smoke check on `main`, topic branches, and `release`. It does not publish an image or deploy. A release push may also be observed by an external Coolify webhook; that setting is not stored in this repository.

In Coolify, select the Dockerfile build pack, use the repository root as the build context, and set the Dockerfile path to `Dockerfile`. Do not select the Compose build pack: `compose.yaml` is for local development, defines only the local Postgres service, and contains development-only database settings. Build the image from the repository root. Its Node 24 stage builds the Vite UI, then its .NET 10 stages publish the API and copy the UI into `wwwroot`. The image exposes port `8080` and serves the UI and API from the same origin. Its baked `ASPNETCORE_URLS` binds to `http://+:8080`; `/api/health` returns success only while Postgres is reachable. The API and UI require no build-time secrets, Cloudflare AI credentials, or LLM service.

The app container has no bundled database. Create and start DuoLINQo's own Postgres resource and database/user first. Wait until Postgres is accepting connections, then start the app; on its first start the API runs the checked-in EF Core migrations before serving requests. If Coolify shows both resources as Exited, start the database first and confirm it is healthy before starting the app. Cloudflare Tunnel should route `duolinqo.toby-sym.co.uk` to the DuoLINQo app service on port `8080`; UI and API share this host, so no separate `/api` route is needed. The app uses no Cloudflare AI or LLM credentials.

Set the runtime environment variables `ConnectionStrings__Postgres` (the dedicated database connection string), `Auth__CookieName=DuoLINQo.Auth`, `Auth__KeyDirectory=/var/lib/duolinqo/keys`, and `ASPNETCORE_ENVIRONMENT=Production`. Mount a private persistent volume at `/var/lib/duolinqo/keys` so Identity cookies survive container replacement. The Docker image already binds to port `8080`; these are runtime settings, not build-time secrets. The release version file is public build metadata. No production connection string, cookie key, webhook, or credential is stored in the repository.

## Database migrations, backups, and restore

The API applies pending EF Core migrations on startup. The checked-in migrations create the Identity and practice tables, add nullable draft/snapshot columns, and add two uniqueness constraints. They do not delete practice rows. If the target database already contains app data, check the constraint preconditions before starting the app: there must be at most one active session per user and at most one attempt per session/question. A violation makes startup migration fail and keeps the app unavailable until corrected.

Before starting against any database that may contain data, take a backup of DuoLINQo's Postgres database and the private Data Protection key volume. Keep the database and key-volume backups together. Test restoration into separate DuoLINQo resources before relying on them; never restore LIFT data into DuoLINQo. To restore, stop the app, restore the database backup and key volume, then start the app and confirm `/api/health`. If the key volume cannot be restored, stored progress remains in Postgres but existing sign-in cookies will need to be replaced by logging in again.

For an existing DuoLINQo schema, these read-only checks show whether the two unique indexes can be created:

```sql
SELECT "SessionId", "QuestionId", COUNT(*)
FROM "PracticeAttempts"
GROUP BY "SessionId", "QuestionId"
HAVING COUNT(*) > 1;

SELECT "UserId", COUNT(*)
FROM "PracticeSessions"
WHERE "CompletedAt" IS NULL
GROUP BY "UserId"
HAVING COUNT(*) > 1;
```

## Manual first-deploy checklist

1. Promote the reviewed `main` commit only after its green CI result; the `release` push also runs CI and may be seen by Coolify if its external source is configured to track `release`.
2. Keep `client/release-version.txt` on `release` only. It sets the frontend's visible version; no tag, GitHub Release, or manual build argument is needed.
3. In Coolify, select the Dockerfile build pack, root build context, and `Dockerfile`; route `duolinqo.toby-sym.co.uk` to the DuoLINQo app service on port `8080`. Cloudflare Tunnel should route this hostname to that app service. The UI and API share the hostname; no separate `/api` route is needed.
4. Start DuoLINQo's dedicated Postgres resource first. Configure the runtime variable `ConnectionStrings__Postgres` with its connection string, `Auth__CookieName` as `DuoLINQo.Auth`, `Auth__KeyDirectory` as `/var/lib/duolinqo/keys`, and explicitly set `ASPNETCORE_ENVIRONMENT=Production`.
5. Mount a private persistent volume at `/var/lib/duolinqo/keys` and configure backups for both it and the Postgres database. Review the migration preconditions and take a backup first if the database may contain data.
6. Start the app after Postgres is healthy. Wait for `/api/health` to return `{"status":"ok","database":"ok"}` before checking sign-up and a saved session.

This repository contains no automated image publication or deploy workflow. GitHub checks do not inspect external Coolify source settings, webhook delivery, database backups, tunnel routing, or secret values.
