using System.IO;
using System.Net;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MessengerDesktop.Models;
using MessengerDesktop.Services;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Win32;

namespace MessengerDesktop;

public partial class ChatWindow : Window
{
    private readonly ApiService _api;
    private HubConnection? _hub;
    private int _currentChatId;
    private readonly HashSet<int> _displayedIds = new();
    private string? _pendingAttachmentUrl;
    private bool _isSearchMode = false;

    public ChatWindow(ApiService api)
    {
        InitializeComponent();
        _api = api;
        CurrentUserLabel.Text = api.CurrentUsername;
        LoadChats();
    }

    private async void LoadChats()
    {
        await LoadChatsAsync();
    }

    private async Task LoadChatsAsync()
    {
        var chats = await _api.GetChatsAsync();
        ChatsList.ItemsSource = chats;
    }

    private async void ChatsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChatsList.SelectedItem is not Chat chat) return;

        if (_isSearchMode)
        {
            var directChat = await _api.GetOrCreateDirectChatAsync(chat.Id);
            if (directChat != null)
            {
                _isSearchMode = false;
                SearchBox.Text = "";
                await LoadChatsAsync();
                await OpenChat(directChat.Id, directChat.Name);
            }
        }
        else
        {
            await OpenChat(chat.Id, chat.Name);
        }
    }

    private async Task OpenChat(int chatId, string chatName)
    {
        _currentChatId = chatId;
        _displayedIds.Clear();
        ChatHeader.Text = chatName;
        EmptyState.Visibility = Visibility.Collapsed;
        MessagesScroll.Visibility = Visibility.Visible;
        InputArea.Visibility = Visibility.Visible;
        MessagesPanel.Children.Clear();

        var messages = await _api.GetMessagesAsync(chatId);
        foreach (var m in messages) AppendMessage(m);
        ScrollToBottom();
        await ConnectSignalR(chatId);
    }

    private void AppendMessage(Message m)
    {
        if (_displayedIds.Contains(m.Id)) return;
        _displayedIds.Add(m.Id);

        var isMine = m.Sender.Id == _api.CurrentUserId;
        var bubble = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(isMine ? 80 : 8, 4, isMine ? 8 : 80, 4),
            Background = isMine
                ? new SolidColorBrush(Color.FromRgb(74, 144, 226))
                : new SolidColorBrush(Colors.White),
            HorizontalAlignment = isMine ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Effect = isMine ? null : new System.Windows.Media.Effects.DropShadowEffect
            { BlurRadius = 4, Opacity = 0.1, ShadowDepth = 1 }
        };

        var panel = new StackPanel();
        var foreground = isMine ? Brushes.White : Brushes.Black;

        panel.Children.Add(new TextBlock
        {
            Text = m.Sender.Username,
            FontSize = 11,
            Foreground = isMine ? new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)) : Brushes.Gray,
            Margin = new Thickness(0, 0, 0, 3)
        });

        if (!string.IsNullOrEmpty(m.Content))
            panel.Children.Add(new TextBlock
            {
                Text = m.Content,
                Foreground = foreground,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14
            });

        panel.Children.Add(new TextBlock
        {
            Text = m.SentAt.ToLocalTime().ToString("HH:mm"),
            FontSize = 11,
            Foreground = isMine ? new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)) : Brushes.Gray,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 3, 0, 0)
        });

        bubble.Child = panel;
        MessagesPanel.Children.Add(bubble);
    }

    private void ScrollToBottom()
    {
        MessagesScroll.UpdateLayout();
        MessagesScroll.ScrollToEnd();
    }

    private async Task ConnectSignalR(int chatId)
    {
        if (_hub != null)
        {
            try { await _hub.DisposeAsync(); } catch { }
        }

        var handler = new System.Net.Http.HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
            UseCookies = true,
            CookieContainer = _api.CookieContainer
        };

        _hub = new HubConnectionBuilder()
            .WithUrl("https://localhost:7175/hubs/chat",
                opts => opts.HttpMessageHandlerFactory = _ => handler)
            .WithAutomaticReconnect()
            .Build();

        _hub.On<System.Text.Json.JsonElement>("ReceiveMessage", (data) =>
        {
            Dispatcher.Invoke(() =>
            {
                try
                {
                    var senderId = data.GetProperty("sender").GetProperty("id").GetInt32();
                    if (senderId == _api.CurrentUserId) return;
                    var msg = new Message
                    {
                        Id = data.GetProperty("id").GetInt32(),
                        Content = data.GetProperty("content").GetString() ?? "",
                        SentAt = data.GetProperty("sentAt").GetDateTime(),
                        Sender = new User
                        {
                            Id = senderId,
                            Username = data.GetProperty("sender").GetProperty("username").GetString() ?? ""
                        }
                    };
                    AppendMessage(msg);
                    ScrollToBottom();
                }
                catch { }
            });
        });

        try
        {
            await _hub.StartAsync();
            await _hub.InvokeAsync("JoinChat", chatId.ToString());
        }
        catch (Exception ex)
        {
            MessageBox.Show($"SignalR ошибка: {ex.Message}");
        }
    }

    private void SendBtn_Click(object sender, RoutedEventArgs e)
    {
        _ = SendMessage();
    }

    private async void MessageInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await SendMessage();
    }

    private async Task SendMessage()
    {
        var content = MessageInput.Text.Trim();
        if (string.IsNullOrEmpty(content) && _pendingAttachmentUrl == null) return;

        try
        {
            var message = await _api.SendMessageAsync(_currentChatId, content, _pendingAttachmentUrl);
            if (message != null)
            {
                message.Content = content;
                message.AttachmentUrl = _pendingAttachmentUrl;
                message.Sender = new User { Id = _api.CurrentUserId, Username = _api.CurrentUsername };
                AppendMessage(message);
                MessageInput.Text = "";
                _pendingAttachmentUrl = null;
                ScrollToBottom();
            }
            else
            {
                MessageBox.Show("Сообщение не отправлено — сервер вернул пустой ответ");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ошибка отправки: {ex.Message}");
        }
    }

    private async void AttachBtn_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Изображения|*.jpg;*.jpeg;*.png;*.gif;*.webp"
        };
        if (dialog.ShowDialog() != true) return;

        var url = await _api.UploadFileAsync(dialog.FileName);
        if (url != null)
        {
            _pendingAttachmentUrl = url;
            MessageInput.Text = "📎 Картинка прикреплена";
        }
    }

    private async void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var query = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(query))
        {
            _isSearchMode = false;
            LoadChats();
            return;
        }

        _isSearchMode = true;
        var users = await _api.SearchUsersAsync(query);
        ChatsList.ItemsSource = users.Select(u => new Chat
        {
            Id = u.Id,
            Name = u.Username,
            IsGroup = false
        }).ToList();
    }

    private async void NewGroupBtn_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new GroupDialog(_api);
        dialog.Owner = this;
        if (dialog.ShowDialog() == true)
            LoadChats();
    }

    private async void LogoutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_hub != null) await _hub.DisposeAsync();
        var mainWindow = new MainWindow();
        mainWindow.Show();
        Close();
    }

    private async void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_hub != null) await _hub.DisposeAsync();
    }
}