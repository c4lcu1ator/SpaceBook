using System.Windows;
using System.Windows.Controls;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Services;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class BookingEditWindow : Window
{
    private readonly LookupRepository _lookups = new();
    private readonly BookingService _service = new();
    private bool _ready;

    private static readonly List<string> Times = BuildTimes();

    public BookingEditWindow(Room? preselectedRoom = null, DateTime? date = null,
        DateTime? start = null, DateTime? end = null)
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync(preselectedRoom, date, start, end);
    }

    private async Task InitializeAsync(Room? preselectedRoom, DateTime? date, DateTime? start, DateTime? end)
    {
        try
        {
            StartBox.ItemsSource = Times;
            EndBox.ItemsSource = Times;
            DateBox.SelectedDate = date?.Date ?? DateTime.Today;

            var rooms = await _lookups.GetRoomsForComboAsync();
            RoomBox.ItemsSource = rooms;
            RoomBox.SelectedItem = preselectedRoom is null
                ? rooms.FirstOrDefault()
                : rooms.FirstOrDefault(r => r.RoomId == preselectedRoom.RoomId) ?? rooms.FirstOrDefault();

            var users = await _lookups.GetUsersForComboAsync();
            UserBox.ItemsSource = users;
            UserBox.SelectedIndex = users.Count > 0 ? 0 : -1;

            StartBox.SelectedItem = (start ?? DateTime.Today.AddHours(9)).ToString("HH:mm");
            EndBox.SelectedItem = (end ?? DateTime.Today.AddHours(10)).ToString("HH:mm");
            if (StartBox.SelectedItem is null)
            {
                StartBox.SelectedItem = "09:00";
            }

            if (EndBox.SelectedItem is null)
            {
                EndBox.SelectedItem = "10:00";
            }

            AttendeesBox.Text = "1";
            _ready = true;

            await RefreshSlotsAsync(preselectedRoom, date, start, end);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось подготовить форму брони.\n\n" + ex.Message);
        }
    }

    private async Task RefreshSlotsAsync(Room? focusedRoom = null, DateTime? date = null,
        DateTime? start = null, DateTime? end = null)
    {
        if (RoomBox.SelectedItem is not Room room || DateBox.SelectedDate is not DateTime day)
        {
            return;
        }

        CapacityText.Text = $"{room.Capacity} чел.";

        var slots = await _service.GetFreeSlotsAsync(room.RoomId, day);
        SlotsList.ItemsSource = slots;

        if (focusedRoom is not null && start is not null && end is not null)
        {
            return;
        }

        // Подставляем первый свободный интервал, если выбранное время занято.
        var startTime = StartBox.SelectedItem as string;
        var endTime = EndBox.SelectedItem as string;
        if (startTime is null || endTime is null)
        {
            return;
        }

        var desiredStart = day.Date + TimeSpan.Parse(startTime);
        var desiredEnd = day.Date + TimeSpan.Parse(endTime);
        var isBusy = slots.All(s => desiredStart < s.Start || desiredEnd > s.End);
        if (isBusy && slots.Count > 0)
        {
            var slot = slots.OrderByDescending(s => s.Hours).First();
            StartBox.SelectedItem = slot.Start.ToString("HH:mm");
            EndBox.SelectedItem = slot.End > slot.Start.AddHours(1)
                ? slot.Start.AddHours(1).ToString("HH:mm")
                : slot.End.ToString("HH:mm");
        }
    }

    private async void RoomOrDate_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            await RefreshSlotsAsync();
        }
    }

    private void SlotsList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (SlotsList.SelectedItem is not FreeSlot slot)
        {
            return;
        }

        StartBox.SelectedItem = slot.Start.ToString("HH:mm");
        EndBox.SelectedItem = slot.End.ToString("HH:mm");
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (RoomBox.SelectedItem is not Room room)
        {
            AppDialog.Error("Выберите помещение.");
            return;
        }

        if (UserBox.SelectedItem is not User user)
        {
            AppDialog.Error("Выберите сотрудника.");
            return;
        }

        if (DateBox.SelectedDate is not DateTime day)
        {
            AppDialog.Error("Выберите дату.");
            return;
        }

        if (StartBox.SelectedItem is not string startText || EndBox.SelectedItem is not string endText)
        {
            AppDialog.Error("Выберите время начала и окончания.");
            return;
        }

        short? attendees = null;
        if (!string.IsNullOrWhiteSpace(AttendeesBox.Text))
        {
            if (!short.TryParse(AttendeesBox.Text.Trim(), out var parsed) || parsed <= 0)
            {
                AppDialog.Error("Число участников должно быть положительным целым числом.");
                return;
            }

            attendees = parsed;
        }

        var request = new BookingCreateRequest
        {
            RoomId = room.RoomId,
            UserId = user.UserId,
            StartsAt = day.Date + TimeSpan.Parse(startText),
            EndsAt = day.Date + TimeSpan.Parse(endText),
            Purpose = PurposeBox.Text.Trim(),
            Attendees = attendees
        };

        try
        {
            await _service.CreateAsync(request);
            DialogResult = true;
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось создать бронь.\n\n" + ex.Message);
        }
    }

    private static List<string> BuildTimes()
    {
        var times = new List<string>();
        for (var time = TimeSpan.FromHours(BookingService.WorkStartHour);
             time <= TimeSpan.FromHours(BookingService.WorkEndHour);
             time = time.Add(TimeSpan.FromMinutes(15)))
        {
            times.Add(time.Hours == 24 ? "24:00" : time.ToString(@"hh\:mm"));
        }

        return times;
    }
}
