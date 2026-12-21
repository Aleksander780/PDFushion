using CommunityToolkit.Mvvm.ComponentModel;
using PDF_reader.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading;

namespace PDF_reader.GeneratingPatterns
{
    public partial class PagesNavigatorSingleton : ObservableObject
    {
        private static readonly Lazy<PagesNavigatorSingleton> _instance = new(() => new PagesNavigatorSingleton(), LazyThreadSafetyMode.ExecutionAndPublication);

        public static PagesNavigatorSingleton Instance => _instance.Value;

        private readonly Stack<ViewModelBase> _history = new();
        private readonly object _lock = new();

        [ObservableProperty]
        private ViewModelBase? _current;

        [ObservableProperty]
        private bool _canGoBack;

        private PagesNavigatorSingleton() { }

        public void NavigateTo(ViewModelBase viewModel)
        {
            if (viewModel is null)
            {
                throw new ArgumentNullException(nameof(viewModel));
            }

            lock (_lock)
            {
                if (Current is not null)
                {
                    _history.Push(Current);
                }

                Current = viewModel;
                CanGoBack = _history.Count > 0;
            }
        }

        public void GoBack()
        {
            ViewModelBase previous;

            lock (_lock)
            {
                if (_history.Count == 0)
                {
                    return;
                }

                previous = _history.Pop();
                Current = previous;
                CanGoBack = _history.Count > 0;
            }
        }

        public void Reset(ViewModelBase root)
        {
            lock (_lock)
            {
                _history.Clear();
                Current = root;
                CanGoBack = false;
            }
        }

        public T? GetCurrentViewModel<T>() where T : ViewModelBase
        {
            lock (_lock)
            {
                return Current as T;
            }
        }
    }
}