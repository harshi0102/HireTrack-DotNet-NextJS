# HireTrack — Recruitment & Applicant Tracking System
A local portfolio demonstration built with ASP.NET Core .NET 10, EF Core, SQLite, Next.js and TypeScript. Create job openings, register candidates, prevent duplicate applications, filter candidates and update hiring stages.

## Run locally
Install .NET 10 SDK and Node.js 22+. Open two terminals from this directory.

Backend:
```sh
cd backend
dotnet restore
dotnet run --urls http://localhost:5080
```
Swagger: http://localhost:5080/swagger. SQLite database is created automatically using EnsureCreated (not migrations).

Frontend:
```sh
cd frontend
npm install
npm run dev
```
Open http://localhost:3000. The API URL defaults to localhost:5080; optionally copy .env.example to .env.local.

## Manual smoke test
1. Create a job. 2. Add a candidate to that job. 3. Try adding the same email again; expect conflict. 4. Change stage to Interview and check dashboard. 5. Refresh to verify persistence. 6. Filter by name and stage.

## Limitations
Local single-user demonstration only. No authentication, production access controls, resume upload or automated tests. Use fictional candidate data. Do not expose this API publicly. Runtime/build tests have not been performed in the generation environment. Before public deployment, add authentication, authorization, migrations, validation and automated tests.
