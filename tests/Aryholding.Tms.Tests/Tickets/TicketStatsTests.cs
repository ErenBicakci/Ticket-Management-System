using Aryholding.Tms.TicketManagement.API.Controllers;
using Aryholding.Tms.TicketManagement.Application.Commands.StatsManagement.GetUserTicketStats;
using Aryholding.Tms.TicketManagement.Domain.Constants;

namespace Aryholding.Tms.Tests.Tickets;

public sealed class TicketStatsTests : IDisposable
{
    private readonly TicketScenario _scenario = new();
    private readonly ControllerCaller _api;

    public TicketStatsTests()
    {
        _api = TicketApi.Create(_scenario);
        _scenario.AddTicket(TicketStatusCodes.Accepted, TicketScenario.Staff);
        _scenario.AddTicket(TicketStatusCodes.Accepted, TicketScenario.HrManager, TicketScenario.HrCategoryCode);
    }

    public void Dispose()
    {
        _api.Dispose();
        _scenario.Dispose();
    }

    [Theory]
    [InlineData(TicketScenario.Manager, "HR")]
    [InlineData(TicketScenario.HrManager, "IT")]
    [InlineData(TicketScenario.Staff, "IT")]
    [InlineData(TicketScenario.Staff, null)]
    public async Task Statistics_need_a_manager_level_in_the_requested_department(string username, string? departmentCode)
    {
        var (status, users) = await Stats(username, departmentCode);

        Assert.Equal(403, status);
        Assert.Empty(users);
    }

    [Fact]
    public async Task Manager_sees_their_own_department()
    {
        var (status, users) = await Stats(TicketScenario.Manager, "IT");

        Assert.Equal(200, status);
        Assert.Equal([TicketScenario.Staff], users);
    }

    [Fact]
    public async Task Without_a_department_only_the_managed_departments_are_included()
    {
        // The manager also has a role in HR, but below the manager level.
        _scenario.AddRole(TicketScenario.Manager, "HR", 6);

        Assert.Equal([TicketScenario.Staff], (await Stats(TicketScenario.Manager, null)).Users);

        _scenario.AddRole(TicketScenario.HrManager, "IT", 7);

        Assert.Equal(
            [TicketScenario.HrManager, TicketScenario.Staff],
            (await Stats(TicketScenario.HrManager, null)).Users);
    }

    [Fact]
    public async Task Super_user_sees_every_department_without_a_role()
    {
        _scenario.MakeSuperUser(TicketScenario.Requester);

        Assert.Equal([TicketScenario.HrManager], (await Stats(TicketScenario.Requester, "HR")).Users);
        Assert.Equal(
            [TicketScenario.HrManager, TicketScenario.Staff],
            (await Stats(TicketScenario.Requester, null)).Users);
    }

    [Fact]
    public async Task Unknown_department_is_not_found()
    {
        Assert.Equal(404, (await Stats(TicketScenario.Manager, "NOPE")).Status);
    }

    private async Task<(int Status, string[] Users)> Stats(string username, string? departmentCode)
    {
        var (status, _, result) = await _api.Call<StatsController>(
            username, async c => await c.GetUserTicketStats(departmentCode: departmentCode));
        return (status, (result as List<UserTicketStatsDto>)?.Select(s => s.UserName).ToArray() ?? []);
    }
}
