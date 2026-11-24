using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.Tutorial
{
    // Tutorial overlay'ini sürer: karartma + spotlight (öğretilen elemanın etrafını 4 panelle çerçeveler → sadece o eleman
    // tıklanabilir, OYUN ELEMANLARINA DOKUNULMAZ) + diyalog kutusu (konuşmacı + metin + Devam) + opsiyonel seslendirme + Atla.
    // Prefab'ı/UI'ı kullanıcı kurar; bu script alanları Inspector'dan bağlanıp sürülür.
    public class TutorialOverlayView : MonoBehaviour
    {
        [Header("Root")]
        public CanvasGroup root;                 // tüm overlay'i aç/kapa (alpha + blocksRaycasts)

        [Header("Spotlight mask (4 karartma paneli — hepsi raycast target ON)")]
        public RectTransform maskTop;
        public RectTransform maskBottom;
        public RectTransform maskLeft;
        public RectTransform maskRight;
        public float spotlightPadding = 10f;     // deliğin etrafına pay

        [Header("Dialogue")]
        public GameObject      dialoguePanel;
        public TextMeshProUGUI speakerText;
        public TextMeshProUGUI bodyText;
        public Button          nextButton;        // "Devam" — Tap adımlarında görünür
        public Button          skipButton;        // tutorial'ı atla

        [Header("Voice")]
        public AudioSource voiceSource;

        public event Action OnSkip;

        Action _onNext;

        void Awake()
        {
            // YALNIZ 4 maske + butonlar raycast alsın; diğer tüm overlay grafiklerinin (root/arka plan/dialog paneli) raycastTarget'ını
            // KAPAT → spotlight deliği ve freeInteraction board gerçekten tıklanabilir, overlay blocksRaycasts=true KALIR → Skip butonu
            // HER adımda çalışır (freeInteraction'da da). Böylece ayrıca blocksRaycasts toggle'ına gerek kalmaz.
            if (root != null)
                foreach (var g in root.GetComponentsInChildren<Graphic>(true))
                {
                    var t = g.transform;
                    bool keep = t == maskTop || t == maskBottom || t == maskLeft || t == maskRight
                             || (nextButton != null && t.IsChildOf(nextButton.transform))
                             || (skipButton != null && t.IsChildOf(skipButton.transform));
                    if (!keep) g.raycastTarget = false;
                }
            if (nextButton) nextButton.onClick.AddListener(() => { var cb = _onNext; _onNext = null; cb?.Invoke(); });
            if (skipButton) skipButton.onClick.AddListener(() => OnSkip?.Invoke());
            SetVisible(false);
            // Normal oyunda (tutorial DEĞİL) overlay'i TAMAMEN kapat → 0 render/batch maliyeti. Awake kurulumu bitti; tutorial modda açık kalır.
            if (!ForgeOfMagic.Core.GameManager.TutorialMode && root != null) root.gameObject.SetActive(false);
        }

        public void SetVisible(bool on)
        {
            if (root == null) return;
            root.alpha          = on ? 1f : 0f;
            root.blocksRaycasts = on;
            root.interactable   = on;
        }

        // Diyalog göster. tapToContinue=true ise "Devam" butonu görünür ve basınca onNext çağrılır;
        // false ise (Action adımı) buton gizli — ilerleme oyuncunun aksiyonuyla olur (Director yönetir).
        public void ShowDialogue(string speaker, string body, AudioClip voice, bool tapToContinue, Action onNext)
        {
            if (dialoguePanel) dialoguePanel.SetActive(true);
            if (speakerText) speakerText.text = ForgeOfMagic.Core.Loc.T(speaker ?? "");
            if (bodyText)    bodyText.text    = ForgeOfMagic.Core.Loc.T(body ?? "");
            if (nextButton)  nextButton.gameObject.SetActive(tapToContinue);
            _onNext = onNext;

            if (voiceSource)
            {
                voiceSource.Stop();
                if (voice != null) { voiceSource.clip = voice; voiceSource.Play(); }
            }
        }

        public void HideDialogue()
        {
            if (dialoguePanel) dialoguePanel.SetActive(false);
        }

        // Spotlight: hedefin etrafını çerçevele (delik bırak). target null → tam karartma (delik yok).
        public void SetSpotlight(RectTransform target)
        {
            if (maskTop == null || maskBottom == null || maskLeft == null || maskRight == null) return;
            if (root == null) { return; }
            var rootRect = (RectTransform)root.transform;
            float rw = rootRect.rect.width, rh = rootRect.rect.height;

            // Varsayılan: delik yok (merkez, sıfır boyut) → top+bottom tüm ekranı kaplar = tam karartma.
            float cx = 0f, cy = 0f, hw = 0f, hh = 0f;

            if (target != null && TryGetLocalRect(target, rootRect, out var center, out var size))
            {
                cx = center.x; cy = center.y;
                hw = size.x + spotlightPadding * 2f;
                hh = size.y + spotlightPadding * 2f;
            }

            float halfW = rw / 2f, halfH = rh / 2f;
            float holeL = cx - hw / 2f, holeR = cx + hw / 2f;
            float holeB = cy - hh / 2f, holeT = cy + hh / 2f;

            // Top: deliğin üstü → ekran üstü (tam genişlik)
            Place(maskTop,    new Vector2(0f, (holeT + halfH) / 2f),    new Vector2(rw, Mathf.Max(0f, halfH - holeT)));
            // Bottom: ekran altı → deliğin altı (tam genişlik)
            Place(maskBottom, new Vector2(0f, (-halfH + holeB) / 2f),   new Vector2(rw, Mathf.Max(0f, holeB + halfH)));
            // Left: deliğin solu (yalnız delik yüksekliğinde)
            Place(maskLeft,   new Vector2((-halfW + holeL) / 2f, cy),   new Vector2(Mathf.Max(0f, holeL + halfW), hh));
            // Right: deliğin sağı (yalnız delik yüksekliğinde)
            Place(maskRight,  new Vector2((holeR + halfW) / 2f, cy),    new Vector2(Mathf.Max(0f, halfW - holeR), hh));
        }

        public void ClearSpotlight() => SetSpotlight(null);

        // Maskeleri aç/kapa. false → board tamamen serbest (freeInteraction adımı): maskeler gizlenir, karartma+block kalkar;
        // sadece diyalog kutusu görünür/etkileşimli kalır. true → normal spotlight gating'e dön.
        public void SetBlocking(bool on)
        {
            if (maskTop)    maskTop.gameObject.SetActive(on);
            if (maskBottom) maskBottom.gameObject.SetActive(on);
            if (maskLeft)   maskLeft.gameObject.SetActive(on);
            if (maskRight)  maskRight.gameObject.SetActive(on);
            // NOT: root.blocksRaycasts'e DOKUNULMAZ (hep true, SetVisible'dan) → Skip butonu her adımda tıklanabilir kalır.
            // freeInteraction'da board zaten tıklanır çünkü maskeler kapalı + overlay grafikleri raycastTarget=false (bkz Awake).
        }

        static void Place(RectTransform panel, Vector2 anchoredPos, Vector2 size)
        {
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot     = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = anchoredPos;
            panel.sizeDelta        = size;
        }

        // target'ın root-local (merkez orijinli) merkez+boyutunu hesapla.
        static bool TryGetLocalRect(RectTransform target, RectTransform root, out Vector2 center, out Vector2 size)
        {
            center = Vector2.zero; size = Vector2.zero;
            var cam = GetCanvasCamera(root);
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);   // 0=BL,1=TL,2=TR,3=BR
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, cam, out var lp)) return false;
                min = Vector2.Min(min, lp);
                max = Vector2.Max(max, lp);
            }
            center = (min + max) * 0.5f;
            size   = max - min;
            return true;
        }

        static Camera GetCanvasCamera(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            // Overlay canvas → kamera null; Screen Space - Camera / World → worldCamera.
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }
    }
}
