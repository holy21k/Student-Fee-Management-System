# School Ledger implementation

## Boundary and request flow

1. React Router renders the user's workspace. Vite proxies /api to ASP.NET Core locally. The client holds a short-lived bearer token in memory. Reloading the tab asks the user to sign in again.
2. ASP.NET Core validates the issuer, audience, signature and 60-minute expiry. It checks the active user and role in SQL Server on each request. Role policies and the student's query scope are independent checks. A foreign financial ID returns 404 so the response does not confirm the object's existence.
3. The administration, finance, ledger, reports and authentication controllers bind request records. Services return explicit projections or response records. No entity graph or password hash is sent to clients.
4. Application services perform the rules and use the Infrastructure DbContext as the data access boundary. The EF identity map and DbSets serve as unit of work and repositories. Domain holds the records. The initial EF migration executes a copy of Appendix A. Configuration, authentication, routing and startup stay in the API.
5. A database transaction wraps each API write. A transaction-owned SQL Server application lock serializes writes, including number assignment and cross-table reference checks. A failure rolls back the write. A rejected login is a special case because failed attempts must persist. Reads and downloads do not acquire the write lock.

## Why the write lock is shared

The reference can be present in either of two tables. Independent unique constraints cannot prevent two simultaneous writers from using one reference across tables. Operations take the lock before checking both tables. Approval excludes only its source notification. Direct database changes bypass the service, so restrict database access and route user writes through the API. The lock prioritizes correctness at school scale and limits write throughput. Reassess with load data before serving multiple schools.

## Routes

|Route under /api|Purpose|
|---|---|
|POST auth/login, auth/password|Issue token or verify current password before replacement|
|GET setup|Role-filtered setup projections and students|
|POST users, parents, academic-years, grades, sections, students, fee-types, fee-items|Admin creates a row or edits by ID. Two terms are generated per new year|
|DELETE grades/{id}|Only unreferenced grades|
|GET dashboard|Role-filtered ledger, dashboard and report inputs|
|GET statements/{id}, invoices/{id}|One student's or one invoice's scoped ledger|
|POST invoices|Preview or issue to exactly one grade or one student|
|POST discounts, payments, payments/{id}/void|Finance operations|
|POST payment-notifications|Parent or Student bank submission per FR-28|
|POST payment-notifications/{id}/review|Finance approval or rejection|
|GET receipts/{id}|Download the current valid receipt PDF|
|GET reports/collections?from=YYYY-MM-DD&to=YYYY-MM-DD|Inclusive staff report, all terms|

The client reuses the scoped ledger for statement and invoice views. It computes filtered CSVs from the displayed fields before pagination. Amounts in the database use decimal(10,2). Browser aggregates add integer cents. No online checkout, mobile money or late-fee automation was added.

## Visual evidence

See [Figma file](https://www.figma.com/design/lRFyAnQJetS8A6pIg22bdM/Untitled?node-id=0-1) and the exported [references](../references). The online file was inaccessible. The prototype montage informed the split login, indigo and teal palette, staff navigation, family header, finance quick action, collection chart, setup links and right drawer. The fourth account shortcut reflects the Student role in the specification. Small screens retain scrollable navigation and horizontally scrollable ledgers. Full frame-by-frame comparison remains open.
