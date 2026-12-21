using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;

namespace PDF_reader.ViewModels
{
    public partial class SetPasswordViewModel : ViewModelBase
    {
        public bool IsOpenMode { get; }

        public string FileName { get; }

        [ObservableProperty] private string _password = string.Empty;
        [ObservableProperty] private string _confirmPassword = string.Empty;
        [ObservableProperty] private string? _errorMessage;

        public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

        public bool ShowConfirmPassword => !IsOpenMode;
        public string Title => IsOpenMode ? "Открытие PDF" : "Установка пароля";
        public string ActionButtonText => IsOpenMode ? "Открыть" : "Защитить";

        public event Action<string?>? Finished;

        public SetPasswordViewModel(string fileName)
        {
            FileName = fileName;
            IsOpenMode = false;
            OnPropertyChanged(nameof(IsOpenMode));
            OnPropertyChanged(nameof(ShowConfirmPassword));
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(ActionButtonText));
        }

        public SetPasswordViewModel(string fileName, bool isOpenMode)
        {
            FileName = fileName;
            IsOpenMode = isOpenMode;
            OnPropertyChanged(nameof(IsOpenMode));
            OnPropertyChanged(nameof(ShowConfirmPassword));
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(ActionButtonText));
        }

        partial void OnErrorMessageChanged(string? value)
        {
            OnPropertyChanged(nameof(HasError));
        }

        [RelayCommand]
        private void Confirm()
        {
            ErrorMessage = null;

            if (string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "Введите пароль.";
                return;
            }

            if (!IsOpenMode && Password != ConfirmPassword)
            {
                ErrorMessage = "Пароли не совпадают.";
                return;
            }

            Finished?.Invoke(Password);
        }

        [RelayCommand]
        private void Cancel()
        {
            Finished?.Invoke(null);
        }
    }
}