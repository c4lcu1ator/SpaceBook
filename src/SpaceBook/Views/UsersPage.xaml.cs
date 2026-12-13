using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class UsersPage : UserControl
{
    private readonly UsersRepository _users = new();

    public UsersPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var items = await _users.GetAllAsync(SearchBox.Text);
            Grid.ItemsSource = items;
            CountText.Text = $"Найдено: {items.Count}";
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить пользователей.\n\n" + ex.Message);
        }
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var window = new UserEditWindow(null) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (Grid.SelectedItem is not User user)
        {
            AppDialog.Info("Сначала выберите пользователя в таблице.");
            return;
        }

        var window = new UserEditWindow(user) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not User user)
        {
            AppDialog.Info("Сначала выберите пользователя в таблице.");
            return;
        }

        if (!AppDialog.Confirm($"Удалить пользователя «{user.FullName}»?"))
        {
            return;
        }

        try
        {
            await _users.DeleteAsync(user.UserId);
            await LoadAsync();
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message + "\n\nСовет: снимите флажок «Активен» вместо удаления.");
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось удалить пользователя.\n\n" + ex.Message);
        }
    }
}
