// Galaxy Raid multiplayer: talks to the CashWorld server's live connection (socket.io, loaded by the game page).
// Messages come back to Unity as "event|json" through SendMessage(<object>, "OnNet", ...).
mergeInto(LibraryManager.library, {
  CWMP_Connect: function (tokenPtr, objPtr) {
    var token = UTF8ToString(tokenPtr), obj = UTF8ToString(objPtr);
    if (typeof io === 'undefined') { console.warn('[CashWorld] multiplayer: socket client not loaded'); return 0; }
    if (window.__cwmp) { try { window.__cwmp.disconnect(); } catch (e) {} }
    var s = io({ auth: { token: token }, transports: ['websocket', 'polling'] });
    window.__cwmp = s;
    var send = function (ev, d) { try { SendMessage(obj, 'OnNet', ev + '|' + JSON.stringify(d || {})); } catch (e) {} };
    s.on('connect', function () { send('connect', {}); s.emit('galaxy:join'); });   // also re-joins after a reconnect
    s.on('disconnect', function () { send('disconnect', {}); });
    ['galaxy:seated', 'galaxy:players', 'galaxy:tap'].forEach(function (e) { s.on(e, function (d) { send(e, d); }); });
    return 1;
  },
  CWMP_Tap: function (x, y) {
    if (window.__cwmp && window.__cwmp.connected) window.__cwmp.emit('galaxy:tap', { x: x, y: y });
  },
  CWMP_Close: function () {
    if (window.__cwmp) { try { window.__cwmp.disconnect(); } catch (e) {} window.__cwmp = null; }
  }
});
