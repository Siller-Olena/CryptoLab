import { useSyncExternalStore } from "react";
import { clearLog, getEntries, subscribe } from "./log";

const pretty = (t) => {
  try {
    return JSON.stringify(JSON.parse(t), null, 2);
  } catch {
    return t;
  }
};

// Панель HTTP-обміну: по одному запису на пару запит/відповідь, у порядку відправки
export default function ExchangePanel() {
  const entries = useSyncExternalStore(subscribe, getEntries);
  return (
    <section className="panel">
      <div className="panel-head">
        <h2>HTTP-обмін</h2>
        <button onClick={clearLog}>Очистити</button>
      </div>
      {entries.length === 0 && <p className="hint">Запитів ще не було.</p>}
      {entries.map((e, i) => {
        const st = e.response?.status;
        const cls = st >= 200 && st < 300 ? "ok" : "bad";
        return (
          <details key={e.id} className="entry" open={i === entries.length - 1}>
            <summary>
              #{e.id} {e.label} — {e.request.method} {e.request.url}{" "}
              <b className={cls}>{st ?? "…"}</b> {e.response && `(${e.response.durationMs} мс)`}
            </summary>
            <h4>Запит</h4>
            <pre>{JSON.stringify(e.request.headers, null, 2)}</pre>
            {e.request.body && <pre>{pretty(e.request.body)}</pre>}
            {e.response && (
              <>
                <h4>Відповідь {e.response.status}</h4>
                <pre>{JSON.stringify(e.response.headers, null, 2)}</pre>
                {e.response.body && <pre>{pretty(e.response.body)}</pre>}
              </>
            )}
            {e.message && (
              <>
                <h4>Повідомлення</h4>
                <pre>
                  {`Оригінал: ${e.message.original}\nЗашифровані дані: ${e.message.encrypted}\nРозшифрована відповідь: ${e.message.reply}`}
                </pre>
              </>
            )}
          </details>
        );
      })}
    </section>
  );
}
