// Scroll motion. Everything is readable without it: classes and variables are
// only set when motion is allowed, and only transform/opacity change on scroll.
(function () {
  "use strict";
  if (matchMedia("(prefers-reduced-motion: reduce)").matches || !("IntersectionObserver" in window)) return;
  var root = document.documentElement;
  root.classList.add("motion");
  var $ = function (s) { return document.querySelector(s); };
  var clamp = function (v) { return Math.min(1, Math.max(0, v)); };
  var ease = function (t) { return 1 - Math.pow(1 - t, 3); };

  /* 1. Entrances: a row arrives left to right, once */
  function arrive(selector) {
    var io = new IntersectionObserver(function (entries) {
      var n = 0;
      entries.forEach(function (e) {
        if (!e.isIntersecting) return;
        io.unobserve(e.target);
        e.target.style.setProperty("--d", Math.min(n++, 7) * 60 + "ms");
        e.target.classList.add("here");
      });
    }, { rootMargin: "0px 0px -6% 0px", threshold: 0 });
    document.querySelectorAll(selector).forEach(function (el) {
      // what is already on screen stays put
      if (el.getBoundingClientRect().top < innerHeight) return;
      el.classList.add("arrive");
      io.observe(el);
    });
  }
  arrive(".fact, .tile, .group dl > div, .cl-item, .step");

  /* 2. Scroll-linked parts: f(progress 0..1) while the element crosses the view */
  var live = [];
  var pending = false;
  function frame() {
    pending = false;
    live.forEach(function (p) { if (p.on) p.run(p.el.getBoundingClientRect(), innerHeight); });
  }
  function ask() { if (!pending) { pending = true; requestAnimationFrame(frame); } }
  var near = new IntersectionObserver(function (entries) {
    entries.forEach(function (e) {
      live.forEach(function (p) { if (p.el === e.target) p.on = e.isIntersecting; });
    });
    ask();
  }, { rootMargin: "20% 0px" });
  function link(el, run) { if (el) { live.push({ el: el, run: run, on: false }); near.observe(el); } }
  addEventListener("scroll", ask, { passive: true });
  addEventListener("resize", ask);

  // the preview display settles into place as it comes up
  var device = $(".device");
  link(device, function (r, h) {
    device.style.setProperty("--in", ease(clamp((h - r.top) / (h * 0.7))).toFixed(3));
  });

  // "Light that follows the record": the section holds while the words are
  // sung through and the light comes up behind the screen
  var lead = $(".feature.lead");
  var words = [];
  if (lead) {
    var p = lead.querySelector("p");
    p.textContent.split(/(\s+)/).forEach(function (part, i, all) {
      if (i === 0) p.textContent = "";
      if (/^\s*$/.test(part)) { p.appendChild(document.createTextNode(part)); return; }
      var s = document.createElement("span");
      s.className = "lw";
      s.textContent = part;
      p.appendChild(s);
      words.push({ el: s, v: "" });
    });
    link(lead, function (r, h) {
      var room = r.height - h;
      // pinned: across the hold. Not pinned (phones): as it crosses the view.
      var t = room > 80 ? clamp((-r.top + h * 0.25) / (room + h * 0.1)) : clamp((h * 0.8 - r.top) / (h * 0.6));
      words.forEach(function (w, i) {
        var v = (0.34 + 0.66 * clamp(t * 1.12 * (words.length + 4) - i - 1)).toFixed(2);
        if (v !== w.v) { w.v = v; w.el.style.opacity = v; }
      });
      lead.style.setProperty("--t", t.toFixed(3));
    });
  }

  // the two features under it drift at slightly different speeds
  document.querySelectorAll(".feature:not(.lead)").forEach(function (el, i) {
    link(el, function (r, h) {
      var t = clamp((h - r.top) / (h + r.height));
      el.style.setProperty("--y", ((0.5 - t) * (i ? 72 : 24)).toFixed(1) + "px");
    });
  });

  // closing sky moves slower than the page
  var get = $(".get");
  link(get, function (r, h) {
    get.style.setProperty("--sky", ((clamp((h - r.top) / (h + r.height)) - 0.5) * 16).toFixed(2) + "%");
  });

  /* 3. The logo is written, then stays */
  var mark = $(".get-card .icon .stroke");
  if (mark) {
    mark.classList.add("unwritten");
    var once = new IntersectionObserver(function (e) {
      if (!e[0].isIntersecting) return;
      once.disconnect();
      mark.classList.add("written");
    }, { threshold: 1 });
    once.observe($(".get-card .icon"));
  }

  /* 4. The compare handle shows once that it moves, unless you got there first */
  var stage = $(".hct-compare-stage"), range = stage && stage.querySelector("input");
  if (stage) {
    var touched = false;
    ["pointerdown", "keydown", "input"].forEach(function (t) {
      range.addEventListener(t, function () { touched = true; }, { once: true });
    });
    var hint = new IntersectionObserver(function (e) {
      if (!e[0].isIntersecting) return;
      hint.disconnect();
      var t0 = performance.now() + 400;
      requestAnimationFrame(function step(now) {
        if (touched) return;
        var t = clamp((now - t0) / 2000);
        stage.style.setProperty("--pos", (50 + Math.sin(t * Math.PI * 2) * 14 * (1 - t * 0.4)).toFixed(2) + "%");
        if (t < 1) requestAnimationFrame(step);
        else stage.style.setProperty("--pos", "50%");
      });
    }, { threshold: 0.6 });
    hint.observe(stage);
  }

  /* 5. The display leans a little towards the pointer */
  var display = $("#meet-screen");
  if (display && matchMedia("(hover: hover) and (pointer: fine)").matches) {
    display.addEventListener("pointermove", function (e) {
      var r = device.getBoundingClientRect();
      device.style.setProperty("--rx", ((0.5 - (e.clientY - r.top) / display.offsetHeight) * 2.4).toFixed(2) + "deg");
      device.style.setProperty("--ry", (((e.clientX - r.left) / r.width - 0.5) * 3).toFixed(2) + "deg");
    });
    display.addEventListener("pointerleave", function () {
      device.style.setProperty("--rx", "0deg");
      device.style.setProperty("--ry", "0deg");
    });
  }
})();
