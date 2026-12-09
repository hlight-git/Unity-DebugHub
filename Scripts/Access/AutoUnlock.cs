using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Hlight.Debug.Hub
{
    /// Tự mở khoá ở công ty (spec ① §3.4, ② §3): tới được trang nội bộ và trang trả đúng chuỗi biết trước = coi như đã
    /// gõ đúng password. Kiểm lúc mở / quay lại app trên nền tảng không hỏi quyền mạng cục bộ (ChecksAtLaunch), còn lại
    /// chỉ khi ô password mở.
    ///
    /// IP nội bộ không phải danh tính (mạng nào cũng tự đặt được 10.x), nên trang phải trả đúng một chuỗi. Máy người chơi
    /// ngoài công ty có gửi request lúc mở app, nhưng hỏng trong ≤ 2 s và không hiện gì.
    ///
    /// Trang chứ không IP công khai: server là của công ty, còn IP nhà mạng có thể đổi giữa hai lần phát hành.
    /// Giả được trang (dựng máy cùng IP trả đúng chuỗi trên Wi-Fi riêng) là mở được: an toàn ngang password, không hơn. Bản
    /// store không muốn có cửa này thì bật `DEBUG_HUB_DISABLE`.
    ///
    /// **Chỉ mạng riêng.** Host của trang (IP gõ thẳng, hoặc mọi IP mà tên miền phân giải ra) phải nằm trong dải riêng: 10/8,
    /// 172.16/12, 192.168/16, IPv6 fc00::/7. Trang ở IP công khai bị bỏ qua, không gửi request: nó mở được từ Internet thì mọi máy
    /// người chơi có mạng đều tự mở khoá — đã xảy ra với một cấu hình trỏ vào trang đăng nhập GitLab công khai. Loopback (127/8,
    /// ::1), link-local và 100.64/10 (CGNAT của nhà mạng) cũng không tính: loopback là chính cái máy (ai cũng dựng server trên máy
    /// mình được), CGNAT là mạng chung của khách nhà mạng. Inspector và lúc build cảnh báo trang không đạt (<see cref="ProblemOf(Page, IPAddress[])"/>).
    ///
    /// **Ngoại lệ duy nhất:** <see cref="Page.ipAllowlisted"/> — server có IP công khai nhưng tự chặn mọi IP ngoài công ty (ví dụ
    /// GitLab chỉ mở cho mạng công ty). Package không kiểm được server có chặn thật hay không, nên đây là lời cam kết của người cấu
    /// hình; Inspector luôn nhắc thử từ 4G. Chỉ nhận với https://: chứng chỉ của tên miền là thứ chứng minh đúng server — trang
    /// http:// thì Wi-Fi nào cũng giả được bằng DNS riêng.
    [Serializable]
    public class AutoUnlock
    {
        /// Server trong LAN trả lời trong vài chục ms; quá chừng này coi như không ở công ty. Dùng cho cả lượt phân giải tên và
        /// lượt request.
        private const int TIMEOUT_SECONDS = 2;

        [Serializable]
        public struct Page
        {
            [Tooltip("Trang chỉ mở được trong mạng công ty, ví dụ http://10.10.0.204/. Host phải ở mạng riêng (10.x, 172.16–31.x, 192.168.x): IP công khai bị bỏ qua. http:// cần Player Settings → Allow downloads over HTTP = Always.")]
            public string url;

            [Tooltip("Chuỗi bắt buộc có trong trang, ví dụ <title>Zego Dashboard</title>. Dùng tiêu đề, đừng dùng ETag/hash: hai thứ đó đổi mỗi lần deploy.")]
            public string mustContain;

            [Tooltip("Server công khai, đã chặn IP ngoài: host có IP công khai nhưng server chỉ trả lời máy trong mạng công ty (ví dụ GitLab công ty). Chỉ tính với https://. PHẢI thử trước: điện thoại tắt Wi-Fi, dùng 4G, không VPN — mở được url này là mọi máy người chơi đều tự mở khoá hub.")]
            public bool ipAllowlisted;
        }

        /// Nhiều trang để dự phòng: một server đổi IP hay sập giữa hai lần phát hành thì trang khác vẫn mở khoá.
        [Tooltip("Khớp một trang là đủ. Thêm trang của server khác để dự phòng.")]
        [SerializeField] private Page[] pages = Array.Empty<Page>();

        public AutoUnlock() { }

        /// Test.
        internal AutoUnlock(params Page[] pages) => this.pages = pages ?? Array.Empty<Page>();

        /// Inspector, bộ build: soát cấu hình.
        internal IReadOnlyList<Page> Pages => pages;

        internal bool Configured
        {
            get
            {
                foreach (var page in pages)
                {
                    if (Usable(page)) return true;
                }
                return false;
            }
        }

        /// Spec ② §3: kiểm ngầm lúc mở app và mỗi lần quay lại app, không chờ ô password — chỉ trên nền tảng không có hộp xin
        /// quyền mạng cục bộ. iOS, tvOS, visionOS và app macOS 15+ hiện hộp đó lần đầu chạm mạng cục bộ: kiểm lúc mở app là
        /// mọi người chơi và reviewer đều thấy, nên ở đó chỉ kiểm khi ô password mở. Editor macOS chỉ hỏi chính Unity một lần.
        internal static bool ChecksAtLaunch(RuntimePlatform platform) => platform switch
        {
            RuntimePlatform.Android or RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor or
                RuntimePlatform.LinuxPlayer or RuntimePlatform.LinuxEditor or RuntimePlatform.OSXEditor => true,
            _ => false,
        };

        internal static bool Usable(Page page) => !string.IsNullOrWhiteSpace(page.url) && !string.IsNullOrEmpty(page.mustContain);

        /// Trang được tick <see cref="Page.ipAllowlisted"/> và là https:// — không xét IP của host (xem doc của lớp).
        internal static bool TrustsPublicHost(Page page) =>
            page.ipAllowlisted && Uri.TryCreate(page.url?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

        /// Một trang đang kiểm: chờ phân giải tên (khi host là tên miền), rồi request.
        private sealed class Probe
        {
            internal Page Page;
            internal IPAddress[] Addresses;
            internal Task<IPAddress[]> Lookup;
            internal float LookupDeadline;
            internal UnityWebRequest Request;
        }

        /// Gửi mọi trang song song; trang đầu tiên khớp thì gọi onMatch đúng một lần rồi dừng. Trang mà host không nằm trong mạng
        /// riêng bị bỏ, không gửi gì (xem doc của lớp).
        public IEnumerator Check(Action onMatch)
        {
            var pending = new List<Probe>();
            foreach (var page in pages)
            {
                if (!Usable(page)) continue;
                if (!TryHost(page.url, out var host, out var literal))
                {
                    Warn(page.url, "url không phải http(s):// tuyệt đối");
                    continue;
                }
                var probe = new Probe { Page = page };
                if (TrustsPublicHost(page))
                {
                    // Server tự chặn IP ngoài: không cần biết host ở đâu, chứng chỉ https là thứ xác nhận server.
                    probe.Request = Send(page.url);
                    pending.Add(probe);
                    continue;
                }
                if (literal != null) probe.Addresses = new[] { literal };
                else
                {
                    try
                    {
                        probe.Lookup = Dns.GetHostAddressesAsync(host);
                        probe.LookupDeadline = Time.realtimeSinceStartup + TIMEOUT_SECONDS;
                    }
                    catch (Exception)
                    {
                        // Nền tảng không phân giải được tên (WebGL): không biết host ở đâu thì không gửi.
                        continue;
                    }
                }
                if (Advance(probe)) pending.Add(probe);
            }

            try
            {
                while (pending.Count > 0)
                {
                    for (var i = pending.Count - 1; i >= 0; i--)
                    {
                        var probe = pending[i];
                        if (probe.Request == null)
                        {
                            if (!Advance(probe)) pending.RemoveAt(i);
                            continue;
                        }
                        var request = probe.Request;
                        if (!request.isDone) continue;
                        pending.RemoveAt(i);

                        var body = request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null;
                        var matched = PageMatches(request.result, request.responseCode, body, probe.Page.mustContain);
                        request.Dispose();
                        probe.Request = null;
                        if (!matched) continue;
                        onMatch();
                        yield break;
                    }
                    yield return null;
                }
            }
            finally
            {
                foreach (var probe in pending) probe.Request?.Dispose();
            }
        }

        /// Đi tiếp một trang chưa có request: có địa chỉ (IP gõ thẳng, hoặc lượt phân giải đã xong) thì kiểm mạng riêng rồi gửi.
        /// false = bỏ trang này (host không ở mạng riêng, phân giải hỏng / quá giờ).
        private static bool Advance(Probe probe)
        {
            if (probe.Addresses == null)
            {
                var lookup = probe.Lookup;
                if (!lookup.IsCompleted) return Time.realtimeSinceStartup < probe.LookupDeadline;
                if (lookup.IsFaulted || lookup.IsCanceled)
                {
                    // Đọc Exception để task hỏng không thành "unobserved" lúc GC.
                    _ = lookup.Exception;
                    return false;
                }
                probe.Addresses = lookup.Result;
            }
            var problem = ProblemOf(probe.Page, probe.Addresses);
            if (problem != null)
            {
                Warn(probe.Page.url, problem);
                return false;
            }
            probe.Request = Send(probe.Page.url);
            return true;
        }

        private static UnityWebRequest Send(string url)
        {
            var request = UnityWebRequest.Get(url);
            // Redirect sang trang đăng nhập Wi-Fi không được tính là "tới được".
            request.redirectLimit = 0;
            request.timeout = TIMEOUT_SECONDS;
            request.SendWebRequest();
            return request;
        }

        internal static bool PageMatches(UnityWebRequest.Result result, long code, string body, string mustContain) =>
            result == UnityWebRequest.Result.Success && code == 200 && !string.IsNullOrEmpty(mustContain) &&
            body != null && body.Contains(mustContain);

        /// Host của url http(s) tuyệt đối; <paramref name="literal"/> là IP khi host gõ thẳng IP (không cần phân giải).
        internal static bool TryHost(string url, out string host, out IPAddress literal)
        {
            host = null;
            literal = null;
            if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
            host = uri.DnsSafeHost;
            if (string.IsNullOrEmpty(host)) return false;
            if (IPAddress.TryParse(host, out var address)) literal = address;
            return true;
        }

        /// Vì sao trang này, với host ở các địa chỉ này, không dùng được để tự mở khoá; null = dùng được.
        internal static string ProblemOf(Page page, IPAddress[] addresses)
        {
            if (TrustsPublicHost(page)) return null;
            var problem = ProblemOf(addresses);
            if (problem != null && page.ipAllowlisted)
                problem += "; ô \"Ip Allowlisted\" (server công khai, đã chặn IP ngoài) chỉ có tác dụng với https://";
            return problem;
        }

        /// Vì sao các địa chỉ này không dùng được để tự mở khoá; null = mọi địa chỉ đều trong mạng riêng.
        internal static string ProblemOf(IPAddress[] addresses)
        {
            if (addresses == null || addresses.Length == 0) return "tên miền không phân giải ra địa chỉ nào";
            foreach (var address in addresses)
            {
                if (!IsPrivate(address))
                    return $"host ở {address}, không thuộc mạng riêng (10.x, 172.16–31.x, 192.168.x, fc00::/7): mở được từ Internet thì " +
                        "mọi máy có mạng đều tự mở khoá, nên trang bị bỏ qua (server công khai đã chặn IP ngoài công ty: dùng https:// " +
                        "và tick \"Ip Allowlisted\")";
            }
            return null;
        }

        /// IPv4 10/8, 172.16/12, 192.168/16; IPv6 fc00::/7 (ULA). IPv4 bọc trong IPv6 (::ffff:a.b.c.d) xét như IPv4.
        internal static bool IsPrivate(IPAddress address)
        {
            if (address == null) return false;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            var bytes = address.GetAddressBytes();
            return address.AddressFamily switch
            {
                AddressFamily.InterNetwork => bytes[0] == 10 || (bytes[0] == 172 && (bytes[1] & 0xF0) == 16) ||
                                              (bytes[0] == 192 && bytes[1] == 168),
                AddressFamily.InterNetworkV6 => (bytes[0] & 0xFE) == 0xFC,
                _ => false,
            };
        }

        /// Cấu hình sai chỉ nói ở Editor / Development build, mỗi url một lần mỗi phiên: bản phát hành không kể cho ai biết hub kiểm
        /// trang nào.
        private static readonly HashSet<string> warned = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => warned.Clear();

        private static void Warn(string url, string problem)
        {
            if (!(Application.isEditor || UnityEngine.Debug.isDebugBuild) || !warned.Add(url ?? string.Empty)) return;
            UnityEngine.Debug.LogWarning($"[DebugHub] Tự mở khoá: bỏ qua trang {url} — {problem}.");
        }
    }
}
