using CryptoLab.Common;
using Microsoft.AspNetCore.Mvc;

namespace CryptoLab.Api.Controllers;

[ApiController]
[Route("api/keys")]
public class KeysController : ControllerBase
{
    private readonly IRsaService _rsa;
    private readonly KeyStorage _storage;

    public KeysController(IRsaService rsa, KeyStorage storage)
    {
        _rsa = rsa;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult List()
        => Ok(_storage.List().Select(x => KeyDto.From(x.Id, x.Keys)));

    [HttpPost]
    public IActionResult Create([FromBody] KeyNameRequest? req)
    {
        var keys = _rsa.GenerateCryptoKeys();
        keys.Name = req?.Name?.Trim() ?? string.Empty;
        var id = _storage.Add(keys);
        return Created($"/api/keys/{id}", KeyDto.From(id, keys));
    }

    [HttpPut("{id:int}")]
    public IActionResult Rename(int id, [FromBody] KeyNameRequest req)
    {
        if (!_storage.Rename(id, req.Name?.Trim() ?? string.Empty)) return NotFound();
        return Ok(KeyDto.From(id, _storage.Get(id)!));
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        if (!_storage.Remove(id)) return NotFound();
        return NoContent();
    }
}