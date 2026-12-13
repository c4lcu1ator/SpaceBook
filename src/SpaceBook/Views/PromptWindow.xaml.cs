using System.Windows;

namespace SpaceBook.Views;

public partial class PromptWindow : Window
{
    private PromptWindow(string title, string label)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        LabelText.Text = label;
        Loaded += (_, _) => InputBox.Focus();
    }

    /// <summary>Возвращает введённый текст или null, если пользователь отменил ввод.</summary>
    public static string? Ask(Window owner, string title, string label)
    {
        var window = new PromptWindow(title, label) { Owner = owner };
        return window.ShowDialog() == true ? window.InputBox.Text.Trim() : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
