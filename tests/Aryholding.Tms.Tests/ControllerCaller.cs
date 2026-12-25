using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Aryholding.Tms.Tests;

/// <summary>
/// Calls controller actions behind a service's exception middleware, so tests see the status code
/// and error body a client gets. Routing, model binding and authorization filters do not run.
/// </summary>
public sealed class ControllerCaller(
    ServiceProvider provider, Func<RequestDelegate, RequestDelegate> exceptionMiddleware) : IDisposable
{
    public async Task<(int Status, JsonElement Error, object? Result)> Call<TController>(
        string username, Func<TController, Task<IActionResult?>> action) where TController : ControllerBase
    {
        await using var scope = provider.CreateAsyncScope();
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("username", username)], "test")),
            Response = { Body = new MemoryStream() }
        };
        var controller = ActivatorUtilities.CreateInstance<TController>(scope.ServiceProvider);
        controller.ControllerContext = new ControllerContext { HttpContext = http };

        object? result = null;
        await exceptionMiddleware(
            async _ => result = Assert.IsType<OkObjectResult>(await action(controller)).Value)(http);

        http.Response.Body.Position = 0;
        var error = http.Response.Body.Length == 0
            ? default
            : (await JsonDocument.ParseAsync(http.Response.Body)).RootElement;
        return (http.Response.StatusCode, error, result);
    }

    public void Dispose() => provider.Dispose();
}
