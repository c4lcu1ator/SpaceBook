using System.Data;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SpaceBook.Data;
using SpaceBook.Models;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class ReportPage : UserControl
{
    private readonly ReportRepository _reports = new();
    private readonly BuildingsRepository _buildings = new();
    private DataTable? _table;

    private static readonly Dictionary<string, string> Captions = new()
    {
        ["building_name"] = "Здание",
        ["room_number"] = "Номер",
        ["room_name"] = "Название",
        ["capacity"] = "Вместимость",
        ["hourly_rate"] = "Тариф",
        ["bookings_count"] = "Броней",
        ["booked_hours"] = "Занято, ч",
        ["occupancy_percent"] = "Занятость, %",
        ["revenue"] = "Стоимость, ₽"
    };

    public ReportPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            FromPicker.SelectedDate = DateTime.Today.AddDays(-7);
            ToPicker.SelectedDate = DateTime.Today.AddDays(7);

            var buildings = await _buildings.GetAllAsync();
            var list = new List<Building> { new() { BuildingId = 0, Name = "Все здания" } };
            list.AddRange(buildings);
            BuildingBox.ItemsSource = list;
            BuildingBox.SelectedIndex = 0;

            await LoadAsync();
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось подготовить отчёт.\n\n" + ex.Message);
        }
    }

    private async void Build_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        var from = FromPicker.SelectedDate ?? DateTime.Today.AddDays(-7);
        var to = ToPicker.SelectedDate ?? DateTime.Today;

        if (to < from)
        {
            AppDialog.Error("Дата окончания периода не может быть раньше даты начала.");
            return;
        }

        var buildingId = (BuildingBox.SelectedItem as Building)?.BuildingId;
        buildingId = buildingId is > 0 ? buildingId : null;

        try
        {
            _table = await _reports.GetOccupancyAsync(from, to, buildingId);
            Grid.ItemsSource = _table.DefaultView;
            UpdateTotals();
        }
        catch (ValidationException ex)
        {
            AppDialog.Error(ex.Message);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось построить отчёт.\n\n" + ex.Message);
        }
    }

    private void UpdateTotals()
    {
        if (_table is null || _table.Rows.Count == 0)
        {
            TotalBookings.Text = "0";
            TotalHours.Text = "0";
            AverageOccupancy.Text = "0%";
            TotalRevenue.Text = "0";
            return;
        }

        var bookings = Sum("bookings_count");
        var hours = Sum("booked_hours");
        var occupancy = Average("occupancy_percent");
        var revenue = Sum("revenue");

        TotalBookings.Text = bookings.ToString("N0");
        TotalHours.Text = hours.ToString("N1");
        AverageOccupancy.Text = occupancy.ToString("N1") + "%";
        TotalRevenue.Text = revenue.ToString("N0");
    }

    private double Sum(string column)
    {
        if (_table is null || _table.Rows.Count == 0)
        {
            return 0;
        }

        var value = _table.Compute($"SUM([{column}])", string.Empty);
        return value is DBNull or null ? 0 : Convert.ToDouble(value);
    }

    private double Average(string column)
    {
        if (_table is null || _table.Rows.Count == 0)
        {
            return 0;
        }

        // Средняя занятость по помещениям (невзвешенное среднее).
        var values = _table.Rows.Cast<DataRow>()
            .Select(r => r[column] is DBNull ? 0 : Convert.ToDouble(r[column]))
            .ToList();
        return values.Count == 0 ? 0 : values.Average();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_table is null || _table.Rows.Count == 0)
        {
            AppDialog.Info("Сначала сформируйте отчёт за период.");
            return;
        }

        var dialog = new SaveFileDialog
        {
            FileName = $"SpaceBook-occupancy-{DateTime.Today:yyyy-MM-dd}.csv",
            Filter = "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var builder = new StringBuilder();
            builder.AppendLine(string.Join(";", _table.Columns.Cast<DataColumn>()
                .Select(c => Captions.TryGetValue(c.ColumnName, out var caption) ? caption : c.ColumnName)));

            foreach (DataRow row in _table.Rows)
            {
                builder.AppendLine(string.Join(";", _table.Columns.Cast<DataColumn>()
                    .Select(c => Escape(row[c]))));
            }

            File.WriteAllText(dialog.FileName, builder.ToString(), new UTF8Encoding(true));
            AppDialog.Info("Отчёт сохранён:\n" + dialog.FileName);
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось сохранить файл.\n\n" + ex.Message);
        }
    }

    private static string Escape(object value)
    {
        var text = value is DBNull ? string.Empty : Convert.ToString(value) ?? string.Empty;
        return text.Contains(';') || text.Contains('"')
            ? "\"" + text.Replace("\"", "\"\"") + "\""
            : text;
    }
}
