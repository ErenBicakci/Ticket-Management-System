using Aryholding.Tms.GeneralService.API.Attributes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Aryholding.Tms.Tests.General;

public class RedisCacheAttributeTests
{
    private readonly IServiceProvider _services =
        new ServiceCollection().AddDistributedMemoryCache().BuildServiceProvider();

    private readonly RedisCacheAttribute _cache = new(expirationMinutes: 10, cacheKey: "categories_all");
    private int _actionCalls;

    [Fact]
    public async Task Repeated_request_is_served_from_the_cache_until_it_is_cleared()
    {
        await Get();
        var cached = await Get();

        Assert.Equal(1, _actionCalls);
        Assert.Equal("[\"call 1\"]", cached);

        var context = Context("");
        await new ClearCacheAttribute("categories_all").OnActionExecutionAsync(context, () => Execute(context));
        await Get();

        Assert.Equal(3, _actionCalls);
    }

    [Fact]
    public async Task Filtered_request_neither_reads_nor_fills_the_shared_entry()
    {
        await Get("?departmentCode=IT");
        var all = await Get();
        var filtered = await Get("?departmentCode=HR");

        Assert.Equal("[\"call 2\"]", all);
        Assert.Equal("[\"call 3\"]", filtered);
        Assert.Equal("[\"call 2\"]", await Get());
    }

    private async Task<string> Get(string query = "")
    {
        var context = Context(query);
        IActionResult? result = null;

        await _cache.OnActionExecutionAsync(context, async () =>
        {
            var executed = await Execute(context);
            result = executed.Result;
            return executed;
        });

        var ok = Assert.IsType<OkObjectResult>(result ?? context.Result);
        return System.Text.Json.JsonSerializer.Serialize(ok.Value);
    }

    private Task<ActionExecutedContext> Execute(ActionExecutingContext context)
    {
        _actionCalls++;
        return Task.FromResult(new ActionExecutedContext(context, [], context.Controller)
        {
            Result = new OkObjectResult(new[] { $"call {_actionCalls}" })
        });
    }

    private ActionExecutingContext Context(string query)
    {
        var http = new DefaultHttpContext { RequestServices = _services };
        http.Request.QueryString = new QueryString(query);
        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
        return new ActionExecutingContext(action, [], new Dictionary<string, object?>(), new object());
    }
}
