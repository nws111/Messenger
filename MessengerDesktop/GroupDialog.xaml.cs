using System.Windows;
using System.Windows.Controls;
using MessengerDesktop.Models;
using MessengerDesktop.Services;
using System.Text.Json;
using System.Text;
using System.Net.Http;

namespace MessengerDesktop;

public partial class GroupDialog : Window
{
    private readonly ApiService _api;
    private readonly List<User> _selectedMembers = new();

    public GroupDialog(ApiService api)
    {
        InitializeComponent();
        _api = api;
    }

    private async void MemberSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        var query = MemberSearch.Text.Trim();
        if (string.IsNullOrEmpty(query)) { SearchResults.ItemsSource = null; return; }
        var users = await _api.SearchUsersAsync(query);
        SearchResults.ItemsSource = users.Where(u => !_selectedMembers.Any(m => m.Id == u.Id)).ToList();
    }

    private void SearchResults_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SearchResults.SelectedItem is not User user) return;
        if (_selectedMembers.Any(m => m.Id == user.Id)) return;
        _selectedMembers.Add(user);
        SelectedMembers.ItemsSource = null;
        SelectedMembers.ItemsSource = _selectedMembers;
        MemberSearch.Text = "";
        SearchResults.ItemsSource = null;
    }

    private async void CreateBtn_Click(object sender, RoutedEventArgs e)
    {
        var name = GroupName.Text.Trim();
        if (string.IsNullOrEmpty(name)) { MessageBox.Show("Введите название группы"); return; }
        if (_selectedMembers.Count == 0) { MessageBox.Show("Добавьте хотя бы одного участника"); return; }

        var memberIds = _selectedMembers.Select(m => m.Id).ToList();
        var http = _api.GetHttpClient();
        var res = await http.PostAsync("/api/chats",
            new StringContent(JsonSerializer.Serialize(new { name, memberIds }),
            Encoding.UTF8, "application/json"));

        if (res.IsSuccessStatusCode)
        {
            DialogResult = true;
            Close();
        }
        else
        {
            MessageBox.Show("Ошибка при создании группы");
        }
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}