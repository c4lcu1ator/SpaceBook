using System.Windows;

namespace SpaceBook.Ui;

/// <summary>Единые диалоги приложения.</summary>
public static class AppDialog
{
    public static void Error(string message) =>
        MessageBox.Show(message, "SpaceBook", MessageBoxButton.OK, MessageBoxImage.Warning);

    public static void Info(string message) =>
        MessageBox.Show(message, "SpaceBook", MessageBoxButton.OK, MessageBoxImage.Information);

    public static bool Confirm(string message) =>
        MessageBox.Show(message, "SpaceBook", MessageBoxButton.YesNo, MessageBoxImage.Question)
        == MessageBoxResult.Yes;
}
