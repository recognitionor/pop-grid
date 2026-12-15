// 온라인 대전 연결: 익명 계정, 프로필·전적, 대기실 → 대전방 WebSocket.
// 서버: server/ (Cloudflare Worker). 서버가 모든 판정을 하고, 여기서는 누른 칸 번호만 보냄.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

namespace PopGrid
{
    // ---------- 서버 메시지 (JsonUtility가 없는 필드는 기본값으로 둠) ----------
    [Serializable] public class PlayerInfo { public string nick; public int rating; }
    [Serializable] public class FinalInfo { public string result; public int me, them, delta, rating; }
    [Serializable]
    public class ServerMsg
    {
        public string type, room, reason, result;
        public PlayerInfo opp; public PlayerInfo[] players;
        public int you, turn, left, first, by, cell, me, them, delta, rating;
        public bool auto;
        public int[] v, own, popped;
        public double deadline, now;
        public FinalInfo final;
    }
    [Serializable] public class RecentGame { public double at; public string opp; public int oppRating, me, them, delta; public string result; }
    [Serializable] public class OnlineProfile { public string id, nick, region; public int rating, w, l, d, games; public RecentGame[] recent; }
    [Serializable] class Account { public string id, token, nick, region; public int rating; }
    [Serializable] public class ClearInfo { public bool ok; public int stars, total, moves; public string nick; public bool mine, isNew, nine; public int nineCount, bestRank, pops; }
    [Serializable] public class StageData { public string level; public RankRow[] best, most; public int myBest, myMost; }
    [Serializable] public class RankRow { public string nick, extra; public int value; public bool me; }
    [Serializable] public class RankData { public RankRow[] rating, stars, troll, fast; public int myRating, myStars, myTroll, myTrollCount, myFast; }

    [Serializable] public class RegionInfo { public string key, top; public int players, stars; }
    [Serializable] public class RegionData { public string my; public RegionInfo[] list; }
    [Serializable] class RegionReply { public bool ok; public string region, error; }

    // ---------- WebSocket (WebGL은 브라우저 다리, 그 외는 .NET) ----------
    public interface ISocket { int State { get; } void Send(string s); string Poll(); void Close(); }   // State: 0 연결 중, 1 열림, 3 닫힘

#if UNITY_WEBGL && !UNITY_EDITOR
    sealed class WebGLSocket : ISocket
    {
        [DllImport("__Internal")] static extern int PGWS_Open(string url);
        [DllImport("__Internal")] static extern int PGWS_State(int id);
        [DllImport("__Internal")] static extern void PGWS_Send(int id, string msg);
        [DllImport("__Internal")] static extern string PGWS_Poll(int id);
        [DllImport("__Internal")] static extern void PGWS_Close(int id);
        readonly int id;
        public WebGLSocket(string url) { id = PGWS_Open(url); }
        public int State => PGWS_State(id);
        public void Send(string s) => PGWS_Send(id, s);
        public string Poll() => PGWS_Poll(id);
        public void Close() => PGWS_Close(id);
    }
#endif

    sealed class NetSocket : ISocket
    {
        readonly System.Net.WebSockets.ClientWebSocket ws = new System.Net.WebSockets.ClientWebSocket();
        readonly ConcurrentQueue<string> q = new ConcurrentQueue<string>();
        volatile int state;
        public NetSocket(string url) { _ = Run(new Uri(url)); }
        async System.Threading.Tasks.Task Run(Uri uri)
        {
            try
            {
                await ws.ConnectAsync(uri, default); state = 1;
                var buf = new byte[16384]; var sb = new System.Text.StringBuilder();
                while (ws.State == System.Net.WebSockets.WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), default);
                    if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                    sb.Append(System.Text.Encoding.UTF8.GetString(buf, 0, r.Count));
                    if (r.EndOfMessage) { q.Enqueue(sb.ToString()); sb.Clear(); }
                }
            }
            catch { }
            state = 3;
        }
        public int State => state;
        public void Send(string s) { if (state == 1) _ = ws.SendAsync(new ArraySegment<byte>(System.Text.Encoding.UTF8.GetBytes(s)), System.Net.WebSockets.WebSocketMessageType.Text, true, default); }
        public string Poll() => q.TryDequeue(out var s) ? s : null;
        public void Close() { try { _ = ws.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "", default); } catch { } state = 3; }
    }

    /// <summary>기기 위치 한 번 읽기 (동네 인증용). 웹은 브라우저 위치, 앱은 OS 위치 권한.</summary>
    public static class Geo
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void PG_GeoStart();
        [DllImport("__Internal")] static extern int PG_GeoState();
        [DllImport("__Internal")] static extern double PG_GeoLat();
        [DllImport("__Internal")] static extern double PG_GeoLon();
#endif
        public static bool Ok { get; private set; }
        public static double Lat { get; private set; }
        public static double Lon { get; private set; }
        public static IEnumerator Read()
        {
            Ok = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            PG_GeoStart();
            float until = Time.realtimeSinceStartup + 12;
            while (PG_GeoState() == 0 && Time.realtimeSinceStartup < until) yield return null;
            if (PG_GeoState() == 1) { Ok = true; Lat = PG_GeoLat(); Lon = PG_GeoLon(); }
#else
            if (!Input.location.isEnabledByUser) yield break;
            Input.location.Start(500, 500);
            float until = Time.realtimeSinceStartup + 12;
            while (Input.location.status == LocationServiceStatus.Initializing && Time.realtimeSinceStartup < until) yield return null;
            if (Input.location.status == LocationServiceStatus.Running) { Ok = true; Lat = Input.location.lastData.latitude; Lon = Input.location.lastData.longitude; }
            Input.location.Stop();
#endif
        }
    }

    public static class Sockets
    {
        public static ISocket Open(string url)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new WebGLSocket(url);
#else
            return new NetSocket(url);
#endif
        }
    }

    // ---------- 계정·프로필 ----------
    public sealed class OnlineService
    {
        public const string Base = "https://pop-grid-server.recognitionor.workers.dev";
        Account acct;
        public OnlineProfile Profile { get; private set; }
        public bool Ready => acct != null;
        public string Nick => Profile?.nick ?? acct?.nick ?? "";
        public int Rating => Profile?.rating ?? acct?.rating ?? 1000;
        public string Error { get; private set; } = "";
        string Q => $"id={acct.id}&token={acct.token}";
        public string MatchUrl => Base.Replace("https://", "wss://") + "/match?" + Q;
        public string RoomUrl(string room) => Base.Replace("https://", "wss://") + "/room/" + room + "?" + Q;

        public RankData Rank { get; private set; }

        /// <summary>클리어 기록 보내기: 서버가 수 순서를 다시 둬 보고 별·최다 수 기록을 갱신</summary>
        public IEnumerator SubmitClear(string level, int[] moves, int ms, Action<ClearInfo> done)
        {
            if (acct == null) yield break;
            var body = System.Text.Encoding.UTF8.GetBytes("{\"level\":\"" + level + "\",\"moves\":[" + string.Join(",", moves) + "],\"ms\":" + ms + "}");
            using var req = new UnityWebRequest(Base + "/clear?" + Q, "POST") { uploadHandler = new UploadHandlerRaw(body), downloadHandler = new DownloadHandlerBuffer() };
            req.SetRequestHeader("content-type", "application/json");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            ClearInfo r = null; try { r = JsonUtility.FromJson<ClearInfo>(req.downloadHandler.text); } catch { }
            if (r != null && r.ok) done?.Invoke(r);
        }

        public StageData Stage { get; private set; }
        /// <summary>스테이지 랭킹: 번개왕(최소 수 + 빠른 시간), 물장구왕(최다 수)</summary>
        public IEnumerator FetchStage(string level)
        {
            Stage = null;
            using var req = UnityWebRequest.Get(Base + "/stage?level=" + level + (acct != null ? "&" + Q : ""));
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            try { Stage = JsonUtility.FromJson<StageData>(req.downloadHandler.text); } catch { }
        }

        // 도전 과제는 전국 순위만 참조한다. 늦게 도착한 다른 지역의 응답도 섞이지 않게 한다.
        public RankData LocalRank { get; private set; }
        public bool LoadingRank { get; private set; }
        public bool LoadingLocal { get; private set; }
        public RegionData Regions { get; private set; }
        public string Region => acct?.region ?? "";
        public bool SavingRegion { get; private set; }
        public bool LoadingRegions { get; private set; }
        int nationalRequest, localRequest, regionsRequest, regionVersion;
        bool registering;

        static T Read<T>(UnityWebRequest req) where T : class
        {
            if (req.result != UnityWebRequest.Result.Success) return null;
            try { return JsonUtility.FromJson<T>(req.downloadHandler.text); }
            catch (ArgumentException) { return null; }
        }

        public IEnumerator FetchRank(Action done = null, string region = "")
        {
            bool local = !string.IsNullOrEmpty(region);
            int request = local ? ++localRequest : ++nationalRequest;
            if (local) { LoadingLocal = true; LocalRank = null; }
            else LoadingRank = true;
            if (!Ready) yield return Refresh();
            RankData result = null;
            if (Ready)
            {
                using var req = UnityWebRequest.Get(Base + "/rank?" + Q + (local ? "&region=" + UnityWebRequest.EscapeURL(region) : ""));
                req.timeout = 10;
                yield return req.SendWebRequest();
                result = Read<RankData>(req);
            }
            if (local)
            {
                if (request != localRequest) yield break;
                LocalRank = result;
                LoadingLocal = false;
            }
            else
            {
                // 클리어 직후에는 최신 요청으로 판정하되, 먼저 요청한 과제 확인도 놓치지 않는다.
                if (request != nationalRequest)
                {
                    if (done == null) yield break;
                    while (LoadingRank) yield return null;
                    if (Rank != null) done();
                    yield break;
                }
                Rank = result;
                LoadingRank = false;
            }
            if (result != null) done?.Invoke();
        }

        void RememberRegion(string key)
        {
            if (Profile != null) Profile.region = key;
            if (acct.region == key) return;
            acct.region = key;
            PlayerPrefs.SetString("pg.account", JsonUtility.ToJson(acct));
            PlayerPrefs.Save();
        }

        public IEnumerator FetchRegions()
        {
            int request = ++regionsRequest;
            LoadingRegions = true;
            Regions = null;
            if (!Ready) yield return Refresh();
            if (Ready)
            {
                using var req = UnityWebRequest.Get(Base + "/regions?" + Q);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (request != regionsRequest) yield break;
                var result = Read<RegionData>(req);
                if (result?.list != null && Ready)
                {
                    Regions = result;
                    if (result.my != null) RememberRegion(result.my);
                }
            }
            if (request == regionsRequest) LoadingRegions = false;
        }

        /// <summary>동네 설정 실패 이유: "far" = 지금 위치와 멂, "nolocation" = 위치를 알 수 없음, "" = 통신 문제</summary>
        public string RegionError { get; private set; } = "";
        public IEnumerator SetRegion(string key, Action<bool> done)
        {
            if (SavingRegion) yield break;
            SavingRegion = true;
            if (!Ready) yield return Refresh();
            bool ok = false; RegionError = "";
            yield return Geo.Read();   // 동네 인증: 서버가 이 위치에서 가까운 동네인지 확인 (권한이 없으면 IP 위치로 판단)
            if (Ready)
            {
                string where = Geo.Ok ? ",\"lat\":" + Geo.Lat.ToString("F5", System.Globalization.CultureInfo.InvariantCulture) + ",\"lon\":" + Geo.Lon.ToString("F5", System.Globalization.CultureInfo.InvariantCulture) : "";
                var body = System.Text.Encoding.UTF8.GetBytes("{\"region\":\"" + key + "\"" + where + "}");
                using var req = new UnityWebRequest(Base + "/region?" + Q, "POST") {
                    uploadHandler = new UploadHandlerRaw(body), downloadHandler = new DownloadHandlerBuffer(), timeout = 10 };
                req.SetRequestHeader("content-type", "application/json");
                yield return req.SendWebRequest();
                var result = Read<RegionReply>(req);
                ok = Ready && result != null && result.ok && result.region == key;
                if (!ok) { try { RegionError = JsonUtility.FromJson<RegionReply>(req.downloadHandler.text)?.error ?? ""; } catch { } }
                if (ok)
                {
                    regionVersion++;
                    RememberRegion(key);
                }
            }
            SavingRegion = false;
            done?.Invoke(ok);
            if (ok) yield return FetchRegions();
        }

        public OnlineService()
        {
            try { var s = PlayerPrefs.GetString("pg.account", ""); if (s != "") acct = JsonUtility.FromJson<Account>(s); } catch { acct = null; }
        }

        /// <summary>계정이 없으면 만들고, 프로필(점수·전적)을 받아 옴.</summary>
        public IEnumerator Refresh(Action<bool> done = null)
        {
            if (registering)
            {
                while (registering) yield return null;
                if (!Ready) { done?.Invoke(false); yield break; }
            }
            Error = "";
            if (acct == null)
            {
                registering = true;
                using var reg = new UnityWebRequest(Base + "/register", "POST") { downloadHandler = new DownloadHandlerBuffer() };
                reg.timeout = 10;
                yield return reg.SendWebRequest();
                registering = false;
                acct = Read<Account>(reg);
                if (acct == null) { Error = "서버에 연결하지 못했어요"; done?.Invoke(false); yield break; }
                PlayerPrefs.SetString("pg.account", JsonUtility.ToJson(acct)); PlayerPrefs.Save();
            }
            using var me = UnityWebRequest.Get(Base + "/me?" + Q);
            int version = regionVersion;
            me.timeout = 10;
            yield return me.SendWebRequest();
            var profile = Read<OnlineProfile>(me);
            if (profile == null || !Ready)
            {
                if (me.responseCode == 401) { acct = null; PlayerPrefs.DeleteKey("pg.account"); }   // 서버에서 지워진 계정 → 다음에 새로 만듦
                Error = "서버에 연결하지 못했어요"; done?.Invoke(false); yield break;
            }
            Profile = profile;
            if (version == regionVersion && profile.region != null) RememberRegion(profile.region);
            else profile.region = Region;
            done?.Invoke(true);
        }
    }

    // ---------- 매칭 + 대전방 ----------
    public sealed class MatchClient
    {
        public enum Phase { Idle, Searching, Matched, Playing, Ended, Failed }
        public Phase State { get; private set; } = Phase.Idle;
        public PlayerInfo Opp { get; private set; }
        public string Room { get; private set; }
        public float SearchStart { get; private set; }
        public string FailReason { get; private set; } = "";
        readonly OnlineService svc;
        ISocket lobby, room;
        int retries; float retryAt = -1;
        double offsetMs;   // 서버 시각 - 내 시각
        public readonly Queue<ServerMsg> Inbox = new Queue<ServerMsg>();

        public MatchClient(OnlineService s) { svc = s; }
        static double LocalMs => (DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds;
        /// <summary>서버 기준 마감 시각까지 남은 초</summary>
        public float SecondsUntil(double serverMs) => (float)((serverMs - (LocalMs + offsetMs)) / 1000.0);

        public void Search()
        {
            Stop();
            if (!svc.Ready) { Fail("서버에 연결하지 못했어요"); return; }
            lobby = Sockets.Open(svc.MatchUrl); State = Phase.Searching; SearchStart = Time.time; Opp = null; Room = null; retries = 0;
        }

        public void Stop()
        {
            lobby?.Close(); room?.Close(); lobby = room = null; State = Phase.Idle; Inbox.Clear(); retryAt = -1;
        }

        void Fail(string why) { FailReason = why; State = Phase.Failed; lobby?.Close(); room?.Close(); lobby = room = null; }

        public void Send(int cell) { if (room != null && room.State == 1) room.Send("{\"type\":\"move\",\"cell\":" + cell + "}"); }

        public void Update()
        {
            if (lobby != null)
            {
                for (string s; (s = lobby.Poll()) != null;)
                {
                    var m = Parse(s); if (m == null) continue;
                    if (m.type == "matched") { Opp = m.opp; Room = m.room; State = Phase.Matched; lobby.Close(); lobby = null; room = Sockets.Open(svc.RoomUrl(Room)); break; }
                }
                if (lobby != null && lobby.State == 3) Fail("서버에 연결하지 못했어요");
            }
            if (room != null)
            {
                for (string s; (s = room.Poll()) != null;)
                {
                    var m = Parse(s); if (m == null) continue;
                    if (m.now > 0) offsetMs = m.now - LocalMs;
                    if (m.type == "state" || m.type == "move") { State = Phase.Playing; retries = 0; }
                    if (m.type == "end" || m.type == "ended") State = Phase.Ended;
                    Inbox.Enqueue(m);
                }
                // 대전 중 끊기면 다시 접속 (서버가 판을 그대로 들고 있음)
                if (room.State == 3 && State != Phase.Ended)
                {
                    room = null;
                    if (retries++ < 6) retryAt = Time.time + Mathf.Min(4, .6f * retries); else Fail("연결이 끊겼어요");
                }
            }
            if (retryAt > 0 && Time.time >= retryAt && Room != null) { retryAt = -1; room = Sockets.Open(svc.RoomUrl(Room)); }
        }

        static ServerMsg Parse(string s) { try { return JsonUtility.FromJson<ServerMsg>(s); } catch { return null; } }
    }
}
