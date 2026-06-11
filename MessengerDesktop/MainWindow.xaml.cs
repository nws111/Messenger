using System.Windows;
using System.Windows.Controls;
using MessengerDesktop.Services;

namespace MessengerDesktop;

public partial class MainWindow : Window
{
    private readonly ApiService _api = new();

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void LoginBtn_Click(object sender, RoutedEventArgs e)
    {
        LoginError.Visibility = Visibility.Collapsed;
        LoginBtn.IsEnabled = false;
        LoginBtn.Content = "Входим...";

        var username = LoginUsername.Text.Trim();
        var password = LoginPassword.Password;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            LoginError.Text = "Заполните все поля";
            LoginError.Visibility = Visibility.Visible;
            LoginBtn.IsEnabled = true;
            LoginBtn.Content = "Войти";
            return;
        }

        try
        {
            var success = await _api.LoginAsync(username, password);
            if (success)
            {
                var chatWindow = new ChatWindow(_api);
                chatWindow.Show();
                Close();
            }
            else
            {
                LoginError.Text = "Неверное имя пользователя или пароль";
                LoginError.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            LoginError.Text = $"Ошибка подключения: {ex.Message}";
            LoginError.Visibility = Visibility.Visible;
        }

        LoginBtn.IsEnabled = true;
        LoginBtn.Content = "Войти";
    }

    private async void RegisterBtn_Click(object sender, RoutedEventArgs e)
    {
        RegError.Visibility = Visibility.Collapsed;
        RegSuccess.Visibility = Visibility.Collapsed;
        RegBtn.IsEnabled = false;
        RegBtn.Content = "Регистрируем...";

        var username = RegUsername.Text.Trim();
        var email = RegEmail.Text.Trim();
        var password = RegPassword.Password;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            RegError.Text = "Заполните все поля";
            RegError.Visibility = Visibility.Visible;
            RegBtn.IsEnabled = true;
            RegBtn.Content = "Зарегистрироваться";
            return;
        }

        try
        {
            var success = await _api.RegisterAsync(username, email, password);
            if (success)
            {
                RegSuccess.Text = "Готово! Теперь войдите.";
                RegSuccess.Visibility = Visibility.Visible;
                TabControl.SelectedIndex = 0;
                LoginUsername.Text = username;
            }
            else
            {
                RegError.Text = "Пользователь с таким именем уже существует";
                RegError.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            RegError.Text = $"Ошибка подключения: {ex.Message}";
            RegError.Visibility = Visibility.Visible;
        }

        RegBtn.IsEnabled = true;
        RegBtn.Content = "Зарегистрироваться";
    }
}