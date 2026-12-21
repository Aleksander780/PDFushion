using PDF_reader.Interfaces;
using PDF_reader.Model;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class SettingsService : IService<string>, ILifeCycle
    {
        private bool _isInitialized;
        private bool _isDisposed;
        private string? _configDir;
        private string? _configFile;

        public AppSettings Current { get; private set; } = new();

        public void StartLifeCycle()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(SettingsService));
            }

            if (_isInitialized)
            {
                return;
            }

            _configDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "PDFushion");

            _configFile = Path.Combine(_configDir, "config.json");

            _isInitialized = true;

            Load();
        }

        public Task ExecutingLifeCycleAsync()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(SettingsService));
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _configDir = null;
            _configFile = null;
            Current = new AppSettings();
            _isInitialized = false;
            _isDisposed = true;
        }

        public Task<string?> ExecuteAsync()
        {
            return Task.FromResult<string?>(_configFile);
        }

        public void Load()
        {
            if (_isDisposed)
            {
                return;
            }

            if (!_isInitialized)
            {
                Current = new AppSettings();
                return;
            }

            if (string.IsNullOrEmpty(_configFile))
            {
                Current = new AppSettings();
                return;
            }

            try
            {
                if (!File.Exists(_configFile))
                {
                    Current = new AppSettings();
                    return;
                }

                string json = File.ReadAllText(_configFile);
                Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                Current = new AppSettings();
            }
        }

        public void Save()
        {
            if (_isDisposed)
            {
                return;
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (string.IsNullOrEmpty(_configDir) || string.IsNullOrEmpty(_configFile))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(_configDir);
                string json = JsonSerializer.Serialize(Current, new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(_configFile, json);
            }
            catch
            {
                // не роняем приложение из-за ошибки записи настроек
            }
        }
    }
}