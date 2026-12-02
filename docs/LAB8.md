# Лабораторна 8: OpenID Connect (Keycloak) у CryptoLab

Порти: Keycloak `8080`, Web API `5080`, SPA `4200`. (Якщо 8080 зайнятий, змініть лівий порт у `compose.yaml` і адресу в `public/config.js`, `appsettings.json`, `LAB_TOKEN_URL`.)
Якщо раніше робили `kubectl port-forward ... 8080:80` (лаб. 5), зупиніть його на час лаби.

## 1. Запуск Keycloak

```powershell
Copy-Item .env.example .env        # відкрийте .env і задайте свій пароль
docker compose up -d
```
Адмін-консоль: http://localhost:8080 (admin / пароль з `.env`). `.env` у `.gitignore`.

## 2. Налаштування realm (один раз)

1. Realm: у списку realm натисніть **Create realm**, назва `oidc-lab`. Далі **Realm settings → Login → User registration: On**.
2. Client `lab-spa` (Clients → Create client): Client type OpenID Connect, Client ID `lab-spa`. Capability config: **Client authentication Off**, **Standard flow On**, Implicit flow Off, Direct access grants Off. Login settings: Valid redirect URIs `http://localhost:4200/`, Valid post logout redirect URIs `http://localhost:4200/`, Web origins `http://localhost:4200`. Вкладка **Advanced → Advanced settings → Proof Key for Code Exchange Code Challenge Method = S256**.
3. Audience для API: Clients → `lab-spa` → **Client scopes → lab-spa-dedicated → Configure a new mapper → Audience**: Name `lab-api-audience`, **Included Custom Audience `lab-api`**, **Add to access token On** (Add to ID token Off).
4. Client `lab-console` (Clients → Create client): Client authentication **On**, Service accounts roles **On**, Standard flow / Implicit / Direct access grants **Off**. Вкладка Credentials: Client Authenticator **Client Id and Secret**; скопіюйте Client secret. У **Client scopes → lab-console-dedicated** додайте такий самий Audience mapper (`lab-api`, Add to access token On).
5. Тестовий користувач можна створити самореєстрацією з SPA.

Discovery: http://localhost:8080/realms/oidc-lab/.well-known/openid-configuration (issuer, authorization_endpoint, token_endpoint, jwks_uri, end_session_endpoint).

## 3. Запуск API і SPA

```powershell
# термінал 1 (PostgreSQL з лаб. 3 має працювати)
dotnet run --project src/CryptoLab.Api --urls http://localhost:5080

# термінал 2
cd src/CryptoLab.Web
npm install
npm run dev          # http://localhost:4200
```
Крипто-сесія в `appsettings.json` живе 15 секунд (`Session:ExpiresInSeconds`): надішліть повідомлення, зачекайте 15+ с і надішліть ще раз, у панелі буде 440, нова сесія і повтор.

## 4. Консольний клієнт (client_credentials)

```powershell
$env:LAB_CONSOLE_CLIENT_SECRET = "<secret з Keycloak>"
curl.exe --user "lab-console:$env:LAB_CONSOLE_CLIENT_SECRET" --data "grant_type=client_credentials" http://localhost:8080/realms/oidc-lab/protocol/openid-connect/token
dotnet run --project src/CryptoLab.Client            # 200 для GET /api/sessions + повідомлення
dotnet run --project src/CryptoLab.Client -- --no-token   # 401
$env:LAB_CONSOLE_CLIENT_SECRET = "wrong"; dotnet run --project src/CryptoLab.Client   # invalid_client
```
Секрет береться лише зі змінної середовища, у код, репозиторій і лог не потрапляє.

## 5. Таблиця перевірок

| Перевірка | Як | Очікувано |
|---|---|---|
| Усі маршрути без токена | `curl.exe -i http://localhost:5080/api/sessions` (і `/api/keys`, `/api/secure/public-key`) | 401 |
| Реєстрація і вхід | кнопки на `/` | користувач з'явився в Keycloak, SPA показує ім'я |
| GET /api/sessions після входу | сторінка `/app` | 200 і список |
| Відправка повідомлення | поле + «Надіслати» | у панелі обмін, шифртекст, розшифрована відповідь |
| Сесія протухла, токен живий | пауза 15+ с | 440, нова сесія, успішний повтор |
| ID token замість access | Swagger Authorize з ID token | 401 (aud = lab-spa) |
| Вихід | «Вийти» | гість, «Увійти» знову відкриває форму Keycloak |

## 6. Відповіді на контрольні запитання

**Ролі.** SPA це клієнт: показує інтерфейс, ініціює вхід і шле запити з токеном. Keycloak це сервер автентифікації: перевіряє користувача, видає коди й токени. Web API це ресурсний сервер: перевіряє токен і віддає дані, пароля користувача не бачить.

**code_challenge і code_verifier.** SPA генерує випадковий code_verifier і рахує з нього code_challenge (SHA-256, S256). У запит на авторизацію (браузер → Keycloak) іде тільки code_challenge, а в запит обміну коду на токен (token endpoint) іде code_verifier. Keycloak перевіряє, що вони збігаються, тож украдений code без verifier марний.

**ID token і aud.** ID token потрібен клієнту, щоб дізнатися, хто увійшов (ім'я, email); для API його не використовують. aud в access token має містити id Web API (`lab-api`), щоб API приймало лише токени, видані саме для нього, а не для іншого сервісу.

**Що перевіряє API.** Підпис токена (ключі з JWKS за discovery), issuer, audience, строк дії. Без цього або з неправильним токеном повертається 401.

**Logout проти 440.** Вихід у Keycloak завершує браузерну сесію користувача, токени більше не оновлюються. Код 440 означає, що спливла лише крипто-сесія (AES-ключ) на сервері: користувач залишається залогіненим, SPA створює нову крипто-сесію й повторює запит.

**Від чийого імені запит.** З SPA API діє від імені користувача (sub користувача, токен authorization code). З консольним клієнтом токен client_credentials належить самому сервісному акаунту `lab-console`, тут користувача немає.
