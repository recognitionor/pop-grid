// 지역 지도와 동네 고르기. 지도, 이름표, 손가락 모두 같은 420 단위 변환을 쓴다.
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public sealed partial class GameController
    {
        PondMap towns;
        LeafView leaves;
        Town selected, rankTown;
        Town MyTown => towns.Find(net.Region);
        bool fromRank, returnToLocal, listing, saveFailed;
        List<string> provinces;
        List<Town> choices;
        int townPage;
        const int PageSize = 21;
        float zoom = 1, pinch;
        Vector2 pan, fingerStart, fingerLast;
        bool dragging, moved;
        readonly List<(Rect rect, Town town)> markers = new List<(Rect, Town)>();
        Rect Lake => new Rect(10, 127, 400, H - 309);
        float MapScale => zoom * Mathf.Min(Lake.width / towns.width, Lake.height / towns.height);
        Vector2 MapMiddle => new Vector2(towns.width, towns.height) * .5f;
        Vector2 ToMap(Vector2 p) => MapMiddle + (p - Lake.center - pan) / MapScale;
        Vector2 OnLake(Town t) => Lake.center + pan + (t.Point - MapMiddle) * MapScale;
        Vector2 HudPoint(Vector2 p) => new Vector2(p.x - left, height - p.y - top) / scale;

        void OpenMap()
        {
            fromRank = panel == Panel.Rank;
            returnToLocal = fromRank && rankTown != null && rankTown == MyTown;
            selected = fromRank ? rankTown : null;
            leaves ??= new LeafView(towns, fx.fxMaterial);
            provinces ??= towns.Provinces();
            listing = saveFailed = false;
            pan = Vector2.zero;
            zoom = 1;
            Open(Panel.Map);
            StartCoroutine(net.FetchRegions());
        }

        void ShowRank(Town town)
        {
            rankTown = town;
            Open(Panel.Rank);
            StartCoroutine(net.FetchRank(region: town?.key ?? ""));
        }

        void MapBack()
        {
            if (listing && choices != null) choices = null;
            else if (listing) listing = false;
            else if (fromRank) ShowRank(returnToLocal ? MyTown : rankTown);
            else Open(Panel.Home);
        }

        void ChooseTown(Town town, bool focus)
        {
            selected = town;
            listing = saveFailed = false;
            if (!focus) return;
            zoom = 3;
            pan = (MapMiddle - town.Point) * MapScale;
            ClampPan();
        }

        void MapAction(Action action, int value)
        {
            switch (action)
            {
                case Action.MapBack: MapBack(); break;
                case Action.MyTown:
                    if (MyTown != null) ChooseTown(MyTown, true);
                    else goto case Action.TownList;
                    break;
                case Action.TownList: listing = true; choices = null; break;
                case Action.Province: choices = towns.InProvince(provinces[value]); townPage = 0; break;
                case Action.TownPage: townPage += value; break;
                case Action.PickTown: ChooseTown(choices[value], true); break;
                case Action.Zoom:
                    if (value == 0) { zoom = 1; pan = Vector2.zero; }
                    else
                    {
                        var target = selected ?? MyTown;
                        Vector2 focus = target != null && Lake.Contains(OnLake(target)) ? OnLake(target) : Lake.center;
                        ZoomAt(focus, focus, value > 0 ? 1.6f : 1 / 1.6f);
                    }
                    break;
                case Action.TownRank: ShowRank(selected ?? MyTown); break;
                case Action.SaveTown:
                    var town = selected;
                    saveFailed = false;
                    StartCoroutine(net.SetRegion(town.key, ok => saveFailed = !ok && selected == town));
                    break;
            }
        }

        void ClampPan()
        {
            Vector2 limit = MapMiddle * MapScale;
            pan.x = Mathf.Clamp(pan.x, -limit.x, limit.x);
            pan.y = Mathf.Clamp(pan.y, -limit.y, limit.y);
        }

        void ZoomAt(Vector2 before, Vector2 after, float ratio)
        {
            Vector2 point = ToMap(before);
            zoom = Mathf.Clamp(zoom * ratio, 1, 8);
            pan = after - Lake.center - (point - MapMiddle) * MapScale;
            ClampPan();
        }

        bool MapInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { CancelPress(); MapBack(); return true; }
            if (listing) return false;
            if (Input.touchCount >= 2)
            {
                pressed = default;
                dragging = false;
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                Vector2 p = HudPoint(a.position), q = HudPoint(b.position), mid = (p + q) / 2;
                float distance = Vector2.Distance(p, q);
                if (a.phase == TouchPhase.Canceled || b.phase == TouchPhase.Canceled || !Lake.Contains(mid))
                    pinch = 0;
                else
                {
                    if (pinch > 0) ZoomAt(fingerLast, mid, distance / pinch);
                    pinch = distance;
                    fingerLast = mid;
                }
                return true;
            }
            pinch = 0;
            if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Canceled) { CancelPress(); return true; }
            var mouse = Input.mousePosition;
            Vector2 point = HudPoint(mouse);
            if (Lake.Contains(point) && Input.mouseScrollDelta.y != 0)
                ZoomAt(point, point, Mathf.Pow(1.16f, Input.mouseScrollDelta.y));
            if (Input.GetMouseButtonDown(0) && Lake.Contains(point) && Hit(new Vector2(mouse.x, height - mouse.y)).action == Action.None)
            {
                CancelPress();
                dragging = true;
                moved = false;
                fingerStart = fingerLast = point;
            }
            if (!dragging) return false;
            if (Vector2.Distance(fingerStart, point) > 6) moved = true;
            if (moved)
            {
                pan += point - fingerLast;
                ClampPan();
                fingerLast = point;
            }
            if (Input.GetMouseButtonUp(0))
            {
                dragging = false;
                if (!moved && Lake.Contains(point))
                {
                    var town = PickAt(point);
                    if (town != null) { ChooseTown(town, false); sound.Click(); }
                }
            }
            return true;
        }

        Town PickAt(Vector2 point)
        {
            // 이름표와 꽃도 누를 수 있게 하되, 거기서 끌기 시작해도 지도가 움직인다.
            foreach (var marker in markers)
                if (marker.town != null && marker.rect.Contains(point)) return marker.town;
            var hit = leaves.Pick(ToMap(point));
            if (hit != null) return hit;

            // 작은 섬은 물 위를 눌러도 가까운 중심점을 잡는다.
            float nearest = 14;
            foreach (var t in towns.regions)
            {
                float d = Vector2.Distance(point, OnLake(t));
                if (d < nearest) { nearest = d; hit = t; }
            }
            return hit;
        }

        void MapScreen()
        {
            var home = MyTown;
            if (listing) { TownList(home); return; }
            var focus = selected ?? home;
            var area = Lake;
            leaves.Draw(Box(Center, area.center.y, area.width, area.height), ToMap(area.min),
                area.size / MapScale, zoom, home, focus, net.Regions);
            MapMarkers(home, focus);
            Title("동네 연못", Center, 41, 32);
            Pill(Action.MapBack, fromRank ? "랭킹" : "홈으로", 63, 41, 88, Paper, 0, 17);
            Pill(Action.TownList, "지역 목록", 354, 41, 98, Paper, 0, 17);
            Pill(Action.MyTown, home == null ? "내 동네 고르기  >" : "내 동네   " + home.name + "  >", Center, 98, 246, Gold, 0, 18);
            Pill(Action.Zoom, "+", 377, H - 322, 46, Paper, 1, 25);
            Pill(Action.Zoom, "-", 377, H - 269, 46, Paper, -1, 25);
            Pill(Action.Zoom, "전체", 377, H - 216, 50, Paper, 0, 16);
            MapCard(home, focus);
        }

        // 이름표가 서로 겹치지 않게 내 동네와 선택 지역을 먼저 놓는다.
        void MapMarkers(Town home, Town focus)
        {
            markers.Clear();
            var area = Lake;
            markers.Add((new Rect(345, H - 352, 65, 170), null));
            if (zoom == 1 && pan == Vector2.zero && focus != null)
            {
                float y = H - 215;
                markers.Add((new Rect(178, y - 17, 164, 34), null));
                Fill(260, y, 164, 33, new Color(.02f,.28f,.31f,.84f));
                leaves.Flower(Box(197, y, 25, 25));
                Text("별이 모이면 꽃이 피어요", 272, y, 13, White, 133);
            }
            bool Fits(Town town, Rect r)
            {
                if (!area.Contains(r.min) || !area.Contains(r.max)) return false;
                foreach (var other in markers) if (other.rect.Overlaps(r)) return false;
                markers.Add((r, town));
                return true;
            }
            void Pin(Town t, bool mine)
            {
                if (t == null) return;
                Vector2 p = OnLake(t);
                if (!Fits(t, new Rect(p.x - 9, p.y - 9, 18, 18))) return;
                var c = mine ? Gold : Coral;
                Fill(p.x, p.y, 17, 17, Ink);
                Fill(p.x, p.y, 13, 13, White);
                Fill(p.x, p.y, 9, 9, c);
                bool bloom = leaves.Stats(t)?.stars > 0;
                float w = (bloom ? 42 : 22) + t.label.Length * 16;
                float x = Mathf.Clamp(p.x, area.xMin + w / 2 + 1, area.xMax - w / 2 - 1);
                float y = p.y < area.yMin + 43 ? p.y + 26 : p.y - 26;
                if (!Fits(t, new Rect(x - w / 2, y - 15, w, 30))) return;
                Fill(x, y + 1, w, 28, Ink);
                Fill(x, y - 1, w - 4, 24, c);
                if (bloom) leaves.Flower(Box(x - w / 2 + 16, y - 1, 21, 21));
                Text(t.label, bloom ? x + 10 : x, y - 1, 16, Ink, w);
            }
            Pin(focus, focus == home);
            if (home != focus) Pin(home, true);
            foreach (var t in towns.regions)
            {
                var info = leaves.Stats(t);
                if (info == null || info.stars <= 0 || t == focus || t == home) continue;
                Vector2 p = OnLake(t);
                float s = Mathf.Min(31, 12 + Mathf.Log10(1 + info.stars) * 4 + zoom);
                if (Fits(t, new Rect(p.x - s / 2, p.y - s / 2, s, s))) leaves.Flower(Box(p.x, p.y, s, s));
            }
            foreach (var t in towns.regions)
            {
                if (t == focus || t == home) continue;
                if (zoom < 2 && t.prov != t.label && t.prov != "제주" && t.label != "울릉" && t.label != "강릉" && t.label != "옹진") continue;
                Vector2 p = OnLake(t);
                float w = 11 + t.label.Length * 13;
                if (!Fits(t, new Rect(p.x - w / 2, p.y - 11, w, 22))) continue;
                Fill(p.x, p.y, w - 3, 19, new Color(.02f, .27f, .29f, .84f));
                Text(t.label, p.x, p.y, 13, White, w);
            }
        }

        void MapCard(Town home, Town town)
        {
            float y = H - 97;
            Shell(Center, y, 378, 157, Paper, 28);
            if (town == null)
            {
                Pic(frog, 91, y - 23, 80, White);
                Text("궁금한 동네를 눌러 보세요", 248, y - 42, 20, Ink, 250);
                Text("별이 모이면 꽃이 피어요", 248, y - 10, 16, Teal, 250);
                Pill(Action.TownList, "내 동네 고르기", Center, y + 39, 234, Lime);
                return;
            }
            var info = leaves.Stats(town);
            Text(town.name, 112, y - 45, 20, Ink, 153);
            string summary = net.LoadingRegions ? "불러오는 중..." : net.Regions == null ? "연결을 확인해 주세요" :
                $"참가자 {info?.players ?? 0}명   별 {info?.stars ?? 0}개";
            Text(summary, 284, y - 44, summary.Length > 20 ? 13 : 15, Teal, 200);
            Fill(Center, y - 10, 328, 30, C(0xdaf2df));
            Text(saveFailed ? (net.RegionError == "far" ? "지금 있는 곳과 가까운 동네만 설정할 수 있어요" : net.RegionError == "nolocation" ? "위치를 확인할 수 없어요. 위치 권한을 켜 주세요" : "저장하지 못했어요. 다시 눌러 주세요") : net.SavingRegion ? "위치를 확인하고 있어요" :
                !string.IsNullOrEmpty(info?.top) ? "1등   " + info.top : net.Regions == null ? "지도는 계속 둘러볼 수 있어요" : "아직 1등이 없어요", Center, y - 10, 16, Ink, 320);
            if (home == town) Pill(Action.TownList, "동네 바꾸기", 111, y + 39, 148, White, 0, 17);
            else Pill(net.SavingRegion ? Action.None : Action.SaveTown, "내 동네로 설정", 111, y + 39, 148, Gold, 0, 17);
            Pill(Action.TownRank, "이 지역 순위 보기", 289, y + 39, 184, Lime, 0, 18);
        }

        void TownList(Town home)
        {
            bool first = choices == null;
            Title(first ? "시 / 도 선택" : choices[0].prov + " 지역 선택", Center, 52, 32);
            Shell(Center, H / 2 + 7, 380, 548, Paper);
            Text(home == null ? "내 동네를 골라 주세요" : "내 동네   " + home.name, Center, H / 2 - 229, 20, Teal);
            int start = first ? 0 : townPage * PageSize;
            int count = first ? provinces.Count : choices.Count;
            for (int k = 0; k < PageSize && start + k < count; k++)
            {
                int i = start + k;
                string text = first ? provinces[i] : choices[i].name;
                bool mine = first ? home?.prov == text : home == choices[i];
                Pill(first ? Action.Province : Action.PickTown, text, 90 + 120 * (k % 3), H / 2 - 176 + 55 * (k / 3), 108,
                    mine ? Gold : C(0xd7eee3), i, text.Length > 5 ? 15 : 17);
            }
            if (count - start < 10)
                Pic(frog, Center, H / 2 + 104, 148, White);
            Text(first ? "시와 도를 고르면 동네가 나와요" : "지도로 확인한 뒤 내 동네로 설정해요", Center, H / 2 + 200, 15, Teal);
            if (count > PageSize) Text($"{townPage + 1} / {(count + PageSize - 1) / PageSize}", Center, H / 2 + 244, 16, Ink);
            if (start > 0) Pill(Action.TownPage, "이전", 91, H / 2 + 244, 94, Blue, -1, 17);
            if (start + PageSize < count) Pill(Action.TownPage, "다음", 329, H / 2 + 244, 94, Blue, 1, 17);
            Pill(Action.MapBack, first ? "지도로" : "시 / 도 다시 고르기", Center, H - 48, 194, Lime);
        }
    }
}
