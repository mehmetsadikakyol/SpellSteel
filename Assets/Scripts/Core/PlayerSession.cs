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

        public string Token    { get; private set; }
        public string Username { get; private set; }
        public bool   IsGuest  { get; private set; }
        public bool   IsLoggedIn => !string.IsNullOrEmpty(Token);

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadFromPrefs();
        }

        void LoadFromPrefs()
        {
            Token    = PlayerPrefs.GetString(TokenKey,    "");
            Username = PlayerPrefs.GetString(UsernameKey, "");
        }

        public void SetLoggedIn(string token, AuthUser user)
        {
            Token    = token;
            Username = user.username;
            IsGuest  = false;
            PlayerPrefs.SetString(TokenKey,    token);
            PlayerPrefs.SetString(UsernameKey, user.username);
            PlayerPrefs.Save();
        }

        public void SetGuest()
        {
            Token    = "";
            Username = "Guest";
            IsGuest  = true;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.Save();
        }

        public void Logout()
        {
            Token    = "";
            Username = "";
            IsGuest  = false;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.Save();
        }
    }
}
