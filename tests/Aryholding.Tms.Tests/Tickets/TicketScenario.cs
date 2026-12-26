using Aryholding.Tms.TicketManagement.Application.Services.Implementationts;
using Aryholding.Tms.TicketManagement.Application.Services.Interfaces;
using Aryholding.Tms.TicketManagement.Domain.Entities;
using Aryholding.Tms.TicketManagement.Infrastructure.Data;
using Aryholding.Tms.TicketManagement.Infrastructure.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;

namespace Aryholding.Tms.Tests.Tickets;

/// <summary>
/// A seeded ticket database with an IT and an HR category and users at different levels.
/// Each property returns a repository on a fresh context, like a new request would get.
/// </summary>
public sealed class TicketScenario : IDisposable
{
    public const string Requester = "requester";
    public const string Staff = "staff";
    public const string Intern = "intern";
    public const string Manager = "manager";
    public const string HrManager = "hr-manager";
    public const string CategoryCode = "HARDWARE";
    public const string HrCategoryCode = "LEAVE";

    private readonly SqliteDatabase<TicketDbContext> _database = new();

    public TicketScenario()
    {
        Context = _database.CreateContext();
        DataSeeder.SeedAsync(Context).GetAwaiter().GetResult();

        AddUser(Requester);
        AddUser(Staff, "IT", 2);
        AddUser(Intern, "IT", 1);
        AddUser(Manager, "IT", 7);
        AddUser(HrManager, "HR", 7);

        AddCategory("Hardware", CategoryCode, "IT");
        AddCategory("Leave", HrCategoryCode, "HR");
        Context.SaveChanges();
        Context.ChangeTracker.Clear();
    }

    public TicketDbContext Context { get; }
    public UserRepository Users => new(Context);
    public TicketRepository Tickets => new(Context);
    public TicketStatusRepository Statuses => new(Context);
    public TicketCategoryRepository Categories => new(Context);
    public TicketSeverityRepository Severities => new(Context);
    public ITicketEventService Events => new TicketEventService(new TicketHistoryRepository(Context), Context);

    public long AddTicket(
        string statusCode,
        string? assignedTo = null,
        string categoryCode = CategoryCode,
        string createdBy = Requester)
    {
        var ticket = new Ticket
        {
            Title = "Broken laptop",
            Description = "The laptop does not turn on.",
            UserId = createdBy,
            AssignedUserId = assignedTo,
            CategoryId = Context.TicketCategories.Single(c => c.TicketCategoryCode == categoryCode).Id,
            TicketStatusId = Context.TicketStatuses.Single(s => s.TicketStatusCode == statusCode).Id
        };
        Context.Tickets.Add(ticket);
        Context.SaveChanges();
        Context.ChangeTracker.Clear();
        return ticket.Id;
    }

    /// <summary>Reads the stored ticket through a separate context, so only saved changes are visible.</summary>
    public Ticket ReadTicket(long id)
    {
        using var context = _database.CreateContext();
        return context.Tickets
            .Include(t => t.TicketStatus)
            .Include(t => t.TicketHistories).ThenInclude(h => h.OldStatus)
            .Include(t => t.TicketHistories).ThenInclude(h => h.NewStatus)
            .Include(t => t.TicketHistories).ThenInclude(h => h.TicketEventType)
            .Single(t => t.Id == id);
    }

    public int CountTickets()
    {
        using var context = _database.CreateContext();
        return context.Tickets.Count();
    }

    public void Dispose()
    {
        Context.Dispose();
        _database.Dispose();
    }

    private void AddCategory(string name, string code, string departmentCode)
    {
        Context.TicketCategories.Add(new TicketCategory
        {
            Name = name,
            TicketCategoryCode = code,
            DepartmentId = Context.Departments.Single(d => d.DepartmentCode == departmentCode).DepartmentId,
            PriorityLevelId = Context.PriorityLevels.Single(p => p.Level == 4).PriorityLevelId
        });
    }

    public void AddRole(string username, string departmentCode, int level)
    {
        Context.UserDepartmentRoles.Add(Role(username, departmentCode, level));
        Context.SaveChanges();
        Context.ChangeTracker.Clear();
    }

    public void DeactivateRoles(string username)
    {
        foreach (var role in Context.UserDepartmentRoles.Where(r => r.UserId == username))
        {
            role.IsActive = false;
        }
        Context.SaveChanges();
        Context.ChangeTracker.Clear();
    }

    public void MakeSuperUser(string username)
    {
        Context.Users.Single(u => u.UserName == username).SuperUser = true;
        Context.SaveChanges();
        Context.ChangeTracker.Clear();
    }

    private void AddUser(string name, string? departmentCode = null, int level = 0)
    {
        Context.Users.Add(new ApplicationUser
        {
            Id = name,
            UserName = name,
            FirstName = name,
            LastName = "User",
            EmployeeId = name
        });

        if (departmentCode != null)
        {
            Context.UserDepartmentRoles.Add(Role(name, departmentCode, level));
        }
    }

    private UserDepartmentRole Role(string username, string departmentCode, int level) => new()
    {
        UserId = username,
        DepartmentId = Context.Departments.Single(d => d.DepartmentCode == departmentCode).DepartmentId,
        PriorityLevelId = Context.PriorityLevels.Single(p => p.Level == level).PriorityLevelId,
        Description = username,
        IsActive = true
    };
}
