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

`main` is for local development and reviewed changes. `release` is reserved for production configuration and deliberate promotion. CI builds and checks `main` and topic branches but never publishes an image or deploys. Production promotion stays manual: review the `main` commit and CI result, then promote it to `release` using Toby's normal release process. This repository does not contain an automated publish or deploy workflow.

Build the production image from the repository root with the checked-in `Dockerfile`. Its Node 24 stage builds the Vite UI, then its .NET 10 stages publish the API and copy the UI into `wwwroot`. The final image serves both from the same origin on port 8080; `/api/health` returns success only while Postgres is reachable. The Dockerfile has no dependency on LIFT files or services.

The app container has no bundled database. Create and start DuoLINQo's own Postgres resource and database/user first. Wait until Postgres is accepting connections, then start the app; on its first start the API runs the checked-in EF Core migrations before serving requests. A clean database smoke check is: start the dedicated DB, run the app against it, confirm `/api/health` reports `database: ok`, and create a disposable account/session. If Coolify shows both resources as Exited on first deploy, start the database first, confirm it is healthy, then start or redeploy the app.

Set Coolify's runtime environment variable `ConnectionStrings__Postgres` to the dedicated database connection string. Also set `Auth__CookieName` to `DuoLINQo.Auth` and `Auth__KeyDirectory` to `/var/lib/duolinqo/keys`, then mount a private persistent volume at that path so Identity cookies survive container replacement. Keep that volume private and backed up. No production connection string, cookie key, webhook, or credential is stored in the repository.

## Manual first-deploy checklist

1. Keep the reviewed `main` commit and its green CI result as the source for the promotion.
2. Promote that commit to `release` using Toby's normal release process.
3. In Coolify, build from the repository root with `Dockerfile` and route `duolinqo.toby-sym.co.uk` to container port `8080`.
4. Create and start DuoLINQo's dedicated Postgres resource. Set `ConnectionStrings__Postgres`, `Auth__CookieName`, and `Auth__KeyDirectory`, and mount a private persistent volume at `/var/lib/duolinqo/keys`.
5. Start the app after Postgres is healthy. The API applies EF Core migrations at startup; wait for `/api/health` to return `{"status":"ok","database":"ok"}` before checking sign-up and a saved session.

This MVP task leaves `release`, Git tags, GHCR, and Coolify untouched. No automated production publish or deploy workflow is included.
