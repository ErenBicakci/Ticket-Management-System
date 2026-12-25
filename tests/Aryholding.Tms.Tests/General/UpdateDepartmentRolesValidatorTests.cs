using Aryholding.Tms.GeneralService.Application.Commands.DepartmentManagement.UpdateDepartmentRoles;

namespace Aryholding.Tms.Tests.General;

public class UpdateDepartmentRolesValidatorTests
{
    // Level 0 is how the frontend removes a user from a department.
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void Level_must_be_a_role_or_zero_for_removal(int level, bool valid)
    {
        var dto = new UpdateDepartmentUserRoleDTO { UserUsername = "staff", PriorityLevel = level };

        var result = new UpdateDepartmentRolesValidator().Validate(new UpdateDepartmentRolesCommand(dto, "IT", "manager"));

        Assert.Equal(valid, result.IsValid);
    }
}
