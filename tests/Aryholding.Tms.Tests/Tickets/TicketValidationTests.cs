using System.Text.Json;
using Aryholding.Tms.TicketManagement.API.Controllers;
using Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.CreateTicket;

namespace Aryholding.Tms.Tests.Tickets;

public sealed class TicketValidationTests : IDisposable
{
    private readonly TicketScenario _scenario = new();
    private readonly ControllerCaller _api;

    public TicketValidationTests() => _api = TicketApi.Create(_scenario);

    public void Dispose()
    {
        _api.Dispose();
        _scenario.Dispose();
    }

    [Fact]
    public async Task Invalid_ticket_is_rejected_with_the_field_errors()
    {
        var (status, error) = await Create("PC", "Too short");

        Assert.Equal(400, status);
        Assert.Equal("VALIDATION_ERROR", error.GetProperty("errorCode").GetString());
        Assert.Equal(["Title", "Description"], error.GetProperty("errors").EnumerateObject().Select(e => e.Name));
        Assert.Equal(0, _scenario.CountTickets());
    }

    [Fact]
    public async Task Valid_ticket_passes_validation()
    {
        Assert.Equal(200, (await Create("Broken laptop", "The laptop does not turn on.")).Status);
        Assert.Equal(1, _scenario.CountTickets());
    }

    private async Task<(int Status, JsonElement Error)> Create(string title, string description)
    {
        var dto = new CreateTicketDto
        {
            Title = title,
            Description = description,
            CategoryCode = TicketScenario.CategoryCode,
            SeverityCode = "HIGH"
        };
        var (status, error, _) = await _api.Call<TicketController>(
            TicketScenario.Requester, async c => (await c.Create(dto)).Result);
        return (status, error);
    }
}
