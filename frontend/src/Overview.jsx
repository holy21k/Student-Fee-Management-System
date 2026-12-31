import React from "react";
import { Link } from "react-router-dom";
import { money, sum } from "./api";
import { Table } from "./Shared";
export function Overview({ d, finance, family, actions }) {
  const h = d.dashboard;
  if (family)
    return (
      <>
        <section className="performance">
          <small>Outstanding across all terms</small>
          <h2>{money(sum(d.invoices, "balance"))}</h2>
        </section>
        <div className="children">
          {d.students.map((s) => (
            <section key={s.studentId}>
              <small>
                {d.grade(s.gradeId)} · {s.studentNo}
              </small>
              <h3>{s.fullName}</h3>
              <p>Outstanding balance</p>
              <h2>
                {money(
                  sum(
                    d.invoices.filter((b) => b.studentId === s.studentId),
                    "balance",
                  ),
                )}
              </h2>
              <Link to={"/statements/" + s.studentId}>View account →</Link>
            </section>
          ))}
        </div>
        {!d.students.length && (
          <p>No students linked. Contact the school administrator.</p>
        )}
      </>
    );
  const monthly = Array.from({ length: 6 }, (_, i) => {
    const date = new Date();
    date.setUTCDate(1);
    date.setUTCMonth(date.getUTCMonth() - 5 + i);
    return [
      date.toLocaleString("en", { month: "short", timeZone: "UTC" }),
      sum(
        d.payments.filter(
          (p) =>
            p.status === "Valid" &&
            p.paidOn.startsWith(date.toISOString().slice(0, 7)),
        ),
      ),
    ];
  });
  const peak = Math.max(
    1000,
    Math.ceil(Math.max(...monthly.map((m) => m[1])) / 1000) * 1000,
  );
  const line = monthly
    .map(
      ([, v], i) => (i ? "L" : "M") + i * 100 + " " + (160 - (152 * v) / peak),
    )
    .join(" ");
  const late = d.invoices.filter((b) => b.days);
  return (
    <>
      {finance ? (
        <section className="quick row">
          <div>
            <small>Quick action</small>
            <h3>Record a payment</h3>
            <p>Apply cash or a bank deposit to an existing invoice.</p>
          </div>
          <button onClick={() => actions.pay()}>Record payment</button>
        </section>
      ) : (
        <section className="row performance">
          <div>
            <small>Collection performance</small>
            <h2>{h.percentage}% collected</h2>
            <p>{money(h.net)} after discounts</p>
          </div>
          <progress
            aria-label="Percentage collected"
            max="100"
            value={h.percentage}
          />
        </section>
      )}
      <div className="cards">
        {Object.entries({
          "Total billed": money(h.billed),
          Collected: money(h.collected),
          Outstanding: money(h.outstanding),
          Students: d.students.filter((s) => s.status === "Active").length,
        }).map(([k, v]) => (
          <section key={k}>
            <small>{k}</small>
            <h2>{v}</h2>
          </section>
        ))}
      </div>
      <div className="charts">
        <section>
          <h3>Monthly collections</h3>
          <p>● Valid payments · ETB</p>
          <div className="plot">
            {[1, 0.75, 0.5, 0.25, 0].map((n) => (
              <div key={n}>{((peak * n) / 1000).toFixed(1)}k</div>
            ))}
            <svg viewBox="0 0 500 160" preserveAspectRatio="none">
              <path d={line + " L500 160 H0 Z"} fill="#14b8a621" />
              <path d={line} fill="none" stroke="#0d9488" strokeWidth="3" />
            </svg>
          </div>
          <div className="months">
            {monthly.map(([m, v]) => (
              <abbr key={m} title={money(v)}>
                {m}
              </abbr>
            ))}
          </div>
        </section>
        <section>
          <h3>Needs attention</h3>
          <p className="late">{money(sum(late, "balance"))} overdue</p>
          {late.slice(0, 3).map((b) => (
            <p key={b.invoiceId}>
              {b.fullName} · {money(b.balance)}
            </p>
          ))}
          <Link to="/outstanding">Review balances →</Link>
        </section>
        <section>
          <h3>Outstanding by grade</h3>
          {h.grades.map((g) => (
            <div className="grade" key={g.gradeId}>
              {d.grade(g.gradeId)}
              <progress
                aria-label={d.grade(g.gradeId) + " outstanding"}
                max={Math.max(1, ...h.grades.map((x) => x.amount))}
                value={g.amount}
              />
              {money(g.amount)}
            </div>
          ))}
        </section>
        <section>
          <h3>{finance ? "Collections" : "School setup"}</h3>
          {(finance
            ? ["invoices", "notifications", "collections"]
            : ["academic-years", "students", "fee-items"]
          ).map((k) => (
            <Link key={k} to={"/" + k}>
              {k.replace("-", " ")} →
            </Link>
          ))}
        </section>
      </div>
      <Table
        name="Recent payments"
        search={false}
        rows={d.payments
          .filter((p) => p.status === "Valid")
          .sort((a, b) => b.paidOn.localeCompare(a.paidOn))
          .slice(0, 5)}
        columns={{
          Student: (p) => d.bill(p).fullName,
          Method: "method",
          Paid: (p) => p.paidOn.slice(0, 10),
          Amount: (p) => money(p.amount),
        }}
      />
    </>
  );
}
