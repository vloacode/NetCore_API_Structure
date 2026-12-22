using KitApi.Application.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using KitApi.Application.Features.Auth;

namespace KitApi.Api.Authorization;

/// <summary>El 403 de un administrador sin 2FA lleva su propio código, para que el cliente lo mande a activarla (standards/08).</summary>
public sealed class TwoFactorRequiredResultHandler(IConfiguration configuration, IProblemDetailsService problems) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Forbidden || !AdminTwoFactor.IsMissing(context.User, configuration))
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = StatusCodes.Status403Forbidden,
                Title = AuthErrors.TwoFactorRequired.Message,
                Extensions = { ["code"] = AuthErrors.TwoFactorRequired.Code }
            }
        });
    }
}
