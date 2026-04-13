using Microsoft.Maui.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PeopleCounterDesktop.Services
{
    public static class AuthCookieStore
    {
        private const string CookieKey = "AuthCookie";
        private const string UserKey = "User";
        private const string AuthFlagKey = "IsAuthenticated";

        // Synchronous, never throws — use this as the authoritative auth flag.
        public static void SetAuthenticated(bool value) =>
            Preferences.Default.Set(AuthFlagKey, value);

        public static bool IsAuthenticated() =>
            Preferences.Default.Get(AuthFlagKey, false);

        public static async Task SaveCookie(string cookie)
        {
            await SecureStorage.SetAsync(CookieKey, cookie);
        }

        public static async Task<string?> GetCookie()
        {
            try { return await SecureStorage.GetAsync(CookieKey); }
            catch { return null; }
        }

        public static void ClearCookie()
        {
            try { SecureStorage.Remove(CookieKey); } catch { }
        }

        public static async Task SaveUser(string user)
        {
            await SecureStorage.SetAsync(UserKey, user);
        }

        public static async Task<string?> GetUser()
        {
            try
            {
                var value = await SecureStorage.GetAsync(UserKey);
                return string.IsNullOrEmpty(value) ? null : value;
            }
            catch { return null; }
        }

        public static void ClearUser()
        {
            try { SecureStorage.Remove(UserKey); } catch { }
        }
    }
}
