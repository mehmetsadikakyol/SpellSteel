using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;

namespace ForgeOfMagic.Core
{
    // EN-AZ-MANUEL lokalizasyon. Sahne yüklenince + dil değişince TÜM TMP metinlerini gezip orijinal İngilizce'yi
    // ANAHTAR alarak çeviri tablosundan değiştirir → per-component wiring YOK. Dinamik kod metinleri için Loc.T("...").
    //
    // Çeviri kaynağı: Resources/loc/<locale>.json → { "entries": [ { "key": "Play", "value": "Oyna" }, ... ] }.
    //   • "en" = kaynak dil, dosya YOK (key = value). Yeni dil = yeni json dosyası (kod değişmez).
    //   • Tabloda OLMAYAN metin İngilizce kalır (faction adları Human/Chaos… + rush/lifesteal + sayılar tabloya konmaz).
    //
    // RuntimeInitializeOnLoadMethod ile sahne öncesi otomatik oluşur — hiçbir sahneye elle eklenmez.
    public class LocalizationManager : MonoBehaviour
    {
        public static LocalizationManager Instance { get; private set; }

        [System.Serializable] class LocPair { public string key; public string value; }
        [System.Serializable] class LocFile { public LocPair[] entries; }
        class Tracked { public string key; public string applied; }

        string _locale = "en";
        readonly Dictionary<string, string>    _table = new();   // İngilizce → çeviri (mevcut locale)
        readonly Dictionary<TMP_Text, Tracked> _tmps  = new();   // her TMP'nin orijinal anahtarı + son uygulanan değer

        public string Locale => _locale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("LocalizationManager");
            go.AddComponent<LocalizationManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _locale = PlayerPrefs.GetString("locale", "en");
            LoadTable(_locale);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy() { if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded; }
        void OnSceneLoaded(Scene s, LoadSceneMode m) => LocalizeAll();
        void Start() => LocalizeAll();   // ilk (zaten yüklü) sahne için

        public void SetLocale(string locale)
        {
            if (string.IsNullOrEmpty(locale) || locale == _locale) return;
            _locale = locale;
            PlayerPrefs.SetString("locale", locale);
            PlayerPrefs.Save();
            LoadTable(locale);
            LocalizeAll();
        }

        void LoadTable(string locale)
        {
            _table.Clear();
            if (locale == "en") return;   // kaynak dil — tablo yok
            var ta = Resources.Load<TextAsset>($"loc/{locale}");
            if (ta == null) { Debug.LogWarning($"[Loc] Resources/loc/{locale}.json bulunamadı"); return; }
            var f = JsonUtility.FromJson<LocFile>(ta.text);
            if (f?.entries != null)
                foreach (var e in f.entries)
                    if (!string.IsNullOrEmpty(e?.key)) _table[e.key] = e.value;
        }

        // İngilizce metni mevcut locale'e çevir (tabloda yoksa İngilizce kalır).
        public string Translate(string english)
        {
            if (string.IsNullOrEmpty(english) || _locale == "en") return english;
            // Trailing newline/space'i yut (designer metinleri + dinamik) → anahtar eşleşsin. Bulunmazsa İngilizce kalır.
            return _table.TryGetValue(english.Trim(), out var v) && !string.IsNullOrEmpty(v) ? v : english;
        }

        // Tüm aktif+inaktif TMP'leri gez: orijinal İngilizce'yi anahtar alıp çevir. Kod dışarıdan değiştirdiyse yeniden-anahtarla
        // (böylece dinamik Loc.T metnini EZMEZ). Tabloda olmayan (sayı/faction/kart) metin değişmez.
        public void LocalizeAll()
        {
            var all = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var tmp in all)
            {
                if (tmp == null) continue;
                if (!_tmps.TryGetValue(tmp, out var t))
                    _tmps[tmp] = t = new Tracked { key = tmp.text, applied = tmp.text };
                else if (tmp.text != t.applied)   // metin bizim uyguladığımız değilse → kod değiştirdi, yeni anahtar
                    t.key = tmp.text;

                // Anahtarı TRIM'leyerek ara (designer metinlerinde trailing newline/space var: "Decks\n" gibi → "Decks"
                // ile eşleşmezdi). Çeviri BULUNURSA uygula; yoksa metne DOKUNMA (İngilizce/kart adı/sayı olduğu gibi kalsın).
                // Hedef: çeviri BULUNURSA onu, YOKSA (İngilizce'ye dönüş VEYA tabloda yok) orijinal İngilizce ANAHTARINI.
                // BUG FIX: eski kod İngilizce'de/çeviri yokken metne DOKUNMUYORDU → başka dilden İngilizce'ye dönünce
                // metin çevrilmiş halde kalıyordu. Artık t.key'e geri döner. Sayı/kart/faction'da t.key zaten mevcut
                // metne eşit (üstteki re-key) → tmp.text != target false → yazılmaz, görünür değişiklik olmaz (güvenli).
                string target = (_locale != "en" && _table.TryGetValue(t.key.Trim(), out var v) && !string.IsNullOrEmpty(v))
                    ? v : t.key;
                if (tmp.text != target) tmp.text = target;
                t.applied = target;
            }
        }
    }

    // Dinamik kod metinleri için kısayol: label.text = Loc.T("Finding opponent...")
    public static class Loc
    {
        public static string T(string english) =>
            LocalizationManager.Instance != null ? LocalizationManager.Instance.Translate(english) : english;
    }
}
