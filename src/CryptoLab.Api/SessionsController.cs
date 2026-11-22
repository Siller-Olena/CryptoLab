using Microsoft.AspNetCore.Mvc;

namespace CryptoLab.Api.Controllers;

[ApiController]
[Route("api/sessions")]
public class SessionsController : ControllerBase
{
    private readonly SessionStorage _sessions;

    public SessionsController(SessionStorage sessions) => _sessions = sessions;

    // GET /api/sessions: усі сесії зі станом і терміном дії (UTC)
    [HttpGet]
    public ActionResult<IEnumerable<SessionInfoDto>> GetAll()
    {
        var now = DateTime.UtcNow;
        var result = _sessions.GetAll().Select(s => new SessionInfoDto(
            s.Id,
            s.IsValid && s.ExpiredAt > now ? "valid" : "invalid",
            DateTime.SpecifyKind(s.ExpiredAt, DateTimeKind.Utc)));
        return Ok(result);
    }
}