using System.Windows;
using System.Windows.Controls;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class RoomsPage : UserControl
{
    private readonly RoomsRepository _rooms = new();
    private readonly BuildingsRepository _buildings = new();
    private readonly LookupRepository _lookups = new();
    private bool _ready;

    public RoomsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            var buildings = await _buildings.GetAllAsync();
            var buildingList = new List<Building> { new() { BuildingId = 0, Name = "Все здания" } };
            buildingList.AddRange(buildings);
            BuildingFilter.ItemsSource = buildingList;
            BuildingFilter.SelectedIndex = 0;

            var amenities = await _lookups.GetAmenitiesAsync();
            var amenityList = new List<Amenity> { new() { AmenityId = 0, Name = "Все удобства" } };
            amenityList.AddRange(amenities);
            AmenityFilter.ItemsSource = amenityList;
            AmenityFilter.SelectedIndex = 0;

            _ready = true;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить каталог помещений.\n\n" + ex.Message);
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            var buildingId = (BuildingFilter.SelectedItem as Building)?.BuildingId;
            var amenityId = (AmenityFilter.SelectedItem as Amenity)?.AmenityId;
            short? minCapacity = short.TryParse(MinCapacityBox.Text, out var capacity) && capacity > 0
                ? capacity
                : null;

            var items = await _rooms.GetAllAsync(
                SearchBox.Text,
                buildingId is null or 0 ? null : buildingId,
                minCapacity,
                amenityId is null or 0 ? null : amenityId);

            RoomsGrid.ItemsSource = items;
            CountText.Text = $"Найдено: {items.Count}";
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось выполнить поиск.\n\n" + ex.Message);
        }
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            await LoadAsync();
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var window = new RoomEditWindow(null) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e) => await EditSelectedAsync();

    private async void RoomsGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await EditSelectedAsync();

    private async Task EditSelectedAsync()
    {
        if (RoomsGrid.SelectedItem is not Room room)
        {
            AppDialog.Info("Сначала выберите помещение в таблице.");
            return;
        }

        var window = new RoomEditWindow(room) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (RoomsGrid.SelectedItem is not Room room)
        {
            AppDialog.Info("Сначала выберите помещение в таблице.");
            return;
        }

        if (!AppDialog.Confirm($"Удалить помещение «{room.Title}»?"))
        {
            return;
        }

        try
        {
            await _rooms.DeleteAsync(room.RoomId);
            await LoadAsync();
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message + "\n\nСовет: снимите флажок «Активно» вместо удаления.");
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось удалить помещение.\n\n" + ex.Message);
        }
    }
}
