namespace QuizPulse.Api.Extensions;

public static class RealtimeServiceCollectionExtensions
{
    public static IServiceCollection AddRealtimeServices(this IServiceCollection services)
    {
        services.AddSignalR();
        return services;
    }
}
