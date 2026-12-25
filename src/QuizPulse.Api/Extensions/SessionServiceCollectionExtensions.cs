using FluentValidation;
using QuizPulse.Api.Services.Sessions;
using QuizPulse.Api.Validators.Sessions;

namespace QuizPulse.Api.Extensions;

public static class SessionServiceCollectionExtensions
{
    public static IServiceCollection AddGameSessionServices(this IServiceCollection services)
    {
        services.AddSingleton<IJoinCodeGenerator, JoinCodeGenerator>();
        services.AddScoped<IGameSessionService, GameSessionService>();
        services.AddValidatorsFromAssemblyContaining<CreateGameSessionRequestValidator>();

        return services;
    }
}
