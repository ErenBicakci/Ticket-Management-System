using Aryholding.Tms.TicketManagement.Application.DTOs;
using MediatR;

namespace Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.GetMyTickets
{
    /// <summary>Lists the tickets the user created, in any department.</summary>
    public record GetMyTicketsCommand(
        string Username,
        string? SeverityCode,
        string? StatusCode,
        string? CategoryCode,
        int Page,
        string? OrderDirection
    ) : IRequest<IEnumerable<TicketResponseDto>>;
}
