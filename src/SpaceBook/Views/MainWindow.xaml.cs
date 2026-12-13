using System.Windows;
using System.Windows.Controls;
using SpaceBook.Ui;

namespace SpaceBook.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        NavRooms.IsChecked = true;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentHost is null || sender is not RadioButton button)
        {
            return;
        }

        try
        {
            ContentHost.Content = (button.Tag as string) switch
            {
                "rooms" => new RoomsPage(),
                "bookings" => new BookingsPage(),
                "calendar" => new CalendarPage(),
                "slots" => new FreeSlotsPage(),
                "users" => new UsersPage(),
                "buildings" => new BuildingsPage(),
                "report" => new ReportPage(),
                _ => ContentHost.Content
            };
        }
        catch (Exception ex)
        {
            AppDialog.Error("Не удалось открыть раздел.\n\n" + ex.Message);
        }
    }
}
