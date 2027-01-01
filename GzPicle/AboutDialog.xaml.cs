using System.Reflection;
using System.Windows;

namespace GzPicle;

public partial class AboutDialog : Window
{
    public AboutDialog()
    {
        InitializeComponent();
        VersionText.Text = $"GzPicle Version {Assembly.GetExecutingAssembly().GetName().Version!.ToString(3)}";
    }
}
