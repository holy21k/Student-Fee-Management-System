# Phase 1 audit and conflict report

Sources in priority order are the December guideline, IEEE Mini SRS, Deliverable 2 including Appendix A, six prior screenshot views and legacy source. The Figma URL returned an access error. No complete frame inspection was possible. The images show a split sign-in, indigo rail, teal graphs, dark theme, payment drawer and family header. Thumbnail maps cannot establish exact spacing or all interactions.

|Existing implementation|Gap and affected stories|Correction and priority|Verification|
|---|---|---|---|
|Program.cs salted hashes, lockout, cookies|US01–03 stale sessions, missing student and management|P0 JWT and live role validation|invalid, locked, disabled, role and password requests|
|Model.cs SQLite EnsureCreated and guardian join|US04–07 fixed year, text grades and section, no parent contact|P0 Users, AcademicYear, Term, Grade, Section, Student, Parent, StudentParent, FeeType, FeeItem|compare migration metadata, edit fees after issue|
|Bill, Charge, Entry|US08–12 conflated history, admin billing, browser print|P0 separate Invoice, InvoiceLine, Discount, Payment, Receipt, PaymentNotification and atomic finance writes|replay, concurrency, rollback, PDF|
|main.jsx, style.css, ledger.css|US13–16 single term, missing phone, chronology and typed routes|P1 scoped reports, React Router and shared controls|date ranges, CSV, mobile|
|Parent filter and pending entries|US17–20 incomplete bank and rejection details|P0 ownership and atomic review|two households and invalid access|
|Fees.csproj, package scripts, start script, README and old smoke test|SDK 8, no migrations or npm tests|P1 SDK 10, xUnit and Playwright|clean builds and tests|

## Architecture and implementation order

Keep the earlier ZIP as the original baseline. Use a new SQL database without modifying the SQLite data. Preserve snapshot charges, earliest due dates, hashed passwords and existing visual language. Follow Appendix A exactly for business tables, with EF history separate. Resolve the cover's simulated writes in favor of SRS persistence. Enforce finance-only issuance and Student submission of own notifications per FR-28, with no direct financial writes. Use an application check for at least one current year alongside the filtered index for at most one. Percentage applies to open balance. Issuance, discounts, payments and decisions are serialized for the school.

Build Domain, EF Infrastructure, Application services and API controllers followed by accounts, academic setup, billing, review, reporting, React features, verification and handoff. The test matrix is the acceptance checklist.

