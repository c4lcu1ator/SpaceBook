using System.Windows;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class BuildingEditWindow : Window
{
    private readonly Building? _building;
    private readonly BuildingsRepository _buildings = new();

    public BuildingEditWindow(Building? building)
    {
        InitializeComponent();
        _building = building;

        if (building is null)
        {
            return;
        }

        HeaderText.Text = "Редактирование здания";
        Title = building.Name;
        NameBox.Text = building.Name;
        AddressBox.Text = building.Address;
        CityBox.Text = building.City;
        FloorsBox.Text = building.Floors?.ToString();
        ActiveBox.IsChecked = building.IsActive;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            AppDialog.Error("Укажите название здания.");
            return;
        }

        if (string.IsNullOrWhiteSpace(AddressBox.Text))
        {
            AppDialog.Error("Укажите адрес здания.");
            return;
        }

        byte? floors = null;
        if (!string.IsNullOrWhiteSpace(FloorsBox.Text))
        {
            if (!byte.TryParse(FloorsBox.Text.Trim(), out var parsed) || parsed is 0 or > 100)
            {
                AppDialog.Error("Число этажей должно быть от 1 до 100.");
                return;
            }

            floors = parsed;
        }

        var building = _building ?? new Building();
        building.Name = NameBox.Text.Trim();
        building.Address = AddressBox.Text.Trim();
        building.City = CityBox.Text.Trim();
        building.Floors = floors;
        building.IsActive = ActiveBox.IsChecked == true;

        try
        {
            if (_building is null)
            {
                await _buildings.InsertAsync(building);
            }
            else
            {
                await _buildings.UpdateAsync(building);
            }

            DialogResult = true;
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось сохранить здание.\n\n" + ex.Message);
        }
    }
}
