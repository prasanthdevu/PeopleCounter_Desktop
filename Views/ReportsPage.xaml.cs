using PeopleCounterDesktop.ViewModels;

namespace PeopleCounterDesktop.Views;

public partial class ReportsPage : ContentPage
{
    private ReportViewModel _viewModel;

    public ReportsPage(ReportViewModel vm)
    {
        InitializeComponent();
        BindingContext = _viewModel = vm;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateToggleButtonText();
    }

    private void OnViewModelPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReportViewModel.IsLineChartVisible))
            UpdateToggleButtonText();
    }

    private void UpdateToggleButtonText()
    {
        ToggleButton.Text = _viewModel.IsLineChartVisible ? "Bar Chart" : "Line Chart";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ReportViewModel vm)
            await vm.Init();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }
}
