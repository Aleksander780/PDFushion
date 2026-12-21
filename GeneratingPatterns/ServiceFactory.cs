using PDF_reader.Interfaces;
using PDF_reader.Services;
using System;
using System.Collections.Generic;

namespace PDF_reader.GeneratingPatterns
{
    public class ServiceFactory
    {
        private readonly Dictionary<Type, object> _instances = new();
        private readonly LifecycleManager _lifecycle = new();
        private readonly object _lock = new();

        public TService GetService<TService>()
        {
            Type requested = typeof(TService);

            if (requested.IsInterface || requested.IsAbstract)
            {
                throw new InvalidOperationException(
                    $"Фабрика работает только с конкретными реализациями. " +
                    $"Запрошен тип {requested.FullName} — это {(requested.IsInterface ? "интерфейс" : "абстрактный класс")}.");
            }

            lock (_lock)
            {

                if (_instances.TryGetValue(requested, out var existing))
                {
                    return (TService)existing;
                }

                return Create<TService>(() => Activator.CreateInstance(requested)!);
            }
        }

        private TService Create<TService>(Func<object> creator)
        {
            object instance = creator();
            _instances[instance.GetType()] = instance;

            if (instance is ILifeCycle lifecycle)
            {
                _lifecycle.Register(lifecycle);
            }

            return (TService)instance;
        }

        public void RemoveService<TService>()
        {
            lock (_lock)
            {
                if (_instances.Remove(typeof(TService), out object? instance))
                {
                    if (instance is ILifeCycle lifecycle)
                    {
                        _lifecycle.Unregister(lifecycle);
                    }
                }
            }
        }

        public void DisposeAll()
        {
            lock (_lock)
            {
                _lifecycle.DisposeAll();
                _instances.Clear();
            }
        }
    }
}
