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

  G.nodes.forEach(function (n) { nodeById[n.id] = n; });
  G.edges.forEach(function (e) {
    if (!incoming[e.to]) incoming[e.to] = [];
    incoming[e.to].push(e);
    if (!outgoing[e.from]) outgoing[e.from] = [];
    outgoing[e.from].push(e);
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

  // ---------- edges ----------
  G.edges.forEach(function (e) {
    var a = nodeById[e.from], b = nodeById[e.to];
    if (!a || !b) return;
    var p1 = a._outPin && a._outPin[e.fromPort];
    var p2 = b._inPin && b._inPin[e.toPort];
    if (!p1 || !p2) return;
    var d = "M " + p1.x + " " + p1.y + " C " + (p1.x + 70) + " " + p1.y + ", " +
            (p2.x - 70) + " " + p2.y + ", " + p2.x + " " + p2.y;
    var cls = "edge" + (e.multiple ? " multiple" : "") + (e.inverted ? " inverted" : "");
    var path = el("path", { d: d, "class": cls });
    path.appendChild(el("title", null, (e.signal || "") + (e.inverted ? " (инверсия)" : "")));
    path.__from = e.from;
    path.__to = e.to;
    edgesLayer.appendChild(path);
  });

  // ---------- nodes ----------
  G.nodes.forEach(function (n) {
    var g = el("g", { "class": "node", transform: "translate(" + n._x + "," + n._y + ")", "data-id": n.id });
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
      var pinCls = kind === "external" ? "ext" : kind === "constant" ? "const" :
                   kind === "expression" ? "expr" : kind === "multiple" ? "multi" : "in";
      g.appendChild(el("circle", { cx: 0, cy: cy, r: 3, "class": "pin " + pinCls }));
      g.appendChild(el("text", { x: 8, y: cy + 3, "class": "port", fill: "var(--in)" }, truncate(p.port, 12)));
      g.appendChild(el("text", { x: 48, y: cy + 3, "class": "sig" }, truncate(p.signal || "—", 25)));
      g.appendChild(el("title", null, p.port + " ← " + (p.signal || "—") + " [" + kind + "]"));
    });

    (n.outputs || []).forEach(function (p, i) {
      var cy = pt + i * 16 + 8;
      g.appendChild(el("circle", { cx: n._w, cy: cy, r: 3, "class": "pin out" }));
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

  // ---------- details ----------
  function pill(kind) {
    return "<span class='pill " + kind + "'>" + kind + "</span>";
  }

  function select(n, g) {
    if (selected) selected.classList.remove("selected");
    selected = g;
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
      html += "<tr><td class='mono'>" + esc(p.port) + "</td><td class='mono'>" + esc(p.signal || "—") +
              "</td><td>" + pill(kind) + "</td><td class='mono'>" + esc(from || "—") + "</td></tr>";
    });
    html += "</table>";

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
  svg.addEventListener("click", function () { if (!moved) { /* keep selection */ } });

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
  document.addEventListener("keydown", function (e) { if (e.key === "Escape") closeHelp(); });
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
