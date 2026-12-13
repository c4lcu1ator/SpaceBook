using System.Windows;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class UserEditWindow : Window
{
    private readonly User? _user;
    private readonly UsersRepository _users = new();

    public UserEditWindow(User? user)
    {
        InitializeComponent();
        _user = user;

        if (user is null)
        {
            return;
        }

        HeaderText.Text = "Редактирование пользователя";
        Title = user.FullName;
        NameBox.Text = user.FullName;
        EmailBox.Text = user.Email;
        PhoneBox.Text = user.Phone;
        DepartmentBox.Text = user.Department;
        ActiveBox.IsChecked = user.IsActive;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            AppDialog.Error("Укажите ФИО.");
            return;
        }

        var email = EmailBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || !email.Contains('.'))
        {
            AppDialog.Error("Укажите корректный адрес почты.");
            return;
        }

        var user = _user ?? new User();
        user.FullName = NameBox.Text.Trim();
        user.Email = email;
        user.Phone = PhoneBox.Text.Trim();
        user.Department = DepartmentBox.Text.Trim();
        user.IsActive = ActiveBox.IsChecked == true;

        try
        {
            if (_user is null)
            {
                await _users.InsertAsync(user);
            }
            else
            {
                await _users.UpdateAsync(user);
            }

            DialogResult = true;
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message + "\n\nПроверьте, что почта не повторяется.");
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось сохранить пользователя.\n\n" + ex.Message);
        }
    }
}
