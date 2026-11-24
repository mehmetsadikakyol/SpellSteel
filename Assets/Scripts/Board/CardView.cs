using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class CardView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public TextMeshProUGUI manaCostText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public Image           cardFrame;
        public Button          cardButton;
        public GameObject      minionFrameShadow;

        [Header("Card Frame")]
        public Sprite minionFrameSprite;
        public Sprite spellFrameSprite;

        [Header("Sacrifice badge (opsiyonel)")]
        [Tooltip("Kartın köşesindeki sacrifice-değeri göstergesi. Sprite'ı sacrificeSprites'tan seçilir.")]
        public Image    sacrificeBadge;
        [Tooltip("index = sacrifice değeri (0,1,2,3,4). Eksik/aralık dışıysa badge gizlenir.")]
        public Sprite[] sacrificeSprites;

        [Header("Rarity Crystal")]
        public Image  rarityGem;
        public Sprite commonGem;
        public Sprite rareGem;
        public Sprite epicGem;
        public Sprite legendaryGem;
        public Sprite mythicGem;

        [Header("Rarity Gem Glow (opsiyonel — additive)")]
        public Image  rarityGemGlow;   // gem'in ARKASINA additive-blend glow; Image'e additive material ata
        public Sprite commonGemGlow;
        public Sprite rareGemGlow;
        public Sprite epicGemGlow;
        public Sprite legendaryGemGlow;
        public Sprite mythicGemGlow;

        static readonly Color ColDefault = Color.white;
        static readonly Color ColBuffed  = new Color(0f, 208f / 255f, 1f);  // #00D0FF
        static readonly Color ColReduced = new Color(1f, 0.6f, 0.68f);  // pudra pembe

        static Color StatColor(int current, int baseVal)
        {
            if (current > baseVal) return ColBuffed;
            if (current < baseVal) return ColReduced;
            return ColDefault;
        }

        static void ApplyStat(TextMeshProUGUI tmp, int current, int baseVal)
        {
            if (tmp == null) return;
            tmp.text  = current.ToString();
            tmp.color = StatColor(current, baseVal);
        }

        static CardView _currentSelected;

        CardData             _card;
        int                  _handIndex;
        public int           HandIndex          => _handIndex;
        public bool          IsCurrentlySelected => _currentSelected == this;
        public int           CardManaCost        => _card?.mana_cost ?? 999;
        int                  _originalSiblingIndex;
        RectTransform        _rt;
        SaberSimpleController _saberSimple;

        void Awake()
        {
            _rt          = GetComponent<RectTransform>();
            _saberSimple = GetComponent<SaberSimpleController>();
            if (_rt) _rt.pivot = new Vector2(0.5f, 0f);
        }

        public void Setup(CardData card, int handIndex)
        {
            _card      = card;
            _handIndex = handIndex;

            if (nameText)
            {
                nameText.enableAutoSizing = true;
                nameText.fontSizeMin      = 9;
                nameText.fontSizeMax      = 16;
                nameText.text             = Loc.T(card.name);
            }
            if (descText)     descText.text     = Loc.T(card.description ?? "");
            ApplyStat(manaCostText, card.mana_cost, card.base_mana_cost);

            if (attackText) attackText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (healthText) healthText.gameObject.SetActive(card.CardType == CardType.Minion);
            ApplyStat(attackText, card.attack, card.base_attack);
            ApplyStat(healthText, card.health, card.base_health);

            if (artImage != null && !string.IsNullOrEmpty(card.image_url))
                ImageLoader.Instance?.LoadImage(DeviceProfile.CardArtUrl(card.image_url, card.thumb_image_url), artImage);

            ApplyCardFrame(card.CardType);
            ApplyRarityGem(card.Rarity);
            ApplySacrifice(card.sacrifice);

            _originalSiblingIndex = transform.GetSiblingIndex();
            AnimateScale(new Vector3(baseScale, baseScale, 1f));
            cardButton?.onClick.AddListener(OnClicked);
        }

        void ApplyCardFrame(CardType cardType)
        {
            if (cardFrame == null) return;
            var sprite = cardType == CardType.Spell ? spellFrameSprite : minionFrameSprite;
            if (sprite != null) cardFrame.sprite = sprite;
        }

        // Sacrifice badge: değere (0-4) göre sprite. Sprite yoksa/aralık dışıysa badge gizlenir.
        void ApplySacrifice(int value)
        {
            if (sacrificeBadge == null) return;
            if (sacrificeSprites != null && value >= 0 && value < sacrificeSprites.Length && sacrificeSprites[value] != null)
            {
                sacrificeBadge.sprite  = sacrificeSprites[value];
                sacrificeBadge.enabled = true;
            }
            else sacrificeBadge.enabled = false;
        }

        void ApplyRarityGem(Rarity rarity)
        {
            if (rarityGem == null) return;
            var sprite = rarity switch
            {
                Rarity.Rare      => rareGem,
                Rarity.Epic      => epicGem,
                Rarity.Legendary => legendaryGem,
                Rarity.Mythic    => mythicGem,
                _                => commonGem,
            };
            if (sprite != null) rarityGem.sprite = sprite;

            // Glow katmanı (opsiyonel): rarity'nin glow sprite'ı varsa additive blend (material Inspector'da)
            // ile gem'in ARKASINDA göster; yoksa glow'u gizle. Gem sprite'ı zaten üstte.
            if (rarityGemGlow != null)
            {
                var glow = rarity switch
                {
                    Rarity.Rare      => rareGemGlow,
                    Rarity.Epic      => epicGemGlow,
                    Rarity.Legendary => legendaryGemGlow,
                    Rarity.Mythic    => mythicGemGlow,
                    _                => commonGemGlow,
                };
                rarityGemGlow.sprite  = glow;
                rarityGemGlow.enabled = glow != null;
            }
        }

        public static void ClearCurrentSelected(bool animateScaleDown = true)
        {
            if (_currentSelected == null) return;
            // animateScaleDown=false: kartı yere oynarken küçültme animasyonu OYNATMA — kart
            // selected ölçeğinde (1.8) kalsın, PlayMinionCardAnimation onu gizleyip aynı pozisyon/
            // ölçekteki uçan kartla değiştirsin (deselect "geri zıplama" hissi olmasın).
            if (animateScaleDown) _currentSelected.DeselectVisual();   // scale-down + pozisyonu geri al
            _currentSelected._saberSimple?.SetActive(false);
            _currentSelected = null;
        }

        // Esc kısayolu / dış deselect: seçili kartı TAM deselect eder (visual + GameManager state). Deselect olduysa true.
        public static bool DeselectCurrent()
        {
            if (_currentSelected == null) return false;
            _currentSelected.Deselect();   // ClearHandSelection + DeselectVisual + saber off + UpdateGlows
            return true;
        }

        public static Sprite GetCurrentSelectedArtSprite() => _currentSelected?.artImage?.sprite;

        public static Vector3 GetCurrentSelectedWorldCenter()
        {
            if (_currentSelected == null) return Vector3.zero;
            var rt = _currentSelected.GetComponent<RectTransform>();
            if (rt == null) return _currentSelected.transform.position;
            // pivot (0.5,0) → merkez local'de (0, height/2, 0)
            return rt.TransformPoint(new Vector3(0f, rt.rect.height / 2f, 0f));
        }

        void OnClicked()
        {
            if (BoardController.Instance != null && BoardController.Instance.IsInputLocked) return;
            var gm = GameManager.Instance;
            if (gm == null) return;

            CancelHover();   // hover yukarı-kaymasını iptal et → seçim gerçek yuva pozisyonunu yakalasın

            if (_currentSelected == this)
            {
                Deselect();
                return;
            }

            if (_currentSelected != null && _currentSelected != this)
                _currentSelected.Deselect();

            gm.SelectHandCard(_handIndex);

            // SelectHandCard sessizce fail edebilir (mana yetersiz vb.)
            if (!gm.IsHandCardSelected(_handIndex))
            {
                // Debug.Log($"[CardView] Card {_handIndex} cannot be played (mana/board full?)");
                return;
            }

            // Üste çık
            _originalSiblingIndex = transform.GetSiblingIndex();
            transform.SetAsLastSibling();

            var bc = BoardController.Instance;
            if (bc?.audioSource != null && bc.cardSelectClip != null)
                bc.audioSource.PlayOneShot(bc.cardSelectClip);

            // Scale-up + aynı anda sabit X'e kay + Y offset (board'u kapatmasın). Deselect'te orijinaline döner.
            if (!_posStored) { _origAnchoredPos = _rt.anchoredPosition; _posStored = true; }
            AnimateScalePos(new Vector3(selectedScale, selectedScale, 1f), new Vector2(selectedX, _origAnchoredPos.y + selectedY));
            _currentSelected = this;
            minionFrameShadow?.SetActive(false);

            if ((_card.CardType == CardType.Minion || _card.CardType == CardType.Spell) && _saberSimple != null)
            {
                _saberSimple.ApplyMinionSelectedPreset();
                _saberSimple.SetActive(true);
            }
        }

        void SetAlpha(float a)
        {
            foreach (var img in GetComponentsInChildren<Image>(true))
            {
                var c = img.color;
                img.color = new Color(c.r, c.g, c.b, a);
            }
        }

        public void Deselect()
        {
            GameManager.Instance?.ClearHandSelection();
            // sibling'i BURADA restore ETME — kart yerine yerleşene kadar üstte kalsın; DeselectVisual animasyon bitince restore eder.
            var bc = BoardController.Instance;
            if (bc?.audioSource != null && bc.cardSelectClip != null)
                bc.audioSource.PlayOneShot(bc.cardSelectClip);
            DeselectVisual();   // scale-down + pozisyonu geri al (sağa kayıp yerine gelir)
            _saberSimple?.SetActive(false);
            minionFrameShadow?.SetActive(true);
            if (_currentSelected == this) _currentSelected = null;
            BoardController.Instance?.UpdateGlows();
        }

        // Kart sabit-tasarım prefab (160×240) — büyütmek için TÜM kartı orantılı scale ederiz (sizeDelta değil, children
        // stretch etmez). baseScale = dinlenme ölçeği; hover/select/deselect buna göre döner (1'e değil). HandLayoutController set eder.
        public float baseScale = 1f;

        public void SetScaleImmediate(float s)
        {
            baseScale      = s;
            _transitioning = false;
            StopAllCoroutines();
            if (_rt != null) _rt.localScale = new Vector3(s, s, 1f);
        }

        void AnimateScale(Vector3 target)
        {
            _transitioning = false;   // scale-only reset (Setup) → transition bayrağını temizle (stuck-true olmasın)
            StopAllCoroutines();
            StartCoroutine(ScaleRoutine(target));
        }

        System.Collections.IEnumerator ScaleRoutine(Vector3 target)
        {
            Vector3 from    = _rt.localScale;
            float   elapsed = 0f;
            float   duration = 0.35f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t  = Mathf.Clamp01(elapsed / duration);
                // Ease out cubic: hızlı başla, yumuşak bitir
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                _rt.localScale = Vector3.LerpUnclamped(from, target, ease);
                yield return null;
            }

            _rt.localScale = target;
        }

        // ── Seçilince kayma (scale-up + pozisyon birlikte animasyon) ──
        [Header("Seçilince pozisyon (board'u kapatmasın)")]
        public float selectedX = -450f;   // seçili kart bu SABİT X'e gider (tüm kartlar aynı). Inspector'dan tune et.
        public float selectedY = 0f;      // orijinal Y'ye OFFSET (0 = mevcut Y'de kal; +yukarı / −aşağı ince ayar). Inspector'dan tune et.
        public float selectDuration = 0.35f;   // select/deselect (scale + pozisyon) animasyon süresi (s). Büyüt = yavaşlar.
        public float selectedScale  = 2.4f;     // seçili kart ölçeği. Inspector'dan tune et.
        Vector2 _origAnchoredPos;
        bool    _posStored;
        bool    _transitioning;   // select/deselect pozisyon animasyonu sürüyor → bu sürede hover ETME (anchoredPosition çakışması)

        void DeselectVisual()   // scale-down + orijinal pozisyona dön; ANİMASYON BİTİNCE sibling'i restore et (yerleşene kadar ÜSTTE kalır)
        {
            int restoreIdx = _originalSiblingIndex;
            AnimateScalePos(new Vector3(baseScale, baseScale, 1f), _posStored ? _origAnchoredPos : _rt.anchoredPosition,
                            () => transform.SetSiblingIndex(restoreIdx));
        }

        void AnimateScalePos(Vector3 targetScale, Vector2 targetPos, System.Action onComplete = null)
        {
            _transitioning = true;   // hover poll bu kartı animasyon bitene kadar atlar (pozisyon çakışması yok)
            StopAllCoroutines();
            StartCoroutine(ScalePosRoutine(targetScale, targetPos, onComplete));
        }

        System.Collections.IEnumerator ScalePosRoutine(Vector3 targetScale, Vector2 targetPos, System.Action onComplete)
        {
            Vector3 fromScale = _rt.localScale;
            Vector2 fromPos   = _rt.anchoredPosition;
            float elapsed = 0f, duration = Mathf.Max(0.01f, selectDuration);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                _rt.localScale       = Vector3.LerpUnclamped(fromScale, targetScale, ease);
                _rt.anchoredPosition = Vector2.LerpUnclamped(fromPos, targetPos, ease);
                yield return null;
            }
            _rt.localScale       = targetScale;
            _rt.anchoredPosition = targetPos;
            _transitioning = false;   // animasyon bitti → hover tekrar serbest (imleç üstündeyse bir sonraki poll hover'lar)
            onComplete?.Invoke();   // deselect'te: sibling'i burada restore et (kart yerine oturunca), önce değil
        }

        // ── Hover: el/mulligan kartının üzerine gelince hafif yukarı kayması (seçili değilken). ──
        // MERKEZİ POLL: her frame imlecin altındaki EN ÜSTTEKİ el kartını (EV footprint + sibling) bulup onu
        // hover'lar, diğerlerini indirir. OnPointerEnter'a bağlı DEĞİL → kaçan enter yok; EV footprint'ine göre
        // ölçtüğü için titreme yok; _liftApplied ile ev türetildiği için tırmanma yok; sibling ile overlap doğru.
        // SADECE playerHandZone + mulliganCardZone çocukları hover'lar (fly/preview kartları canvas'a parent → hariç).
        [Header("Hover")]
        public float hoverLift     = 30f;     // hover'da yukarı kayma (px). Inspector'dan tune et.
        public float hoverDuration = 0.12f;   // hover animasyon süresi (s)
        bool      _hovered;
        float     _liftApplied;               // o an uygulanmış lift (px). EV = anchoredPosition - _liftApplied.
        Coroutine _hoverCo;
        Canvas    _hoverCanvas;

        static readonly System.Collections.Generic.List<CardView> _hoverAll = new System.Collections.Generic.List<CardView>();
        static int _hoverFrame = -1;

        void OnEnable()  { if (!_hoverAll.Contains(this)) _hoverAll.Add(this); }
        void OnDisable() { _hoverAll.Remove(this); if (_hovered || _liftApplied != 0f) CancelHover(); }

        void Update()
        {
            // Frame'de bir kez global hover durumunu hesapla (aktif CardView'lerden ilki çalıştırır, diğerleri atlar).
            if (Time.frameCount == _hoverFrame) return;
            _hoverFrame = Time.frameCount;
            UpdateHovers();
        }

        static void UpdateHovers()
        {
            var bc = BoardController.Instance;
            // Hover mouse-only: SADECE masaüstünde (mouse var). Mobilde (Android/iOS) Input.mousePosition son DOKUNMA
            // konumunu döndürür → kart "hover"da takılı kalırdı (deselect sonrası / tur başında). Mobilde hover TAMAMEN
            // kapalı: best=null kalır → aşağıdaki döngü tüm kartları un-hover eder (takılı kalan da sıfırlanır).
            bool hoverEnabled = !Application.isMobilePlatform && Input.mousePresent;
            Vector2 mp = Input.mousePosition;
            CardView best = null; int bestSib = int.MinValue;
            if (bc != null && hoverEnabled && !bc.IsGameOver)   // menüde / mobilde (mouse yok) / oyun bittiyse hiçbir kart hover'lamaz
            {
                for (int i = 0; i < _hoverAll.Count; i++)
                {
                    var cv = _hoverAll[i];
                    if (cv == null || !cv.isActiveAndEnabled || cv._rt == null) continue;
                    if (_currentSelected == cv) continue;                                 // seçili kart hover'lamaz
                    if (cv._transitioning) continue;                                      // select/deselect animasyonu sürerken hover'lama
                    var par = cv.transform.parent;
                    if (par != bc.playerHandZone && par != bc.mulliganCardZone) continue; // fly/preview hariç
                    if (!cv.OverHome(mp, cv._hovered)) continue;
                    int sib = cv.transform.GetSiblingIndex();
                    if (best == null || sib >= bestSib) { best = cv; bestSib = sib; }      // en üstteki (topmost)
                }
            }
            for (int i = 0; i < _hoverAll.Count; i++)
            {
                var cv = _hoverAll[i];
                if (cv != null) cv.SetHover(cv == best);
            }
        }

        // İmleç kartın "aktif" footprint'i içinde mi? EV footprint'i + kart yukarı kalktığı için ÜST tarafı hoverLift
        // kadar genişletilir (kalkmış kartın GÖRÜNÜR üstünü de kapsar → üst kenarda titreme/awkward drop olmaz).
        // Hysteresis (currentlyHovered → ±margin): sınırda gir-çık titremesini önler (deadzone).
        bool OverHome(Vector2 screenPos, bool currentlyHovered)
        {
            if (_rt == null) return false;
            if (_hoverCanvas == null) _hoverCanvas = GetComponentInParent<Canvas>();
            Camera cam = (_hoverCanvas != null && _hoverCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _hoverCanvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, screenPos, cam, out Vector2 lp)) return false;
            lp.y += _liftApplied;                          // imleci EV çerçevesine taşı (uygulanmış lift'i geri al)
            var   r = _rt.rect;
            float m = currentlyHovered ? 8f : -8f;         // hysteresis: hovered'ken bırak zor / değilken başla zor
            return lp.x >= r.xMin - m && lp.x <= r.xMax + m
                && lp.y >= r.yMin - m && lp.y <= r.yMax + hoverLift + m;   // ÜST tarafı hoverLift kadar genişlet
        }

        void SetHover(bool on)
        {
            if (_transitioning) return;   // transition sürerken hover'a dokunma (pozisyon çakışması)
            if (on == _hovered) return;
            _hovered = on;
            StartHover(on ? hoverLift : 0f);
        }

        // Seçim başlamadan hover'ı iptal et → kart gerçek yuvasına insin (seçim _origAnchoredPos'u doğru yakalasın).
        void CancelHover()
        {
            if (_hoverCo != null) { StopCoroutine(_hoverCo); _hoverCo = null; }
            if (_rt != null && _liftApplied != 0f)
            {
                var p = _rt.anchoredPosition; p.y -= _liftApplied; _rt.anchoredPosition = p;   // lift'i geri al → ev
            }
            _liftApplied = 0f;
            _hovered     = false;
        }

        void StartHover(float targetLift)
        {
            if (_hoverCo != null) StopCoroutine(_hoverCo);
            _hoverCo = StartCoroutine(HoverRoutine(targetLift));
        }

        // KRİTİK (climb fix): EV pozisyonu = anchoredPosition - _liftApplied (mevcut YÜKSELMİŞ konumdan DEĞİL).
        // Kart yukarı animasyon halindeyken imleç kartın altından kurtulup re-enter yaparsa bile lift BİRİKMEZ →
        // kart tırmanmaz; her zaman aynı yuva ile [0, hoverLift] arasında kalır.
        System.Collections.IEnumerator HoverRoutine(float targetLift)
        {
            float fromLift = _liftApplied;
            float baseX    = _rt.anchoredPosition.x;
            float baseY    = _rt.anchoredPosition.y - _liftApplied;   // gerçek yuva Y'si (lift'ten arındırılmış)
            float elapsed = 0f, dur = Mathf.Max(0.01f, hoverDuration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                _liftApplied = Mathf.LerpUnclamped(fromLift, targetLift, ease);
                _rt.anchoredPosition = new Vector2(baseX, baseY + _liftApplied);
                yield return null;
            }
            _liftApplied = targetLift;
            _rt.anchoredPosition = new Vector2(baseX, baseY + targetLift);
            _hoverCo = null;
        }
    }
}
