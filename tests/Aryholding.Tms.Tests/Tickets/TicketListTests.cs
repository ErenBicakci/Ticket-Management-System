using Aryholding.Tms.TicketManagement.API.Controllers;
using Aryholding.Tms.TicketManagement.Application.DTOs;
using Aryholding.Tms.TicketManagement.Domain.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Aryholding.Tms.Tests.Tickets;

public sealed class TicketListTests : IDisposable
{
    private readonly TicketScenario _scenario = new();
    private readonly ControllerCaller _api;
    private readonly long _itTicket;
    private readonly long _hrTicket;

    public TicketListTests()
    {
        _api = TicketApi.Create(_scenario);
        _itTicket = _scenario.AddTicket(TicketStatusCodes.Pending);
        _hrTicket = _scenario.AddTicket(TicketStatusCodes.Pending, categoryCode: TicketScenario.HrCategoryCode);
    }

    public void Dispose()
    {
        _api.Dispose();
        _scenario.Dispose();
    }

    [Fact]
    public async Task Manager_sees_only_their_own_department()
    {
        Assert.Equal([_itTicket], (await AllTickets(TicketScenario.Manager)).Ids);
        Assert.Equal([_hrTicket], (await AllTickets(TicketScenario.HrManager)).Ids);
    }

    [Fact]
    public async Task Filters_do_not_reach_into_another_department()
    {
        var byCategory = await AllTickets(TicketScenario.Manager, categoryCode: TicketScenario.HrCategoryCode);
        var byUser = await AllTickets(TicketScenario.Manager, username: TicketScenario.Requester);

        Assert.Equal(200, byCategory.Status);
        Assert.Empty(byCategory.Ids);
        Assert.Equal([_itTicket], byUser.Ids);
    }

    [Fact]
    public async Task Only_departments_with_level_six_or_higher_are_included()
    {
        _scenario.AddRole(TicketScenario.Requester, "IT", 6);
        _scenario.AddRole(TicketScenario.Requester, "HR", 5);

        Assert.Equal([_itTicket], (await AllTickets(TicketScenario.Requester)).Ids);
    }

    [Theory]
    [InlineData(TicketScenario.Requester)]
    [InlineData(TicketScenario.Staff)]
    public async Task User_without_level_six_is_forbidden(string username)
    {
        Assert.Equal(403, (await AllTickets(username)).Status);
    }

    [Fact]
    public async Task Removed_role_no_longer_gives_access()
    {
        _scenario.DeactivateRoles(TicketScenario.Manager);

        Assert.Equal(403, (await AllTickets(TicketScenario.Manager)).Status);
    }

    [Fact]
    public async Task Super_user_sees_every_department_without_a_role()
    {
        _scenario.MakeSuperUser(TicketScenario.Requester);

        Assert.Equal([_itTicket, _hrTicket], (await AllTickets(TicketScenario.Requester)).Ids.Order());
    }

    [Fact]
    public async Task Pages_are_filled_with_tickets_the_manager_may_see()
    {
        // A full page of newer HR tickets must not push the IT ticket off the first page.
        for (var i = 0; i < 10; i++)
        {
            _scenario.AddTicket(TicketStatusCodes.Pending, categoryCode: TicketScenario.HrCategoryCode);
        }

        Assert.Equal([_itTicket], (await AllTickets(TicketScenario.Manager)).Ids);
    }

    [Fact]
    public async Task My_tickets_returns_own_tickets_in_every_department_without_a_role()
    {
        _scenario.AddTicket(TicketStatusCodes.Pending, createdBy: TicketScenario.Staff);

        var all = await MyTickets(TicketScenario.Requester);
        var hr = await MyTickets(TicketScenario.Requester, TicketScenario.HrCategoryCode);

        Assert.Equal(200, all.Status);
        Assert.Equal([_itTicket, _hrTicket], all.Ids.Order());
        Assert.Equal([_hrTicket], hr.Ids);
    }

    [Fact]
    public async Task My_tickets_does_not_add_the_department_tickets_of_a_manager()
    {
        var own = _scenario.AddTicket(TicketStatusCodes.Pending, createdBy: TicketScenario.Manager);

        Assert.Equal([own], (await MyTickets(TicketScenario.Manager)).Ids);
    }

    private Task<(int Status, long[] Ids)> AllTickets(
        string caller, string? categoryCode = null, string? username = null) =>
        List(caller, c => c.GetTicketsBySeverityAndStatusAndCategoryAndUser(null, null, categoryCode, username, 1, "desc"));

    private Task<(int Status, long[] Ids)> MyTickets(string caller, string? categoryCode = null) =>
        List(caller, c => c.GetTicketsBySeverityAndStatusAndCategoryAndUser(null, null, categoryCode, 1, "desc"));

    private async Task<(int Status, long[] Ids)> List(
        string caller, Func<TicketController, Task<ActionResult<IEnumerable<TicketResponseDto>>>> action)
    {
        var (status, _, result) = await _api.Call<TicketController>(caller, async c => (await action(c)).Result);
        return (status, (result as IEnumerable<TicketResponseDto>)?.Select(t => t.TicketId).ToArray() ?? []);
    }
}
