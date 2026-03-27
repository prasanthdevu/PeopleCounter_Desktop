namespace PeopleCounterDesktop.Services
{
    /// <summary>
    /// Caches session-scoped data that does not change during a login session,
    /// avoiding repeated network calls on every page visit.
    /// Call Clear() on logout.
    /// </summary>
    internal static class UserSession
    {
        public static bool? IsAdmin { get; set; }

        public static void Clear() => IsAdmin = null;
    }
}
