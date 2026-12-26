using Aryholding.Tms.GeneralService.API.Extensions;
using Aryholding.Tms.GeneralService.API.Middlewares;
using Aryholding.Tms.GeneralService.Domain.Entities;
using Aryholding.Tms.GeneralService.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aryholding.Tms.Tests.General;

/// <summary>A GeneralService database with an IT and an HR department and IT users at different levels.</summary>
public sealed class GeneralScenario : IDisposable
{
    private readonly SqliteDatabase<GeneralDbContext> _database = new();

    public GeneralScenario()
    {
        using var context = CreateContext();
        context.Departments.AddRange(
            new Department { DepartmentId = 1, DepartmentName = "IT", DepartmentCode = "IT" },
            new Department { DepartmentId = 2, DepartmentName = "HR", DepartmentCode = "HR" });
        context.PriorityLevels.AddRange(Enumerable.Range(1, 10).Select(level => new PriorityLevel
        {
            PriorityLevelId = level,
            Level = level,
            Name = $"Level {level}",
            PriorityLevelCode = $"L{level}"
        }));
        AddUser(context, "manager", 7);
        AddUser(context, "owner", 10);
        AddUser(context, "staff", 2);
        AddUser(context, "newcomer", null);
        context.SaveChanges();
    }

    public GeneralDbContext CreateContext() => _database.CreateContext();

    /// <summary>GeneralService's own service registrations on this database.</summary>
    public ControllerCaller CreateApi()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => CreateContext());
        services.AddRepositories();
        services.AddApplicationServices();
        services.AddValidation();
        return new ControllerCaller(
            services.BuildServiceProvider(),
            next => new GlobalExceptionHandlingMiddleware(
                next, NullLogger<GlobalExceptionHandlingMiddleware>.Instance).InvokeAsync);
    }

    public int? ActiveItLevel(string username)
    {
        using var context = CreateContext();
        return context.UserDepartmentRoles
            .Where(r => r.UserId == username)
            .Select(r => (int?)r.PriorityLevel!.Level)
            .SingleOrDefault();
    }

    public void Dispose() => _database.Dispose();

    private static void AddUser(GeneralDbContext context, string name, int? itLevel)
    {
        context.Users.Add(new ApplicationUser
        {
            Id = name,
            UserName = name,
            FirstName = name,
            LastName = "User",
            EmployeeId = name
        });

        if (itLevel != null)
        {
            context.UserDepartmentRoles.Add(new UserDepartmentRole
            {
                UserId = name,
                DepartmentId = 1,
                PriorityLevelId = itLevel.Value,
                Description = name,
                IsActive = true
            });
        }
    }
}
