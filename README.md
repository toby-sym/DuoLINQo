# DuoLINQo

DuoLINQo is a small, focused practice arcade for learning C# through five-question sessions. Pick a topic and a challenge level, get useful explanations and hints, then come back to your saved progress.

## Run locally

Requirements: Docker Compose, .NET 10 SDK, and Node.js 24.

```sh
docker compose up -d db
dotnet run --project src/DuoLINQo.Api --urls http://localhost:5142
```

In another terminal:

```sh
npm ci --prefix client
npm run dev --prefix client -- --host 0.0.0.0 --port 3000
```

Open <http://localhost:3000>, create an account, and start with **Quick play**. The API uses the `duolinqo` database on its own local Postgres service at port 5434. The app creates its EF Core schema at startup. It does not need an LLM or code runner.

## Checks

Keep the local Postgres service running from the setup step above for the API flow test.

```sh
npm run lint --prefix client
npm run validate:bank --prefix client
npm test --prefix client
dotnet test tests/DuoLINQo.Api.Tests.csproj
```

See [docs/question-bank.md](docs/question-bank.md) for the tagged bank format and [docs/deployment.md](docs/deployment.md) for the local/production split.
