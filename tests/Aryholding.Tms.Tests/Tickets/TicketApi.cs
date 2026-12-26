using Aryholding.Tms.TicketManagement.API.Extensions;
using Aryholding.Tms.TicketManagement.API.Middlewares;
using Aryholding.Tms.TicketManagement.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Aryholding.Tms.Tests.Tickets;

public static class TicketApi
{
    /// <summary>TicketManagement's own service registrations on the scenario's database, without Kafka.</summary>
    public static ControllerCaller Create(TicketScenario scenario)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(scenario.Context);
        services.AddSingleton(Substitute.For<ITicketEventPublisher>());
        services.AddRepositories();
        services.AddApplicationServices();
        services.AddValidation();
        return new ControllerCaller(
            services.BuildServiceProvider(),
            next => new GlobalExceptionHandlingMiddleware(
                next, NullLogger<GlobalExceptionHandlingMiddleware>.Instance).InvokeAsync);
    }
}
