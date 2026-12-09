using NUnit.Framework;
using UnityEngine.Networking;

namespace Hlight.Debug.Hub.Tests
{
    public class AutoUnlockTests
    {
        private const string TITLE = "<title>Zego Dashboard</title>";

        [Test]
        public void Page_MatchesOnlyOk200_WithTheMarker()
        {
            Assert.IsTrue(AutoUnlock.PageMatches(UnityWebRequest.Result.Success, 200, "<html>" + TITLE + "</html>", TITLE));
            Assert.IsFalse(AutoUnlock.PageMatches(UnityWebRequest.Result.Success, 200, "<title>Router</title>", TITLE),
                "máy khác trùng IP nội bộ không được tính");
            Assert.IsFalse(AutoUnlock.PageMatches(UnityWebRequest.Result.Success, 204, TITLE, TITLE));
            Assert.IsFalse(AutoUnlock.PageMatches(UnityWebRequest.Result.ProtocolError, 302, TITLE, TITLE),
                "redirect sang trang đăng nhập không được tính");
            Assert.IsFalse(AutoUnlock.PageMatches(UnityWebRequest.Result.ConnectionError, 0, null, TITLE));
            Assert.IsFalse(AutoUnlock.PageMatches(UnityWebRequest.Result.Success, 200, TITLE, ""),
                "chưa cấu hình chuỗi thì không bao giờ khớp");
        }

        /// Spec ② §3: vào mạng hợp lệ là mở khoá ngay, trừ iOS — chạm mạng cục bộ lúc mở app làm mọi người chơi
        /// thấy hộp xin quyền.
        [Test]
        public void ChecksAtLaunch_EverywhereButIos()
        {
            foreach (var platform in new[] { UnityEngine.RuntimePlatform.Android, UnityEngine.RuntimePlatform.WindowsPlayer,
                         UnityEngine.RuntimePlatform.WindowsEditor, UnityEngine.RuntimePlatform.OSXEditor })
                Assert.IsTrue(AutoUnlock.ChecksAtLaunch(platform), platform.ToString());
            // Các nền tảng này hỏi quyền mạng cục bộ lần đầu chạm LAN.
            foreach (var platform in new[] { UnityEngine.RuntimePlatform.IPhonePlayer, UnityEngine.RuntimePlatform.OSXPlayer,
                         UnityEngine.RuntimePlatform.tvOS, UnityEngine.RuntimePlatform.VisionOS })
                Assert.IsFalse(AutoUnlock.ChecksAtLaunch(platform), platform.ToString());
        }

        /// Không có trang nào (mảng rỗng, như component mới thêm) thì không gửi gì.
        [Test]
        public void Unconfigured_SendsNothing_AndNeverMatches()
        {
            var unlock = new AutoUnlock();
            var matched = false;
            Assert.IsFalse(unlock.Configured);
            Assert.IsFalse(unlock.Check(() => matched = true).MoveNext());
            Assert.IsFalse(matched);
        }

        /// Chỉ dải mạng riêng mới là "trong công ty": IP công khai, loopback (chính cái máy), link-local, CGNAT của nhà mạng thì không.
        [TestCase("10.10.0.204", true)]
        [TestCase("10.0.0.1", true)]
        [TestCase("172.16.0.1", true)]
        [TestCase("172.31.255.254", true)]
        [TestCase("192.168.1.10", true)]
        [TestCase("fd12:3456::1", true)]
        [TestCase("::ffff:192.168.1.10", true)]
        [TestCase("34.21.246.195", false)]
        [TestCase("8.8.8.8", false)]
        [TestCase("172.15.0.1", false)]
        [TestCase("172.32.0.1", false)]
        [TestCase("192.169.0.1", false)]
        [TestCase("127.0.0.1", false)]
        [TestCase("::1", false)]
        [TestCase("169.254.10.1", false)]
        [TestCase("100.64.0.1", false)]
        [TestCase("fe80::1", false)]
        [TestCase("2001:4860:4860::8888", false)]
        [TestCase("::ffff:8.8.8.8", false)]
        public void IsPrivate_OnlyPrivateRanges(string ip, bool expected)
        {
            Assert.AreEqual(expected, AutoUnlock.IsPrivate(System.Net.IPAddress.Parse(ip)), ip);
        }

        /// Một địa chỉ công khai trong số địa chỉ của tên miền là đủ để bỏ trang; không phân giải ra gì cũng bỏ.
        [Test]
        public void ProblemOf_RejectsAnyPublicAddress()
        {
            var lan = System.Net.IPAddress.Parse("10.10.0.204");
            var wan = System.Net.IPAddress.Parse("34.21.246.195");
            Assert.IsNull(AutoUnlock.ProblemOf(new[] { lan }));
            StringAssert.Contains("34.21.246.195", AutoUnlock.ProblemOf(new[] { lan, wan }));
            Assert.IsNotNull(AutoUnlock.ProblemOf(new System.Net.IPAddress[0]));
            Assert.IsNotNull(AutoUnlock.ProblemOf(null));
        }

        [Test]
        public void TryHost_ReadsIpLiteralsAndNames_OnlyHttp()
        {
            Assert.IsTrue(AutoUnlock.TryHost("http://10.10.0.204/", out var host, out var literal));
            Assert.AreEqual("10.10.0.204", host);
            Assert.IsNotNull(literal);

            Assert.IsTrue(AutoUnlock.TryHost(" https://gitlab.example.com/users/sign_in ", out host, out literal));
            Assert.AreEqual("gitlab.example.com", host);
            Assert.IsNull(literal, "tên miền: phải phân giải");

            Assert.IsTrue(AutoUnlock.TryHost("http://[fd12::1]:8080/", out _, out literal));
            Assert.IsNotNull(literal);

            Assert.IsFalse(AutoUnlock.TryHost("ftp://10.0.0.1/", out _, out _));
            Assert.IsFalse(AutoUnlock.TryHost("10.0.0.1", out _, out _), "thiếu scheme");
        }

        /// Trang gõ thẳng IP công khai: không gửi request nào, lượt kiểm xong ngay, không bao giờ khớp.
        [Test]
        public void PublicIpPage_SendsNothing_AndNeverMatches()
        {
            var unlock = new AutoUnlock(new AutoUnlock.Page { url = "https://34.21.246.195/users/sign_in", mustContain = "Sign in" });
            var matched = false;
            Assert.IsTrue(unlock.Configured);
            Assert.IsFalse(unlock.Check(() => matched = true).MoveNext(), "bỏ ngay, không chờ request");
            Assert.IsFalse(matched);
        }

        /// Ngoại lệ "Ip Allowlisted": chỉ tính với https://, và chỉ khi được tick.
        [Test]
        public void TrustsPublicHost_OnlyTickedHttpsPages()
        {
            Assert.IsTrue(AutoUnlock.TrustsPublicHost(new AutoUnlock.Page { url = " https://gitlab.example.com/users/sign_in ", ipAllowlisted = true }));
            Assert.IsFalse(AutoUnlock.TrustsPublicHost(new AutoUnlock.Page { url = "https://gitlab.example.com/", ipAllowlisted = false }));
            Assert.IsFalse(AutoUnlock.TrustsPublicHost(new AutoUnlock.Page { url = "http://gitlab.example.com/", ipAllowlisted = true }), "http giả được bằng DNS riêng");
            Assert.IsFalse(AutoUnlock.TrustsPublicHost(new AutoUnlock.Page { url = "gitlab.example.com", ipAllowlisted = true }));
        }

        [Test]
        public void ProblemOfPage_AllowsPublicHostOnlyWhenTickedOverHttps()
        {
            var wan = new[] { System.Net.IPAddress.Parse("203.0.113.5") };
            Assert.IsNull(AutoUnlock.ProblemOf(new AutoUnlock.Page { url = "https://203.0.113.5/", ipAllowlisted = true }, wan));
            Assert.IsNotNull(AutoUnlock.ProblemOf(new AutoUnlock.Page { url = "https://203.0.113.5/" }, wan));
            StringAssert.Contains("https://", AutoUnlock.ProblemOf(new AutoUnlock.Page { url = "http://203.0.113.5/", ipAllowlisted = true }, wan),
                "tick mà dùng http: nói rõ vì sao ô tick không có tác dụng");
            Assert.IsNull(AutoUnlock.ProblemOf(new AutoUnlock.Page { url = "http://10.0.0.1/" }, new[] { System.Net.IPAddress.Parse("10.0.0.1") }));
        }

        /// Trang tick "Ip Allowlisted" qua https: gửi request dù IP công khai (lượt kiểm còn chờ). Cùng trang qua http: không gửi.
        [Test]
        public void IpAllowlistedHttpsPage_IsRequested_HttpIsNot()
        {
            const string url = "https://203.0.113.5/users/sign_in";   // TEST-NET-3: không có server thật
            var https = new AutoUnlock(new AutoUnlock.Page { url = url, mustContain = "Sign in", ipAllowlisted = true });
            var check = https.Check(() => { });
            try
            {
                Assert.IsTrue(check.MoveNext(), "đang chờ request");
            }
            finally
            {
                ((System.IDisposable)check).Dispose();
            }

            var http = new AutoUnlock(new AutoUnlock.Page { url = "http://203.0.113.5/users/sign_in", mustContain = "Sign in", ipAllowlisted = true });
            Assert.IsFalse(http.Check(() => { }).MoveNext(), "http + IP công khai: bỏ ngay");
        }
    }
}
