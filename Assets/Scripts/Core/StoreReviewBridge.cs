using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Mağaza in-app rating/review istemi. iOS: SKStoreReviewController (Plugins/iOS/StoreReview.mm).
    // Android: Google Play In-App Review (com.google.android.play:review — mainTemplate.gradle). Desktop/Editor: no-op.
    // NOT: native review UI'sinin gösterilme GARANTİSİ yoktur (OS günlük/yıllık kotalar). "başarı" beklenmez.
    public static class StoreReviewBridge
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void _RequestStoreReview();
#endif

        public static void RequestReview()
        {
#if UNITY_IOS && !UNITY_EDITOR
            try { _RequestStoreReview(); }
            catch (Exception e) { Debug.LogWarning($"[Rating] iOS review failed: {e.Message}"); }
#elif UNITY_ANDROID && !UNITY_EDITOR
            try { RequestAndroidReview(); }
            catch (Exception e) { Debug.LogWarning($"[Rating] Android review failed: {e.Message}"); }
#else
            Debug.Log("[Rating] RequestReview no-op (iOS/Android dışı).");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // ReviewManagerFactory.create(activity).requestReviewFlow() → başarılıysa launchReviewFlow(activity, reviewInfo).
        static void RequestAndroidReview()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var factory = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory");
            var manager = factory.CallStatic<AndroidJavaObject>("create", activity);
            var requestTask = manager.Call<AndroidJavaObject>("requestReviewFlow");
            requestTask.Call<AndroidJavaObject>("addOnCompleteListener", new RequestFlowListener(manager, activity));
        }

        // requestReviewFlow tamamlanınca çağrılır (Task<ReviewInfo>). Başarılıysa akışı UI thread'de başlat.
        class RequestFlowListener : AndroidJavaProxy
        {
            readonly AndroidJavaObject _manager, _activity;
            public RequestFlowListener(AndroidJavaObject manager, AndroidJavaObject activity)
                : base("com.google.android.play.core.tasks.OnCompleteListener") { _manager = manager; _activity = activity; }

            void onComplete(AndroidJavaObject task)
            {
                try
                {
                    if (!task.Call<bool>("isSuccessful")) return;
                    var reviewInfo = task.Call<AndroidJavaObject>("getResult");
                    _activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        try { _manager.Call<AndroidJavaObject>("launchReviewFlow", _activity, reviewInfo); }
                        catch (Exception e) { Debug.LogWarning($"[Rating] launchReviewFlow failed: {e.Message}"); }
                    }));
                }
                catch (Exception e) { Debug.LogWarning($"[Rating] review onComplete failed: {e.Message}"); }
            }
        }
#endif
    }
}
