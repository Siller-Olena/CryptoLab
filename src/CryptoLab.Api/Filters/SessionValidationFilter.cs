using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CryptoLab.Api.Filters;

public class SessionValidationFilter : IAsyncActionFilter
{
    private readonly SessionStorage _sessions;

    public SessionValidationFilter(SessionStorage sessions) => _sessions = sessions;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var sessionId = context.HttpContext.Request.Headers["x-session-id"].ToString();
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            context.Result = new BadRequestObjectResult("x-session-id is required");
            return;
        }

        var session = _sessions.GetSession(sessionId);
        if (session is null)
        {
            context.Result = new NotFoundObjectResult("Session not found");
            return;
        }

        if (session.ExpiredAt <= DateTime.UtcNow)
        {
            session.IsValid = false;                          // позначити як невалідну
            context.Result = new StatusCodeResult(440);       // код з завдання
            return;
        }

        await next();   // сесія жива: виконується метод контролера
    }
}