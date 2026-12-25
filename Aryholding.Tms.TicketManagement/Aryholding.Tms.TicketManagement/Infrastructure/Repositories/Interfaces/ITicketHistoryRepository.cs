using Aryholding.Tms.TicketManagement.Application.Commands.StatsManagement.GetUserTicketStats;
using Aryholding.Tms.TicketManagement.Domain.Entities;

namespace Aryholding.Tms.TicketManagement.Infrastructure.Repositories.Interfaces
{
    public interface ITicketHistoryRepository : IBaseRepository<TicketHistory>
    {
       Task<TicketHistory?> GetById(int id);

       Task<IEnumerable<TicketHistory>> GetAllByTicketIdAsync(long ticketId);

       /// <param name="departmentIds">The departments to include, or null for all of them.</param>
       Task<List<UserTicketStatsDto>> GetUserTicketStatsAsync(
           DateTime? fromUtc,
           DateTime? toUtc,
           List<int>? departmentIds,
           CancellationToken cancellationToken = default);
    }
}
