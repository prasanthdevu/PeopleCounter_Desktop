using Microsoft.Maui.Controls;
using PeopleCounterDesktop.ViewModels;

namespace PeopleCounterDesktop.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage(LoginViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
