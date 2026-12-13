using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class BuildingsPage : UserControl
{
    private readonly BuildingsRepository _buildings = new();

    public BuildingsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var items = await _buildings.GetAllAsync();
            Grid.ItemsSource = items;
            CountText.Text = $"Всего зданий: {items.Count}";
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить список зданий.\n\n" + ex.Message);
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var window = new BuildingEditWindow(null) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (Grid.SelectedItem is not Building building)
        {
            AppDialog.Info("Сначала выберите здание в таблице.");
            return;
        }

        var window = new BuildingEditWindow(building) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Building building)
        {
            AppDialog.Info("Сначала выберите здание в таблице.");
            return;
        }

        if (!AppDialog.Confirm($"Удалить здание «{building.Name}»?"))
        {
            return;
        }

        try
        {
            await _buildings.DeleteAsync(building.BuildingId);
            await LoadAsync();
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message + "\n\nСовет: снимите флажок «Активно» вместо удаления.");
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось удалить здание.\n\n" + ex.Message);
        }
    }
}
