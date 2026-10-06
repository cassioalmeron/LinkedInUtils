using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace LinkedInUtils.Core.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructuralServices(this IServiceCollection services)
    {
        // Get all types in the current assembly that are in the LinkedInUtils.Core.Services namespace
        var serviceTypes = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(type => type.Namespace == "LinkedInUtils.Core.Services" &&
                          !type.IsAbstract &&
                          !type.IsInterface &&
                          !type.IsNested &&
                          type.IsClass);

        // Register each service type as scoped, as its "I" + class name interface when it has one
        foreach (var serviceType in serviceTypes)
        {
            var serviceInterface = serviceType.GetInterface($"I{serviceType.Name}");

            if (serviceInterface is null)
                services.AddScoped(serviceType);
            else
                services.AddScoped(serviceInterface, serviceType);
        }

        return services;
    }
}
