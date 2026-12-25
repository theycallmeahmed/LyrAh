/* High-craft transitions set 2 + UX + showpiece (2026-12-18).
   Site only. Deliberately independent of app.js/film.js (the known
   duplicate `const calm` there is left untouched) — the preview tabs
   are driven from here so they work either way. */
(function () {
  "use strict";
  var calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
  var canHover = matchMedia("(hover:hover) and (pointer:fine)").matches;
  function store(k, v) { try { if (v === undefined) return JSON.parse(localStorage.getItem(k) || "null"); localStorage.setItem(k, JSON.stringify(v)); } catch (e) { return null; } }

  /* descriptive button text */
  document.querySelectorAll("a.btn").forEach(function (a) {
    var t = a.textContent.trim();
    if (t === "Download") a.textContent = "Download LyrAh for Windows";
    if (t === "Get the latest") a.textContent = "Download the latest LyrAh";
  });

  /* magnetic download CTA (hero primary) */
  var cta = document.querySelector('.open-copy a.btn[href="dl.php"], .hero a.btn[href="dl.php"]');
  if (cta && canHover && !calm) {
    cta.addEventListener("pointermove", function (e) {
      var r = cta.getBoundingClientRect();
      var dx = (e.clientX - (r.left + r.width / 2)) / r.width;
      var dy = (e.clientY - (r.top + r.height / 2)) / r.height;
      cta.classList.add("hct-mag");
      cta.style.transform = "translate(" + (dx * 7).toFixed(1) + "px," + (dy * 5).toFixed(1) + "px) scale(1.02)";
    });
    cta.addEventListener("pointerleave", function () {
      cta.classList.remove("hct-mag"); cta.style.transform = "";
    });
  }

  /* button-to-progress on every download button (visual sweep) */
  document.querySelectorAll('a.btn[href="dl.php"]').forEach(function (a) {
    a.addEventListener("click", function () {
      a.classList.remove("hct-busy"); void a.offsetWidth; a.classList.add("hct-busy");
      setTimeout(function () { a.classList.remove("hct-busy"); }, 1400);
    });
  });

  /* preview tabs: pill glide + switching + live-preview note.
     (app.js may throw on the duplicate const calm; this stands alone.) */
  var tabsBox = document.querySelector(".tabs");
  var screen = document.getElementById("meet-screen");
  if (tabsBox && screen) {
    var tabs = Array.prototype.slice.call(tabsBox.querySelectorAll("[role='tab']"));
    var imgs = Array.prototype.slice.call(screen.querySelectorAll("img"));
    var pill = document.createElement("span");
    pill.className = "hct-tabpill"; pill.setAttribute("aria-hidden", "true");
    tabsBox.prepend(pill); document.body.classList.add("hct-pill-ready");
    var note = document.createElement("p");
    note.className = "hct-preview-note"; note.setAttribute("aria-live", "polite");
    tabsBox.insertAdjacentElement("afterend", note);
    var cur = 0, timer = null;
    function movePill() {
      var t = tabs[cur]; if (!t) return;
      pill.style.left = t.offsetLeft + "px"; pill.style.top = t.offsetTop + "px";
      pill.style.width = t.offsetWidth + "px"; pill.style.height = t.offsetHeight + "px";
    }
    function show(n) {
      cur = ((n % imgs.length) + imgs.length) % imgs.length;
      imgs.forEach(function (im, k) { im.classList.toggle("on", k === cur); });
      tabs.forEach(function (t, k) { t.setAttribute("aria-selected", String(k === cur)); });
      note.textContent = "Live preview — " + tabs[cur].textContent.trim() +
        " style. Tap another style to see it on the laptop.";
      movePill();
    }
    function restart() {
      clearInterval(timer);
      if (calm) return;
      timer = setInterval(function () {
        if (!document.hidden) show(cur + 1);
      }, 4200);
    }
    tabs.forEach(function (t) {
      t.addEventListener("click", function () { show(+t.dataset.i || 0); restart(); });
    });
    tabsBox.addEventListener("pointerenter", function () { clearInterval(timer); });
    tabsBox.addEventListener("pointerleave", restart);
    addEventListener("resize", movePill);
    show(0); restart();
  }

  /* style tiles: skeleton handoff, liquid-heart favourites, recently viewed */
  var tiles = Array.prototype.slice.call(document.querySelectorAll(".grid-22 .tile"));
  function tileName(tile) {
    var s = tile.querySelector("span");
    return s ? s.textContent.trim() : "";
  }
  var favs = store("lyrah_fav_styles") || [];
  tiles.forEach(function (tile) {
    var img = tile.querySelector("img");
    if (img && !img.complete) {
      tile.classList.add("hct-skel");
      img.addEventListener("load", function () { tile.classList.remove("hct-skel"); }, { once: true });
      img.addEventListener("error", function () { tile.classList.remove("hct-skel"); }, { once: true });
    }
    var name = tileName(tile);
    var heart = document.createElement("button");
    heart.type = "button"; heart.className = "hct-heart";
    heart.setAttribute("aria-pressed", String(favs.indexOf(name) > -1));
    heart.setAttribute("aria-label", "Favourite the " + name + " style");
    heart.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true">' +
      '<path class="fill" d="M12 21s-7.5-4.9-10-9.3C.4 8.6 2.2 5 5.6 5c2 0 3.4 1.1 4.4 2.4h4C15 6.1 16.4 5 18.4 5c3.4 0 5.2 3.6 3.6 6.7C19.5 16.1 12 21 12 21z" transform="scale(.92) translate(1,0)"/>' +
      '<path class="outline" d="M12 20.5S5 16 2.7 11.9C1.3 9.4 2.9 6 6 6c1.8 0 3.1 1 4 2.2.4.6 1.6.6 2 0C12.9 7 14.2 6 16 6c3.1 0 4.7 3.4 3.3 5.9C19 16 12 20.5 12 20.5z"/></svg>';
    heart.addEventListener("click", function (e) {
      e.preventDefault(); e.stopPropagation();
      var i = favs.indexOf(name);
      if (i > -1) favs.splice(i, 1); else favs.push(name);
      store("lyrah_fav_styles", favs);
      heart.setAttribute("aria-pressed", String(i === -1));
      heart.classList.remove("pop"); void heart.offsetWidth; heart.classList.add("pop");
    });
    tile.appendChild(heart);
    tile.addEventListener("click", function () {
      var recent = (store("lyrah_recent_styles") || []).filter(function (n) { return n !== name; });
      recent.unshift(name); store("lyrah_recent_styles", recent.slice(0, 6));
      renderRecent();
    });
  });

  /* forgiving search (expand on focus) + recently viewed chips */
  var stylesHead = document.querySelector(".styles-head");
  var recentBox = null;
  function renderRecent() {
    if (!recentBox) return;
    var recent = store("lyrah_recent_styles") || [];
    recentBox.innerHTML = "";
    recentBox.classList.toggle("show", recent.length > 0);
    if (!recent.length) return;
    var b = document.createElement("b"); b.textContent = "Recently viewed:";
    recentBox.appendChild(b);
    recent.forEach(function (name) {
      var btn = document.createElement("button");
      btn.type = "button"; btn.textContent = name;
      btn.addEventListener("click", function () {
        var tile = tiles.filter(function (t) { return tileName(t) === name; })[0];
        if (!tile) return;
        tile.style.display = "";
        tile.scrollIntoView({ behavior: calm ? "auto" : "smooth", block: "center" });
        tile.classList.add("hct-flash");
        setTimeout(function () { tile.classList.remove("hct-flash"); }, 1400);
      });
      recentBox.appendChild(btn);
    });
  }
  if (stylesHead && tiles.length) {
    var synonyms = {
      iphone: "lock screen|messages|wallet pass", ios: "lock screen|messages",
      phone: "lock screen|messages|notifications", ocean: "sailboat|moonlit sea|tide",
      space: "orbit|eclipse|globe|northern lights", night: "neon alley|night avenue|night city|moonlit sea|snow night",
      rain: "rain on glass|storm", code: "code|terminal", music: "record player|sound wave|album cover",
      urdu: "urdu film", arabic: "urdu film"
    };
    function norm(s) { return s.toLowerCase().replace(/[^a-z0-9 ]/g, " ").replace(/\s+/g, " ").trim(); }
    function subseq(q, s) {
      var i = 0;
      for (var j = 0; j < s.length && i < q.length; j++) if (s[j] === q[i]) i++;
      return i === q.length;
    }
    var wrap = document.createElement("div"); wrap.className = "hct-search";
    wrap.innerHTML = '<label for="hctStyleSearch">Find a style</label>' +
      '<input id="hctStyleSearch" type="search" autocomplete="off" ' +
      'placeholder="Try “rain”, “code”, “lock screen”…" aria-describedby="hctStyleCount">' +
      '<span class="hct-count" id="hctStyleCount" aria-live="polite"></span>';
    stylesHead.insertAdjacentElement("afterend", wrap);
    recentBox = document.createElement("div"); recentBox.className = "hct-recent";
    wrap.insertAdjacentElement("afterend", recentBox);
    renderRecent();
    var input = wrap.querySelector("input"), count = wrap.querySelector(".hct-count");
    function applyFilter() {
      var q = norm(input.value);
      var phrases = [];
      q.split(" ").forEach(function (w) {
        if (synonyms[w]) phrases = phrases.concat(synonyms[w].split("|"));
      });
      var direct = tiles.map(function (tile) {
        var name = norm(tileName(tile));
        return !q || name.indexOf(q) > -1 ||
          phrases.some(function (ph) { return name.indexOf(ph) > -1; });
      });
      var anyDirect = direct.some(Boolean);
      var shown = 0;
      tiles.forEach(function (tile, i) {
        var name = norm(tileName(tile));
        var hit = direct[i] || (!anyDirect && q.length >= 3 &&
          subseq(q.replace(/ /g, ""), name.replace(/ /g, "")));
        tile.style.display = hit ? "" : "none";
        if (hit) shown++;
      });
      count.textContent = q
        ? (shown ? "Showing " + shown + " of " + tiles.length + " pictured styles"
                 : "No style matches — try “rain”, “neon” or “code”")
        : tiles.length + " styles pictured below";
    }
    input.addEventListener("input", applyFilter);
    applyFilter();
  }

  /* sticky mobile download bar (dismissible, after the hero) */
  var bar = document.createElement("div");
  bar.className = "hct-stickybar";
  bar.innerHTML = "<span>LyrAh — free fullscreen lyrics for Windows</span>" +
    '<a href="dl.php">Download</a>' +
    '<button type="button" aria-label="Dismiss download bar">✕</button>';
  document.body.appendChild(bar);
  var dismissed = false;
  bar.querySelector("button").addEventListener("click", function () {
    dismissed = true; bar.classList.remove("show");
  });
  addEventListener("scroll", function () {
    bar.classList.toggle("show", !dismissed && scrollY > 700);
  }, { passive: true });

  /* showpiece: before/after style-compare drag, existing captures only */
  var stylesSec = document.getElementById("styles");
  if (stylesSec) {
    var sec = document.createElement("section");
    sec.className = "hct-compare";
    sec.setAttribute("aria-label", "Compare two LyrAh styles");
    sec.innerHTML = '<div class="hct-compare-in">' +
      "<h2>One song, two ways to see it.</h2>" +
      "<p>Drag across the frame to compare the Lock Screen and Light Waves styles — real captures from the app.</p>" +
      '<div class="hct-compare-stage" style="--pos:50%">' +
      '<img src="assets/styles/aurora.webp?v=2" alt="LyrAh Light Waves fullscreen lyrics style" loading="lazy">' +
      '<img class="hct-compare-top" src="assets/styles/lockscreen.webp?v=2" alt="LyrAh Lock Screen fullscreen lyrics style" loading="lazy">' +
      '<span class="hct-compare-tag l">Lock Screen</span>' +
      '<span class="hct-compare-tag r">Light Waves</span>' +
      '<span class="hct-compare-line" aria-hidden="true"></span>' +
      '<input type="range" min="0" max="100" value="50" ' +
      'aria-label="Compare Lock Screen and Light Waves styles">' +
      "</div></div>";
    stylesSec.parentNode.insertBefore(sec, stylesSec);
    var stage = sec.querySelector(".hct-compare-stage");
    var range = sec.querySelector("input");
    range.addEventListener("input", function () {
      stage.style.setProperty("--pos", range.value + "%");
    });
  }
})();
