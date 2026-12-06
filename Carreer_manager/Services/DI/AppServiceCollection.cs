using System.Reflection;

namespace Carreer_manager.Services.DI;

/// <summary>
/// Conteneur IoC léger compatible IServiceProvider pour l'enregistrement des services applicatifs.
/// </summary>
public sealed class AppServiceCollection
{
    private sealed record ServiceDescriptor(Type ServiceType, Type? ImplementationType, Func<IServiceProvider, object>? Factory, bool IsSingleton);

    private readonly Dictionary<Type, ServiceDescriptor> _descriptors = new();

    public AppServiceCollection AddSingleton<TService>() where TService : class
        => AddSingleton<TService, TService>();

    public AppServiceCollection AddSingleton<TService, TImplementation>()
        where TService : class
        where TImplementation : class, TService
    {
        _descriptors[typeof(TService)] = new ServiceDescriptor(typeof(TService), typeof(TImplementation), null, true);
        return this;
    }

    public AppServiceCollection AddSingleton<TService>(Func<IServiceProvider, TService> factory)
        where TService : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        _descriptors[typeof(TService)] = new ServiceDescriptor(typeof(TService), null, sp => factory(sp), true);
        return this;
    }

    public AppServiceCollection AddTransient<TService, TImplementation>()
        where TService : class
        where TImplementation : class, TService
    {
        _descriptors[typeof(TService)] = new ServiceDescriptor(typeof(TService), typeof(TImplementation), null, false);
        return this;
    }

    public IServiceProvider BuildServiceProvider() => new AppServiceProvider(_descriptors);

    private sealed class AppServiceProvider : IServiceProvider
    {
        private readonly IReadOnlyDictionary<Type, ServiceDescriptor> _descriptors;
        private readonly Dictionary<Type, object> _singletons = new();
        private readonly object _sync = new();

        public AppServiceProvider(Dictionary<Type, ServiceDescriptor> descriptors)
        {
            _descriptors = new Dictionary<Type, ServiceDescriptor>(descriptors);
        }

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IServiceProvider))
            {
                return this;
            }

            if (!_descriptors.TryGetValue(serviceType, out var descriptor))
            {
                return null;
            }

            if (!descriptor.IsSingleton)
            {
                return CreateInstance(descriptor);
            }

            lock (_sync)
            {
                if (_singletons.TryGetValue(serviceType, out var existing))
                {
                    return existing;
                }

                var created = CreateInstance(descriptor);
                _singletons[serviceType] = created;
                return created;
            }
        }

        private object CreateInstance(ServiceDescriptor descriptor)
        {
            if (descriptor.Factory is not null)
            {
                return descriptor.Factory(this);
            }

            var implType = descriptor.ImplementationType!;
            var constructors = implType
                .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .OrderByDescending(c => c.GetParameters().Length)
                .ToArray();

            foreach (var ctor in constructors)
            {
                var parameters = ctor.GetParameters();
                var args = new object?[parameters.Length];
                bool canResolve = true;

                for (int i = 0; i < parameters.Length; i++)
                {
                    var p = parameters[i];
                    var resolved = GetService(p.ParameterType);
                    if (resolved is not null)
                    {
                        args[i] = resolved;
                    }
                    else if (p.HasDefaultValue)
                    {
                        args[i] = p.DefaultValue;
                    }
                    else
                    {
                        canResolve = false;
                        break;
                    }
                }

                if (canResolve)
                {
                    return ctor.Invoke(args);
                }
            }

            throw new InvalidOperationException($"Impossible d'instancier le service {implType.FullName}.");
        }
    }
}
