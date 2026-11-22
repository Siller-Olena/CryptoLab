using CryptoLab.Common;
using Microsoft.AspNetCore.Mvc;

namespace CryptoLab.Api.Controllers;

[ApiController]
[Route("api/crypto-keys")]
public class CryptoKeysController : ControllerBase
{
    private readonly IRsaService _rsa;
    private readonly KeyStorage _storage;

    public CryptoKeysController(IRsaService rsa, KeyStorage storage)
    {
        _rsa = rsa;
        _storage = storage;
    }

    // POST /api/crypto-keys/generate/rsa-keys
    [HttpPost("generate/rsa-keys")]
    public IActionResult GenerateRsaKeys()
    {
        try
        {
            var id = _storage.Add(_rsa.GenerateCryptoKeys());
            return Ok(id);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // GET /api/crypto-keys/rsa-public-key/{id}
    [HttpGet("rsa-public-key/{id:int}")]
    public IActionResult GetPublicKey(int id)
    {
        var keys = _storage.Get(id);
        if (keys is null) return NotFound();
        return Content(keys.PublicKey);
    }
}