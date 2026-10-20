namespace ForgeOfMagic.Core
{
    // Cihaz sınıfı. SADECE Android + kullanılabilir bellek < 1 GB → "low" cihaz; diğer tüm platform/cihazlar normal.
    // Başlangıçta BİR KEZ ölçülür ve sabitlenir: MemAvailable dalgalanır, oturum içinde sınıfın değişmemesi için.
    // Low cihaz davranışı (çağıranlarda): default 30 FPS, maçta thumb-size kart görseli, hero video kapalı (image-only).
    public static class DeviceProfile
    {
        static int _isLow = -1;   // -1 ölçülmedi, 0 hayır, 1 evet

        public static bool IsLowEnd
        {
            get { if (_isLow < 0) _isLow = Compute() ? 1 : 0; return _isLow == 1; }
        }

        // Low cihazda maç içi kart görseli: full yerine thumb (bellek ~3-4x az). Thumb yoksa full'e düşer.
        public static string CardArtUrl(string fullUrl, string thumbUrl)
            => IsLowEnd && !string.IsNullOrEmpty(thumbUrl) ? thumbUrl : fullUrl;

        static bool Compute()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            long availKb = ReadMemAvailableKb();
            return availKb > 0 && availKb < 1024L * 1024L;   // < 1 GB kullanılabilir
#else
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static long ReadMemAvailableKb()
        {
            try
            {
                foreach (var line in System.IO.File.ReadLines("/proc/meminfo"))
                {
                    if (!line.StartsWith("MemAvailable")) continue;
                    var parts = line.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var kb)) return kb;
                    break;
                }
            }
            catch { }
            return -1;
        }
#endif
    }
}
