using Microsoft.Extensions.DependencyInjection;
using PeopleCounterDesktop.Services;
using PeopleCounterDesktop.Views;

namespace PeopleCounterDesktop
{
    public partial class App : Application
    {
        public static IServiceProvider Services { get; private set; } = null!;

        public static string LogFilePath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PeopleCounter", "crash.log");

        public App(IServiceProvider services)
        {
            SetupCrashLogging();
            Application.Current.UserAppTheme = AppTheme.Light;
            Services = services;
            InitializeComponent();
            // Always use Shell as MainPage — switching to a plain ContentPage
            // after Shell is set causes a black screen on WinUI.
            MainPage = Services.GetRequiredService<AppShell>();
            _ = NavigateToShellAsync();
        }

        private static void SetupCrashLogging()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFilePath)!);

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                WriteLog("UnhandledException", e.ExceptionObject?.ToString());

            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                WriteLog("UnobservedTaskException", e.Exception?.ToString());
                e.SetObserved();
            };
        }

        public static void WriteLog(string type, string? message)
        {
            try
            {
                var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{type}]{Environment.NewLine}{message}{Environment.NewLine}{Environment.NewLine}";
                File.AppendAllText(LogFilePath, line);
            }
            catch { }
        }

        protected override Window CreateWindow(IActivationState activationState)
        {
            var window = base.CreateWindow(activationState);
            if (DeviceInfo.Current.Platform == DevicePlatform.WinUI)
            {
                window.Title = System.Reflection.Assembly.GetEntryAssembly().GetName().Name;
            }
            return window;
        }

        public static async Task NavigateToShellAsync()
        {
            try
            {
                var api = Services.GetRequiredService<PeopleCounterApiService>();

                var savedCookie = await AuthCookieStore.GetCookie();
                if (!string.IsNullOrEmpty(savedCookie))
                {
                    ApiClient.CookieContainer.SetCookies(
                        ApiClient.Client.BaseAddress,
                        savedCookie
                    );
                }

                bool isLoggedIn = false;
                try { isLoggedIn = await api.IsLoggedInAsync(); }
                catch { isLoggedIn = false; }

                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    if (isLoggedIn)
                        await Shell.Current.GoToAsync("//Home");
                    else
                        await Shell.Current.GoToAsync("//LoginPage");
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"NavigateToShellAsync failed: {ex}");
                await MainThread.InvokeOnMainThreadAsync(async () =>
                    await Shell.Current.GoToAsync("//LoginPage"));
            }
        }

    }
}
