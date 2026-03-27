using PeopleCounterDesktop.ViewModels;

namespace PeopleCounterDesktop.Views;

public partial class ComparePage : ContentPage
{
    public ComparePage(CompareViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is CompareViewModel vm)
            await vm.Init();
    }
}
