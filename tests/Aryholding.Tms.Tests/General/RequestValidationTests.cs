using System.Text.Json;
using Aryholding.Tms.GeneralService.API.Controllers;
using Aryholding.Tms.GeneralService.Application.Commands.DepartmentManagement.CreateDepartment;
using Aryholding.Tms.GeneralService.Application.Commands.DepartmentManagement.UpdateDepartmentRoles;
using Aryholding.Tms.GeneralService.Application.Commands.TicketCategoryManagement.CreateTicketCategory;

namespace Aryholding.Tms.Tests.General;

public sealed class RequestValidationTests : IDisposable
{
    private readonly GeneralScenario _scenario = new();
    private readonly ControllerCaller _api;

    public RequestValidationTests() => _api = _scenario.CreateApi();

    public void Dispose()
    {
        _api.Dispose();
        _scenario.Dispose();
    }

    [Fact]
    public async Task Invalid_department_is_rejected_with_the_field_errors()
    {
        var dto = new CreateDepartmentDTO { DepartmentName = " ", DepartmentCode = new string('X', 21) };

        var (status, error, _) = await _api.Call<DepartmentController>(
            "owner", async c => (await c.CreateDepartment(dto)).Result);

        AssertInvalid(status, error, "DepartmentName", "DepartmentCode");
        using var context = _scenario.CreateContext();
        Assert.Equal(2, context.Departments.Count());
    }

    [Fact]
    public async Task Invalid_category_is_rejected_with_the_field_errors()
    {
        var dto = new CreateTicketCategoryRequestDto { CategoryName = "", CategoryCode = "", DepartmentCode = "IT" };

        var (status, error, _) = await _api.Call<TicketCategoryController>(
            "manager", async c => (await c.CreateTicketCategory(dto)).Result);

        AssertInvalid(status, error, "CategoryName", "CategoryCode");
        using var context = _scenario.CreateContext();
        Assert.Empty(context.TicketCategories);
    }

    [Fact]
    public async Task Invalid_role_level_is_rejected_and_level_zero_removes_the_role()
    {
        var (status, error, _) = await UpdateRole("staff", 11);
        AssertInvalid(status, error, "PriorityLevel");
        Assert.Equal(2, _scenario.ActiveItLevel("staff"));

        Assert.Equal(200, (await UpdateRole("staff", 0)).Status);
        Assert.Null(_scenario.ActiveItLevel("staff"));
    }

    private Task<(int Status, JsonElement Error, object? Result)> UpdateRole(string username, int level) =>
        _api.Call<DepartmentController>("manager", async c => (await c.UpdateDepartmentUserRole(
            "IT", new UpdateDepartmentUserRoleDTO { UserUsername = username, PriorityLevel = level })).Result);

    private static void AssertInvalid(int status, JsonElement error, params string[] fields)
    {
        Assert.Equal(400, status);
        Assert.Equal("VALIDATION_ERROR", error.GetProperty("errorCode").GetString());
        Assert.Equal(fields, error.GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }
}
