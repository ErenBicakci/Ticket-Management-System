using Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.CreateTicket;
using Aryholding.Tms.TicketManagement.Application.Common.Exceptions;
using Aryholding.Tms.TicketManagement.Application.DTOs;
using Aryholding.Tms.TicketManagement.Application.Services.Interfaces;
using Aryholding.Tms.TicketManagement.Domain.Constants;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Aryholding.Tms.Tests.Tickets;

public sealed class CreateTicketTests : IDisposable
{
    private readonly TicketScenario _scenario = new();
    private readonly ITicketEventPublisher _publisher = Substitute.For<ITicketEventPublisher>();

    public void Dispose() => _scenario.Dispose();

    [Fact]
    public async Task New_ticket_is_pending_and_published_after_it_is_stored()
    {
        var visibleWhenPublished = 0;
        _publisher.WhenForAnyArgs(p => p.PublishAsync(default!, default))
            .Do(_ => visibleWhenPublished = _scenario.CountTickets());

        var response = await Create(TicketScenario.CategoryCode);

        Assert.Equal(TicketStatusCodes.Pending, response.TicketStatusCode);
        Assert.Equal(1, visibleWhenPublished);
        Assert.Equal(
            TicketEventTypeCodes.Created,
            Assert.Single(_scenario.ReadTicket(response.TicketId).TicketHistories).TicketEventType.EventTypeCode);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<TicketEventMessage>(m =>
                m.TicketId == response.TicketId
                && m.EventType == TicketEventTypeCodes.Created
                && m.Actor == TicketScenario.Requester),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_category_stores_and_publishes_nothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Create("NO_SUCH_CATEGORY"));

        Assert.Equal(0, _scenario.CountTickets());
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default);
    }

    [Fact]
    public async Task Nothing_is_stored_or_published_when_the_history_entry_fails()
    {
        var events = Substitute.For<ITicketEventService>();
        events.AddEventAsync(default, default!, default!, default!)
            .ThrowsAsyncForAnyArgs(new IOException("history unavailable"));

        await Assert.ThrowsAsync<IOException>(() => Create(TicketScenario.CategoryCode, events));

        Assert.Equal(0, _scenario.CountTickets());
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default);
    }

    private Task<TicketResponseDto> Create(string categoryCode, ITicketEventService? events = null)
    {
        var handler = new CreateTicketHandler(
            _scenario.Tickets,
            _scenario.Users,
            events ?? _scenario.Events,
            _publisher,
            _scenario.Statuses,
            _scenario.Categories,
            _scenario.Severities);
        var dto = new CreateTicketDto
        {
            Title = "Broken laptop",
            Description = "The laptop does not turn on.",
            CategoryCode = categoryCode,
            SeverityCode = "HIGH"
        };
        return handler.Handle(new CreateTicketCommand(dto, TicketScenario.Requester), default);
    }
}
