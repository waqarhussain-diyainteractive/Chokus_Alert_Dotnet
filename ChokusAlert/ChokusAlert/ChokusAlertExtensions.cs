using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ChokusAlert;

public static class ChokusAlertExtensions
{
    public static IServiceCollection AddChokusAlert(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ChokusAlertOptions>(configuration.GetSection("ChokusAlert"));
        // Required for our anti-spam throttling
        services.AddMemoryCache();
        return services;
    }

    public static IApplicationBuilder UseChokusAlert(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<ChokusAlertMiddleware>();
    }
}