using CodeShare.Infrastructure;
using CodeShare.Interfaces;
using CodeShare.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeShare.Server
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddCodeShareCore(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<ISharingService, SharingService>();
            services.AddSingleton<IFileService, FileService>();
            services.AddSingleton<IPeerService, PeerService>();
            
            return services;
        }

        public static IServiceCollection AddCodeShareDiscovery(this IServiceCollection services)
        {
            services.AddHostedService<DiscoveryService>();
            return services;
        }

        public static IMvcBuilder AddCodeShareControllers(this IServiceCollection services)
        {
            return services.AddControllers()
                .AddApplicationPart(typeof(CodeShare.Server.Controllers.CodeShareController).Assembly);
        }
    }
}
