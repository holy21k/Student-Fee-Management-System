import React, { useState } from "react";
import { GraduationCap } from "lucide-react";
export const brand = (
  <h2>
    <GraduationCap />
    <div>
      School Ledger<small>School fee management</small>
    </div>
  </h2>
);
export function SignIn({ login, error, busy }) {
  const [user, U] = useState("finance");
  return (
    <main className="login">
      <div className="intro">
        {brand}
        <div>
          <small>Education finance workspace</small>
          <h1>A clear record of every school fee.</h1>
          <p>School charges, payments and family accounts in one place.</p>
        </div>
        <svg viewBox="0 0 440 230" aria-hidden="true">
          {Array.from({ length: 10 }, (_, i) => (
            <path
              key={i}
              d={`M${15 + i * 15} 190 V110 C${15 + i * 15} ${-20 + i * 16} ${425 - i * 15} ${-20 + i * 16} ${425 - i * 15} 110 V190 M${i * 15} ${190 + i * 4} H${440 - i * 15}`}
              fill="none"
              stroke="currentColor"
            />
          ))}
        </svg>
        <small>School Ledger · Family & staff access</small>
      </div>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          login(Object.fromEntries(new FormData(e.target)));
        }}
      >
        <div>
          <small>School Ledger · Secure access</small>
          <h1>Sign in</h1>
          <p>Choose a demo account or enter your username.</p>
        </div>
        <div className="roles">
          {Object.entries({
            admin: "Admin",
            finance: "Finance",
            parent: "Parent",
            student: "Student",
          }).map(([k, label]) => (
            <button
              key={k}
              aria-pressed={user === k}
              type="button"
              onClick={() => U(k)}
            >
              {label}
            </button>
          ))}
        </div>
        <label>
          Username
          <input
            name="username"
            autoComplete="username"
            required
            value={user}
            onChange={(e) => U(e.target.value)}
          />
        </label>
        <label>
          Password
          <input
            type="password"
            name="password"
            autoComplete="current-password"
            required
          />
        </label>
        {error && <strong role="alert">{error}</strong>}
        <button disabled={busy}>{busy ? "Signing in…" : "Sign in"}</button>
      </form>
    </main>
  );
}
