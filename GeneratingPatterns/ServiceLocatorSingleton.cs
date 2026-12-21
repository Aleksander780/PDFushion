using PDF_reader.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.GeneratingPatterns
{
    public class ServiceLocatorSingleton
    {
        private static ServiceLocatorSingleton _instance = null;
        public static ServiceLocatorSingleton Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ServiceLocatorSingleton();
                }

                return _instance;
            }
        }

        private readonly ServiceFactory _factory = new ServiceFactory();

        public T GetService<T>() where T : class => _factory.GetService<T>();
        public void DisposeAll() => _factory.DisposeAll();

    }
}
