using PeopleCounterDesktop.Views;
using PeopleCounterDesktop.ViewModels;

namespace PeopleCounterDesktop
{
    public partial class AppShell : Shell
    {
        public AppShell(AppShellViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
            Routing.RegisterRoute(
               nameof(BuildingSensorsPage),
               typeof(BuildingSensorsPage));

            Navigating += OnShellNavigating;
        }

        private void OnShellNavigating(object sender, ShellNavigatingEventArgs e)
        {
            var current = CurrentState?.Location?.OriginalString ?? "";
            var target = e.Target.Location.OriginalString;

            // When the user switches flyout items while BuildingSensorsPage is on the stack,
            // pop it first to keep the Home stack clean.
            if (current.Contains(nameof(BuildingSensorsPage)) && target.StartsWith("//"))
            {
                e.Cancel();
                Dispatcher.Dispatch(async () =>
                {
                    await GoToAsync("..");   // pop BuildingSensorsPage → back to BuildingsPage

                    // If navigating to a different FlyoutItem, continue there.
                    // If navigating to Home, we're already there after the pop.
                    if (!target.Contains("Home"))
                        await GoToAsync(target);
                });
            }
        }
    }
}
