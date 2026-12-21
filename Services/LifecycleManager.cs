using MsBox.Avalonia;
using PDF_reader.Interfaces;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace PDF_reader.Services
{
    public class LifecycleManager
    {
        private readonly List<ILifeCycle> _lifeCycles = new();
        private readonly object _lock = new();

        public void Register(ILifeCycle lifeCycle)
        {
            lock (_lock)
            {
                if (_lifeCycles.Any(x => x.GetType() == lifeCycle.GetType()))
                {
                    return;
                }

                _lifeCycles.Add(lifeCycle);
                lifeCycle.StartLifeCycle();
            }
        }

        public void Unregister(ILifeCycle lifeCycle)
        {
            lock (_lock)
            {
                if (!_lifeCycles.Remove(lifeCycle))
                {
                    return;
                }

                lifeCycle.Dispose();
            }
        }

        public void DisposeAll()
        {
            lock (_lock)
            {
                for (int i = _lifeCycles.Count - 1; i >= 0; i--)
                {
                    _lifeCycles[i].Dispose();
                }

                _lifeCycles.Clear();
            }
        }
    }
}