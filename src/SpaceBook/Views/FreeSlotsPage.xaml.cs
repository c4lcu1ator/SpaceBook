using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Services;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class FreeSlotsPage : UserControl
{
    private readonly LookupRepository _lookups = new();
    private readonly BookingService _service = new();
    private bool _ready;

    public FreeSlotsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            DateBox.SelectedDate = DateTime.Today;

            var rooms = await _lookups.GetRoomsForComboAsync();
            RoomBox.ItemsSource = rooms;
            RoomBox.SelectedIndex = rooms.Count > 0 ? 0 : -1;

            _ready = true;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить помещения.\n\n" + ex.Message);
        }
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            await RefreshAsync();
        }
    }

    private async Task RefreshAsync()
    {
        try
        {
            if (RoomBox.SelectedItem is not Room room || DateBox.SelectedDate is not DateTime day)
            {
                Grid.ItemsSource = null;
                return;
            }

            var slots = await _service.GetFreeSlotsAsync(room.RoomId, day);
            Grid.ItemsSource = slots;
            HintText.Text = slots.Count == 0
                ? "Свободных интервалов нет."
                : $"Свободных интервалов: {slots.Count} · {room.Title}";
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось рассчитать свободные интервалы.\n\n" + ex.Message);
        }
    }

    private void Book_Click(object sender, RoutedEventArgs e) => BookSelected();

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => BookSelected();

    private void BookSelected()
    {
        if (RoomBox.SelectedItem is not Room room || DateBox.SelectedDate is not DateTime day)
        {
            return;
        }

        if (Grid.SelectedItem is not FreeSlot slot)
        {
            AppDialog.Info("Выберите свободный интервал в таблице.");
            return;
        }

        var window = new BookingEditWindow(room, day, slot.Start, slot.End)
        {
            Owner = Window.GetWindow(this)
        };

        if (window.ShowDialog() == true)
        {
            _ = RefreshAsync();
        }
    }
}
