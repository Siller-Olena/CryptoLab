import { useCallback, useEffect, useState } from "react";
import "./App.css";
import ExchangePanel from "./ExchangePanel";
import { initKeycloak, keycloak, login, logout, register, userName } from "./keycloak";
import { loadSessions, sendSecureMessage } from "./secure";

// Публічна сторінка "/": кнопки реєстрації та входу
function PublicPage({ authenticated }) {
  return (
    <div className="page">
      <h1>CryptoLab</h1>
      <p>Публічна сторінка. Захищений обмін повідомленнями доступний після входу.</p>
      {authenticated ? (
        <>
          <p>
            Користувач: <b>{userName()}</b> <button onClick={logout}>Вийти</button>
          </p>
          <a href="/app" className="btn">Відкрити застосунок</a>
        </>
      ) : (
        <div className="form">
          <button onClick={register}>Зареєструватися</button>
          <button onClick={login}>Увійти</button>
        </div>
      )}
    </div>
  );
}

// Сторінка автентифікованого користувача "/app"
function AppPage() {
  const [text, setText] = useState("");
  const [reply, setReply] = useState("");
  const [error, setError] = useState("");
  const [sessions, setSessions] = useState([]);
  const [busy, setBusy] = useState(false);

  const refresh = useCallback(async () => {
    try {
      setSessions(await loadSessions());
      setError("");
    } catch (e) {
      setError("Не вдалося завантажити сесії: " + e.message);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    refresh();
  }, [refresh]);

  const send = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      setReply(await sendSecureMessage(text));
      setError("");
      setText("");
    } catch (err) {
      setError("Помилка відправки: " + err.message);
    } finally {
      setBusy(false);
      refresh();
    }
  };

  return (
    <div className="page wide">
      <div className="top">
        <h1>CryptoLab</h1>
        <div>
          Користувач: <b>{userName()}</b> <button onClick={logout}>Вийти</button>
        </div>
      </div>
      {error && <p className="error">{error}</p>}

      <form onSubmit={send} className="form">
        <input placeholder="Повідомлення" value={text} onChange={(e) => setText(e.target.value)} />
        <button type="submit" disabled={busy || !text}>Надіслати</button>
      </form>
      {reply && <p>Розшифрована відповідь: <code>{reply}</code></p>}

      <h2>Крипто-сесії <button onClick={refresh}>Оновити</button></h2>
      <table>
        <thead><tr><th>ID</th><th>Стан</th><th>Діє до (локальний час)</th></tr></thead>
        <tbody>
          {sessions.map((s) => (
            <tr key={s.id}>
              <td>{s.id}</td>
              <td>{s.state}</td>
              <td>{new Date(s.expiresAt).toLocaleString()}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {sessions.length === 0 && <p className="hint">Сесій немає.</p>}

      <ExchangePanel />
    </div>
  );
}

// Keycloak повертає браузер лише на зареєстрований адрес "/". Тому якщо сторінку відкрито
// за іншим шляхом (наприклад, /app), запам'ятовуємо його і до ініціалізації переходимо на "/".
if (window.location.pathname !== "/") {
  sessionStorage.setItem("returnTo", window.location.pathname);
  window.history.replaceState(null, "", "/" + window.location.search);
}

export default function App() {
  const [ready, setReady] = useState(false);
  const [authenticated, setAuthenticated] = useState(false);
  const [path, setPath] = useState("/");
  const [mustLogin, setMustLogin] = useState(false);

  useEffect(() => {
    initKeycloak()
      .then((auth) => {
        const back = sessionStorage.getItem("returnTo");
        if (back && auth) {
          // користувач автентифікований: відновлюємо сторінку, яку відкривали
          sessionStorage.removeItem("returnTo");
          window.history.replaceState(null, "", back);
          setPath(back);
        } else if (back && !auth) {
          // гість відкрив захищену сторінку напряму: перенаправляємо на форму входу
          setMustLogin(true);
          keycloak.login({ redirectUri: window.location.origin + "/" });
          return;
        }
        setAuthenticated(!!auth);
        setReady(true);
      })
      .catch(() => setReady(true));
  }, []);

  if (!ready || mustLogin) return <div className="page">Завантаження…</div>;
  return path === "/app" ? <AppPage /> : <PublicPage authenticated={authenticated} />;
}
