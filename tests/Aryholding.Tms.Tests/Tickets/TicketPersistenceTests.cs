using Aryholding.Tms.TicketManagement.API.Extensions;
using Aryholding.Tms.TicketManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Aryholding.Tms.Tests.Tickets;

public class TicketPersistenceTests
{
    // EF Core refuses explicit transactions when the provider retries on failure,
    // and SQLite does not retry, so the handler tests cannot catch this.
    [Fact]
    public async Task Postgres_context_allows_the_transactions_the_handlers_open()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DevConnection"] = "Host=localhost;Database=unused"
        });
        builder.AddPersistence();
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<TicketDbContext>();

        Assert.False(context.Database.CreateExecutionStrategy().RetriesOnFailure);
    }
}
