using FluentValidation;
using QuizPulse.Api.Services.Answers;
using QuizPulse.Api.Services.Sessions;
using QuizPulse.Api.Validators.Sessions;

namespace QuizPulse.Api.Extensions;

public static class SessionServiceCollectionExtensions
{
    public static IServiceCollection AddGameSessionServices(this IServiceCollection services)
    {
        services.AddSingleton<IJoinCodeGenerator, JoinCodeGenerator>();
        services.AddSingleton<ISpeedScoringCalculator, SpeedScoringCalculator>();
        services.AddScoped<IGameSessionService, GameSessionService>();
        services.AddScoped<IAnswerService, AnswerService>();
        services.AddValidatorsFromAssemblyContaining<CreateGameSessionRequestValidator>();

        return services;
    }
}
