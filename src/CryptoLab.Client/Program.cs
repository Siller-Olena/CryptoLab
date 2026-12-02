using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CryptoLab.Common;

// Аргументи: [адреса API] [--tamper] [--no-token]
//   --no-token  : не додавати Bearer (покаже 401)
// Секрет клієнта береться ТІЛЬКИ зі змінної середовища LAB_CONSOLE_CLIENT_SECRET.
var tamper = args.Contains("--tamper");
var noToken = args.Contains("--no-token");
var baseUrl = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "http://localhost:5080";
var tokenUrl = Environment.GetEnvironmentVariable("LAB_TOKEN_URL")
               ?? "http://localhost:8080/realms/oidc-lab/protocol/openid-connect/token";
var clientId = Environment.GetEnvironmentVariable("LAB_CONSOLE_CLIENT_ID") ?? "lab-console";
var clientSecret = Environment.GetEnvironmentVariable("LAB_CONSOLE_CLIENT_SECRET");

using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };
using var tokenHttp = new HttpClient();
var rsa = new RsaService();
var aes = new AesService();
var hasher = new HashService();

string? sessionId = null;
AesKey? aesKey = null;

// ---- токен (client_credentials) ----
string? accessToken = null;
DateTime tokenExpiresAt = DateTime.MinValue;

// POST у token endpoint: x-www-form-urlencoded + HTTP Basic client_id:client_secret
async Task<string> GetTokenAsync()
{
    // беремо новий токен, лише якщо старий скоро спливе (запас 10 с)
    if (accessToken is not null && DateTime.UtcNow < tokenExpiresAt.AddSeconds(-10))
        return accessToken;

    if (string.IsNullOrEmpty(clientSecret))
        throw new Exception("Не задано змінну середовища LAB_CONSOLE_CLIENT_SECRET");

    var req = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
    {
        Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("grant_type", "client_credentials") })
    };
    var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
    req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

    var resp = await tokenHttp.SendAsync(req);
    var body = await resp.Content.ReadAsStringAsync();
    if (!resp.IsSuccessStatusCode)
        throw new Exception($"Keycloak відхилив запит токена: {(int)resp.StatusCode} {body}");   // напр. invalid_client

    using var doc = JsonDocument.Parse(body);
    accessToken = doc.RootElement.GetProperty("access_token").GetString();
    tokenExpiresAt = DateTime.UtcNow.AddSeconds(doc.RootElement.GetProperty("expires_in").GetInt32());
    Console.WriteLine($"[token] отримано новий access token, діє {doc.RootElement.GetProperty("expires_in").GetInt32()} с");
    return accessToken!;
}

// Усі виклики API йдуть через цей метод: Bearer додається тут (сам токен у лог не пишемо)
async Task<HttpResponseMessage> SendApiAsync(HttpRequestMessage request)
{
    if (!noToken)
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync());
    return await http.SendAsync(request);
}

async Task EnsureOk(HttpResponseMessage response)
{
    if (response.IsSuccessStatusCode) return;
    var body = await response.Content.ReadAsStringAsync();
    throw new Exception($"{(int)response.StatusCode} {response.ReasonPhrase}: {body}");
}

async Task CreateSessionAsync()
{
    var keyResponse = await SendApiAsync(new HttpRequestMessage(HttpMethod.Get, "/api/secure/public-key"));
    await EnsureOk(keyResponse);
    var rsaId = keyResponse.Headers.GetValues("x-rsa-id").First();
    var publicKey = await keyResponse.Content.ReadAsStringAsync();

    aesKey = aes.GenerateSecretKey();
    sessionId = Guid.NewGuid().ToString();

    var payload = new SessionInitPayload { SessionId = sessionId, Key = aesKey.Key, IV = aesKey.IV };
    var encryptedPayload = rsa.Encrypt(publicKey, JsonSerializer.Serialize(payload));

    var sessionRequest = new HttpRequestMessage(HttpMethod.Post, "/api/secure/session")
    {
        Content = JsonContent.Create(new EncryptedRequest(encryptedPayload))
    };
    sessionRequest.Headers.Add("x-rsa-id", rsaId);
    await EnsureOk(await SendApiAsync(sessionRequest));
    Console.WriteLine($"Створено нову сесію: {sessionId}");
}

// GET /api/sessions: показати код відповіді (очікуємо 200) і список
async Task PrintSessionsAsync()
{
    var resp = await SendApiAsync(new HttpRequestMessage(HttpMethod.Get, "/api/sessions"));
    Console.WriteLine($"GET /api/sessions -> {(int)resp.StatusCode} {resp.ReasonPhrase}");
    Console.WriteLine(await resp.Content.ReadAsStringAsync());
}

try { await PrintSessionsAsync(); }
catch (Exception ex) { Console.WriteLine("Помилка: " + ex.Message); }

while (true)
{
    Console.Write("\nВведіть повідомлення (порожній рядок — вихід): ");
    var message = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(message)) break;

    try
    {
        var sent = false;
        for (var attempt = 0; attempt < 2 && !sent; attempt++)
        {
            if (sessionId is null || aesKey is null)
                await CreateSessionAsync();

            var secure = new SecureMessage(tamper ? message + "!" : message, hasher.ComputeHash(message));
            var json = JsonSerializer.Serialize(secure);

            var msgRequest = new HttpRequestMessage(HttpMethod.Post, "/api/secure/message")
            {
                Content = JsonContent.Create(new EncryptedRequest(aes.Encrypt(aesKey!, json)))
            };
            msgRequest.Headers.Add("x-session-id", sessionId);
            var msgResponse = await SendApiAsync(msgRequest);

            if ((int)msgResponse.StatusCode == 440)
            {
                Console.WriteLine("Сервер повернув 440: сесія застаріла. Створюю нову сесію...");
                sessionId = null;
                aesKey = null;
                continue;
            }

            await EnsureOk(msgResponse);

            var encryptedReply = await msgResponse.Content.ReadFromJsonAsync<EncryptedRequest>();
            var reply = aes.Decrypt(aesKey!, encryptedReply!.Data);

            Console.WriteLine($"Відповідь сервера: {reply}");

            var marker = "Received: ";
            var idx = reply.LastIndexOf(marker);
            if (idx >= 0 && DateTimeOffset.TryParse(reply[(idx + marker.Length)..], out var utcTime))
                Console.WriteLine($"Час отримання (локальний): {utcTime.ToLocalTime():dd.MM.yyyy HH:mm:ss}");

            Console.WriteLine($"Номер сесії: {sessionId}");
            sent = true;
        }
        if (!sent) Console.WriteLine("Не вдалося відправити повідомлення.");
    }
    catch (Exception ex)
    {
        Console.WriteLine("Помилка: " + ex.Message);
    }
}
