import React, { useState } from "react";
import { Collections } from "./Collections";
import { Link, useParams } from "react-router-dom";
import { api, download, money, sum, today } from "./api";
import { Table, Pick } from "./Shared";
const amount = ["amount", "Amount (ETB)", "number"],
  reference = ["bankReference", "Bank reference"],
  date = ["paymentDate", "Payment date", "date", { max: today() }],
  reason = ["reason", "Reason"];
export function commands(d, open, run) {
  const invoice = [
    "invoiceId",
    "Invoice · outstanding",
    d.invoices
      .filter((x) => x.balance > 0)
      .map((b) => ({
        id: b.invoiceId,
        name: b.invoiceNo + " · " + b.fullName + " · " + money(b.balance),
      })),
    { numeric: true },
  ];
  const initial = (b) => ({ invoiceId: b?.invoiceId, paymentDate: today() });
  return {
    pay: (b) =>
      open({
        title: "Record payment",
        content: (v) => {
          const bill = d.bill(v);
          if (!bill)
            return (
              <p>
                {invoice[2].length
                  ? "Select an invoice to review the balance."
                  : "There are no outstanding invoices."}
              </p>
            );
          const left = bill.balance - (v.amount || 0);
          return (
            <section className="quick">
              <small>
                {bill.fullName} · {d.term(bill.termId)}
              </small>
              <h3>{money(bill.balance)} outstanding</h3>
              {left < 0 ? (
                <strong role="alert">Payment exceeds balance.</strong>
              ) : (
                <p>After payment · {money(left)}</p>
              )}
            </section>
          );
        },
        initial: { ...initial(b), method: "Cash" },
        fields: [
          invoice,
          amount,
          ["method", "Method", ["Cash", "Bank Deposit"]],
          date,
          [...reference, "text", { when: (v) => v.method === "Bank Deposit" }],
        ],
        save: (v) =>
          api("payments", {
            ...v,
            bankReference: v.method === "Cash" ? null : v.bankReference,
          }),
        submit: "Save payment",
      }),
    notify: (b) =>
      open({
        title: "Notify bank deposit",
        initial: { ...initial(b), method: "Bank Deposit" },
        fields: [invoice, amount, ["bankName", "Bank name"], reference, date],
        save: (v) => api("payment-notifications", v),
      }),
    discount: (b) =>
      open({
        title: "Apply discount",
        initial: initial(b),
        fields: [
          invoice,
          ["type", "Type", ["Fixed", "Percentage"]],
          ["value", "Fixed ETB or percentage", "number"],
          reason,
        ],
        save: (v) => api("discounts", v),
      }),
    void: (p) =>
      open({
        title: "Void " + p.receiptNo + "?",
        fields: [reason],
        submit: "Void payment",
        save: (v) =>
          api("payments/" + p.paymentId + "/void", { action: "Void", ...v }),
      }),
    decide: (n, action) =>
      open({
        title: action + " " + n.bankReference + "?",
        content: () => (
          <p>
            {n.bankName} · {money(n.amount)} · {d.bill(n).fullName}
          </p>
        ),
        fields: action === "Reject" ? [reason] : [],
        submit: action,
        save: (v) =>
          api("payment-notifications/" + n.notificationId + "/review", {
            action,
            ...v,
          }),
      }),
    pdf: (p) =>
      run(async () => {
        download(await api("receipts/" + p.receiptId), p.receiptNo + ".pdf");
        return { message: "Receipt downloaded." };
      }, false),
    detail: (b) =>
      open({
        title: b.invoiceNo,
        content: () => (
          <>
            <h3>{b.fullName}</h3>
            <p>
              {d.term(b.termId)} · Due {b.dueDate} · {b.display}
            </p>
            {d.lines
              .filter((x) => x.invoiceId === b.invoiceId)
              .map((x) => (
                <p key={x.name}>
                  {x.name} · {money(x.amount)}
                </p>
              ))}
            <p>
              Discounts {money(b.discount)} · Paid {money(b.paid)}
            </p>
            <p>Original total {money(b.total)}</p>
            <b>Outstanding {money(b.balance)}</b>
            <History d={d} id={b.invoiceId} />
          </>
        ),
      }),
    issue: () =>
      open({
        title: "Generate invoices",
        initial: { scope: "Grade" },
        fields: [
          ["termId", "Academic year and term", d.periods, { numeric: true }],
          ["scope", "Bill by", ["Grade", "Student"]],
          [
            "gradeId",
            "Grade",
            d.grades,
            { numeric: true, when: (v) => v.scope === "Grade" },
          ],
          [
            "studentId",
            "Student",
            d.people,
            { numeric: true, when: (v) => v.scope === "Student" },
          ],
        ],
        submit: "Preview",
        save: async (v) => {
          const request = {
            termId: v.termId,
            ...(v.scope === "Grade"
              ? { gradeId: v.gradeId }
              : { studentId: v.studentId }),
          };
          const preview = await api("invoices", { ...request, preview: true });
          open({
            title: "Invoice preview",
            content: () => (
              <>
                <p>
                  {preview.eligible} eligible · {money(preview.total)} per
                  student
                </p>
                {preview.items.map((t) => (
                  <p key={t.name}>
                    {t.name} · {money(t.amount)} · {t.dueDate}
                  </p>
                ))}
                {preview.skipped.map((s) => (
                  <p key={s}>{s}</p>
                ))}
              </>
            ),
            submit: "Issue invoices",
            save: preview.eligible ? () => api("invoices", request) : undefined,
          });
          return { keep: true };
        },
      }),
  };
}
function History({ d, id, student }) {
  const match = (x) =>
    id ? x.invoiceId === id : d.bill(x).studentId === student;
  const events = [
    ...d.invoices.filter(match).map((x) => [x.issuedOn, x.invoiceNo, x.total]),
    ...d.discounts
      .filter(match)
      .map((x) => [
        x.appliedOn,
        x.type + " discount · " + x.reason + " · " + x.officer,
        -x.amount,
      ]),
    ...d.payments
      .filter(match)
      .flatMap((p) => [
        [
          p.paidOn,
          p.receiptNo + " · " + p.method + " · " + p.status,
          -p.amount,
        ],
        ...(p.voidedOn
          ? [
              [
                p.voidedOn,
                "Void " +
                  p.receiptNo +
                  " · " +
                  p.voidReason +
                  " · " +
                  p.voidOfficer +
                  " · " +
                  p.voidedOn.slice(11, 19) +
                  " UTC",
                p.amount,
              ],
            ]
          : []),
      ]),
  ];
  return (
    <section>
      <h3>Account activity</h3>
      {events
        .sort((a, b) => a[0].localeCompare(b[0]))
        .map(([day, label, n], i) => (
          <p key={i}>
            {day.slice(0, 10)} · {label} · {money(n)}
          </p>
        ))}
      {!events.length && <p>No activity yet.</p>}
    </section>
  );
}
export function Ledger({ page, d, actions: a, finance, family }) {
  const { id } = useParams(),
    [grade, G] = useState(""),
    [term, T] = useState(""),
    [status, S] = useState("");
  const target = d.students.find((s) => s.studentId === +id);
  const student = (r) => d.bill(r).fullName;
  if (page === "statements" && !id)
    return (
      <Table
        name="Student accounts"
        rows={d.students}
        columns={{
          Number: "studentNo",
          Name: "fullName",
          Grade: (r) => d.grade(r.gradeId),
          Status: "status",
          Outstanding: (r) =>
            money(
              sum(
                d.invoices.filter((b) => b.studentId === r.studentId),
                "balance",
              ),
            ),
        }}
        actions={(r) => (
          <Link to={"/statements/" + r.studentId}>Statement</Link>
        )}
      />
    );
  if (id && !target) return <p>Student unavailable.</p>;
  const invoiceRows = d.invoices.filter((b) => !id || b.studentId === +id);
  const filtered = invoiceRows.filter(
    (b) =>
      (!grade || b.gradeId == grade) &&
      (!term || b.termId == term) &&
      (!status || b.display === status || b.status === status),
  );
  const valid = (p) => p.status === "Valid";
  const receipt = (p) =>
    valid(p) ? (
      <>
        <button className="light" onClick={() => a.pdf(p)}>
          PDF
        </button>
        {finance && (
          <button className="light" onClick={() => a.void(p)}>
            Void
          </button>
        )}
      </>
    ) : (
      [
        p.voidReason,
        p.voidOfficer,
        p.voidedOn?.replace("T", " ").slice(0, 19) + " UTC",
      ].join(" · ")
    );
  const columns = {
    Date: (p) => p.paidOn.slice(0, 10),
    Receipt: "receiptNo",
    Student: student,
    Invoice: (r) => d.bill(r).invoiceNo,
    Method: "method",
    Amount: (p) => p.amount.toFixed(2),
    Status: "status",
  };
  if (page === "notifications")
    return (
      <>
        <Pick
          label="Decision"
          value={status}
          items={["Pending", "Approved", "Rejected"]}
          set={S}
        />
        <Table
          name="Bank notifications"
          rows={d.notifications.filter((n) => !status || status === n.status)}
          columns={{
            Student: student,
            Invoice: (n) => d.bill(n).invoiceNo,
            Bank: "bankName",
            Reference: "bankReference",
            Paid: "paymentDate",
            Amount: (n) => money(n.amount),
            Status: "status",
            Reason: "rejectReason",
            Submitted: (n) => n.submittedOn.slice(0, 10),
            Processed: (n) => n.processedOn?.slice(0, 10),
          }}
          actions={
            finance
              ? (n) =>
                  n.status === "Pending" &&
                  ["Approve", "Reject"].map((k) => (
                    <button key={k} onClick={() => a.decide(n, k)}>
                      {k}
                    </button>
                  ))
              : null
          }
        />
      </>
    );
  if (page === "collections") return <Collections payments={d.payments} />;
  if (page === "payments")
    return (
      <>
        {finance && <button onClick={() => a.pay()}>Record payment</button>}
        <Table
          name="Payment history"
          rows={d.payments}
          columns={columns}
          actions={receipt}
        />
      </>
    );
  const outstanding = page === "outstanding";
  return (
    <>
      {target && (
        <>
          <section>
            <h2>{target.fullName}</h2>
            <p>
              {target.studentNo} · {d.grade(target.gradeId)} · {target.status}
            </p>
            <h3>Outstanding {money(sum(invoiceRows, "balance"))}</h3>
          </section>
          <History d={d} student={+id} />
        </>
      )}
      <div className="row filters">
        <Pick label="Grade" items={d.grades} value={grade} set={G} />
        <Pick label="Term" items={d.periods} value={term} set={T} />
        <Pick
          label="Status"
          value={status}
          set={S}
          items={[
            "Unpaid",
            "Partially Paid",
            "Overdue",
            ...(outstanding ? [] : ["Paid"]),
          ]}
        />
        {finance && !id && !outstanding && (
          <button onClick={a.issue}>Generate invoices</button>
        )}
      </div>
      <Table
        name={outstanding ? "Outstanding invoices" : "Invoices"}
        rows={filtered.filter((b) => !outstanding || b.balance)}
        columns={{
          Student: "fullName",
          Number: "studentNo",
          Invoice: "invoiceNo",
          Term: (b) => d.term(b.termId),
          Due: "dueDate",
          Balance: (b) => b.balance.toFixed(2),
          Status: "display",
          ...(outstanding
            ? {
                "Days overdue": "days",
                Phone: (b) =>
                  d.phones
                    .filter((p) => p.studentId === b.studentId)
                    .map((p) => p.phone)
                    .join(", "),
              }
            : {}),
        }}
        actions={(b) => (
          <>
            <button className="light" onClick={() => a.detail(b)}>
              Details
            </button>
            {b.balance > 0 &&
              (finance ? (
                <>
                  <button onClick={() => a.pay(b)}>Pay</button>
                  <button className="light" onClick={() => a.discount(b)}>
                    Discount
                  </button>
                </>
              ) : family ? (
                <button onClick={() => a.notify(b)}>Notify</button>
              ) : null)}
          </>
        )}
      />
      {target && (
        <Table
          name="Payments"
          columns={columns}
          rows={d.payments.filter((p) => d.bill(p).studentId === +id)}
          actions={receipt}
        />
      )}
    </>
  );
}
