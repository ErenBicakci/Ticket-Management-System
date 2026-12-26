using Aryholding.Tms.TicketManagement.Application.DTOs;
using MediatR;

namespace Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.GetTickets
{
    /// <summary>
    /// Lists tickets in the departments the caller may see. Username only filters by the ticket's creator.
    /// </summary>
    public record GetTicketsCommand(
        string CallerUsername,
        string? SeverityCode = null,
        string? StatusCode = null,
        string? CategoryCode = null,
        string? Username = null,
        int Page = 1,                       
        string OrderDirection = "desc"      
    ) : IRequest<IEnumerable<TicketResponseDto>>;
}
