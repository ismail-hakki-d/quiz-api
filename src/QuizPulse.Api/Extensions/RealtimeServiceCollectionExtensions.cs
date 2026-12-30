using QuizPulse.Api.Services.Realtime;

namespace QuizPulse.Api.Extensions;

public static class RealtimeServiceCollectionExtensions
{
    public static IServiceCollection AddRealtimeServices(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddScoped<IQuizRealtimeNotifier, QuizRealtimeNotifier>();
        return services;
    }
}
