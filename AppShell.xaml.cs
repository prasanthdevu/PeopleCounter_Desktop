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

            if (current.Contains(nameof(BuildingSensorsPage)) && target.StartsWith("//"))
            {
                e.Cancel();
                Dispatcher.Dispatch(async () =>
                {
                    await GoToAsync("..");   
                    if (!target.Contains("Home"))
                        await GoToAsync(target);
                });
            }
        }
    }
}
