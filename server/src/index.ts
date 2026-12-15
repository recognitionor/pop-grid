// 물방울 대전 서버 (Cloudflare Worker + Durable Objects)
//
//  POST /register              → { id, token, nick, rating }        기기별 익명 계정 (닉네임은 생성만, 자유 입력 없음)
//  GET  /me?id&token           → 프로필 + 전적 (승·패·무, 점수, 최근 20판)
//  WS   /match?id&token        → 대기실. { type:"matched", room, opp } 를 받으면 닫고 방으로
//  WS   /room/<room>?id&token  → 대전방. 서버가 모든 판정 (클라이언트는 누른 칸 번호만 보냄)
//
// 상대가 없으면 BOT_AFTER 초 뒤 AI가 일반 플레이어처럼 매칭됨 (닉네임·점수·생각 시간). AI 여부는 서버 안에만 있고 보내지 않음.
import { DurableObject } from "cloudflare:workers";
import { vsTap, aiMove, newBoard, count, TOTAL_MOVES, NC, nickname, eloDelta, replayDetail } from "./rules.js";
import LEVELS from "./levels.json";
import REGIONS from "./regions.json";

const REGION_KEYS = new Set((REGIONS as any[]).map(r => r.key));
/** 그 위치에서 설정할 수 있는 동네: 중심이 가장 가까운 시·군 3곳 (경계 근처·넓은 군 지역 여유) */
function regionsNear(lat: number, lon: number): string[] {
  const k = Math.cos(lat * Math.PI / 180);
  return (REGIONS as any[]).map(r => ({ key: r.key, d: ((r.lon - lon) * k) ** 2 + (r.lat - lat) ** 2 })).sort((a, b) => a.d - b.d).slice(0, 3).map(r => r.key);
}
/** IP 위치(Cloudflare가 주는 위도·경도)에서 가장 가까운 시·군. 한국 밖이거나 위치를 모르면 "" */
function regionFromRequest(req: Request): string {
  const cf: any = (req as any).cf; if (!cf || cf.country !== "KR") return "";
  const lat = Number(cf.latitude), lon = Number(cf.longitude); if (!isFinite(lat) || !isFinite(lon)) return "";
  let best = "", bd = 1e9;
  for (const r of REGIONS as any[]) { const dx = (r.lon - lon) * Math.cos(lat * Math.PI / 180), dy = r.lat - lat, d = dx * dx + dy * dy; if (d < bd) { bd = d; best = r.key; } }
  return best;
}

export interface Env { LOBBY: DurableObjectNamespace<Lobby>; ROOM: DurableObjectNamespace<Room>; PLAYER: DurableObjectNamespace<Player>; BOARD: DurableObjectNamespace<Board>; }

const ALARM_SLACK_MS = 60, TURN_MS = 15000, FIRST_TURN_MS = 20000, START_WAIT_MS = 10000, BOT_AFTER_MS = 7000, BOT_JITTER_MS = 2000, KEEP_ROOM_MS = 5 * 60000;
const CORS = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "content-type", "Access-Control-Allow-Methods": "GET,POST,OPTIONS" };
const json = (o: unknown, status = 200) => new Response(JSON.stringify(o), { status, headers: { "content-type": "application/json", ...CORS } });

async function sha256(s: string) {
  const d = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(s));
  return [...new Uint8Array(d)].map(b => b.toString(16).padStart(2, "0")).join("");
}
function randomId(n: number) { const a = new Uint8Array(n); crypto.getRandomValues(a); return [...a].map(b => "abcdefghjkmnpqrstuvwxyz23456789"[b % 31]).join(""); }

// ───────────────────────── 플레이어 ─────────────────────────
type Recent = { at: number; opp: string; oppRating: number; me: number; them: number; result: "win" | "lose" | "draw"; delta: number };
type Profile = { id: string; nick: string; region: string; rating: number; w: number; l: number; d: number; games: number; recent: Recent[] };

export class Player extends DurableObject<Env> {
  private async get<T>(k: string, def: T) { return ((await this.ctx.storage.get<T>(k)) ?? def) as T; }
  async create(id: string, tokenHash: string, nick: string, region = "") {
    if (await this.ctx.storage.get("tokenHash")) return false;
    await this.ctx.storage.put({ id, tokenHash, nick, region, rating: 1000, w: 0, l: 0, d: 0, games: 0, recent: [], botLossStreak: 0 });
    return true;
  }
  async verify(tokenHash: string): Promise<Profile | null> {
    if ((await this.ctx.storage.get("tokenHash")) !== tokenHash) return null;
    return this.profile();
  }
  async profile(): Promise<Profile> {
    const m = await this.ctx.storage.get(["id", "nick", "rating", "w", "l", "d", "games", "recent", "region"]);
    return { id: m.get("id") as string, nick: m.get("nick") as string, region: (m.get("region") as string) ?? "", rating: m.get("rating") as number, w: m.get("w") as number, l: m.get("l") as number, d: m.get("d") as number, games: m.get("games") as number, recent: (m.get("recent") as Recent[]) ?? [] };
  }
  async setRegion(region: string) {
    await this.ctx.storage.put("region", region);
    const p = await this.profile();
    await this.env.BOARD.get(this.env.BOARD.idFromName("main")).player(p.id, p.nick, p.rating, p.w, p.l, p.d, region);
    return p;
  }
  /** AI 상대 세기: 처음엔 이기기 쉽게, 점수가 오를수록 대등하게. AI에게 연속으로 지면 한 단계 약하게. */
  async botTuning(): Promise<{ level: number; slip: number }> {
    const rating = await this.get("rating", 1000), games = await this.get("games", 0), streak = await this.get("botLossStreak", 0);
    let level = 2, slip = 0.2;
    if (games < 3) { level = 1; slip = 0.15; }
    else if (rating < 950) { level = 1; slip = 0.1; }
    else if (rating < 1050) { level = 2; slip = 0.30; }
    else if (rating < 1150) { level = 2; slip = 0.18; }
    else if (rating < 1300) { level = 2; slip = 0.08; }
    else { level = 3; slip = 0.12; }
    if (streak >= 2) { slip += 0.15; if (streak >= 3 && level > 1) level -= 1; }
    return { level, slip: Math.min(slip, 0.5) };
  }
  async record(r: Recent, vsBot: boolean): Promise<number> {
    const rating = (await this.get("rating", 1000)) + r.delta;
    const key = r.result === "win" ? "w" : r.result === "lose" ? "l" : "d";
    const recent = [r, ...(await this.get<Recent[]>("recent", []))].slice(0, 20);
    const streak = vsBot ? (r.result === "lose" ? (await this.get("botLossStreak", 0)) + 1 : 0) : await this.get("botLossStreak", 0);
    await this.ctx.storage.put({ rating, [key]: (await this.get(key, 0)) + 1, games: (await this.get("games", 0)) + 1, recent, botLossStreak: streak });
    const p = await this.profile();
    await this.env.BOARD.get(this.env.BOARD.idFromName("main")).player(p.id, p.nick, p.rating, p.w, p.l, p.d, p.region);
    return rating;
  }
}

async function auth(env: Env, url: URL): Promise<Profile | null> {
  const id = url.searchParams.get("id") ?? "", token = url.searchParams.get("token") ?? "";
  if (!/^[a-z0-9]{12}$/.test(id) || token.length < 16) return null;
  return env.PLAYER.get(env.PLAYER.idFromName(id)).verify(await sha256(token));
}

// ───────────────────────── 기록판 (랭킹 · 스테이지별 최다 수 기록) ─────────────────────────
export class Board extends DurableObject<Env> {
  sql: SqlStorage;
  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env); this.sql = ctx.storage.sql;
    this.sql.exec("CREATE TABLE IF NOT EXISTS p(id TEXT PRIMARY KEY, nick TEXT, rating INT DEFAULT 1000, w INT DEFAULT 0, l INT DEFAULT 0, d INT DEFAULT 0, stars INT DEFAULT 0)");
    try { this.sql.exec("ALTER TABLE p ADD COLUMN region TEXT DEFAULT ''"); } catch { }
    this.sql.exec("CREATE TABLE IF NOT EXISTS s(id TEXT, level TEXT, stars INT, PRIMARY KEY(id, level))");
    this.sql.exec("CREATE TABLE IF NOT EXISTS m(level TEXT PRIMARY KEY, id TEXT, nick TEXT, moves INT, at INT)");
    // 스테이지별 개인 기록: best = 최소 수(같으면 빠른 시간), most = 최다 수, nine = 9칸 한 방 마무리 여부
    this.sql.exec("CREATE TABLE IF NOT EXISTS r(level TEXT, id TEXT, nick TEXT, best INT, bestMs INT, most INT, nine INT DEFAULT 0, PRIMARY KEY(level, id))");
  }
  async player(id: string, nick: string, rating: number, w: number, l: number, d: number, region = "") {
    this.sql.exec("INSERT INTO p(id,nick,rating,w,l,d,region) VALUES(?,?,?,?,?,?,?) ON CONFLICT(id) DO UPDATE SET nick=excluded.nick, rating=excluded.rating, w=excluded.w, l=excluded.l, d=excluded.d, region=excluded.region", id, nick, rating, w, l, d, region);
  }
  /** 검증된 클리어: 별 갱신 + 그 판의 최다 수 기록 갱신 */
  async clear(id: string, nick: string, level: string, stars: number, moves: number, ms: number, pops: number, region = "") {
    this.sql.exec("INSERT INTO p(id,nick,region) VALUES(?,?,?) ON CONFLICT(id) DO UPDATE SET region=excluded.region", id, nick, region);
    this.sql.exec("INSERT INTO s(id,level,stars) VALUES(?,?,?) ON CONFLICT(id,level) DO UPDATE SET stars=MAX(stars,excluded.stars)", id, level, stars);
    const total = (this.sql.exec("SELECT COALESCE(SUM(stars),0) t FROM s WHERE id=?", id).one() as any).t as number;
    this.sql.exec("UPDATE p SET stars=? WHERE id=?", total, id);
    const cur = this.sql.exec("SELECT id,nick,moves FROM m WHERE level=?", level).toArray()[0] as any;
    let isNew = false;
    if (!cur || moves > cur.moves) { this.sql.exec("INSERT INTO m(level,id,nick,moves,at) VALUES(?,?,?,?,?) ON CONFLICT(level) DO UPDATE SET id=excluded.id, nick=excluded.nick, moves=excluded.moves, at=excluded.at", level, id, nick, moves, Date.now()); isNew = true; }
    const rec = isNew ? { id, nick, moves } : cur;
    const nine = pops === 9 ? 1 : 0;
    const old = this.sql.exec("SELECT best, bestMs, most, nine FROM r WHERE level=? AND id=?", level, id).toArray()[0] as any;
    const better = !old || moves < old.best || (moves === old.best && ms < old.bestMs);
    this.sql.exec("INSERT INTO r(level,id,nick,best,bestMs,most,nine) VALUES(?,?,?,?,?,?,?) ON CONFLICT(level,id) DO UPDATE SET nick=excluded.nick, best=?, bestMs=?, most=MAX(most,excluded.most), nine=MAX(nine,excluded.nine)",
      level, id, nick, moves, ms, moves, nine, better ? moves : old?.best ?? moves, better ? ms : old?.bestMs ?? ms);
    const mine = this.sql.exec("SELECT best, bestMs FROM r WHERE level=? AND id=?", level, id).one() as any;
    const bestRank = ((this.sql.exec("SELECT COUNT(*) c FROM r WHERE level=? AND (best<? OR (best=? AND bestMs<?))", level, mine.best, mine.best, mine.bestMs).one() as any).c as number) + 1;
    const nineCount = (this.sql.exec("SELECT COUNT(*) c FROM r WHERE id=? AND nine=1", id).one() as any).c as number;
    return { ok: true, stars, total, moves: rec.moves, nick: rec.nick, mine: rec.id === id, isNew, nine: nine === 1, nineCount, bestRank, pops };
  }
  /** 스테이지 랭킹: best = 최소 수 + 빠른 시간, most = 최다 수 */
  async stage(level: string, id: string) {
    const best = this.sql.exec("SELECT id,nick,best,bestMs FROM r WHERE level=? ORDER BY best ASC, bestMs ASC LIMIT 7", level).toArray().map((x: any) => ({ nick: x.nick, value: x.best, extra: (x.bestMs / 1000).toFixed(1) + "초", me: x.id === id }));
    const most = this.sql.exec("SELECT id,nick,most FROM r WHERE level=? ORDER BY most DESC LIMIT 7", level).toArray().map((x: any) => ({ nick: x.nick, value: x.most, extra: "", me: x.id === id }));
    const me = this.sql.exec("SELECT best,bestMs,most FROM r WHERE level=? AND id=?", level, id).toArray()[0] as any;
    const c = (q: string, ...a: any[]) => ((this.sql.exec(q, ...a).one() as any).c as number) + 1;
    return { best, most, level,
      myBest: me ? c("SELECT COUNT(*) c FROM r WHERE level=? AND (best<? OR (best=? AND bestMs<?))", level, me.best, me.best, me.bestMs) : 0,
      myMost: me ? c("SELECT COUNT(*) c FROM r WHERE level=? AND most>?", level, me.most) : 0 };
  }
  async records(id: string) {
    return { list: this.sql.exec("SELECT level, moves, nick, id FROM m").toArray().map((r: any) => ({ level: r.level, moves: r.moves, nick: r.nick, mine: r.id === id })) };
  }
  /** 전체 또는 한 지역(region = 시·군 key)의 순위 */
  async rank(id: string, region = "") {
    const F = region ? ` AND id IN (SELECT id FROM p WHERE region='${region}')` : "";   // region은 호출 전에 목록으로 검증됨
    const row = (r: any, value: number, extra: string) => ({ nick: r.nick, value, extra, me: r.id === id });
    const one = (q: string, ...a: any[]) => ((this.sql.exec(q, ...a).one() as any).c as number) + 1;
    const rating = this.sql.exec(`SELECT * FROM p WHERE w+l+d>0${F} ORDER BY rating DESC LIMIT 8`).toArray().map((r: any) => row(r, r.rating, `${r.w}승 ${r.l}패`));
    const stars = this.sql.exec(`SELECT * FROM p WHERE stars>0${F} ORDER BY stars DESC LIMIT 8`).toArray().map((r: any) => row(r, r.stars, ""));
    const TROLL = `SELECT id, nick, COUNT(*) c, MAX(moves) best FROM m WHERE 1=1${F} GROUP BY id`;
    const troll = this.sql.exec(TROLL + " ORDER BY c DESC, best DESC LIMIT 8").toArray().map((r: any) => row(r, r.c, `최고 ${r.best}수`));
    // 번개왕: 스테이지별 1위(최소 수, 같으면 빠른 시간)를 차지한 판 수
    const FAST = `SELECT a.id id, a.nick nick, COUNT(*) c FROM r a WHERE NOT EXISTS (SELECT 1 FROM r b WHERE b.level=a.level AND (b.best<a.best OR (b.best=a.best AND b.bestMs<a.bestMs)))${F.replace(" AND id IN", " AND a.id IN")} GROUP BY a.id`;
    const fast = this.sql.exec(FAST + " ORDER BY c DESC LIMIT 8").toArray().map((r: any) => row(r, r.c, "1위 판 수"));
    const me = this.sql.exec(`SELECT * FROM p WHERE id=?${F}`, id).toArray()[0] as any;
    const mine = (this.sql.exec(`SELECT COUNT(*) c FROM m WHERE id=?${F}`, id).one() as any).c as number;
    const myFastN = (this.sql.exec("SELECT COALESCE((SELECT c FROM (" + FAST + ") WHERE id=?),0) c", id).one() as any).c as number;
    return {
      rating, stars, troll, fast, region,
      myFast: myFastN > 0 ? one("SELECT COUNT(*) c FROM (" + FAST + ") WHERE c>?", myFastN) : 0,
      myRating: me && me.w + me.l + me.d > 0 ? one(`SELECT COUNT(*) c FROM p WHERE w+l+d>0 AND rating>?${F}`, me.rating) : 0,
      myStars: me && me.stars > 0 ? one(`SELECT COUNT(*) c FROM p WHERE stars>?${F}`, me.stars) : 0,
      myTroll: mine > 0 ? one("SELECT COUNT(*) c FROM (" + TROLL + ") WHERE c>?", mine) : 0,
      myTrollCount: (this.sql.exec("SELECT COUNT(*) c FROM m WHERE id=?", id).one() as any).c as number,
    };
  }
  /** 지역별 요약 (참가자가 있는 지역만): 참가자 수, 별 합계, 별 1등 */
  async regions(id: string) {
    const my = (this.sql.exec("SELECT region FROM p WHERE id=?", id).toArray()[0] as any)?.region ?? "";
    const list = this.sql.exec("SELECT region key, COUNT(*) players, SUM(stars) stars, (SELECT nick FROM p q WHERE q.region=p.region ORDER BY stars DESC LIMIT 1) top FROM p WHERE region<>'' GROUP BY region").toArray();
    return { my, list };
  }
}

// ───────────────────────── 대기실 ─────────────────────────
type Waiting = { id: string; nick: string; rating: number; region: string; since: number; botAt: number };
const LOCAL_FIRST_MS = 4000;   // 처음 4초는 같은 동네 사람만, 그 뒤 전국

export class Lobby extends DurableObject<Env> {
  async fetch(req: Request) {
    const id = req.headers.get("x-id")!;
    const prof = await this.env.PLAYER.get(this.env.PLAYER.idFromName(id)).profile();
    const nick = prof.nick, rating = prof.rating;
    for (const ws of this.ctx.getWebSockets(id)) { try { ws.close(4000, "다른 곳에서 접속"); } catch { } }
    const pair = new WebSocketPair();
    const now = Date.now();
    const w: Waiting = { id, nick, rating, region: prof.region ?? "", since: now, botAt: now + BOT_AFTER_MS + Math.random() * BOT_JITTER_MS };
    this.ctx.acceptWebSocket(pair[1], [id]);
    pair[1].serializeAttachment(w);
    pair[1].send(JSON.stringify({ type: "searching" }));
    await this.ctx.storage.setAlarm(now + 500);
    return new Response(null, { status: 101, webSocket: pair[0] });
  }
  async webSocketMessage() { }
  async webSocketClose(ws: WebSocket) { try { ws.close(); } catch { } }

  async alarm() {
    const now = Date.now();
    const socks = this.ctx.getWebSockets().filter(ws => ws.readyState === 1 && ws.deserializeAttachment());
    const list = socks.map(ws => ({ ws, w: ws.deserializeAttachment() as Waiting })).sort((a, b) => a.w.since - b.w.since);
    const used = new Set<WebSocket>();
    for (const a of list) {
      if (used.has(a.ws)) continue;
      const win = 100 + 40 * ((now - a.w.since) / 1000);   // 기다릴수록 점수 차를 넓게
      let best: typeof a | null = null;
      for (const b of list) {
        if (b === a || used.has(b.ws) || b.w.id === a.w.id) continue;
        // 동네 우선: 같은 동네면 바로, 다른 동네는 둘 다 4초 넘게 기다렸을 때
        const local = a.w.region !== "" && a.w.region === b.w.region;
        if (!local && (now - a.w.since < LOCAL_FIRST_MS || now - b.w.since < LOCAL_FIRST_MS)) continue;
        if (Math.abs(b.w.rating - a.w.rating) <= win && (!best || Math.abs(b.w.rating - a.w.rating) < Math.abs(best.w.rating - a.w.rating))) best = b;
      }
      if (best) {
        used.add(a.ws); used.add(best.ws);
        await this.makeRoom([a.w, best.w], [a.ws, best.ws]);
      } else if (now >= a.w.botAt) {
        used.add(a.ws);
        const tune = await this.env.PLAYER.get(this.env.PLAYER.idFromName(a.w.id)).botTuning();
        const bot = { id: "bot", nick: nickname(), rating: Math.max(600, Math.round(a.w.rating + (Math.random() * 120 - 60))), bot: true, level: tune.level, slip: tune.slip };
        await this.makeRoom([a.w, bot], [a.ws]);
      }
    }
    if (this.ctx.getWebSockets().some(ws => ws.readyState === 1 && !used.has(ws))) await this.ctx.storage.setAlarm(Date.now() + 500);
  }

  private async makeRoom(players: any[], socks: WebSocket[]) {
    const rid = this.env.ROOM.newUniqueId();
    const seats = players.map(p => ({ id: p.id, nick: p.nick, rating: p.rating, bot: !!p.bot, level: p.level ?? 0, slip: p.slip ?? 0 }));
    await this.env.ROOM.get(rid).init(seats);
    for (const ws of socks) {
      const me = (ws.deserializeAttachment() as Waiting).id;
      const opp = seats.find(s => s.id !== me)!;
      ws.serializeAttachment(null);
      ws.send(JSON.stringify({ type: "matched", room: rid.toString(), opp: { nick: opp.nick, rating: opp.rating } }));
      try { ws.close(1000, "matched"); } catch { }
    }
  }
}

// ───────────────────────── 대전방 ─────────────────────────
type Seat = { id: string; nick: string; rating: number; bot: boolean; level: number; slip: number };
type RoomState = {
  seats: Seat[]; v: number[]; own: number[]; turn: number; left: number; first: number;
  started: boolean; ended: boolean; deadline: number; botAt: number; startBy: number; createdAt: number;
  log: { by: number; cell: number; auto: boolean }[]; result?: any;
};

export class Room extends DurableObject<Env> {
  st: RoomState | null = null;
  private async load() { if (!this.st) this.st = (await this.ctx.storage.get<RoomState>("st")) ?? null; return this.st; }
  private async save() { await this.ctx.storage.put("st", this.st); }

  async init(seats: Seat[]) {
    const { v, own } = newBoard();
    const now = Date.now();
    this.st = { seats, v, own, turn: 1, left: TOTAL_MOVES, first: Math.random() < 0.5 ? 1 : 2, started: false, ended: false, deadline: 0, botAt: 0, startBy: now + START_WAIT_MS, createdAt: now, log: [] };
    this.st.turn = this.st.first;
    await this.save();
    await this.ctx.storage.setAlarm(this.st.startBy);
  }

  async fetch(req: Request) {
    const st = await this.load();
    const id = req.headers.get("x-id")!;
    if (!st) return new Response("no room", { status: 404 });
    const seat = st.seats.findIndex(s => s.id === id);
    if (seat < 0) return new Response("not your room", { status: 403 });
    for (const ws of this.ctx.getWebSockets(id)) { try { ws.close(4000, "다시 접속"); } catch { } }
    const pair = new WebSocketPair();
    this.ctx.acceptWebSocket(pair[1], [id]);
    pair[1].serializeAttachment({ seat: seat + 1 });
    pair[1].send(JSON.stringify(this.snapshot(seat + 1)));
    if (!st.started && st.seats.every(s => s.bot || this.ctx.getWebSockets(s.id).length > 0)) await this.start();
    return new Response(null, { status: 101, webSocket: pair[0] });
  }

  private snapshot(you: number) {
    const st = this.st!;
    return {
      type: st.ended ? "ended" : st.started ? "state" : "waiting", you,
      players: st.seats.map(s => ({ nick: s.nick, rating: s.rating })),
      v: st.v, own: st.own, turn: st.turn, left: st.left, first: st.first,
      deadline: st.deadline, now: Date.now(), final: st.ended ? this.resultFor(you) : undefined,
    };
  }
  private resultFor(you: number) { return this.st!.result?.[you - 1]; }
  private broadcast(make: (seat: number) => any) {
    for (const ws of this.ctx.getWebSockets()) {
      const a = ws.deserializeAttachment() as { seat: number } | null; if (!a) continue;
      try { ws.send(JSON.stringify(make(a.seat))); } catch { }
    }
  }

  private async start() {
    const st = this.st!; if (st.started) return;
    st.started = true; st.deadline = Date.now() + FIRST_TURN_MS;
    this.scheduleBot();
    await this.save();
    this.broadcast(seat => this.snapshot(seat));
    await this.armAlarm();
  }
  private seatOf(turn: number) { return this.st!.seats[turn - 1]; }
  private scheduleBot() {
    const st = this.st!, s = this.seatOf(st.turn);
    // 사람 같은 생각 시간: 보통 1~3.2초, 첫 수와 마지막 몇 수는 조금 더
    st.botAt = s.bot ? Date.now() + 900 + Math.random() * 2300 + (st.left >= TOTAL_MOVES - 1 || st.left <= 3 ? 800 : 0) : 0;
  }
  private async armAlarm() {
    const st = this.st!;
    if (st.ended) { await this.ctx.storage.setAlarm(st.createdAt + KEEP_ROOM_MS + 60000); return; }
    const next = st.started ? (st.botAt ? Math.min(st.botAt, st.deadline) : st.deadline) : st.startBy;
    // 알람이 아주 조금 일찍 울릴 때 '지금'으로 다시 맞추면 한참 늦게 울리는 일이 있어 최소 간격을 둠
    await this.ctx.storage.setAlarm(Math.max(next, Date.now() + 30));
  }

  async webSocketMessage(ws: WebSocket, msg: string | ArrayBuffer) {
    const st = await this.load(); if (!st || !st.started || st.ended) return;
    const a = ws.deserializeAttachment() as { seat: number };
    let m: any; try { m = JSON.parse(typeof msg === "string" ? msg : new TextDecoder().decode(msg)); } catch { return; }
    if (m.type === "ping") { ws.send(JSON.stringify({ type: "pong", now: Date.now() })); return; }
    if (m.type !== "move") return;
    if (a.seat !== st.turn) { ws.send(JSON.stringify({ type: "reject", reason: "차례가 아니에요" })); return; }
    const cell = m.cell | 0; if (cell < 0 || cell >= NC) return;
    await this.play(cell, false);
  }
  async webSocketClose(ws: WebSocket) { try { ws.close(); } catch { } }

  private async play(cell: number, auto: boolean) {
    const st = this.st!;
    const by = st.turn, last = st.left === 1;
    const popped = vsTap(st.v, st.own, cell, by, last);
    st.left--; st.log.push({ by, cell, auto });
    if (st.left === 0) { await this.finish(cell, by, popped); return; }
    st.turn = 3 - by; st.deadline = Date.now() + TURN_MS; this.scheduleBot();
    await this.save();
    this.broadcast(() => ({ type: "move", by, cell, auto, popped, v: st.v, own: st.own, turn: st.turn, left: st.left, deadline: st.deadline, now: Date.now() }));
    await this.armAlarm();
  }

  private async finish(cell: number, by: number, popped: number[]) {
    const st = this.st!; st.ended = true;
    const sc = [count(st.own, 1), count(st.own, 2)];
    const res: any[] = [];
    for (let k = 0; k < 2; k++) {
      const me = st.seats[k], op = st.seats[1 - k];
      const score = sc[k] > sc[1 - k] ? 1 : sc[k] < sc[1 - k] ? 0 : 0.5;
      const result = score === 1 ? "win" : score === 0 ? "lose" : "draw";
      let delta = 0, rating = me.rating;
      if (!me.bot) {
        const prof = await this.env.PLAYER.get(this.env.PLAYER.idFromName(me.id)).profile();
        delta = eloDelta(prof.rating, op.rating, score, prof.games);
        rating = await this.env.PLAYER.get(this.env.PLAYER.idFromName(me.id)).record({ at: Date.now(), opp: op.nick, oppRating: op.rating, me: sc[k], them: sc[1 - k], result, delta }, op.bot);
      }
      res.push({ result, me: sc[k], them: sc[1 - k], delta, rating });
    }
    st.result = res;
    await this.save();
    this.broadcast(seat => ({ type: "move", by, cell, auto: false, popped, v: st.v, own: st.own, turn: 0, left: 0, deadline: 0, now: Date.now() }));
    this.broadcast(seat => ({ type: "end", ...res[seat - 1] }));
    await this.armAlarm();
  }

  async alarm() {
    const st = await this.load(); if (!st) return;
    const now = Date.now() + ALARM_SLACK_MS;   // 예정보다 살짝 일찍 울려도 처리
    if (st.ended) { if (now > st.createdAt + KEEP_ROOM_MS) { for (const ws of this.ctx.getWebSockets()) { try { ws.close(1000, "끝"); } catch { } } await this.ctx.storage.deleteAll(); } return; }
    if (!st.started) { if (now >= st.startBy) await this.start(); else await this.armAlarm(); return; }
    const s = this.seatOf(st.turn);
    if (s.bot && st.botAt && now >= st.botAt) {
      await this.play(aiMove(st.v.slice(), st.own.slice(), st.turn, st.left, s.level, Math.random, s.slip), false);
    } else if (now >= st.deadline) {
      // 시간 초과: 대신 둠 (보통 컴퓨터)
      await this.play(aiMove(st.v.slice(), st.own.slice(), st.turn, st.left, 2), true);
    } else await this.armAlarm();
  }
}

// ───────────────────────── 라우터 ─────────────────────────
const ORIGINS = [/^https:\/\/([a-z0-9-]+\.)?pop-grid\.pages\.dev$/, /^http:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/];
function originOk(req: Request) { const o = req.headers.get("origin"); return !o || o === "null" || ORIGINS.some(r => r.test(o)); }

export default {
  async fetch(req: Request, env: Env): Promise<Response> {
    const url = new URL(req.url);
    if (req.method === "OPTIONS") return new Response(null, { headers: CORS });
    if (!originOk(req)) return new Response("origin", { status: 403 });
    if (url.pathname === "/register" && req.method === "POST") {
      const id = randomId(12), token = randomId(32), nick = nickname();
      const region = regionFromRequest(req);
      await env.PLAYER.get(env.PLAYER.idFromName(id)).create(id, await sha256(token), nick, region);
      return json({ id, token, nick, rating: 1000, region });
    }
    if (url.pathname === "/me") {
      const p = await auth(env, url); if (!p) return json({ error: "auth" }, 401);
      if (!p.region) { const rg = regionFromRequest(req); if (rg) { await env.PLAYER.get(env.PLAYER.idFromName(p.id)).setRegion(rg); p.region = rg; } }   // 기존 계정: 처음 한 번 IP로 지정
      return json(p);
    }
    if (url.pathname === "/clear" && req.method === "POST") {
      const p = await auth(env, url); if (!p) return json({ error: "auth" }, 401);
      let body: any; try { body = await req.json(); } catch { return json({ error: "body" }, 400); }
      const L = (LEVELS as any)[body?.level]; if (!L) return json({ error: "level" }, 400);
      const det = replayDetail(L, body.moves); if (!det.stars) return json({ error: "invalid" }, 400);
      // 시간은 클라이언트가 잰 값 (검증 불가). 사람이 낼 수 없는 값만 걸러냄: 한 수에 최소 0.12초
      const n = body.moves.length, ms = Math.min(Math.max(Number(body.ms) || 0, n * 120), 86400000);
      return json(await env.BOARD.get(env.BOARD.idFromName("main")).clear(p.id, p.nick, body.level, det.stars, n, Math.round(ms), det.pops, p.region));
    }
    if (url.pathname === "/stage") {
      const p = await auth(env, url); const lv = url.searchParams.get("level") ?? "";
      if (!(LEVELS as any)[lv]) return json({ error: "level" }, 400);
      return json(await env.BOARD.get(env.BOARD.idFromName("main")).stage(lv, p?.id ?? ""));
    }
    if (url.pathname === "/records" || url.pathname === "/rank") {
      const p = await auth(env, url); const b = env.BOARD.get(env.BOARD.idFromName("main"));
      const rg = url.searchParams.get("region") ?? "";
      if (rg && !REGION_KEYS.has(rg)) return json({ error: "region" }, 400);
      return json(url.pathname === "/rank" ? await b.rank(p?.id ?? "", rg) : await b.records(p?.id ?? ""));
    }
    if (url.pathname === "/regions") {
      const p = await auth(env, url);
      return json(await env.BOARD.get(env.BOARD.idFromName("main")).regions(p?.id ?? ""));
    }
    if (url.pathname === "/region" && req.method === "POST") {
      const p = await auth(env, url); if (!p) return json({ error: "auth" }, 401);
      let body: any; try { body = await req.json(); } catch { return json({ error: "body" }, 400); }
      if (!REGION_KEYS.has(body?.region)) return json({ error: "region" }, 400);
      // 동네 인증: 기기 위치(없으면 IP 위치)에서 가까운 동네만 설정 가능. 한국 밖 좌표는 인정하지 않음
      const lat = Number(body.lat), lon = Number(body.lon);
      const hasGps = isFinite(lat) && isFinite(lon) && lat > 32 && lat < 39.5 && lon > 124 && lon < 132.5;
      const ipRegion = regionFromRequest(req);
      const allowed = hasGps ? regionsNear(lat, lon) : ipRegion ? [ipRegion] : [];
      if (!allowed.includes(body.region)) return json({ ok: false, error: hasGps ? "far" : "nolocation", allowed }, 403);
      await env.PLAYER.get(env.PLAYER.idFromName(p.id)).setRegion(body.region);
      return json({ ok: true, region: body.region });
    }
    if (url.pathname === "/match" || url.pathname.startsWith("/room/")) {
      if (req.headers.get("upgrade") !== "websocket") return new Response("websocket only", { status: 426 });
      const p = await auth(env, url); if (!p) return new Response("auth", { status: 401 });
      const h = new Headers(req.headers); h.set("x-id", p.id);   // 한글 닉네임은 헤더에 못 실으므로 각 DO가 Player에서 읽음
      if (url.pathname === "/match") return env.LOBBY.get(env.LOBBY.idFromName("main")).fetch(new Request(req, { headers: h }));
      let rid: DurableObjectId; try { rid = env.ROOM.idFromString(url.pathname.slice(6)); } catch { return new Response("room", { status: 404 }); }
      return env.ROOM.get(rid).fetch(new Request(req, { headers: h }));
    }
    if (url.pathname === "/") return json({ ok: true, name: "pop-grid-server" });
    return new Response("not found", { status: 404, headers: CORS });
  },
};
