using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Ana menü "Message" düğmesi: admin bir duyuru yayınladıysa (GET /announcement → published) düğmeyi göster;
    // basınca admin'in girdiği URL'yi harici tarayıcıda aç. Yayınlanmamışsa düğme gizli kalır.
    // Bu script menü kökündeki HEP AKTİF bir objeye (ör. MainMenuManager) konur; messageButton Inspector'dan atanır.
    public class AnnouncementButtonController : MonoBehaviour
    {
        [Tooltip("Gösterilecek/gizlenecek 'Message' düğmesi (GameObject). Varsayılan: gizli.")]
        public GameObject messageButton;

        string _url;

        void Start()
        {
            if (messageButton != null) messageButton.SetActive(false);   // varsayılan gizli (yayın yoksa görünmez)

            var btn = messageButton != null ? messageButton.GetComponent<Button>() : null;
            if (btn != null)
            {
                btn.onClick.RemoveListener(OnClick);
                btn.onClick.AddListener(OnClick);
            }

            StartCoroutine(FetchWhenReady());
        }

        IEnumerator FetchWhenReady()
        {
            // ApiClient singleton'ı menü açılışında kurulur — hazır olana kadar kısa süre bekle.
            float t = 0f;
            while (ApiClient.Instance == null && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            if (ApiClient.Instance == null) yield break;

            ApiClient.Instance.GetAnnouncement(res =>
            {
                bool show = res != null && res.published && !string.IsNullOrEmpty(res.url);
                _url = show ? res.url : null;
                if (messageButton != null) messageButton.SetActive(show);
            });
        }

        void OnClick()
        {
            if (!string.IsNullOrEmpty(_url)) Application.OpenURL(_url);
        }
    }
}
