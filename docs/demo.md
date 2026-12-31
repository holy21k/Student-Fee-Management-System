# Eight-minute demonstration

Use a fresh demo database. Keep Swagger open in a second tab. Each role can use its own tab.

1. **Admin, two minutes.** Show total billed and outstanding by grade. Open Academic years and the two generated terms. Search for Hana under Students. Inspect the grade and section, then the linked parent and fee items. Edit a Term 2 fee for Grade 5.
2. **Finance, two minutes.** Generate Grade 5 invoices for Term 2. Preview lines, issue once and repeat the preview to show skips. Apply a fixed scholarship with a reason and record a partial cash payment. Download its PDF. Show that an excess amount fails.
3. **Family, one minute.** Sign in as parent. Compare the two linked balances. Open an invoice and notify a bank deposit with a new reference. Sign in as student in another tab and confirm only Hana appears.
4. **Finance, two minutes.** Open Bank notifications, filter Pending and approve the submitted record. Reject another with a reason. Refresh the parent's page with the refresh button to show the decision. Open a statement, void the earlier cash payment with a reason and compare the balance and collection totals.
5. **Reports and security, one minute.** Filter Outstanding by grade, term and status. Export the CSV. Select a date range under Collections. Show the direct authorization test and explain how the service obtains student IDs from the authenticated user.

## Suggested commits for team review

Each contributor should inspect, run and explain their own changes before committing.

- Database contributor — Map the 16 approved tables and verify the migration catalog.
- API contributor — Authenticate active accounts and enforce household access.
- Billing contributor — Serialize invoice issuance, payment decisions and receipts.
- React contributor — Integrate role workspaces, accessible forms and exports.
- QA contributor — Verify rollback, concurrency, household isolation and PDF contents.
- Documentation contributor — Record setup, test evidence, known gaps and demonstration steps.
