# School Ledger | School Fee Management System

An event-driven course project for a school that bills students by academic term. The web interface uses React and Vite. ASP.NET Core controllers use EF Core to read and write SQL Server. Money is recorded in Ethiopian birr. Use fictional data only in the demo.

## Windows quick start

Use a Windows development machine with a .NET 10 SDK, Node.js 22.15+ with npm, current Chrome and Docker Desktop running Linux containers. The included SQL Server 2022 Developer container is for development and testing. Review Microsoft's SQL Server container license before running the Compose configuration. Allow ports 5192, 5193 and 15433 on loopback. The first run downloads dependencies and the SQL Server image.

From PowerShell in the folder containing SFMS.slnx, run

```powershell
.\start.ps1
```

Open [School Ledger](http://127.0.0.1:5193) after the API prints its listening URL. The launcher installs the locked frontend dependencies and starts Vite in the background. It starts the API in the terminal. Use Ctrl+C to stop the API. For manual control of both terminals use the separate commands below. To stop the database while preserving the volume run `. .\local.ps1` then `docker compose stop`.

### Local demo credentials

|Username|Password|Access|
|---|---|---|
|admin|School2026!|Administrator|
|finance|School2026!|FinanceOfficer|
|parent|School2026!|Parent of Hana and Abel|
|guardian|School2026!|Parent of Sara|
|student|School2026!|Hana's student account|

The login shortcuts fill the username. The actual role comes from SQL Server. Session tokens expire in 60 minutes. Reloading the page clears the in-memory session. Five consecutive failures lock the account for 15 minutes. Updated passwords persist in the database.

## Manual setup and migrations

In the first PowerShell terminal, run

```powershell
. .\local.ps1
docker compose up -d --wait
dotnet restore
dotnet tool restore
dotnet ef database update --project backend/SFMS.Infrastructure --startup-project backend/SFMS.API
dotnet run --project backend/SFMS.API --urls http://127.0.0.1:5192
```

In another terminal from this same folder, run

```powershell
Set-Location frontend
npm.cmd ci
npm.cmd run build
npm.cmd run dev
```

[Swagger](http://127.0.0.1:5192/swagger) is enabled in Development. Submit a username and password at POST /api/auth/login. Copy only the returned token into Authorize. The UI adds the Bearer prefix.

The API applies pending migrations at startup. The manual update command is also available for a clean SQL database. Seed data is inserted at API startup only when the environment is Development, DemoPassword is configured and Users is empty. Restarting preserves transactions. No automatic conversion of the previous SQLite file takes place.

### Existing SQL Server 2019+ or Express

Use an empty development database and an account with permission to apply migrations. For example in a new PowerShell session, use

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__School = 'Server=.\SQLEXPRESS;Database=SFMS_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$env:JwtKey = [Convert]::ToBase64String($bytes)
$env:DemoPassword = 'School2026!'
.\start.ps1 -ExistingSql
```

Adjust the instance name. For manual migrations use the same environment and skip local.ps1 and Docker. See .env.example. Only use TrustServerCertificate with a local development server. The local Docker helper stores generated credentials in ignored .secrets.local. Keep that file private. Losing the database password does not reset a persistent volume. Production requires trusted TLS, externally managed secrets, least privilege, backup policy and first-user provisioning. Do not deploy the demo settings.

## Tests

Use a dedicated development SQL instance with database creation permissions. The integration fixtures use random database names and remove only their own test databases. Browser tests create additional fictional school records in the running instance. Use a separate database for browser tests if the demonstration data must remain unchanged.

```powershell
. .\local.ps1
docker compose up -d --wait
dotnet test --filter FullyQualifiedName~RulesTests
dotnet test
Set-Location frontend
npm.cmd ci
npm.cmd test
```

Run npm ci before starting Vite. Skip that line if Vite is already serving this folder. Start the API and Vite before npm test using the same demo password. The tests expect a fresh demo seed. For Edge set `$env:PW_CHANNEL = 'msedge'`. For Firefox run `npx.cmd playwright install firefox` and set `$env:PW_CHANNEL = 'firefox'`. For bundled Chromium install it using `npx.cmd playwright install chromium` and set `$env:PW_CHANNEL = 'chromium'`. See [test results](docs/test-results.md) for the tested configurations and open checks.

## Source map

|Path|Responsibility|
|---|---|
|backend/SFMS.Domain|16 domain entity types|
|backend/SFMS.Infrastructure|EF model configuration, SQL Server lock and migration|
|backend/SFMS.Application|Request contracts, account, setup, billing, seed, read, report and receipt services|
|backend/SFMS.API|Controllers, error and transaction middleware, auth, OpenAPI and startup|
|backend/SFMS.Tests|xUnit, SQL-backed WebApplicationFactory and schema tests|
|frontend/src|React Router shell, access, shared controls, administration, billing, dashboard, reports and API client|
|frontend/tests|Playwright browser workflows and direct HTTP ownership tests|
|docs|Audit, architecture, SQL transcription, screenshots, reference documents and demonstration|

Read the [audit](docs/audit.md), [architecture](docs/architecture/design.md), [database notes](docs/database/schema.md) and [live demonstration](docs/demo.md). The original [Figma link](https://www.figma.com/design/lRFyAnQJetS8A6pIg22bdM/Untitled?node-id=0-1) could not be opened here. Reference exports informed the styling.

## Troubleshooting

- If SQL Server is starting, run `docker compose ps` and `docker compose logs --tail 60 database` after loading local.ps1. Check Docker's available memory and the local port.
- If migration authentication fails, verify the selected server and secret without printing passwords. The first-run volume retains its original password.
- If 5193 is occupied, use the existing Vite instance or stop its terminal before starting another. Vite proxies /api to 5192.
- If the list is empty, check the logged-in role, current year, school enrollment and term fee items. A nonempty Users table skips the demo seed.
- A rejected reference stays reserved. Use a new bank transaction reference. Voids retain the original payment and receipt for audit.
- If a report has no rows, check both inclusive dates and whether payments have been voided. Use the header refresh button to see changes by another operator.

## Sources and attribution

The course guideline, Mini SRS, logical database dictionary, Figma exports and prior School Ledger code are in the project history or docs/references. Microsoft ASP.NET Core, Identity PasswordHasher, JWT Bearer, EF Core SQL Server, SqlClient, Swashbuckle, QuestPDF Community for educational use, xUnit and Microsoft.AspNetCore.Mvc.Testing support the API. React, React Router, Vite, Inter via Fontsource and Lucide provide the UI. Playwright and PDF.js verify the browser and PDF outputs. CSharpier and Prettier were used for formatting. Review QuestPDF licensing before use outside the educational project. OpenAI Codex assisted with the audit, implementation, tests and documentation. Team members must review their contributions, follow course AI disclosure rules and make their own meaningful Git commits.
