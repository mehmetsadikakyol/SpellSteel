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
        const string ExternalKey = "auth_external";

        public string Token    { get; private set; }
        public string Username { get; private set; }
        public string UserId   { get; private set; }   // Paddle checkout customData'ya geçer
        public bool   IsGuest  { get; private set; }
        public bool   IsLoggedIn => !string.IsNullOrEmpty(Token);
        // Oynanan maç sayısı (GetMe/auth-me'den; tutorial oto-tetiği için). Known: veri geldi mi (gelmeden tetikleme yapma).
        public int    GamesPlayed      { get; private set; }
        public bool   GamesPlayedKnown { get; private set; }
        public void   SetGamesPlayed(int n) { GamesPlayed = n; GamesPlayedKnown = true; }
        // Bu oturum Steam ile mi açıldı → Steam microtxn (Buy Gold) için gerekli. Kalıcı (PlayerPrefs).
        public bool   SteamAuthed { get; private set; }
        // Bu oturum harici sağlayıcı (Steam/Google Play) ile mi açıldı → hesabın email'i YOK ("Verify Email" anlamsız). Kalıcı.
        public bool   ExternalAuthed { get; private set; }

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
            // Steam her zaman email'siz; eski Steam oturumları ExternalKey'i taşımasa da doğru kalsın diye SteamAuthed'i de kapsa.
            ExternalAuthed = SteamAuthed || PlayerPrefs.GetInt(ExternalKey, 0) == 1;
        }

        // viaSteam: Steam ile mi (Steam microtxn için gerekli). viaGooglePlay: Google Play ile mi. viaApple: Sign in with Apple ile mi.
        // Üçü de hesapta email OLMADIĞI anlamına gelir → ExternalAuthed. Email/register → hepsi false.
        public void SetLoggedIn(string token, AuthUser user, bool viaSteam = false, bool viaGooglePlay = false, bool viaApple = false)
        {
            Token          = token;
            Username       = user.username;
            UserId         = user.id;
            IsGuest        = false;
            GamesPlayedKnown = false;   // taze login → değer GetMe'den gelecek (eski kullanıcının sayısı sızmasın)
            SteamAuthed    = viaSteam;
            ExternalAuthed = viaSteam || viaGooglePlay || viaApple;
            PlayerPrefs.SetString(TokenKey,    token);
            PlayerPrefs.SetString(UsernameKey, user.username);
            PlayerPrefs.SetString(UserIdKey,   user.id ?? "");
            PlayerPrefs.SetInt(SteamKey, viaSteam ? 1 : 0);
            PlayerPrefs.SetInt(ExternalKey, ExternalAuthed ? 1 : 0);
            PlayerPrefs.Save();
        }

        // Steam bağlandıktan sonra: bu oturumu Steam-yetkili say → gold satın alma gate'i (GoldShop) açılır. Kalıcı yaz.
        public void MarkSteamLinked()
        {
            SteamAuthed    = true;
            ExternalAuthed = true;
            PlayerPrefs.SetInt(SteamKey, 1);
            PlayerPrefs.SetInt(ExternalKey, 1);
            PlayerPrefs.Save();
        }

        // Rename sonrası: yeni JWT + username'i sakla (auth yöntemi/flag'ler değişmez). Yoksa app yeniden açılınca eski isme döner.
        public void UpdateIdentity(string token, string username)
        {
            if (!string.IsNullOrEmpty(token))    { Token = token;       PlayerPrefs.SetString(TokenKey, token); }
            if (!string.IsNullOrEmpty(username)) { Username = username; PlayerPrefs.SetString(UsernameKey, username); }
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
            IsGuest        = true;
            UserId         = "";
            SteamAuthed    = false;
            ExternalAuthed = false;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.DeleteKey(SteamKey);
            PlayerPrefs.DeleteKey(ExternalKey);
            PlayerPrefs.Save();
        }

        public void Logout()
        {
            Token          = "";
            Username       = "";
            IsGuest        = false;
            UserId         = "";
            GamesPlayed      = 0;
            GamesPlayedKnown = false;
            SteamAuthed    = false;
            ExternalAuthed = false;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.DeleteKey(SteamKey);
            PlayerPrefs.DeleteKey(ExternalKey);
            PlayerPrefs.Save();
        }
    }
}
