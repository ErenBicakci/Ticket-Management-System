using FluentValidation;

namespace Aryholding.Tms.GeneralService.Application.Commands.DepartmentManagement.UpdateDepartmentRoles
{
    public class UpdateDepartmentRolesValidator : AbstractValidator<UpdateDepartmentRolesCommand>
    {
        public UpdateDepartmentRolesValidator()
        {
            RuleFor(x => x.Dto.UserUsername)
                .NotEmpty().WithMessage("User username is required.")
                .OverridePropertyName("UserUsername");

            RuleFor(x => x.Dto.PriorityLevel)
                .InclusiveBetween(0, 10).WithMessage("Priority level must be between 1 and 10, or 0 to remove the role.")
                .OverridePropertyName("PriorityLevel");
        }
    }
}
