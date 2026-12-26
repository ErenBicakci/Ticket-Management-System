using Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.ApproveTicket;
using Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.AssignTicket;
using Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.RejectTicket;
using Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.SubmitTicketForApproval;
using Aryholding.Tms.TicketManagement.Application.Common.Exceptions;
using Aryholding.Tms.TicketManagement.Application.Services.Interfaces;
using Aryholding.Tms.TicketManagement.Domain.Constants;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Aryholding.Tms.Tests.Tickets;

public sealed class TicketWorkflowTests : IDisposable
{
    private readonly TicketScenario _scenario = new();

    public void Dispose() => _scenario.Dispose();

    [Fact]
    public async Task Ticket_moves_from_pending_to_approved_and_records_every_status_change()
    {
        var id = _scenario.AddTicket(TicketStatusCodes.Pending);

        await Assign(id, TicketScenario.Manager, TicketScenario.Staff);
        await Submit(id, TicketScenario.Staff);
        await Reject(id, TicketScenario.Manager);
        await Submit(id, TicketScenario.Staff);
        await Approve(id, TicketScenario.Manager);

        var ticket = _scenario.ReadTicket(id);
        Assert.Equal(TicketStatusCodes.Approved, ticket.TicketStatus!.TicketStatusCode);
        Assert.Equal(TicketScenario.Staff, ticket.AssignedUserId);
        Assert.Equal(
            [
                "PENDING>ACCEPTED by manager",
                "ACCEPTED>WAITING_APPROVAL by staff",
                "WAITING_APPROVAL>ACCEPTED by manager",
                "ACCEPTED>WAITING_APPROVAL by staff",
                "WAITING_APPROVAL>APPROVED by manager"
            ],
            ticket.TicketHistories
                .Where(h => h.TicketEventType.EventTypeCode == TicketEventTypeCodes.StatusChanged)
                .OrderBy(h => h.Id)
                .Select(h => $"{h.OldStatus!.TicketStatusCode}>{h.NewStatus!.TicketStatusCode} by {h.ChangedByUserId}"));
    }

    [Theory]
    [InlineData(TicketScenario.Staff)]
    [InlineData(TicketScenario.HrManager)]
    public async Task Only_a_manager_of_the_ticket_department_can_approve_or_reject(string username)
    {
        var id = _scenario.AddTicket(TicketStatusCodes.WaitingApproval, TicketScenario.Staff);

        await Assert.ThrowsAsync<UnauthorizedException>(() => Approve(id, username));
        await Assert.ThrowsAsync<UnauthorizedException>(() => Reject(id, username));

        AssertUnchanged(id, TicketStatusCodes.WaitingApproval);
    }

    [Theory]
    [InlineData(TicketStatusCodes.Pending)]
    [InlineData(TicketStatusCodes.Accepted)]
    [InlineData(TicketStatusCodes.Approved)]
    public async Task Approve_and_reject_need_a_ticket_waiting_for_approval(string statusCode)
    {
        var id = _scenario.AddTicket(statusCode, TicketScenario.Staff);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Approve(id, TicketScenario.Manager));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Reject(id, TicketScenario.Manager));

        AssertUnchanged(id, statusCode);
    }

    [Fact]
    public async Task Unknown_ticket_is_reported_as_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Approve(999, TicketScenario.Manager));
        await Assert.ThrowsAsync<NotFoundException>(() => Reject(999, TicketScenario.Manager));
    }

    [Fact]
    public async Task Status_change_is_rolled_back_when_the_history_entry_cannot_be_written()
    {
        var id = _scenario.AddTicket(TicketStatusCodes.WaitingApproval, TicketScenario.Staff);
        var events = Substitute.For<ITicketEventService>();
        events.AddStatusChangeAsync(default, default!, default, default, default!)
            .ThrowsAsyncForAnyArgs(new IOException("history unavailable"));
        var handler = new ApproveTicketHandler(_scenario.Users, _scenario.Tickets, events, _scenario.Statuses);

        await Assert.ThrowsAsync<IOException>(
            () => handler.Handle(new ApproveTicketCommand(TicketScenario.Manager, id), default));

        AssertUnchanged(id, TicketStatusCodes.WaitingApproval);
    }

    [Fact]
    public async Task Ticket_cannot_be_assigned_to_someone_outside_its_department()
    {
        var id = _scenario.AddTicket(TicketStatusCodes.Pending);

        await Assert.ThrowsAsync<BusinessException>(
            () => Assign(id, TicketScenario.Manager, TicketScenario.HrManager));

        AssertUnchanged(id, TicketStatusCodes.Pending);
    }

    [Theory]
    [InlineData(TicketStatusCodes.WaitingApproval)]
    [InlineData(TicketStatusCodes.Approved)]
    public async Task Ticket_cannot_be_reassigned_once_submitted(string statusCode)
    {
        var id = _scenario.AddTicket(statusCode, TicketScenario.Staff);

        await Assert.ThrowsAsync<BusinessException>(
            () => Assign(id, TicketScenario.Manager, TicketScenario.Intern));

        AssertUnchanged(id, statusCode);
    }

    [Fact]
    public async Task Only_the_assignee_can_submit_for_approval()
    {
        var id = _scenario.AddTicket(TicketStatusCodes.Accepted, TicketScenario.Staff);

        await Assert.ThrowsAsync<UnauthorizedException>(() => Submit(id, TicketScenario.Manager));

        AssertUnchanged(id, TicketStatusCodes.Accepted);
    }

    private void AssertUnchanged(long id, string statusCode)
    {
        var ticket = _scenario.ReadTicket(id);
        Assert.Equal(statusCode, ticket.TicketStatus!.TicketStatusCode);
        Assert.Empty(ticket.TicketHistories);
    }

    private Task Assign(long id, string by, string to) =>
        new AssignTicketHandler(_scenario.Users, _scenario.Tickets, _scenario.Events, _scenario.Statuses)
            .Handle(new AssignTicketCommand(by, id, to), default);

    private Task Submit(long id, string by) =>
        new SubmitTicketForApprovalHandler(_scenario.Users, _scenario.Tickets, _scenario.Statuses, _scenario.Events)
            .Handle(new SubmitTicketForApprovalCommand(by, id), default);

    private Task Approve(long id, string by) =>
        new ApproveTicketHandler(_scenario.Users, _scenario.Tickets, _scenario.Events, _scenario.Statuses)
            .Handle(new ApproveTicketCommand(by, id), default);

    private Task Reject(long id, string by) =>
        new RejectTicketHandler(_scenario.Users, _scenario.Tickets, _scenario.Statuses, _scenario.Events)
            .Handle(new RejectTicketCommand(by, id), default);
}
