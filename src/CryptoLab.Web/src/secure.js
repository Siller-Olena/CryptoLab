import { aesDecrypt, aesEncrypt, newAesSession, rsaEncrypt, sha256B64 } from "./crypto";
import { apiFetch } from "./http";
import { patchEntry } from "./log";

// Поточна крипто-сесія живе в пам'яті сторінки
let session = null;

// 1) публічний ключ -> 2) нова AES-сесія -> 3) POST /secure/session (RSA-шифрування)
async function createSession() {
  const keyRes = await apiFetch("/secure/public-key", { label: "Отримання публічного ключа RSA" });
  if (!keyRes.ok) throw new Error(`public-key: HTTP ${keyRes.status}`);
  const rsaId = keyRes.headers.get("x-rsa-id");
  if (!rsaId) throw new Error("Немає заголовка x-rsa-id");

  const s = await newAesSession();
  const encrypted = await rsaEncrypt(keyRes.text, s.payloadJson(s.id));
  const res = await apiFetch("/secure/session", {
    method: "POST",
    headers: { "x-rsa-id": rsaId },
    body: JSON.stringify({ data: encrypted }),
    label: "Створення крипто-сесії",
  });
  if (!res.ok) throw new Error(`session: HTTP ${res.status} ${res.text}`);
  session = s;
}

// Надсилання повідомлення: шифрування, хеш, обробка 440 (нова сесія і повтор)
export async function sendSecureMessage(text) {
  for (let attempt = 0; attempt < 2; attempt++) {
    if (!session) await createSession();

    const hash = await sha256B64(text);
    const encrypted = await aesEncrypt(session, JSON.stringify({ Data: text, Hash: hash }));
    const res = await apiFetch("/secure/message", {
      method: "POST",
      headers: { "x-session-id": session.id },
      body: JSON.stringify({ data: encrypted }),
      label: attempt === 0 ? "Відправка повідомлення" : "Повтор після 440 (нова сесія)",
    });

    if (res.status === 440) {
      patchEntry(res.entryId, { message: { original: text, encrypted, reply: "440: крипто-сесія застаріла" } });
      session = null; // нова сесія буде створена на наступній ітерації
      continue;
    }
    if (!res.ok) {
      patchEntry(res.entryId, { message: { original: text, encrypted, reply: `Помилка ${res.status}: ${res.text}` } });
      throw new Error(`HTTP ${res.status}: ${res.text}`);
    }
    const reply = await aesDecrypt(session, res.json.data);
    patchEntry(res.entryId, { message: { original: text, encrypted, reply } });
    return reply;
  }
  throw new Error("Не вдалося відправити повідомлення після повторної спроби");
}

export async function loadSessions() {
  const res = await apiFetch("/sessions", { label: "Список крипто-сесій" });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.json;
}
