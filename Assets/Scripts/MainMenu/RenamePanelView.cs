using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Kullanıcı adı değiştirme popup'ı. ProfilePanelView.renameButton → Open(renameCount, gold, onDone).
    // İlk 3 rename ücretsiz, sonrası 100 gold (server otoriter; burada sadece bilgi/ön-validasyon gösterilir).
    public class RenamePanelView : MonoBehaviour
    {
        [Header("Panel")]
        public GameObject panel;

        [Header("Girdi")]
        public TMP_InputField input;
        public Button         confirmButton;
        public Button         cancelButton;

        [Header("Bilgi / durum")]
        public GameObject      costGroup;      // gold ikon + tutar — ücretli durumda göster
        public TextMeshProUGUI costText;       // "100"
        public TextMeshProUGUI infoText;       // "2 free renames left" / "Costs 100 gold"
        public TextMeshProUGUI errorText;      // hata mesajı (kırmızı)
        public GameObject      busyIndicator;  // opsiyonel — istek sürerken

        const int FREE_RENAMES = 3;
        const int RENAME_COST  = 100;
        static readonly Regex NameRe = new Regex("^[a-zA-Z0-9_]{3,32}$");

        Action<RenameResponse> _onDone;
        bool _busy;
        string Token => PlayerSession.Instance?.Token;

        void Awake()
        {
            if (confirmButton) confirmButton.onClick.AddListener(Confirm);
            if (cancelButton)  cancelButton.onClick.AddListener(Close);
            if (panel) panel.SetActive(false);
        }

        public void Open(int renameCount, int gold, Action<RenameResponse> onDone)
        {
            _onDone = onDone;
            _busy   = false;
            int freeLeft = Mathf.Max(0, FREE_RENAMES - renameCount);
            bool paid = freeLeft == 0;

            if (costGroup) costGroup.SetActive(paid);
            if (costText)  costText.text = RENAME_COST.ToString();
            if (infoText)  infoText.text = paid
                ? Loc.T("Costs 100 gold")
                : Loc.T("{0} free renames left").Replace("{0}", freeLeft.ToString());
            if (errorText) errorText.text = "";
            if (input)     input.text = "";
            if (busyIndicator) busyIndicator.SetActive(false);
            if (panel) panel.SetActive(true);
            if (input) input.Select();
        }

        public void Close()
        {
            if (panel) panel.SetActive(false);
        }

        void Confirm()
        {
            if (_busy) return;
            string name = (input ? input.text : "").Trim();
            if (!NameRe.IsMatch(name))
            {
                if (errorText) errorText.text = Loc.T("Invalid username. Use 3–32 characters — letters, numbers, or underscore only.");
                return;
            }
            var token = Token;
            if (string.IsNullOrEmpty(token)) return;

            _busy = true;
            if (busyIndicator) busyIndicator.SetActive(true);
            if (errorText) errorText.text = "";

            ApiClient.Instance?.Rename(token, name,
                r =>
                {
                    _busy = false;
                    if (busyIndicator) busyIndicator.SetActive(false);
                    PlayerSession.Instance?.UpdateIdentity(r.token, r.username);   // yeni JWT + username kalıcı
                    _onDone?.Invoke(r);
                    Close();
                },
                err =>
                {
                    _busy = false;
                    if (busyIndicator) busyIndicator.SetActive(false);
                    if (errorText) errorText.text = Loc.T(err);   // server mesajı İngilizce → Loc.T lokalize dener, yoksa aynen gösterir
                });
        }
    }
}
