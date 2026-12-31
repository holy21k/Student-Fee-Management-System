import React, { useState, useEffect, useRef } from "react";
import { X, Download } from "lucide-react";
import { csv } from "./api";
export function Table({
  name,
  rows,
  columns,
  actions,
  footer = [],
  search = true,
}) {
  const [query, Q] = useState(""),
    [index, I] = useState(0);
  const values = (r) =>
    Object.values(columns).map((f) => (typeof f === "function" ? f(r) : r[f]));
  const filtered = rows.filter((r) =>
    values(r).join(" ").toLowerCase().includes(query.toLowerCase()),
  );
  const page = Math.min(
    index,
    Math.max(0, Math.ceil(filtered.length / 12) - 1),
  );
  return (
    <section>
      <div className="row filters">
        <h3>{name}</h3>
        <span />
        {search && (
          <input
            aria-label={"Search " + name}
            placeholder="Search records"
            value={query}
            onChange={(e) => {
              Q(e.target.value);
              I(0);
            }}
          />
        )}
        <button
          className="light"
          disabled={!filtered.length}
          onClick={() =>
            csv(name, [
              Object.keys(columns),
              ...filtered.map(values),
              ...footer,
            ])
          }
        >
          <Download />
          CSV
        </button>
      </div>
      <div className="scroll">
        <table>
          <thead>
            <tr>
              {Object.keys(columns).map((k) => (
                <th key={k}>{k}</th>
              ))}
              {actions && <th>Actions</th>}
            </tr>
          </thead>
          <tbody>
            {filtered.slice(page * 12, page * 12 + 12).map((r, i) => (
              <tr key={i}>
                {values(r).map((v, j) => (
                  <td key={j}>
                    {[
                      "Paid",
                      "Pending",
                      "Voided",
                      "Overdue",
                      "Active",
                      "Partially Paid",
                      "Approved",
                      "Rejected",
                    ].includes(v) ? (
                      <small className={"badge " + v}>{v}</small>
                    ) : (
                      v
                    )}
                  </td>
                ))}
                {actions && (
                  <td>
                    <div className="row">{actions(r)}</div>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
        {!filtered.length && <p>No matching records.</p>}
      </div>
      {filtered.length > 12 && (
        <div className="row filters">
          <button disabled={!page} onClick={() => I(page - 1)}>
            Previous
          </button>
          {page + 1} / {Math.ceil(filtered.length / 12)}
          <button
            disabled={(page + 1) * 12 >= filtered.length}
            onClick={() => I(page + 1)}
          >
            Next
          </button>
        </div>
      )}
    </section>
  );
}
export function Dialog({ config, close, run, error, busy }) {
  const {
    title,
    fields = [],
    initial = {},
    save,
    content,
    submit = "Save",
  } = config;
  const [v, V] = useState(initial),
    ref = useRef();
  useEffect(() => {
    ref.current.showModal();
  }, []);
  return (
    <dialog
      ref={ref}
      onCancel={(e) => {
        e.preventDefault();
        if (!busy) close();
      }}
    >
      <form
        onSubmit={(e) => {
          e.preventDefault();
          if (save) run(() => save(v));
        }}
      >
        <div className="row">
          <h2>{title}</h2>
          <span />
          <button
            type="button"
            aria-label="Close"
            className="light"
            disabled={busy}
            onClick={close}
          >
            <X />
          </button>
        </div>
        {content?.(v)}
        {fields.map(([key, label, type = "text", options = {}]) => {
          if (options.when && !options.when(v)) return null;
          const list = typeof type === "function" ? type(v) : type;
          const props = {
            required: !options.optional,
            value: v[key] ?? (options.multiple ? [] : ""),
            onChange: (e) => {
              const t = e.target;
              const value = options.multiple
                ? [...t.selectedOptions].map((o) => Number(o.value))
                : options.bool
                  ? t.value === "true"
                  : type === "number" || options.numeric
                    ? t.value === ""
                      ? null
                      : Number(t.value)
                    : t.value;
              V({
                ...v,
                [key]: value,
                ...(options.clear ? { [options.clear]: null } : {}),
              });
            },
          };
          return (
            <label key={key}>
              {label}
              {Array.isArray(list) ? (
                <select {...props} aria-label={label} multiple={options.multiple}>
                  {!options.multiple && <option value="">Select…</option>}
                  {list.map((o) => (
                    <option key={o.id ?? o} value={o.id ?? o}>
                      {o.name ?? o}
                    </option>
                  ))}
                </select>
              ) : (
                <input
                  {...props}
                  type={type}
                  min={type === "number" ? 0.01 : undefined}
                  step={type === "number" ? ".01" : undefined}
                  max={options.max}
                  maxLength={options.length || 255}
                  autoComplete={
                    type === "password" ? "new-password" : undefined
                  }
                />
              )}
            </label>
          );
        })}
        {error && <strong role="alert">{error}</strong>}
        {save && <button disabled={busy}>{busy ? "Saving…" : submit}</button>}
      </form>
    </dialog>
  );
}
export function Pick({ label, items, value, set }) {
  return (
    <label>
      {label}
      <select aria-label={label} value={value} onChange={(e) => set(e.target.value)}>
        <option value="">All</option>
        {items.map((x) => (
          <option key={x.id ?? x} value={x.id ?? x}>
            {x.name ?? x}
          </option>
        ))}
      </select>
    </label>
  );
}
