using UnityEngine;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Core
{
    // Oturum bilgisini tüm sahneler boyunca tutar
    public class PlayerSession : MonoBehaviour
    {
        public static PlayerSession Instance { get; private set; }

        const string TokenKey    = "auth_token";
        const string UsernameKey = "auth_username";
        const string UserIdKey   = "auth_userid";
        const string SteamKey    = "auth_steam";

        public string Token    { get; private set; }
        public string Username { get; private set; }
        public string UserId   { get; private set; }   // Paddle checkout customData'ya geçer
        public bool   IsGuest  { get; private set; }
        public bool   IsLoggedIn => !string.IsNullOrEmpty(Token);
        // Bu oturum Steam ile mi açıldı → Steam microtxn (Buy Gold) için gerekli. Kalıcı (PlayerPrefs).
        public bool   SteamAuthed { get; private set; }

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadFromPrefs();
        }

        void LoadFromPrefs()
        {
            Token       = PlayerPrefs.GetString(TokenKey,    "");
            Username    = PlayerPrefs.GetString(UsernameKey, "");
            UserId      = PlayerPrefs.GetString(UserIdKey,   "");
            SteamAuthed = PlayerPrefs.GetInt(SteamKey, 0) == 1;
        }

        // viaSteam: giriş Steam ile mi yapıldı (Steam microtxn için gerekli). Email/register → false.
        public void SetLoggedIn(string token, AuthUser user, bool viaSteam = false)
        {
            Token       = token;
            Username    = user.username;
            UserId      = user.id;
            IsGuest     = false;
            SteamAuthed = viaSteam;
            PlayerPrefs.SetString(TokenKey,    token);
            PlayerPrefs.SetString(UsernameKey, user.username);
            PlayerPrefs.SetString(UserIdKey,   user.id ?? "");
            PlayerPrefs.SetInt(SteamKey, viaSteam ? 1 : 0);
            PlayerPrefs.Save();
        }

        // GetMe yanıtından userId backfill — bu alan eklenmeden önce login olmuş eski oturumlar için.
        public void SetUserId(string id)
        {
            if (string.IsNullOrEmpty(id) || id == UserId) return;
            UserId = id;
            PlayerPrefs.SetString(UserIdKey, id);
            PlayerPrefs.Save();
        }

        public void SetGuest()
        {
            Token       = "";
            Username    = "Guest";
            IsGuest     = true;
            UserId      = "";
            SteamAuthed = false;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.DeleteKey(SteamKey);
            PlayerPrefs.Save();
        }

        public void Logout()
        {
            Token       = "";
            Username    = "";
            IsGuest     = false;
            UserId      = "";
            SteamAuthed = false;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.DeleteKey(SteamKey);
            PlayerPrefs.Save();
        }
    }
}
