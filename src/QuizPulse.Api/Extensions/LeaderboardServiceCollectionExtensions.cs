using QuizPulse.Api.Services.Leaderboard;

namespace QuizPulse.Api.Extensions;

public static class LeaderboardServiceCollectionExtensions
{
    public static IServiceCollection AddLeaderboardServices(this IServiceCollection services)
    {
        services.AddSingleton<ILeaderboardCache, LeaderboardCache>();
        services.AddScoped<ILeaderboardService, LeaderboardService>();
        return services;
    }
}
