using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Aryholding.Tms.AuthService.API.Extensions;
using Aryholding.Tms.AuthService.Application.Commands.Auth.Login;
using Aryholding.Tms.AuthService.Application.Commands.Auth.RegisterUser;
using Aryholding.Tms.AuthService.Application.DTOs;
using Aryholding.Tms.AuthService.Domain.Entities;
using Aryholding.Tms.AuthService.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Aryholding.Tms.Tests.Auth;

/// <summary>Sends commands through the service's own MediatR pipeline and ASP.NET Identity setup.</summary>
public sealed class LoginTests : IDisposable
{
    private const string Email = "staff@example.com";
    private const string Password = "Sample-Passw0rd";
    private static readonly string Key = new('k', 32);

    private readonly SqliteDatabase<AuthDbContext> _database = new();
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public LoginTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _database.CreateContext());
        services.AddIdentityCoreAuth();
        services.AddRepositories();
        services.AddApplicationServices();
        services.AddValidatorsFromAssemblyContaining<LoginUserCommandValidator>();
        services.Configure<JWT>(jwt =>
        {
            jwt.Key = Key;
            jwt.Issuer = "issuer";
            jwt.Audience = "audience";
            jwt.DurationInMinutes = 60;
        });
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    private ISender Sender => _scope.ServiceProvider.GetRequiredService<ISender>();

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task Registered_user_gets_a_signed_token_with_the_department_role()
    {
        var registration = await Sender.Send(Registration());
        await AddRole(registration.UserId!, "IT", 7);

        var login = await Sender.Send(new LoginUserCommand(Email, Password));

        Assert.True(login.IsAuthenticated);
        new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(
            login.Token,
            new TokenValidationParameters
            {
                ValidIssuer = "issuer",
                ValidAudience = "audience",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key))
            },
            out var validated);
        var token = Assert.IsType<JwtSecurityToken>(validated);
        Assert.Equal("staff", token.Claims.Single(c => c.Type == "username").Value);
        Assert.Equal("IT", token.Claims.Single(c => c.Type == "departmentCode").Value);
        Assert.Equal("7", token.Claims.Single(c => c.Type == "priority").Value);
        Assert.Equal("false", token.Claims.Single(c => c.Type == "superUser").Value);
        Assert.InRange(token.ValidTo, DateTime.UtcNow.AddMinutes(58), DateTime.UtcNow.AddMinutes(61));
    }

    [Fact]
    public async Task Wrong_password_returns_no_token()
    {
        await Sender.Send(Registration());

        var login = await Sender.Send(new LoginUserCommand(Email, "wrong-password"));

        Assert.False(login.IsAuthenticated);
        Assert.Empty(login.Token);
    }

    [Fact]
    public async Task Invalid_commands_are_stopped_before_the_handler()
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => Sender.Send(new LoginUserCommand("not-an-email", Password)));

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => Sender.Send(Registration() with { Email = "not-an-email", EmployeeId = "1" }));

        Assert.Equal(["Email", "EmployeeId"], error.Errors.Select(e => e.PropertyName).Order());
        Assert.Empty(_scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().Users);
    }

    private static RegisterUserCommand Registration() =>
        new("Sample", "Staff", "staff", Email, Password, "EMP-001");

    private async Task AddRole(string userId, string departmentCode, int level)
    {
        await using var context = _database.CreateContext();
        context.UserDepartmentRoles.Add(new UserDepartmentRole
        {
            UserId = userId,
            Department = new Department { DepartmentName = departmentCode, DepartmentCode = departmentCode },
            PriorityLevel = new PriorityLevel { Level = level, Name = "Manager", PriorityLevelCode = "MANAGER" },
            Description = "Manager",
            IsActive = true
        });
        await context.SaveChangesAsync();
    }
}
