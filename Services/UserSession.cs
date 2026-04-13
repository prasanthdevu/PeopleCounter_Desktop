namespace PeopleCounterDesktop.Services
{

    internal static class UserSession
    {
        public static bool? IsAdmin { get; set; }

        public static void Clear() => IsAdmin = null;
    }
}
