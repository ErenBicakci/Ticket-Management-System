using FluentValidation;

namespace Aryholding.Tms.TicketManagement.Application.Commands.TicketManagement.GetMyTickets
{
    public class GetMyTicketsValidator : AbstractValidator<GetMyTicketsCommand>
    {
        public GetMyTicketsValidator()
        {
            RuleFor(x => x.SeverityCode)
                .MaximumLength(50).WithMessage("Severity code cannot exceed 50 characters");

            RuleFor(x => x.StatusCode)
                .MaximumLength(50).WithMessage("Status code cannot exceed 50 characters");

            RuleFor(x => x.CategoryCode)
                .MaximumLength(50).WithMessage("Category code cannot exceed 50 characters");
        }
    }
}
