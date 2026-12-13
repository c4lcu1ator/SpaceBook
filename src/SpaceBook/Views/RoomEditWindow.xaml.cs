using System.Windows;
using System.Windows.Controls;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class RoomEditWindow : Window
{
    private readonly Room? _room;
    private readonly RoomsRepository _rooms = new();
    private readonly BuildingsRepository _buildings = new();
    private readonly LookupRepository _lookups = new();

    public RoomEditWindow(Room? room)
    {
        InitializeComponent();
        _room = room;
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            var buildings = await _buildings.GetAllAsync();
            BuildingBox.ItemsSource = buildings;

            var amenities = await _lookups.GetAmenitiesAsync();
            var selectedIds = _room is null
                ? new List<int>()
                : await _rooms.GetAmenityIdsAsync(_room.RoomId);

            AmenitiesList.ItemsSource = amenities
                .Select(a => new AmenityOption
                {
                    AmenityId = a.AmenityId,
                    Name = a.Name,
                    IsSelected = selectedIds.Contains(a.AmenityId)
                })
                .ToList();

            if (_room is null)
            {
                HeaderText.Text = "Новое помещение";
                BuildingBox.SelectedIndex = buildings.Count > 0 ? 0 : -1;
                ActiveBox.IsChecked = true;
                return;
            }

            HeaderText.Text = "Редактирование помещения";
            Title = _room.Title;
            BuildingBox.SelectedItem = buildings.FirstOrDefault(b => b.BuildingId == _room.BuildingId);
            NumberBox.Text = _room.Number;
            NameBox.Text = _room.Name;
            FloorBox.Text = _room.Floor?.ToString();
            CapacityBox.Text = _room.Capacity.ToString();
            RateBox.Text = _room.HourlyRate?.ToString("0.##");
            ActiveBox.IsChecked = _room.IsActive;

            var typeItem = TypeBox.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => string.Equals(i.Content as string, _room.RoomType, StringComparison.Ordinal));
            TypeBox.SelectedItem = typeItem;
            if (typeItem is null)
            {
                TypeBox.Text = _room.RoomType ?? "";
            }
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить данные помещения.\n\n" + ex.Message);
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (BuildingBox.SelectedItem is not Building building)
        {
            AppDialog.Error("Выберите здание.");
            return;
        }

        if (string.IsNullOrWhiteSpace(NumberBox.Text))
        {
            AppDialog.Error("Укажите номер помещения.");
            return;
        }

        if (!short.TryParse(CapacityBox.Text.Trim(), out var capacity) || capacity is < 1 or > 500)
        {
            AppDialog.Error("Вместимость должна быть числом от 1 до 500.");
            return;
        }

        short? floor = null;
        if (!string.IsNullOrWhiteSpace(FloorBox.Text))
        {
            if (!short.TryParse(FloorBox.Text.Trim(), out var parsedFloor))
            {
                AppDialog.Error("Этаж должен быть целым числом.");
                return;
            }

            floor = parsedFloor;
        }

        decimal? rate = null;
        if (!string.IsNullOrWhiteSpace(RateBox.Text))
        {
            if (!decimal.TryParse(RateBox.Text.Trim(), out var parsedRate) || parsedRate < 0)
            {
                AppDialog.Error("Тариф должен быть неотрицательным числом.");
                return;
            }

            rate = parsedRate;
        }

        var room = _room ?? new Room();
        room.BuildingId = building.BuildingId;
        room.Number = NumberBox.Text.Trim();
        room.Name = NameBox.Text.Trim();
        room.Floor = floor;
        room.Capacity = capacity;
        room.RoomType = (TypeBox.SelectedItem as ComboBoxItem)?.Content as string ?? TypeBox.Text.Trim();
        room.HourlyRate = rate;
        room.IsActive = ActiveBox.IsChecked == true;

        var amenityIds = (AmenitiesList.ItemsSource as IEnumerable<AmenityOption>)?
            .Where(a => a.IsSelected)
            .Select(a => a.AmenityId)
            .ToList() ?? new List<int>();

        try
        {
            if (_room is null)
            {
                room.RoomId = await _rooms.InsertAsync(room);
            }
            else
            {
                await _rooms.UpdateAsync(room);
            }

            await _rooms.SaveAmenitiesAsync(room.RoomId, amenityIds);
            DialogResult = true;
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось сохранить помещение.\n\n" + ex.Message);
        }
    }
}
