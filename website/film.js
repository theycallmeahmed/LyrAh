// Scroll-driven canvas film: lo frames first (every 8, 4, 2, then the rest),
// hi frames nearest to the playhead, exponential follow, idle drift.
document.documentElement.classList.add("js");
const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
if (calm) document.documentElement.classList.add("calm");
if ("scrollRestoration" in history) history.scrollRestoration = "manual";

const $ = (s, r = document) => r.querySelector(s);
const open = $(".open");
const stage = open && $(".open-stage");
const canvas = open && $(".open-film");
const root = document.documentElement;

const splitWords = (h) => {
  if (!h || h.dataset.split) return;
  h.dataset.split = "1";
  const walk = (node) => {
    if (node.nodeType === 3) {
      const frag = document.createDocumentFragment();
      let i = 0;
      for (const part of node.textContent.split(/(\s+)/)) {
        if (!part) continue;
        if (/^\s+$/.test(part)) {
          frag.appendChild(document.createTextNode(part));
          continue;
        }
        const span = document.createElement("span");
        span.className = "w";
        span.style.setProperty("--i", String(i++));
        span.textContent = part;
        frag.appendChild(span);
      }
      node.replaceWith(frag);
    } else if (node.nodeType === 1 && node.tagName !== "BR") {
      [...node.childNodes].forEach(walk);
    }
  };
  [...h.childNodes].forEach(walk);
};
document.querySelectorAll(".sing").forEach(splitWords);

const inView = (el) => {
  const io = new IntersectionObserver(
    (entries) => {
      for (const e of entries)
        if (e.isIntersecting) {
          e.target.classList.add("in");
          io.unobserve(e.target);
        }
    },
    { threshold: 0.02, rootMargin: "0px 0px -8% 0px" },
  );
  io.observe(el);
};
if (!calm) {
  document.querySelectorAll(".sing, .rise, .io").forEach((el) => {
    if (el.closest(".open")) return;
    inView(el);
  });
} else {
  document.querySelectorAll(".sing, .rise, .io").forEach((el) => el.classList.add("in"));
}

// for headings added later (the compare section)
window.lyrahSing = (h) => {
  splitWords(h);
  if (calm) h.classList.add("in");
  else inView(h);
};

// Visible-only looping recordings
const loops = [...document.querySelectorAll("video.loop, video[data-loop]")];
if (loops.length && "IntersectionObserver" in window) {
  const watch = new IntersectionObserver(
    (entries) => {
      for (const e of entries) {
        const v = e.target;
        if (e.isIntersecting) {
          if (v.dataset.src && !v.src) {
            v.src = v.dataset.src;
            if (v.dataset.poster) v.poster = v.dataset.poster;
          }
          v.preload = "auto";
          v.muted = true;
          v.playsInline = true;
          v.play().catch(() => {});
        } else v.pause();
      }
    },
    { rootMargin: "120px 0px" },
  );
  if (!calm) for (const v of loops) watch.observe(v);
}

// Menu: jump to a section without playing the film
const btn = $(".menu-btn");
const panel = $("#site-menu");
if (btn && panel) {
  const close = () => {
    panel.classList.remove("open");
    btn.setAttribute("aria-expanded", "false");
    setTimeout(() => {
      if (!panel.classList.contains("open")) panel.hidden = true;
    }, calm ? 0 : 200);
  };
  const show = () => {
    panel.hidden = false;
    requestAnimationFrame(() => panel.classList.add("open"));
    btn.setAttribute("aria-expanded", "true");
  };
  btn.addEventListener("click", () => (panel.classList.contains("open") ? close() : show()));
  panel.querySelectorAll("a").forEach((a) => a.addEventListener("click", close));
  document.addEventListener("keydown", (e) => {
    if (e.key !== "Escape" || !panel.classList.contains("open")) return;
    close();
    btn.focus();
  });
  panel.addEventListener("focusout", (e) => {
    if (e.relatedTarget && !panel.contains(e.relatedTarget) && e.relatedTarget !== btn) close();
  });
  document.addEventListener("click", (e) => {
    if (!panel.contains(e.target) && e.target !== btn && !btn.contains(e.target)) close();
  });
}
document.querySelectorAll('a[href^="#"]').forEach((a) => {
  a.addEventListener("click", (e) => {
    const id = a.getAttribute("href").slice(1);
    if (!id) return;
    const target = document.getElementById(id);
    if (!target) return;
    e.preventDefault();
    root.style.scrollBehavior = "auto";
    window.scrollTo({ top: target.getBoundingClientRect().top + scrollY, behavior: "instant" });
    // keyboard and screen-reader users continue from where the link went
    if (!target.hasAttribute("tabindex")) {
      target.tabIndex = -1;
      target.style.outline = "none";
    }
    target.focus({ preventScroll: true });
    requestAnimationFrame(() => {
      root.style.scrollBehavior = "";
    });
  });
});

document.querySelectorAll("a.js-download, a[href='#download']").forEach((a) => {
  a.addEventListener("click", (e) => {
    if (a.getAttribute("href") === "#download") return;
    e.preventDefault();
    location.hash = "download";
  });
});

if (!open || !stage || !canvas || calm) {
  requestAnimationFrame(() => root.classList.add("opened"));
} else {
  const film = JSON.parse(open.dataset.film);
  let N = film.a + film.b;
  const FILM = 6.2;
  const JOIN = 0.46,
    END = 0.9;
  const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
  const frameAt = (p) => {
    if (p <= JOIN) return (p / JOIN) * (film.a - 1);
    if (p <= END) return film.a + ((p - JOIN) / (END - JOIN)) * (film.b - 1);
    return N - 1;
  };
  const drift = (p) => {
    if (p < 0.05) return 9 * (1 - p / 0.05) + 2;
    if (p > 0.3 && p < 0.52) return 2 + 3.5 * clamp((p - 0.3) / 0.06) * clamp((0.52 - p) / 0.04);
    return p < END ? 2 : 0;
  };
  const said = {};
  const put = (name, value) => {
    if (said[name] !== value) {
      said[name] = value;
      stage.style.setProperty(name, value);
    }
  };
  const say = (p, s = p * FILM) => {
    put("--c1", clamp(1 - (p - 0.008) / 0.05).toFixed(3));
    put("--cue", clamp(1 - (p - 0.07) / 0.03).toFixed(3));
    put("--end", clamp((p - (END - 0.012)) / 0.03).toFixed(3));
    const scene = p < 0.06 ? 1 : p < 0.9 ? 2 : s < 6.5 ? 3 : 4;
    if (stage.dataset.scene !== String(scene)) stage.dataset.scene = String(scene);
    if (p > 0.55 && !said.ending) {
      said.ending = true;
      const still = open.querySelector(".end-img");
      if (still) {
        still.loading = "eager";
        if (still.decode) still.decode().catch(() => {});
      }
    }
    const awake = p > 0.915;
    if (awake !== stage.classList.contains("awake")) stage.classList.toggle("awake", awake);
  };

  const file = (i) => "/" + String(i + 1).padStart(4, "0") + ".jpg?v=" + film.v;
  const lo = new Array(N),
    hi = new Array(N);
  const ctx = canvas.getContext("2d", { alpha: false });
  const fit = (i) => hi[i] || lo[i] || null;
  let drawn = null; // the canvas keeps its picture, so only repaint a new frame
  const draw = () => {
    const im = fit(Math.round(cur)) || fit(Math.round(cur) - 1) || fit(Math.round(cur) + 1);
    if (!im) return false;
    const w = canvas.width,
      h = canvas.height;
    if (!w || !h) return false;
    if (im === drawn) return true;
    drawn = im;
    const iw = im.naturalWidth,
      ih = im.naturalHeight;
    const s = Math.max(w / iw, h / ih);
    const dw = iw * s,
      dh = ih * s;
    ctx.drawImage(im, (w - dw) / 2, (h - dh) / 2, dw, dh);
    return true;
  };
  const size = () => {
    // The bitmap matches the canvas element's own layout box (the film
    // frame), not the stage: the frame can be wider than the stage
    // (landscape cover) or narrower (portrait contain), and sizing from
    // the stage distorts the picture in both cases. offsetWidth is the
    // untransformed layout size, so scroll-zoom transforms do not leak in.
    const w = canvas.offsetWidth || stage.clientWidth || 1;
    const h = canvas.offsetHeight || stage.clientHeight || 1;
    const dpr = Math.min(devicePixelRatio || 1, 2);
    canvas.width = Math.max(1, Math.round(w * dpr));
    canvas.height = Math.max(1, Math.round(h * dpr));
    drawn = null;
    if (stage.classList.contains("filming")) draw();
  };
  addEventListener("resize", size);
  size();

  let cur = 0,
    aim = 0,
    speed = 0,
    then = 0,
    seen = true,
    moved = false;
  const loadEl = open.querySelector(".open-load");
  const fetchFrame = (src, done, again = true) => {
    const im = new Image();
    im.decoding = "async";
    im.onload = () => done(im);
    im.onerror = () => {
      if (again) setTimeout(() => fetchFrame(src, done, false), 500);
      else done(null);
    };
    im.src = src;
  };
  const order = [];
  const taken = new Set();
  for (const step of [8, 4, 2, 1])
    for (let i = 0; i < N; i += step)
      if (!taken.has(i)) {
        taken.add(i);
        order.push(i);
      }
  const coarse = Math.ceil(N / 8);
  let next = 0,
    loaded = 0,
    hiBusy = 0,
    hiOn = false;
  const mobile = matchMedia("(max-width: 700px)").matches || navigator.connection?.saveData;
  const hiCap = mobile ? 3 : 6;
  const pullLo = () => {
    if (next >= order.length) return;
    const i = order[next++];
    fetchFrame(film.lo + file(i), (im) => {
      if (im) {
        lo[i] = im;
        if (im.decode) im.decode().catch(() => {});
      }
      loaded++;
      if (loadEl) loadEl.style.setProperty("--loaded", Math.min(1, loaded / coarse).toFixed(3));
      if (loaded === coarse) {
        root.classList.add("film-ready");
        hiOn = true;
        pullHi();
      }
      if (loaded === N) root.classList.add("film-whole");
      pullLo();
    });
  };
  const asked = new Uint8Array(N);
  const pullHi = () => {
    while (hiOn && hiBusy < hiCap) {
      const at = Math.round(aim);
      let i = -1;
      for (let d = 0; d < N && i < 0; d++) {
        if (at + d < N && !asked[at + d]) i = at + d;
        else if (at - d >= 0 && !asked[at - d]) i = at - d;
      }
      if (i < 0) return;
      asked[i] = 1;
      hiBusy++;
      const k = i;
      fetchFrame(film.hi + file(k), (im) => {
        if (im) hi[k] = im;
        hiBusy--;
        pullHi();
      });
    }
  };
  for (let k = 0; k < (mobile ? 3 : 6); k++) pullLo();

  const screens = () => Math.max(0, -open.getBoundingClientRect().top / stage.clientHeight);
  const tick = (now) => {
    if (!seen) return;
    requestAnimationFrame(tick);
    const dt = Math.min(64, now - then || 16.7);
    then = now;
    const s = screens(),
      p = clamp(s / FILM);
    if (p > 0.002) moved = true;
    say(p, s);
    window.lyrahInside?.(s, now, dt);
    const target = clamp(
      frameAt(p) + (drift(p) * (1 - Math.cos((now / 1000) * ((Math.PI * 2) / 7)))) / 2,
      0,
      N - 1,
    );
    aim = target;
    cur += (target - cur) * (1 - Math.exp(-dt / 110));
    if (Math.abs(target - cur) < 0.004) cur = target;
    speed = speed * 0.5 + Math.abs(0) * 0;
    if (!stage.classList.contains("filming")) {
      if (!(moved || fit(Math.round(cur)))) return;
      if (draw()) stage.classList.add("filming");
      return;
    }
    draw();
  };
  new IntersectionObserver(([e]) => {
    const was = seen;
    seen = e.isIntersecting;
    if (seen && !was) {
      then = 0;
      requestAnimationFrame(tick);
    }
  }).observe(open);
  requestAnimationFrame(tick);

  // First glide into the sky; a wheel or touch takes over at once
  const glide = () => {
    if (scrollY > 4) return;
    const to = stage.clientHeight * 0.3,
      t0 = performance.now(),
      D = 1800;
    let stop = false,
      set = scrollY;
    const cancel = () => {
      stop = true;
    };
    for (const type of ["wheel", "touchstart", "pointerdown"])
      addEventListener(type, cancel, { once: true, passive: true });
    addEventListener("keydown", cancel, { once: true });
    root.style.scrollBehavior = "auto";
    const step = (now) => {
      if (stop || Math.abs(scrollY - set) > 2) {
        root.style.scrollBehavior = "";
        return;
      }
      const t = Math.min(1, (now - t0) / D);
      const e = t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
      set = Math.round(to * e);
      window.scrollTo(0, set);
      if (t < 1) requestAnimationFrame(step);
      else root.style.scrollBehavior = "";
    };
    requestAnimationFrame(step);
  };
  requestAnimationFrame(() => root.classList.add("opened"));
  addEventListener("load", () => setTimeout(glide, 700), { once: true });
}
