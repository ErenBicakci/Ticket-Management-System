using Aryholding.Tms.TicketManagement.Application.Common.Exceptions;
using Aryholding.Tms.TicketManagement.Application.Common.Mappers;
using Aryholding.Tms.TicketManagement.Application.DTOs;
using Aryholding.Tms.TicketManagement.Infrastructure.Repositories.Interfaces;
using MediatR;

namespace Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.GetTickets
{
    public class GetTicketsHandler : IRequestHandler<GetTicketsCommand, IEnumerable<TicketResponseDto>>
    {
        private const int RequiredLevel = 6;

        private readonly ITicketRepository _ticketRepository;
        private readonly IUserRepository _userRepository;

        public GetTicketsHandler(ITicketRepository ticketRepository, IUserRepository userRepository)
        {
            _ticketRepository = ticketRepository;
            _userRepository = userRepository;
        }

        public async Task<IEnumerable<TicketResponseDto>> Handle(GetTicketsCommand request, CancellationToken cancellationToken)
        {
            var caller = await _userRepository.GetByUsernameAsync(request.CallerUsername)
                         ?? throw new NotFoundException("User", request.CallerUsername);

            var departmentIds = caller.UserDepartmentRoles
                .Where(r => r.PriorityLevel?.Level >= RequiredLevel)
                .Select(r => r.DepartmentId)
                .ToList();

            if (!caller.SuperUser && departmentIds.Count == 0)
            {
                throw new UnauthorizedAccessException("User does not have the required role to list department tickets.");
            }

            var tickets = await _ticketRepository.GetTicketsWithFiltersAsync(
                caller.SuperUser,
                departmentIds,
                request.SeverityCode,
                request.StatusCode,
                request.CategoryCode,
                request.Username,
                request.OrderDirection,
                request.Page,
                10
            );

            return TicketMapper.MapToResponseDtos(tickets);
        }
    }
}
