using Aryholding.Tms.TicketManagement.Application.Common.Mappers;
using Aryholding.Tms.TicketManagement.Application.DTOs;
using Aryholding.Tms.TicketManagement.Infrastructure.Repositories.Interfaces;
using MediatR;

namespace Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.GetMyTickets
{
    public class GetMyTicketsHandler : IRequestHandler<GetMyTicketsCommand, IEnumerable<TicketResponseDto>>
    {
        private readonly ITicketRepository _ticketRepository;

        public GetMyTicketsHandler(ITicketRepository ticketRepository)
        {
            _ticketRepository = ticketRepository;
        }

        public async Task<IEnumerable<TicketResponseDto>> Handle(GetMyTicketsCommand request, CancellationToken cancellationToken)
        {
            var tickets = await _ticketRepository.GetUserTicketsWithFiltersAsync(
                request.Username,
                request.SeverityCode,
                request.StatusCode,
                request.CategoryCode,
                request.OrderDirection,
                request.Page,
                10);

            return TicketMapper.MapToResponseDtos(tickets);
        }
    }
}
