(function () {
  "use strict";

  var G = window.GRAPH;
  var details = document.getElementById("details");
  if (!G || !G.nodes) {
    details.innerHTML = "<div class='empty'>Нет данных. Запустите <code>generator\\graph\\build-graph.cmd</code>.</div>";
    return;
  }

  var NS = "http://www.w3.org/2000/svg";
  var svg = document.getElementById("canvas");
  var scene = document.getElementById("scene");
  var bandsLayer = document.getElementById("bands");
  var edgesLayer = document.getElementById("edges");
  var wiresLayer = document.getElementById("wires");
  var nodesLayer = document.getElementById("nodes");
  var stats = document.getElementById("stats");
  var search = document.getElementById("search");
  var sheetSel = document.getElementById("sheet");

  var NODE_W = 260;
  var X_GAP = 42;
  var Y_GAP = 18;
  var TOP = 50;
  var LEFT = 40;

  var BUILTINS = {
    EQ: 1, SUB: 1, DIV: 1, ADD: 1, MUL: 1, MOVE: 1, LT: 1, LE: 1, GE: 1,
    AND: 1, OR: 1, NUMBITS: 1
  };
  var PHYSICAL = { PRESS_DYN: 1, LOCKED: 1, FOLLOW: 1 };

  var nodeById = {};
  var nodeEls = {};
  var incoming = {};
  var outgoing = {};
  var selected = null;
  var selectedId = null;
  var selectedEdge = null;

  // --- режим правки связей ---
  var editMode = false;
  var pending = null;          // { node, port, signal }
  var changes = {};            // coord|port -> { coord, port, signal, inverted }
  var history = [];            // снимки для отмены
  var originalInputs = {};     // coord|port -> исходное значение
  var isHttp = location.protocol === "http:" || location.protocol === "https:";

  G.nodes.forEach(function (n) {
    nodeById[n.id] = n;
    (n.inputs || []).forEach(function (p) {
      originalInputs[n.coord + "|" + p.port] = { signal: p.signal || "", inverted: !!p.inverted };
    });
  });

  function esc(s) {
    return String(s == null ? "" : s).replace(/[&<>"]/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c];
    });
  }

  function el(name, attrs, text) {
    var e = document.createElementNS(NS, name);
    if (attrs) Object.keys(attrs).forEach(function (k) { e.setAttribute(k, attrs[k]); });
    if (text != null) e.textContent = text;
    return e;
  }

  function metaLines(n) {
    var lines = [];
    (n.params || []).forEach(function (p) {
      lines.push("P: " + p.name + (p.value ? "=" + p.value : ""));
    });
    var st = n.state || [];
    if (st.length > 4) lines.push("S: " + st[0].name + "…" + st[st.length - 1].name);
    else st.forEach(function (s) { lines.push("S: " + s.name + (s.value ? "=" + s.value : "")); });
    return lines;
  }

  function nodeHeight(n) {
    var pins = Math.max((n.inputs || []).length, (n.outputs || []).length, 1);
    return 34 + metaLines(n).length * 13 + pins * 16 + 10;
  }

  function pinTop(n) { return 34 + metaLines(n).length * 13 + 6; }

  function headerClass(n) {
    if (PHYSICAL[n.type]) return "hdr physical";
    if (BUILTINS[n.type]) return "hdr";
    return "hdr template";
  }

  function truncate(s, n) {
    s = String(s == null ? "" : s);
    return s.length > n ? s.slice(0, n - 1) + "…" : s;
  }

  // ---------- layout: по координатам исходного проекта ----------
  // Координата CONTROL — C<лист, 2 цифры><блок, 3 цифры>, например C02001.
  // Это координата блока в исходном проекте, а не порядок обхода связей.
  function coordParts(n) {
    var m = String(n.coord || "").match(/^C(\d{2})(\d{3})$/);
    if (m) return { sheet: +m[1], block: +m[2] };
    return { sheet: 999, block: 999999 };
  }

  var bySheet = {};
  G.nodes.forEach(function (n) {
    var p = coordParts(n);
    n._sheetNum = p.sheet;
    n._blockNum = p.block;
    var key = n.sheet || ("0" + p.sheet).slice(-2);
    if (!bySheet[key]) bySheet[key] = [];
    bySheet[key].push(n);
  });

  var BAND_LABEL_W = 104;
  var BAND_GAP = 48;
  var MAX_PER_ROW = 12;
  var bands = [];

  var cursorY = TOP;
  Object.keys(bySheet).sort(function (a, b) { return (+a) - (+b); }).forEach(function (key) {
    var group = bySheet[key].sort(function (a, b) {
      return (a._blockNum - b._blockNum) ||
             String(a.coord || "").localeCompare(String(b.coord || "")) ||
             String(a.id || "").localeCompare(String(b.id || ""));
    });

    var bandTop = cursorY;
    var rowTop = bandTop;
    var rowH = 0;
    var x = LEFT + BAND_LABEL_W;
    var maxRight = x;

    group.forEach(function (n, i) {
      if (i > 0 && i % MAX_PER_ROW === 0) {
        rowTop += rowH + Y_GAP;
        rowH = 0;
        x = LEFT + BAND_LABEL_W;
      }
      n._w = NODE_W;
      n._h = nodeHeight(n);
      n._x = x;
      n._y = rowTop;
      x += NODE_W + X_GAP;
      if (n._h > rowH) rowH = n._h;
      if (x - X_GAP > maxRight) maxRight = x - X_GAP;
    });

    var bandBottom = rowTop + rowH;
    bands.push({
      sheet: key,
      y: bandTop,
      h: Math.max(bandBottom - bandTop, 40),
      right: maxRight,
      count: group.length
    });
    cursorY = bandBottom + BAND_GAP;
  });

  bands.forEach(function (b) {
    var band = el("g", { "class": "band", "data-sheet": b.sheet });
    band.appendChild(el("rect", {
      x: LEFT - 16, y: b.y - 30,
      width: (b.right - LEFT) + BAND_LABEL_W + 32,
      height: b.h + 42, rx: 8, "class": "band-box"
    }));
    band.appendChild(el("text", {
      x: LEFT - 4, y: b.y - 10, "class": "band-label"
    }, "Лист " + b.sheet + " · " + b.count + " бл."));
    bandsLayer.appendChild(band);
  });

  G.nodes.forEach(function (n) {
    var pt = pinTop(n);
    n._inPin = {};
    (n.inputs || []).forEach(function (p, i) { n._inPin[p.port] = { x: n._x, y: n._y + pt + i * 16 + 8 }; });
    n._outPin = {};
    (n.outputs || []).forEach(function (p, i) { n._outPin[p.port] = { x: n._x + n._w, y: n._y + pt + i * 16 + 8 }; });
  });

  // ---------- связи ----------
  function isLiteralSignal(s) { return /^[0-9-]/.test(s); }
  function hasOperator(s) { return /[=><#]/.test(s); }
  function edgeKey(e) {
    return e.from + "|" + e.fromPort + "|" + e.to + "|" + e.toPort + "|" + e.signal;
  }

  function rebuildEdges() {
    var producers = {};
    G.nodes.forEach(function (n) {
      (n.outputs || []).forEach(function (o) {
        if (!o.signal) return;
        if (!producers[o.signal]) producers[o.signal] = [];
        producers[o.signal].push({ node: n.id, port: o.port });
      });
    });

    G.edges = [];
    incoming = {};
    outgoing = {};
    var externals = {};
    var multiple = 0;
    Object.keys(producers).forEach(function (s) { if (producers[s].length > 1) multiple++; });

    G.nodes.forEach(function (n) {
      (n.inputs || []).forEach(function (p) {
        var signal = p.signal || "";
        if (signal.length === 0) { p.kind = "empty"; return; }
        if (isLiteralSignal(signal)) { p.kind = "constant"; return; }
        if (hasOperator(signal)) { p.kind = "expression"; return; }

        var list = producers[signal];
        if (list && list.length) {
          p.kind = list.length > 1 ? "multiple" : "edge";
          list.forEach(function (prod) {
            var e = {
              from: prod.node, fromPort: prod.port,
              to: n.id, toPort: p.port,
              signal: signal, inverted: !!p.inverted,
              multiple: list.length > 1
            };
            G.edges.push(e);
            if (!incoming[e.to]) incoming[e.to] = [];
            incoming[e.to].push(e);
            if (!outgoing[e.from]) outgoing[e.from] = [];
            outgoing[e.from].push(e);
          });
        } else {
          p.kind = "external";
          externals[signal] = 1;
        }
      });
    });
    G.stats.edges = G.edges.length;
    G.stats.externals = Object.keys(externals).length;
    G.stats.multipleDrivers = multiple;
  }

  function renderEdges() {
    edgesLayer.innerHTML = "";
    G.edges.forEach(function (e) {
      var a = nodeById[e.from], b = nodeById[e.to];
      if (!a || !b) return;
      var p1 = a._outPin && a._outPin[e.fromPort];
      var p2 = b._inPin && b._inPin[e.toPort];
      if (!p1 || !p2) return;
      var d = "M " + p1.x + " " + p1.y + " C " + (p1.x + 70) + " " + p1.y + ", " +
              (p2.x - 70) + " " + p2.y + ", " + p2.x + " " + p2.y;
      var cls = "edge" + (e.multiple ? " multiple" : "") + (e.inverted ? " inverted" : "");
      if (selectedEdge && edgeKey(selectedEdge) === edgeKey(e)) cls += " selected";
      var path = el("path", { d: d, "class": cls });
      path.appendChild(el("title", null, (e.signal || "") + (e.inverted ? " (инверсия)" : "")));
      path.__from = e.from;
      path.__to = e.to;
      path.__edge = e;
      path.addEventListener("click", function (ev) {
        if (!editMode) return;
        ev.stopPropagation();
        selectEdge(e);
      });
      edgesLayer.appendChild(path);
    });
  }

  function selectEdge(e) {
    selectedEdge = e;
    selectedId = null;
    if (selected) { selected.classList.remove("selected"); selected = null; }
    renderEdges();
    showEdgeDetails(e);
  }

  function showEdgeDetails(e) {
    var a = nodeById[e.from], b = nodeById[e.to];
    if (!a || !b) return;
    var html = "<h2>Связь <span class='mono'>" + esc(e.signal) + "</span></h2>";
    html += "<div class='sub'>" + esc(a.coord) + " : " + esc(e.fromPort) +
            " → " + esc(b.coord) + " : " + esc(e.toPort) +
            (e.inverted ? " · инверсия" : "") + "</div>";
    html += "<p>Вход блока <b>" + esc(b.coord) + "</b>, порт <b>" + esc(e.toPort) + "</b>.</p>";
    html += "<button id='unlink-edge'>Удалить связь</button>";
    details.innerHTML = html;
    var btn = document.getElementById("unlink-edge");
    if (btn) btn.addEventListener("click", function () { disconnectInput(b, e.toPort); });
  }

  // ---------- узлы ----------
  function pinKindClass(kind) {
    return kind === "external" ? "ext" : kind === "constant" ? "const" :
           kind === "expression" ? "expr" : kind === "multiple" ? "multi" : "in";
  }

  function addPin(g, n, p, dir, cy) {
    var x = dir === "out" ? n._w : 0;
    var kind = p.kind || (p.signal ? "unresolved" : "empty");
    var cls = dir === "out" ? "out" : pinKindClass(kind);
    g.appendChild(el("circle", { cx: x, cy: cy, r: 3, "class": "pin " + cls }));
    var hit = el("circle", {
      cx: x, cy: cy, r: 10, "class": "pin-hit",
      "data-node": n.id, "data-port": p.port, "data-dir": dir
    });
    hit.__node = n;
    hit.__port = p.port;
    hit.__dir = dir;
    hit.addEventListener("click", function (ev) {
      if (!editMode) return;
      ev.stopPropagation();
      if (dir === "out") startWire(n, p);
      else finishWire(n, p);
    });
    g.appendChild(hit);
  }

  function renderNodes() {
    nodesLayer.innerHTML = "";
    nodeEls = {};
    G.nodes.forEach(function (n) {
      var g = el("g", { "class": "node", transform: "translate(" + n._x + "," + n._y + ")", "data-id": n.id });
      if (n.id === selectedId) g.classList.add("selected");
      g.appendChild(el("rect", { x: 0, y: 0, width: n._w, height: n._h, rx: 4, "class": "box" }));
      g.appendChild(el("rect", { x: 0, y: 0, width: n._w, height: 34, rx: 4, "class": headerClass(n) }));
      g.appendChild(el("text", { x: 8, y: 14, "class": "type" }, truncate(n.type, 20)));
      g.appendChild(el("text", { x: n._w - 8, y: 14, "class": "coord", "text-anchor": "end" }, n.coord || ""));
      if (n.name) g.appendChild(el("text", { x: 8, y: 27, "class": "name" }, truncate(n.name, 34)));

      metaLines(n).forEach(function (line, i) {
        g.appendChild(el("text", { x: 8, y: 46 + i * 13, "class": "meta" }, truncate(line, 44)));
      });

      var pt = pinTop(n);
      (n.inputs || []).forEach(function (p, i) {
        var cy = pt + i * 16 + 8;
        var kind = p.kind || (p.signal ? "unresolved" : "empty");
        addPin(g, n, p, "in", cy);
        g.appendChild(el("text", { x: 8, y: cy + 3, "class": "port", fill: "var(--in)" }, truncate(p.port, 12)));
        g.appendChild(el("text", { x: 48, y: cy + 3, "class": "sig" }, truncate(p.signal || "—", 25)));
        g.appendChild(el("title", null, p.port + " ← " + (p.signal || "—") + " [" + kind + "]"));
      });

      (n.outputs || []).forEach(function (p, i) {
        var cy = pt + i * 16 + 8;
        addPin(g, n, p, "out", cy);
        g.appendChild(el("text", { x: n._w - 8, y: cy + 3, "class": "port", fill: "var(--out)", "text-anchor": "end" }, truncate(p.port, 12)));
        g.appendChild(el("text", { x: n._w - 48, y: cy + 3, "class": "sig", "text-anchor": "end" }, truncate(p.signal || "—", 25)));
        g.appendChild(el("title", null, p.port + " → " + (p.signal || "—")));
      });

      g.addEventListener("click", function (ev) {
        ev.stopPropagation();
        if (moved) return;
        select(n, g);
      });
      nodeEls[n.id] = g;
      nodesLayer.appendChild(g);
    });
  }

  // ---------- действия редактора ----------
  function outputSignal(n, port) {
    var o = (n.outputs || []).filter(function (x) { return x.port === port; })[0];
    if (!o) return "";
    if (o.signal) return o.signal;
    return BUILTINS[n.type] ? n.coord : n.coord + "_" + port;
  }

  function startWire(n, p) {
    var signal = outputSignal(n, p.port);
    if (!signal) return;
    pending = { node: n, port: p.port, signal: signal };
    svg.classList.add("wiring");
    updatePendingPath(null);
  }

  function cancelWire() {
    pending = null;
    svg.classList.remove("wiring");
    wiresLayer.innerHTML = "";
  }

  function toWorld(evt) {
    var r = svg.getBoundingClientRect();
    return { x: (evt.clientX - r.left - tx) / scale, y: (evt.clientY - r.top - ty) / scale };
  }

  function updatePendingPath(pt) {
    wiresLayer.innerHTML = "";
    if (!pending) return;
    var src = pending.node._outPin && pending.node._outPin[pending.port];
    if (!src) return;
    var end = pt || src;
    var d = "M " + src.x + " " + src.y + " C " + (src.x + 70) + " " + src.y + ", " +
            (end.x - 70) + " " + end.y + ", " + end.x + " " + end.y;
    wiresLayer.appendChild(el("path", { d: d, "class": "wire-pending" }));
  }

  function finishWire(n, p) {
    if (!pending) return;
    if (pending.node === n) { cancelWire(); return; }
    var inp = (n.inputs || []).filter(function (x) { return x.port === p.port; })[0];
    if (!inp) { cancelWire(); return; }

    pushHistory(n, p.port);
    inp.signal = pending.signal;
    inp.inverted = false;
    markChange(n, p.port);
    cancelWire();
    renderAll();
    select(n, nodeEls[n.id]);
  }

  function disconnectInput(n, port) {
    var inp = (n.inputs || []).filter(function (x) { return x.port === port; })[0];
    if (!inp) return;
    pushHistory(n, port);
    // У встроенного блока пустой вход — ошибка генератора, поэтому ставим 0.
    inp.signal = BUILTINS[n.type] ? "0" : "";
    inp.inverted = false;
    markChange(n, port);
    renderAll();
    select(n, nodeEls[n.id]);
  }

  function inputText(p) {
    return (p.inverted ? "@" : "") + (p.signal || "");
  }

  // Ручной ввод сигнала/константы во вход. "@СИГНАЛ" — инверсия.
  function applyInputValue(n, port, raw) {
    var inp = (n.inputs || []).filter(function (x) { return x.port === port; })[0];
    if (!inp) return;
    var v = String(raw == null ? "" : raw).trim();
    if (v === "@") v = "";
    if (v === "") { disconnectInput(n, port); return; }
    if (v === inputText(inp)) return;
    pushHistory(n, port);
    inp.inverted = v.charAt(0) === "@";
    inp.signal = inp.inverted ? v.substring(1).trim() : v;
    markChange(n, port);
    renderAll();
    select(n, nodeEls[n.id]);
  }

  function pushHistory(n, port) {
    var inp = (n.inputs || []).filter(function (x) { return x.port === port; })[0];
    if (!inp) return;
    history.push({
      nodeId: n.id, coord: n.coord, port: port,
      before: { signal: inp.signal || "", inverted: !!inp.inverted }
    });
  }

  function markChange(n, port) {
    var inp = (n.inputs || []).filter(function (x) { return x.port === port; })[0];
    if (!inp) return;
    var key = n.coord + "|" + port;
    var orig = originalInputs[key] || { signal: "", inverted: false };
    if ((inp.signal || "") === orig.signal && !!inp.inverted === !!orig.inverted) delete changes[key];
    else changes[key] = { coord: n.coord, port: port, signal: inp.signal || "", inverted: !!inp.inverted };
    updateDirty();
  }

  function undo() {
    var h = history.pop();
    if (!h) return;
    var n = nodeById[h.nodeId];
    var inp = n && (n.inputs || []).filter(function (x) { return x.port === h.port; })[0];
    if (!n || !inp) return;
    inp.signal = h.before.signal;
    inp.inverted = h.before.inverted;
    markChange(n, h.port);
    renderAll();
    if (nodeEls[n.id]) select(n, nodeEls[n.id]);
  }

  function updateDirty() {
    var count = Object.keys(changes).length;
    var save = document.getElementById("save");
    var undoBtn = document.getElementById("undo");
    save.disabled = count === 0;
    undoBtn.disabled = history.length === 0;
    save.textContent = count ? "Сохранить (" + count + ")" : "Сохранить";
  }

  function renderAll() {
    rebuildEdges();
    renderEdges();
    renderNodes();
    applyFilter();
    updateStats();
  }

  function updateStats() {
    stats.textContent = G.stats.nodes + " блоков · " + G.stats.edges + " связей · " +
      G.stats.externals + " внешних · " + G.stats.multipleDrivers + " мультидрайверов";
  }

  // ---------- сохранение ----------
  function saveChanges() {
    var list = Object.keys(changes).map(function (k) { return changes[k]; });
    if (list.length === 0) return;

    if (!isHttp) {
      var blob = new Blob([JSON.stringify({ changes: list }, null, 2)], { type: "application/json" });
      var a = document.createElement("a");
      a.href = URL.createObjectURL(blob);
      a.download = "gnrc-changes.json";
      a.click();
      setTimeout(function () { URL.revokeObjectURL(a.href); }, 1000);
      details.innerHTML = "<div class='empty'>Изменения скачаны в <code>gnrc-changes.json</code>. " +
        "Для записи в GNRC запустите <code>generator\\editor\\serve.cmd</code> и откройте " +
        "<code>http://127.0.0.1:8765/</code>.</div>";
      return;
    }

    var save = document.getElementById("save");
    save.disabled = true;
    save.textContent = "Сохранение…";
    fetch("/api/apply", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ changes: list })
    }).then(function (r) { return r.json().then(function (j) { return { status: r.status, body: j }; }); })
      .then(function (res) {
        if (!res.body.ok) throw new Error(res.body.error || ("HTTP " + res.status));
        window.location.reload();
      })
      .catch(function (err) {
        updateDirty();
        details.innerHTML = "<div class='empty'>Не удалось сохранить: " + esc(err.message) + "</div>";
      });
  }

  rebuildEdges();
  renderEdges();
  renderNodes();

  // ---------- details ----------
  function pill(kind) {
    return "<span class='pill " + kind + "'>" + kind + "</span>";
  }

  function select(n, g) {
    if (selected) selected.classList.remove("selected");
    selected = g;
    selectedId = n.id;
    selectedEdge = null;
    g.classList.add("selected");
    var inEdges = incoming[n.id] || [];
    var outEdges = outgoing[n.id] || [];
    var html = "<h2>" + esc(n.type) + " <span class='mono'>" + esc(n.coord) + "</span></h2>";
    html += "<div class='sub'>" + esc(n.name || "—") + " · лист " + esc(n.sheet || "—") +
            " · блок " + esc(n.block || "—") + "</div>";
    if (n.passport) html += "<div><a href='" + esc(n.passport) + "' target='_blank'>паспорт шаблона</a></div>";

    html += "<h3>Входы</h3><table><tr><th>порт</th><th>сигнал</th><th>тип</th><th>от</th></tr>";
    (n.inputs || []).forEach(function (p) {
      var from = inEdges.filter(function (e) { return e.toPort === p.port; })
                        .map(function (e) { return e.from; }).join(", ");
      var kind = p.kind || (p.signal ? "unresolved" : "empty");
      var sig = inputText(p);
      var cell = editMode
        ? "<input class='sig-input' data-port='" + esc(p.port) + "' value=\"" + esc(sig) +
          "\" title='Введите сигнал, константу или @СИГНАЛ для инверсии. Enter — применить.'>"
        : esc(sig || "—");
      html += "<tr><td class='mono'>" + esc(p.port) + "</td><td class='mono'>" + cell +
              "</td><td>" + pill(kind) +
              (editMode ? " <button class='unlink' data-port='" + esc(p.port) + "' title='Отключить вход'>×</button>" : "") +
              "</td><td class='mono'>" + esc(from || "—") + "</td></tr>";
    });
    html += "</table>";
    if (editMode) {
      html += "<div class='edit-hint'>Правка: впишите сигнал в поле входа и нажмите Enter; " +
              "или потяните от выхода <b>→</b> к входу. <code>@</code> перед именем — инверсия. " +
              "Клик по связи — удалить.</div>";
    }

    html += "<h3>Выходы</h3><table><tr><th>порт</th><th>сигнал</th><th>потребители</th></tr>";
    (n.outputs || []).forEach(function (p) {
      var to = outEdges.filter(function (e) { return e.fromPort === p.port; })
                       .map(function (e) { return e.to; }).join(", ");
      html += "<tr><td class='mono'>" + esc(p.port) + "</td><td class='mono'>" + esc(p.signal || "—") +
              "</td><td class='mono'>" + esc(to || "—") + "</td></tr>";
    });
    html += "</table>";

    if ((n.params || []).length) {
      html += "<h3>Параметры</h3><table>";
      n.params.forEach(function (p) {
        html += "<tr><td class='mono'>" + esc(p.name) + "</td><td class='mono'>" + esc(p.value || "—") + "</td></tr>";
      });
      html += "</table>";
    }
    if ((n.state || []).length) {
      html += "<h3>Состояние</h3><table>";
      n.state.forEach(function (p) {
        html += "<tr><td class='mono'>" + esc(p.name) + "</td><td class='mono'>" + esc(p.value || "—") + "</td></tr>";
      });
      html += "</table>";
    }
    details.innerHTML = html;
    Array.prototype.forEach.call(details.querySelectorAll(".unlink"), function (btn) {
      btn.addEventListener("click", function (ev) {
        ev.stopPropagation();
        disconnectInput(n, btn.getAttribute("data-port"));
      });
    });
    Array.prototype.forEach.call(details.querySelectorAll(".sig-input"), function (inpEl) {
      inpEl.addEventListener("change", function (ev) {
        ev.stopPropagation();
        applyInputValue(n, inpEl.getAttribute("data-port"), inpEl.value);
      });
      inpEl.addEventListener("keydown", function (ev) {
        if (ev.key === "Enter") {
          ev.preventDefault();
          inpEl.blur();
        }
      });
    });
  }

  // ---------- filter ----------
  function applyFilter() {
    var q = search.value.trim().toLowerCase();
    var sheet = sheetSel.value;
    G.nodes.forEach(function (n) {
      var g = nodeEls[n.id];
      var hay = [n.id, n.type, n.name, n.coord, n.sheet].concat(
        (n.inputs || []).map(function (p) { return p.port + " " + p.signal; }),
        (n.outputs || []).map(function (p) { return p.port + " " + p.signal; })
      ).join(" ").toLowerCase();
      var match = (!q || hay.indexOf(q) >= 0) && (!sheet || n.sheet === sheet);
      g.classList.toggle("dim", !match);
      g.__match = match;
    });
    Array.prototype.forEach.call(bandsLayer.childNodes, function (band) {
      band.classList.toggle("dim", !!sheet && band.getAttribute("data-sheet") !== sheet);
    });
    Array.prototype.forEach.call(edgesLayer.childNodes, function (path) {
      var a = nodeEls[path.__from], b = nodeEls[path.__to];
      var hide = (a && a.classList.contains("dim")) || (b && b.classList.contains("dim"));
      path.classList.toggle("dim", !!hide);
    });
  }

  // ---------- pan / zoom ----------
  var scale = 1, tx = 0, ty = 0, drag = null, moved = false;
  function applyTransform() {
    scene.setAttribute("transform", "translate(" + tx + "," + ty + ") scale(" + scale + ")");
  }
  function fit() {
    var rect = svg.getBoundingClientRect();
    var minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
    G.nodes.forEach(function (n) {
      minX = Math.min(minX, n._x); minY = Math.min(minY, n._y);
      maxX = Math.max(maxX, n._x + n._w); maxY = Math.max(maxY, n._y + n._h);
    });
    scale = Math.min((rect.width - 60) / (maxX - minX), (rect.height - 60) / (maxY - minY), 1.1);
    tx = (rect.width - (maxX - minX) * scale) / 2 - minX * scale;
    ty = (rect.height - (maxY - minY) * scale) / 2 - minY * scale;
    applyTransform();
  }
  function zoomAt(factor, mx, my) {
    var wx = (mx - tx) / scale, wy = (my - ty) / scale;
    scale *= factor;
    scale = Math.max(0.05, Math.min(3, scale));
    tx = mx - wx * scale;
    ty = my - wy * scale;
    applyTransform();
  }

  svg.addEventListener("mousedown", function (e) {
    if (e.button !== 0) return;
    drag = { x: e.clientX, y: e.clientY, tx: tx, ty: ty };
    moved = false;
    svg.classList.add("dragging");
  });
  window.addEventListener("mousemove", function (e) {
    if (pending) updatePendingPath(toWorld(e));
    if (!drag) return;
    var dx = e.clientX - drag.x, dy = e.clientY - drag.y;
    if (Math.abs(dx) + Math.abs(dy) > 3) moved = true;
    tx = drag.tx + dx; ty = drag.ty + dy;
    applyTransform();
  });
  window.addEventListener("mouseup", function () {
    drag = null;
    setTimeout(function () { moved = false; }, 50);
    svg.classList.remove("dragging");
  });
  svg.addEventListener("wheel", function (e) {
    e.preventDefault();
    var rect = svg.getBoundingClientRect();
    zoomAt(e.deltaY < 0 ? 1.12 : 1 / 1.12, e.clientX - rect.left, e.clientY - rect.top);
  }, { passive: false });
  svg.addEventListener("click", function () { if (!moved && pending) cancelWire(); });

  function setEditMode(on) {
    editMode = on;
    document.body.classList.toggle("editing", on);
    document.getElementById("edit").textContent = on ? "Выход из правки" : "Правка";
    cancelWire();
    if (selectedId && nodeEls[selectedId]) select(nodeById[selectedId], nodeEls[selectedId]);
    else if (selectedEdge) renderEdges();
    updateDirty();
  }

  document.getElementById("edit").addEventListener("click", function () {
    setEditMode(!editMode);
  });
  document.getElementById("save").addEventListener("click", saveChanges);
  document.getElementById("undo").addEventListener("click", undo);

  document.getElementById("fit").addEventListener("click", fit);
  document.getElementById("zoom-in").addEventListener("click", function () {
    var r = svg.getBoundingClientRect(); zoomAt(1.2, r.width / 2, r.height / 2);
  });
  document.getElementById("zoom-out").addEventListener("click", function () {
    var r = svg.getBoundingClientRect(); zoomAt(1 / 1.2, r.width / 2, r.height / 2);
  });
  search.addEventListener("input", applyFilter);
  sheetSel.addEventListener("change", applyFilter);

  var helpModal = document.getElementById("help-modal");
  function openHelp() { helpModal.classList.remove("hidden"); }
  function closeHelp() { helpModal.classList.add("hidden"); }
  document.getElementById("help").addEventListener("click", openHelp);
  document.getElementById("help-close").addEventListener("click", closeHelp);
  helpModal.addEventListener("click", function (e) { if (e.target === helpModal) closeHelp(); });
  document.addEventListener("keydown", function (e) {
    if (e.key === "Escape") { closeHelp(); cancelWire(); }
    if ((e.key === "Delete" || e.key === "Backspace") && editMode && !pending) {
      if (selectedEdge) {
        var to = nodeById[selectedEdge.to];
        if (to) { e.preventDefault(); disconnectInput(to, selectedEdge.toPort); }
      }
    }
  });
  if (new URLSearchParams(window.location.search).get("help") === "1") openHelp();

  // ---------- init ----------
  var sheets = {};
  G.nodes.forEach(function (n) { if (n.sheet) sheets[n.sheet] = 1; });
  Object.keys(sheets).sort().forEach(function (s) {
    var o = document.createElement("option");
    o.value = s; o.textContent = "Лист " + s;
    sheetSel.appendChild(o);
  });

  stats.textContent = G.stats.nodes + " блоков · " + G.stats.edges + " связей · " +
    G.stats.externals + " внешних · " + G.stats.multipleDrivers + " мультидрайверов";
  scale = 0.8;
  tx = 20;
  ty = 20;

  var pre = new URLSearchParams(window.location.search).get("select");
  if (pre && nodeEls[pre]) {
    var n0 = nodeById[pre];
    var r0 = svg.getBoundingClientRect();
    tx = r0.width / 2 - (n0._x + n0._w / 2) * scale;
    ty = r0.height / 2 - (n0._y + n0._h / 2) * scale;
    select(n0, nodeEls[pre]);
  }
  applyTransform();
})();
