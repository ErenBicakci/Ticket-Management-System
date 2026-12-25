using Aryholding.Tms.GeneralService.API.Controllers;

namespace Aryholding.Tms.Tests.General;

public sealed class DepartmentDashboardTests : IDisposable
{
    private readonly GeneralScenario _scenario = new();
    private readonly ControllerCaller _api;

    public DepartmentDashboardTests() => _api = _scenario.CreateApi();

    public void Dispose()
    {
        _api.Dispose();
        _scenario.Dispose();
    }

    [Theory]
    [InlineData("staff", "IT", 200)]
    [InlineData("staff", "HR", 403)]
    [InlineData("owner", "HR", 403)]
    [InlineData("staff", "NOPE", 404)]
    public async Task Dashboard_is_for_members_of_the_department(string username, string departmentCode, int expected)
    {
        var (status, _, _) = await _api.Call<DepartmentController>(
            username, async c => (await c.GetDepartmentDashboard(departmentCode)).Result);

        Assert.Equal(expected, status);
    }
}
