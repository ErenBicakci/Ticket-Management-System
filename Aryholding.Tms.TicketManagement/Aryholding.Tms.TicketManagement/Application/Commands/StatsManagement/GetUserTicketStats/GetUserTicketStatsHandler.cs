using Aryholding.Tms.TicketManagement.Application.Common.Exceptions;
using Aryholding.Tms.TicketManagement.Domain.Entities;
using Aryholding.Tms.TicketManagement.Infrastructure.Repositories.Interfaces;
using MediatR;

namespace Aryholding.Tms.TicketManagement.Application.Commands.StatsManagement.GetUserTicketStats
{
    public class GetUserTicketStatsHandler : IRequestHandler<GetUserTicketStatsCommand, List<UserTicketStatsDto>>
    {
        private const int ManagerLevel = 7;

        private readonly ITicketHistoryRepository _ticketHistoryRepository;
        private readonly IUserRepository _userRepository;
        private readonly IDepartmentRepository _departmentRepository;

        public GetUserTicketStatsHandler(
            ITicketHistoryRepository ticketHistoryRepository,
            IUserRepository userRepository,
            IDepartmentRepository departmentRepository)
        {
            _ticketHistoryRepository = ticketHistoryRepository;
            _userRepository = userRepository;
            _departmentRepository = departmentRepository;
        }

        public async Task<List<UserTicketStatsDto>> Handle(GetUserTicketStatsCommand request, CancellationToken cancellationToken)
        {
            var user = await _userRepository.GetByUsernameAsync(request.Username)
                       ?? throw new NotFoundException("User", request.Username);

            var departmentIds = string.IsNullOrEmpty(request.DepartmentCode)
                ? GetManagedDepartmentIds(user)
                : [await GetRequestedDepartmentIdAsync(user, request.DepartmentCode)];

            return await _ticketHistoryRepository.GetUserTicketStatsAsync(
                request.FromUtc,
                request.ToUtc,
                departmentIds,
                cancellationToken);
        }

        private async Task<int> GetRequestedDepartmentIdAsync(ApplicationUser user, string departmentCode)
        {
            var departmentId = await _departmentRepository.GetIdByCodeAsync(departmentCode)
                               ?? throw new NotFoundException("Department", departmentCode);

            if (!user.SuperUser && !await _userRepository.UserHasRoleInDepartmentAsync(user.Id, ManagerLevel, departmentId))
            {
                throw new UnauthorizedAccessException("User does not have the required role to view this department's statistics.");
            }

            return departmentId;
        }

        /// <summary>Returns null for a super user, who may see every department.</summary>
        private static List<int>? GetManagedDepartmentIds(ApplicationUser user)
        {
            if (user.SuperUser)
            {
                return null;
            }

            var departmentIds = user.UserDepartmentRoles
                .Where(r => r.PriorityLevel?.Level >= ManagerLevel)
                .Select(r => r.DepartmentId)
                .ToList();

            return departmentIds.Count > 0
                ? departmentIds
                : throw new UnauthorizedAccessException("User does not have the required role to view statistics.");
        }
    }
}
