using System.Collections.Generic;
using UnityEngine;
using TMPro;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.MainMenu
{
    // Settings'e ekle: bir TMP_Dropdown'a bu bileşeni koy (ya da dropdown'u `dropdown`'a bağla) → dil seçimi.
    // Seçim PlayerPrefs'e yazılır; değişince tüm menü metni anında yeniden lokalize olur (LocalizationManager).
    // Yeni dil eklemek: Languages dizisine satır + Resources/loc/<code>.json dosyası. Kod başka değişmez.
    public class LanguageDropdown : MonoBehaviour
    {
        public TMP_Dropdown dropdown;

        // (görünen ad, locale kodu). Sıra = dropdown sırası. Her dil KENDİ adıyla (endonym) listelenir
        // ki kullanıcı mevcut arayüz dili ne olursa olsun kendi dilini tanısın.
        // Yeni dil eklemek: buraya satır + Resources/loc/<code>.json. Kod başka değişmez.
        static readonly (string label, string code)[] Languages =
        {
            ("English",              "en"),
            ("Türkçe",               "tr"),
            ("Deutsch",              "de"),
            ("Français",             "fr"),
            ("Italiano",             "it"),
            ("Español",              "es"),
            ("Español (Latam)",      "es-419"),
            ("Português",            "pt"),
            ("Português (Brasil)",   "pt-br"),
            ("Русский",              "ru"),
            ("Dansk",                "da"),
            ("Norsk",                "no"),
            ("Svenska",              "sv"),
            ("Suomi",                "fi"),
            ("Bahasa Indonesia",     "id"),
            ("简体中文",              "zh-hans"),
            ("繁體中文",              "zh-hant"),
            ("日本語",                "ja"),
            ("한국어",                "ko"),
        };

        void Awake()
        {
            if (dropdown == null) dropdown = GetComponent<TMP_Dropdown>();
            if (dropdown == null) { Debug.LogWarning("[LanguageDropdown] TMP_Dropdown yok"); return; }

            dropdown.ClearOptions();
            var opts = new List<string>();
            foreach (var l in Languages) opts.Add(l.label);
            dropdown.AddOptions(opts);

            string cur = LocalizationManager.Instance != null ? LocalizationManager.Instance.Locale : "en";
            int idx = System.Array.FindIndex(Languages, l => l.code == cur);
            dropdown.SetValueWithoutNotify(idx >= 0 ? idx : 0);

            dropdown.onValueChanged.AddListener(OnChanged);
        }

        void OnChanged(int i)
        {
            if (i < 0 || i >= Languages.Length) return;
            LocalizationManager.Instance?.SetLocale(Languages[i].code);
        }
    }
}
