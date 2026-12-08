
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AumoDesktop.Shell.Ribbon;

public sealed partial class RibbonCoaPanel : UserControl
{
    public event EventHandler<string>? CommandInvoked;

    public RibbonCoaPanel()
    {
        InitializeComponent();
    }

    private void OnButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is RibbonButton button)
        {
            CommandInvoked?.Invoke(this, button.CommandId);
        }
    }
}
