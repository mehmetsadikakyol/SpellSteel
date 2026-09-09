using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // "Link Steam" — e-posta ile açılmış bir hesaba Steam kimliğini bağlar (o hesap Steam'de IAP yapabilsin diye).
    // Steam login IAP için steam_id ŞART (Google/Apple'da değil). "email → steam yeni hesap → progress kaybı" sorununu çözer.
    //
    // Görünürlük (GetMe otoriter): SADECE Steam platformunda + hesabın Steam'i bağlı DEĞİLSE + guest değilse buton görünür.
    // Tek buton: basınca Steam ticket → /auth/link-steam → success/fail. steamId throwaway hesaptaysa server RECLAIM eder.
    //
    // Kurulum: Settings/hesap paneline ekle; SettingsPanelView.OnEnable → RefreshTrigger() çağırmalı (LinkEmail gibi).
    public class LinkSteamPanelView : MonoBehaviour
    {
        [Header("UI")]
        public Button          linkButton;   // "Link Steam"
        public TextMeshProUGUI statusText;    // sonuç mesajı (opsiyonel)

        bool _busy;
        string Token => PlayerSession.Instance?.Token;
        static bool SteamAvailable => SteamAuthManager.Instance != null && SteamAuthManager.Instance.IsAvailable;

        // SettingsPanelView.OnEnable çağırır. Görünürlüğü Steam platformu + GetMe.steamLinked'e göre kurar.
        public void RefreshTrigger()
        {
            if (linkButton) { linkButton.onClick.RemoveListener(OnLinkClicked); linkButton.onClick.AddListener(OnLinkClicked); }
            SetStatus("");
            var token = Token;
            // Steam platformunda değil (mobil/web) veya guest → hiç gösterme.
            if (!SteamAvailable || string.IsNullOrEmpty(token)) { Show(false); return; }

            ApiClient.Instance?.GetMe(token,
                resp => Show(resp != null && !resp.steamLinked),   // zaten Steam bağlıysa gizle
                _    => Show(true));                                 // GetMe hatası → göster (güvenli; basınca server yine doğrular)
        }

        void OnLinkClicked()
        {
            if (_busy) return;
            if (!SteamAvailable) { SetStatus(Loc.T("Steam is not available in this build.")); return; }
            _busy = true;
            if (linkButton) linkButton.interactable = false;
            SetStatus(Loc.T("Linking..."));

            SteamAuthManager.Instance.LinkToCurrentAccount(
                onSuccess: () =>
                {
                    _busy = false;
                    PlayerSession.Instance?.MarkSteamLinked();   // bu oturum artık Steam-yetkili → gold satın alma açılır
                    SetStatus(Loc.T("Steam linked!"));
                    Show(false);
                },
                onError: err =>
                {
                    _busy = false;
                    if (linkButton) linkButton.interactable = true;
                    SetStatus(Loc.T(err));   // server mesajı (İngilizce) → Loc.T lokalize dener, yoksa aynen gösterir
                });
        }

        void Show(bool v)        { if (linkButton) linkButton.gameObject.SetActive(v); }
        void SetStatus(string m) { if (statusText) statusText.text = m; }
    }
}
