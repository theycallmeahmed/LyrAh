// Preview tabs in the first section after the film: four styles on one
// display, a gentle auto-advance, and the light each one throws behind it.
(function () {
  "use strict";
  var calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
  var screen = document.getElementById("meet-screen");
  var tabsBox = document.querySelector(".tabs");
  var tabs = tabsBox ? Array.prototype.slice.call(tabsBox.querySelectorAll("[role='tab']")) : [];
  if (!screen || !tabs.length) return;
  var imgs = Array.prototype.slice.call(screen.querySelectorAll("img"));

  // ambient light: tiny blurred copies of the same captures
  var glow = document.createElement("div");
  glow.className = "glow";
  glow.setAttribute("aria-hidden", "true");
  var lights = imgs.map(function (im) {
    var c = document.createElement("img");
    c.src = im.getAttribute("src");
    c.alt = "";
    glow.appendChild(c);
    return c;
  });
  screen.parentNode.insertBefore(glow, screen);

  var pill = document.createElement("span");
  pill.className = "hct-tabpill";
  pill.setAttribute("aria-hidden", "true");
  tabsBox.prepend(pill);
  document.body.classList.add("hct-pill-ready");

  var note = document.createElement("p");
  note.className = "hct-preview-note";
  tabsBox.insertAdjacentElement("afterend", note);

  var cur = 0, timer = null;
  function movePill() {
    pill.style.translate = tabs[cur].offsetLeft + "px 0";
    pill.style.width = tabs[cur].offsetWidth + "px";
  }
  function show(n) {
    cur = ((n % imgs.length) + imgs.length) % imgs.length;
    imgs.forEach(function (im, k) {
      im.classList.toggle("on", k === cur);
      im.setAttribute("aria-hidden", String(k !== cur));
      lights[k].classList.toggle("on", k === cur);
    });
    tabs.forEach(function (t, k) {
      t.setAttribute("aria-selected", String(k === cur));
      t.tabIndex = k === cur ? 0 : -1;
    });
    note.textContent = "Live preview — " + tabs[cur].textContent.trim() + " style. Tap another style to see it on the display.";
    movePill();
  }
  function held() { return document.hidden || tabsBox.matches(":hover") || tabsBox.contains(document.activeElement); }
  function restart() {
    clearInterval(timer);
    if (calm) return;
    timer = setInterval(function () { if (!held()) show(cur + 1); }, 4200);
  }
  tabs.forEach(function (t, k) {
    t.addEventListener("click", function () { show(+t.dataset.i || 0); restart(); });
    t.addEventListener("keydown", function (e) {
      var to = { ArrowRight: k + 1, ArrowLeft: k - 1, Home: 0, End: tabs.length - 1 }[e.key];
      if (to === undefined) return;
      e.preventDefault();
      show(to);
      tabs[cur].focus();
      restart();
    });
  });
  tabsBox.addEventListener("pointerleave", restart);
  addEventListener("resize", movePill);
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(movePill);
  show(0);
  restart();
})();
