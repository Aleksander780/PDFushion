using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;

namespace PDF_reader.ViewModels
{
    public partial class PasswordDialogViewModel : ObservableObject
    {
        [ObservableProperty] private string _fileName = "";
        [ObservableProperty] private string _password = "";
        [ObservableProperty] private string _errorMessage = "";
        [ObservableProperty] private bool _hasError;

        public event Action<string?>? Finished;

        public PasswordDialogViewModel(string fileName)
        {
            FileName = fileName;
        }

        partial void OnPasswordChanged(string value)
        {
            if (HasError)
            {
                HasError = false;
                ErrorMessage = "";
            }
        }

        [RelayCommand]
        private void Confirm()
        {
            if (string.IsNullOrEmpty(Password))
            {
                ShowError("Введите пароль.");
                return;
            }

            Finished?.Invoke(Password);
        }

        [RelayCommand]
        private void Cancel()
        {
            Finished?.Invoke(null);
        }

        public void ShowError(string message)
        {
            ErrorMessage = message;
            HasError = true;
        }
    }
}