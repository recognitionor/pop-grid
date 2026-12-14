// 브라우저 WebSocket 다리. C#이 매 프레임 PGWS_Poll로 받은 메시지를 꺼내 감 (콜백 없이 단순하게).
mergeInto(LibraryManager.library, {
  PGWS_Open: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    if (!window.__pgws) window.__pgws = { next: 1, socks: {} };
    var id = window.__pgws.next++;
    var s = { ws: null, q: [], state: 0, code: 0 };
    try {
      s.ws = new WebSocket(url);
      s.ws.onopen = function () { s.state = 1; };
      s.ws.onmessage = function (e) { if (typeof e.data === "string") s.q.push(e.data); };
      s.ws.onclose = function (e) { s.state = 3; s.code = e.code; };
      s.ws.onerror = function () { if (s.state !== 3) s.state = 3; };
    } catch (e) { s.state = 3; }
    window.__pgws.socks[id] = s;
    return id;
  },
  PGWS_State: function (id) { var s = window.__pgws && window.__pgws.socks[id]; return s ? s.state : 3; },
  PGWS_Code: function (id) { var s = window.__pgws && window.__pgws.socks[id]; return s ? s.code : 0; },
  PGWS_Send: function (id, msgPtr) { var s = window.__pgws && window.__pgws.socks[id]; if (s && s.state === 1) s.ws.send(UTF8ToString(msgPtr)); },
  PGWS_Poll: function (id) {
    var s = window.__pgws && window.__pgws.socks[id];
    if (!s || s.q.length === 0) return null;
    var str = s.q.shift();
    var size = lengthBytesUTF8(str) + 1, buf = _malloc(size);
    stringToUTF8(str, buf, size);
    return buf;
  },
  PGWS_Close: function (id) { var s = window.__pgws && window.__pgws.socks[id]; if (s) { try { s.ws.close(); } catch (e) {} delete window.__pgws.socks[id]; } }
});
