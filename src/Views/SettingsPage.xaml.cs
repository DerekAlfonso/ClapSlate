using ClapSlate.Services;

namespace ClapSlate.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage(SettingsService settings)
    {
        InitializeComponent();
        BindingContext = settings;
    }
}
