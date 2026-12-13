using System.Windows;
using System.Windows.Controls;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Services;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class BookingsPage : UserControl
{
    private readonly BookingsRepository _bookings = new();
    private readonly LookupRepository _lookups = new();
    private readonly BookingService _service = new();
    private bool _ready;

    public BookingsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            FromPicker.SelectedDate = DateTime.Today;
            ToPicker.SelectedDate = DateTime.Today.AddDays(7);

            var rooms = await _lookups.GetRoomsForComboAsync();
            var roomList = new List<Room> { new() { RoomId = 0, Number = "Все помещения" } };
            roomList.AddRange(rooms);
            RoomFilter.ItemsSource = roomList;
            RoomFilter.SelectedIndex = 0;

            var users = await _lookups.GetUsersForComboAsync();
            var userList = new List<User> { new() { UserId = 0, FullName = "Все сотрудники" } };
            userList.AddRange(users);
            UserFilter.ItemsSource = userList;
            UserFilter.SelectedIndex = 0;

            var statuses = new List<BookingStatus> { new() { StatusId = 0, Code = "", Name = "Все статусы" } };
            statuses.AddRange(await _lookups.GetStatusesAsync());
            StatusFilter.ItemsSource = statuses;
            StatusFilter.SelectedIndex = 0;

            _ready = true;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить бронирования.\n\n" + ex.Message);
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            var roomId = (RoomFilter.SelectedItem as Room)?.RoomId;
            var userId = (UserFilter.SelectedItem as User)?.UserId;
            var statusCode = (StatusFilter.SelectedItem as BookingStatus)?.Code;

            var filter = new BookingFilter
            {
                From = FromPicker.SelectedDate ?? DateTime.Today,
                To = ToPicker.SelectedDate ?? DateTime.Today.AddDays(7),
                RoomId = roomId is > 0 ? roomId : null,
                UserId = userId is > 0 ? userId : null,
                StatusCode = string.IsNullOrEmpty(statusCode) ? null : statusCode,
                Search = SearchBox.Text
            };

            var items = await _bookings.GetAsync(filter);
            Grid.ItemsSource = items;
            CountText.Text = $"Найдено броней: {items.Count}";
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
        var window = new BookingEditWindow { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            await LoadAsync();
        }
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Booking booking)
        {
            AppDialog.Info("Сначала выберите бронь в таблице.");
            return;
        }

        if (booking.StatusCode == "cancelled")
        {
            AppDialog.Info("Эта бронь уже отменена.");
            return;
        }

        if (!AppDialog.Confirm(
                $"Отменить бронь «{booking.RoomTitle}» на {booking.TimeRange}?"))
        {
            return;
        }

        var reason = PromptWindow.Ask(
            Window.GetWindow(this)!,
            "Отмена брони",
            "Причина отмены (необязательно):");

        if (reason is null)
        {
            return;
        }

        try
        {
            await _service.CancelAsync(booking.BookingId, reason);
            await LoadAsync();
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось отменить бронь.\n\n" + ex.Message);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();
}
