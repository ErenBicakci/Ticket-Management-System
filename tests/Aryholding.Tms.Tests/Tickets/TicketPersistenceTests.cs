using Aryholding.Tms.TicketManagement.API.Extensions;
using Aryholding.Tms.TicketManagement.Domain.Constants;
using Aryholding.Tms.TicketManagement.Domain.Entities;
using Aryholding.Tms.TicketManagement.Infrastructure.Data;
using Aryholding.Tms.TicketManagement.Infrastructure.Repositories.Implementations;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Aryholding.Tms.Tests.Tickets;

public class TicketPersistenceTests
{
    [Fact]
    public async Task History_is_returned_oldest_first()
    {
        using var scenario = new TicketScenario();
        var id = scenario.AddTicket(TicketStatusCodes.Pending);
        var eventTypeId = scenario.Context.TicketEventTypes.First().Id;
        foreach (var hour in new[] { 3, 1, 2 })
        {
            scenario.Context.TicketHistories.Add(new TicketHistory
            {
                TicketId = id,
                ChangedByUserId = TicketScenario.Manager,
                TicketEventTypeId = eventTypeId,
                ChangedAt = DateTime.UnixEpoch.AddHours(hour),
                EventMessage = $"{hour}"
            });
        }
        await scenario.Context.SaveChangesAsync();

        var history = await new TicketHistoryRepository(scenario.Context).GetAllByTicketIdAsync(id);

        Assert.Equal(["1", "2", "3"], history.Select(h => h.EventMessage));
    }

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
