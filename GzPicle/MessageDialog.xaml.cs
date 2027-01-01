using System.Windows;
using System.Windows.Input;

namespace GzPicle;

/// <summary>ダークモードに対応したメッセージ表示(標準の MessageBox の代わり)。</summary>
public partial class MessageDialog : Window
{
    private MessageDialog() => InitializeComponent();

    public static bool Show(Window? owner, string text, bool cancel = false)
    {
        var dialog = new MessageDialog();
        dialog.Body.Text = text;
        if (!cancel)
        {
            dialog.CancelButton.Visibility = Visibility.Collapsed;
            dialog.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) dialog.Close(); };
        }
        if (owner is { IsLoaded: true }) dialog.Owner = owner;
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog.ShowDialog() == true;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
