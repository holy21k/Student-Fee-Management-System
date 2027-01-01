let session;
export function identify(value) {
  session = value;
}
export async function api(path, body, method = body ? "POST" : "GET") {
  const response = await fetch("/api/" + path, {
    method,
    headers: {
      "Content-Type": "application/json",
      ...(session ? { Authorization: "Bearer " + session.token } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  });
  if (response.status === 401 && session)
    window.dispatchEvent(new Event("expired"));
  if (!response.ok) {
    const error = await response.json().catch(() => ({}));
    throw Error(
      error.detail ||
        Object.values(error.errors || {})
          .flat()
          .join(" ") ||
        error.title ||
        "Could not connect to School Ledger.",
    );
  }
  if (response.status === 204) return;
  if (response.headers.get("Content-Type")?.includes("pdf"))
    return response.blob();
  return response.json();
}
export function download(blob, name) {
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 4000);
}
export const money = (n) =>
  "ETB " +
  Number(n).toLocaleString("en", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });
export const sum = (rows, k = "amount") =>
  rows.reduce((n, x) => n + Math.round(100 * x[k]), 0) / 100;
export const today = () =>
  new Date().toLocaleDateString("sv-SE", { timeZone: "Africa/Addis_Ababa" });
export function csv(name, rows) {
  const data = rows
    .map((row) =>
      row
        .map(
          (x) =>
            '"' +
            String(x ?? "")
              .replace(/^[\s]*[+=@-]/, "'$&")
              .replaceAll('"', '""') +
            '"',
        )
        .join(","),
    )
    .join("\r\n");
  download(
    new Blob(["\uFEFF" + data], { type: "text/csv;charset=utf-8" }),
    name + ".csv",
  );
}
