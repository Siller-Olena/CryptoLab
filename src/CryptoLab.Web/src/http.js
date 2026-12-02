import { keycloak } from "./keycloak";
import { addEntry, maskHeaders, patchEntry } from "./log";

export const API = (window.APP_CONFIG && window.APP_CONFIG.apiUrl) || "/api";

// Єдиний HTTP-клієнт: Authorization: Bearer додається тут, в одному місці.
// Кожен виклик пише окремий запис у журнал (разом з 440, повторами, помилками).
export async function apiFetch(path, { method = "GET", headers = {}, body, label = "" } = {}) {
  // оновлюємо access token, якщо лишилось менше 30 с
  await keycloak.updateToken(30).catch(() => keycloak.login());

  const url = `${API}${path}`;
  const sendHeaders = { ...headers, Authorization: `Bearer ${keycloak.token}` };
  if (body !== undefined) sendHeaders["Content-Type"] = "application/json";

  const entryId = addEntry({
    label,
    request: { method, url, headers: maskHeaders(sendHeaders), body: body ?? null },
    response: null,
  });

  const started = performance.now();
  try {
    const r = await fetch(url, { method, headers: sendHeaders, body });
    const text = await r.text();
    const respHeaders = {};
    r.headers.forEach((v, k) => (respHeaders[k] = v));
    patchEntry(entryId, {
      response: {
        status: r.status,
        durationMs: Math.round(performance.now() - started),
        headers: respHeaders,
        body: text,
      },
    });
    let json = null;
    try {
      json = text ? JSON.parse(text) : null;
    } catch {
      /* відповідь не JSON (наприклад, публічний ключ) */
    }
    return { status: r.status, ok: r.ok, headers: r.headers, text, json, entryId };
  } catch (e) {
    patchEntry(entryId, {
      response: { status: 0, durationMs: Math.round(performance.now() - started), headers: {}, body: String(e) },
    });
    throw e;
  }
}
