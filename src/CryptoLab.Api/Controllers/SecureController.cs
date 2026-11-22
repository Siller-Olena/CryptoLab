using System.Text.Json;
using CryptoLab.Api.Filters;
using CryptoLab.Common;
using Microsoft.AspNetCore.Mvc;

namespace CryptoLab.Api.Controllers;

[ApiController]
[Route("api/secure")]
public class SecureController : ControllerBase
{
    private readonly KeyStorage _keys;
    private readonly SessionStorage _sessions;
    private readonly IRsaService _rsa;
    private readonly IAesService _aes;
    private readonly IHashService _hash;

    public SecureController(
        KeyStorage keys,
        SessionStorage sessions,
        IRsaService rsa,
        IAesService aes,
        IHashService hash)
    {
        _keys = keys;
        _sessions = sessions;
        _rsa = rsa;
        _aes = aes;
        _hash = hash;
    }

    // GET /api/secure/public-key: випадковий публічний ключ + заголовок x-rsa-id
    [HttpGet("public-key")]
    public IActionResult GetPublicKey()
    {
        var random = _keys.GetRandom();
        if (random is null) return NotFound(new { error = "No RSA keys available" });

        var (id, keys) = random.Value;
        Response.Headers["x-rsa-id"] = id.ToString();
        return Content(keys.PublicKey);
    }

    // POST /api/secure/session: розшифрувати дані сесії (RSA) і зберегти AES-ключ
    [HttpPost("session")]
    public IActionResult CreateSession(
        [FromHeader(Name = "x-rsa-id")] int rsaId,
        [FromBody] EncryptedRequest request)
    {
        var pair = _keys.Get(rsaId);
        if (pair is null) return NotFound(new { error = "RSA key pair not found" });

        try
        {
            var json = _rsa.Decrypt(pair.PrivateKey, request.Data);
            var payload = JsonSerializer.Deserialize<SessionInitPayload>(json);
            if (payload is not { SessionId.Length: > 0 })
                return BadRequest(new { error = "Invalid session payload" });

            _sessions.Set(payload.SessionId, new AesKey { Key = payload.Key, IV = payload.IV });
            return Ok(new { message = "Session key saved" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = "Cannot decrypt data: " + ex.Message });
        }
    }

    // POST /api/secure/message: розшифрувати (AES), перевірити хеш, відповісти
    // Перед цим методом працює фільтр SessionValidationFilter (перевірка терміну дії сесії)
    [HttpPost("message")]
    [ServiceFilter(typeof(SessionValidationFilter))]
    public IActionResult SendMessage(
        [FromHeader(Name = "x-session-id")] string sessionId,
        [FromBody] EncryptedRequest request)
    {
        var key = _sessions.Get(sessionId);
        if (key is null) return NotFound(new { error = "Session not found" });

        try
        {
            var plain = _aes.Decrypt(key, request.Data);
            var msg = JsonSerializer.Deserialize<SecureMessage>(plain);

            if (msg is null)
                return BadRequest(new { error = "Invalid message format" });
            if (!_hash.Verify(msg.Data, msg.Hash))
                return BadRequest(new { error = "Integrity check failed" });

            var reply = $"{msg.Data}. Received: {DateTime.UtcNow:O}";
            return Ok(new EncryptedRequest(_aes.Encrypt(key, reply)));
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = "Cannot decrypt message: " + ex.Message });
        }
    }
}