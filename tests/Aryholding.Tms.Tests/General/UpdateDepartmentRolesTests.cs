using Aryholding.Tms.GeneralService.Application.Commands.DepartmentManagement.UpdateDepartmentRoles;
using Aryholding.Tms.GeneralService.Application.Common.Exceptions;
using Aryholding.Tms.GeneralService.Domain.Entities;
using Aryholding.Tms.GeneralService.Infrastructure.Data;
using Aryholding.Tms.GeneralService.Infrastructure.Repositories.Implementations;

namespace Aryholding.Tms.Tests.General;

public sealed class UpdateDepartmentRolesTests : IDisposable
{
    private readonly SqliteDatabase<GeneralDbContext> _database = new();

    public UpdateDepartmentRolesTests()
    {
        using var context = _database.CreateContext();
        context.Departments.Add(new Department { DepartmentId = 1, DepartmentName = "IT", DepartmentCode = "IT" });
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

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Manager_can_add_change_and_remove_a_lower_role()
    {
        await Update("manager", "newcomer", 1);
        Assert.Equal(1, ActiveLevel("newcomer"));

        await Update("manager", "newcomer", 6);
        Assert.Equal(6, ActiveLevel("newcomer"));

        await Update("manager", "newcomer", 0);
        Assert.Null(ActiveLevel("newcomer"));
    }

    [Theory]
    [InlineData("staff", 7)]
    [InlineData("staff", 10)]
    [InlineData("owner", 1)]
    [InlineData("owner", 0)]
    [InlineData("manager", 10)]
    public async Task Manager_cannot_grant_or_touch_a_role_at_or_above_their_own(string target, int level)
    {
        var before = ActiveLevel(target);

        await Assert.ThrowsAsync<BusinessException>(() => Update("manager", target, level));

        Assert.Equal(before, ActiveLevel(target));
    }

    [Fact]
    public async Task Staff_cannot_change_roles()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => Update("staff", "newcomer", 1));

        Assert.Null(ActiveLevel("newcomer"));
    }

    private async Task Update(string admin, string target, int level)
    {
        await using var context = _database.CreateContext();
        var handler = new UpdateDepartmentRolesHandler(
            new UserRepository(context),
            new DepartmentRepository(context),
            new PriorityLevelRepository(context),
            new UserDepartmentRoleRepository(context));
        var dto = new UpdateDepartmentUserRoleDTO { UserUsername = target, PriorityLevel = level };
        await handler.Handle(new UpdateDepartmentRolesCommand(dto, "IT", admin), default);
    }

    private int? ActiveLevel(string username)
    {
        using var context = _database.CreateContext();
        return context.UserDepartmentRoles
            .Where(r => r.UserId == username)
            .Select(r => (int?)r.PriorityLevel!.Level)
            .SingleOrDefault();
    }

    private static void AddUser(GeneralDbContext context, string name, int? level)
    {
        context.Users.Add(new ApplicationUser
        {
            Id = name,
            UserName = name,
            FirstName = name,
            LastName = "User",
            EmployeeId = name
        });

        if (level != null)
        {
            context.UserDepartmentRoles.Add(new UserDepartmentRole
            {
                UserId = name,
                DepartmentId = 1,
                PriorityLevelId = level.Value,
                Description = name,
                IsActive = true
            });
        }
    }
}
