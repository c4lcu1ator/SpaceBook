using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Services;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class CalendarPage : UserControl
{
    private readonly LookupRepository _lookups = new();
    private readonly BuildingsRepository _buildings = new();
    private readonly BookingsRepository _bookings = new();
    private bool _ready;

    private static readonly Brush BusyBackground = BrushFrom("#E8F0FE");
    private static readonly Brush BusyBorder = BrushFrom("#BFD3FF");
    private static readonly Brush FreeBackground = Brushes.White;
    private static readonly Brush LineBrush = BrushFrom("#EDF1F6");

    public CalendarPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            DateBox.SelectedDate = DateTime.Today;

            var buildings = await _buildings.GetAllAsync();
            var list = new List<Building> { new() { BuildingId = 0, Name = "Все здания" } };
            list.AddRange(buildings);
            BuildingBox.ItemsSource = list;
            BuildingBox.SelectedIndex = 0;

            _ready = true;
            await BuildAsync();
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось построить календарь.\n\n" + ex.Message);
        }
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            await BuildAsync();
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await BuildAsync();

    private async Task BuildAsync()
    {
        try
        {
            var day = DateBox.SelectedDate ?? DateTime.Today;
            var buildingId = (BuildingBox.SelectedItem as Building)?.BuildingId;
            buildingId = buildingId is > 0 ? buildingId : null;

            var rooms = await _lookups.GetRoomsForComboAsync();
            var bookings = await _bookings.GetForDayAsync(day, buildingId);

            var filteredRooms = rooms.ToList();

            // Фильтр по зданию: в справочнике помещений хранится имя здания.
            if (BuildingBox.SelectedItem is Building { BuildingId: > 0 } selected)
            {
                filteredRooms = rooms.Where(r => r.BuildingName == selected.Name).ToList();
            }
            else
            {
                filteredRooms = rooms.ToList();
            }

            var active = bookings.Where(b => b.StatusCode != "cancelled").ToList();
            RenderCalendar(day, filteredRooms, active);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось загрузить занятость.\n\n" + ex.Message);
        }
    }

    private void RenderCalendar(DateTime day, List<Room> rooms, List<Booking> bookings)
    {
        CalendarGrid.Children.Clear();
        CalendarGrid.ColumnDefinitions.Clear();
        CalendarGrid.RowDefinitions.Clear();

        var firstHour = BookingService.WorkStartHour;
        var lastHour = BookingService.WorkEndHour;
        var hours = lastHour - firstHour;

        CalendarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        for (var i = 0; i < hours; i++)
        {
            CalendarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        }

        CalendarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
        foreach (var _ in rooms)
        {
            CalendarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        }

        // Заголовки часов
        var corner = new Border
        {
            Background = BrushFrom("#F5F7FB"),
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(0, 0, 1, 1),
            Child = new TextBlock
            {
                Text = "Помещение",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFrom("#6B7785"),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Grid.SetRow(corner, 0);
        Grid.SetColumn(corner, 0);
        CalendarGrid.Children.Add(corner);

        for (var hour = firstHour; hour < lastHour; hour++)
        {
            var header = new Border
            {
                Background = BrushFrom("#F5F7FB"),
                BorderBrush = LineBrush,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Child = new TextBlock
                {
                    Text = $"{hour:00}:00",
                    FontSize = 11,
                    Foreground = BrushFrom("#6B7785"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetRow(header, 0);
            Grid.SetColumn(header, hour - firstHour + 1);
            CalendarGrid.Children.Add(header);
        }

        if (rooms.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "Нет активных помещений для выбранного здания.",
                Margin = new Thickness(12, 12, 0, 0),
                Foreground = BrushFrom("#6B7785")
            };
            CalendarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(empty, 1);
            Grid.SetColumn(empty, 0);
            Grid.SetColumnSpan(empty, hours + 1);
            CalendarGrid.Children.Add(empty);
            return;
        }

        for (var row = 0; row < rooms.Count; row++)
        {
            var room = rooms[row];
            var nameCell = new Border
            {
                BorderBrush = LineBrush,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = new Thickness(10, 4, 6, 4),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = room.Title,
                            FontSize = 12,
                            FontWeight = FontWeights.SemiBold,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = $"{room.BuildingName} · {room.Capacity} чел.",
                            FontSize = 10,
                            Foreground = BrushFrom("#6B7785"),
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                }
            };
            Grid.SetRow(nameCell, row + 1);
            Grid.SetColumn(nameCell, 0);
            CalendarGrid.Children.Add(nameCell);

            for (var hour = firstHour; hour < lastHour; hour++)
            {
                var slotStart = day.Date.AddHours(hour);
                var slotEnd = slotStart.AddHours(1);
                var booking = bookings.FirstOrDefault(b =>
                    b.RoomId == room.RoomId &&
                    b.StartsAt < slotEnd &&
                    b.EndsAt > slotStart);

                var cell = new Border
                {
                    Background = booking is null ? FreeBackground : BusyBackground,
                    BorderBrush = booking is null ? LineBrush : BusyBorder,
                    BorderThickness = new Thickness(0, 0, 1, 1),
                    Padding = new Thickness(3, 2, 3, 2)
                };

                if (booking is not null)
                {
                    var showLabel = booking.StartsAt >= slotStart;
                    cell.ToolTip = $"{booking.TimeRange}\n{booking.RoomTitle}\n" +
                                   $"{booking.UserName}\n{booking.Purpose}";
                    if (showLabel)
                    {
                        cell.Child = new TextBlock
                        {
                            Text = booking.UserName,
                            FontSize = 10,
                            Foreground = BrushFrom("#255CC7"),
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                    }
                }

                Grid.SetRow(cell, row + 1);
                Grid.SetColumn(cell, hour - firstHour + 1);
                CalendarGrid.Children.Add(cell);
            }
        }
    }

    private static Brush BrushFrom(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
