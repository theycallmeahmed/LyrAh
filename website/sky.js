// WebGL sky of glass panes. Scroll drives a flight into the sky, then a spiral of windows.
import * as THREE from "three";

const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
if (calm) {
  /* still layout is CSS-only */
} else if (!window.WebGLRenderingContext) {
  document.documentElement.classList.add("flat");
} else {
  const open = document.querySelector(".open");
  const stage = document.querySelector(".open-stage");
  const layer = document.querySelector(".inside");
  const canvas = document.querySelector(".in-gl");
  const zoomEl = document.querySelector(".open-zoom");
  const frame = document.querySelector(".open-frame");
  const title = document.querySelector(".in-title");
  if (open && stage && layer && canvas && frame) {
    const T = { zoom0: 6.5, zoom1: 7.75, q0: 8.8, step: 0.8 };
    const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
    const inOut = (t) => (t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2);
    const out = (t) => 1 - Math.pow(1 - t, 3);
    const smooth = (a, b, s) => clamp((s - a) / (b - a));

    // Screen of the last film frame, as a share of the 16:9 picture (measured from the renderer)
    const SCR = { u0: 0.144, v0: 0.133, u1: 0.802, v1: 0.851 };

    const renderer = new THREE.WebGLRenderer({
      canvas,
      antialias: !matchMedia("(max-width: 700px)").matches,
      alpha: true,
      powerPreference: "high-performance",
    });
    renderer.setClearColor(0x000000, 0);
    renderer.outputColorSpace = THREE.SRGBColorSpace;

    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(50, 1, 0.1, 200);
    camera.position.set(0, 0, 8);

    let vw = 0,
      vh = 0,
      size = 1; // pane size: large on wide stages, fitted to the width on phones
    const measure = () => {
      const r = stage.getBoundingClientRect();
      vw = r.width;
      vh = r.height;
      if (!vw || !vh) return;
      const cap = Math.min(devicePixelRatio || 1, matchMedia("(max-width: 700px)").matches ? 1.25 : 2);
      const ratio = Math.min(cap, Math.sqrt(4.4e6 / (vw * vh)));
      renderer.setPixelRatio(ratio);
      renderer.setSize(vw, vh, false);
      camera.aspect = vw / vh;
      camera.updateProjectionMatrix();
      const wide = 2 * 9.1 * Math.tan((25 * Math.PI) / 180) * camera.aspect;
      size = Math.min(2.5, (wide * 0.84) / 2.2);
    };
    measure();
    addEventListener("resize", measure);

    const loader = new THREE.TextureLoader();
    const tex = (src, wrap) => {
      const t = loader.load(src);
      t.colorSpace = THREE.SRGBColorSpace;
      t.minFilter = THREE.LinearFilter;
      t.generateMipmaps = false;
      if (wrap) t.wrapS = t.wrapT = THREE.MirroredRepeatWrapping;
      return t;
    };
    const skyA = tex("assets/sky/sky-day.jpg");
    const skyB = tex("assets/sky/sky-gold.jpg");
    const cloudTex = tex("assets/sky/cloud.webp", true);

    const skyMat = new THREE.ShaderMaterial({
      uniforms: {
        uA: { value: skyA },
        uB: { value: skyB },
        uDay: { value: 0 },
        uTime: { value: 0 },
      },
      vertexShader: /* glsl */ `
        varying vec3 vDir;
        void main() {
          vDir = position;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        }`,
      fragmentShader: /* glsl */ `
        uniform sampler2D uA, uB;
        uniform float uDay;
        varying vec3 vDir;
        void main() {
          vec3 d = normalize(vDir);
          vec2 uv = vec2(atan(d.x, -d.z) / 6.2831853 + 0.5, d.y * 0.5 + 0.5);
          vec3 c = mix(texture2D(uA, uv).rgb, texture2D(uB, uv).rgb, uDay);
          gl_FragColor = vec4(c, 1.0);
          #include <colorspace_fragment>
        }`,
      side: THREE.BackSide,
      depthWrite: false,
    });
    const sky = new THREE.Mesh(new THREE.SphereGeometry(80, 48, 32), skyMat);
    scene.add(sky);

    // soft round falloff: the cloud picture runs to its edges, which showed as hard rectangles
    const puff = document.createElement("canvas");
    puff.width = puff.height = 128;
    const pc = puff.getContext("2d");
    const fall = pc.createRadialGradient(64, 64, 0, 64, 64, 64);
    fall.addColorStop(0, "#fff");
    fall.addColorStop(0.45, "#999");
    fall.addColorStop(0.8, "#1c1c1c");
    fall.addColorStop(1, "#000");
    pc.fillStyle = fall;
    pc.fillRect(0, 0, 128, 128);
    const puffTex = new THREE.CanvasTexture(puff);

    const clouds = [];
    const cMat = new THREE.MeshBasicMaterial({
      map: cloudTex,
      alphaMap: puffTex,
      transparent: true,
      opacity: 0.35,
      depthWrite: false,
      side: THREE.DoubleSide,
    });
    for (let i = 0; i < 8; i++) {
      const m = new THREE.Mesh(new THREE.PlaneGeometry(18, 9), cMat.clone());
      m.material.opacity = 0.18 + (i % 3) * 0.06;
      m.position.set(((i * 7) % 17) - 8, ((i * 5) % 9) - 2, -12 - (i % 5) * 3);
      m.userData.spin = 0.01 + i * 0.003;
      scene.add(m);
      clouds.push(m);
    }

    const PANES = [
      { src: "assets/styles/lockscreen.webp", title: "Lock Screen", line: "Time, date and the line being sung." },
      { src: "assets/styles/notify.webp", title: "Notifications", line: "A banner with the cover and the current line." },
      { src: "assets/styles/maps.webp", title: "Maps", line: "Turn-by-turn typography." },
      { src: "assets/styles/wallet.webp", title: "Wallet Pass", line: "The track as a pass." },
      { src: "assets/styles/imessage.webp", title: "Messages", line: "Lines in bubbles, timed to the vocal." },
      { src: "assets/styles/aurora.webp", title: "Aurora", line: "Colour in the air, shifting with the record." },
      { src: "assets/styles/glow.webp", title: "Glow", line: "Type held in the album’s light." },
      { src: "assets/styles/poster.webp", title: "Poster", line: "A large, still layout." },
      { src: "assets/styles/urdu.webp", title: "Urdu", line: "Right-to-left type, with font fallback." },
      { src: "assets/styles/visual.webp", title: "Visual", line: "A bold, graphic take on the lyric." },
      { src: "assets/ui/mini.webp", title: "Mini player", line: "A glass capsule when you want less." },
      { src: "assets/styles/constellation.webp", title: "Constellation", line: "Points of light around the line." },
    ];

    const GLASS_VERT = /* glsl */ `
      varying vec2 vUv;
      varying vec3 vWorld;
      varying vec3 vNormal;
      void main() {
        vUv = uv;
        vec4 w = modelMatrix * vec4(position, 1.0);
        vWorld = w.xyz;
        vNormal = normalize(mat3(modelMatrix) * normal);
        gl_Position = projectionMatrix * viewMatrix * w;
      }`;
    const GLASS_FRAG = /* glsl */ `
      uniform sampler2D uMap;
      uniform float uTime, uNear, uRipple;
      varying vec2 vUv;
      varying vec3 vWorld;
      varying vec3 vNormal;
      void main() {
        vec3 n = normalize(vNormal);
        vec3 view = normalize(cameraPosition - vWorld);
        float fres = pow(1.0 - max(dot(n, view), 0.0), 2.0);
        vec2 rip = vec2(
          sin(vUv.y * 22.0 + uTime * 0.8) + sin(vUv.x * 9.0 + uTime * 0.35),
          cos(vUv.x * 18.0 + uTime * 0.6)
        ) * uRipple * 0.008;
        vec3 pic = texture2D(uMap, clamp(vUv + rip, 0.0, 1.0)).rgb;
        vec3 glass = mix(pic, vec3(0.86, 0.92, 1.0), fres * 0.42);
        vec3 h = normalize(view + vec3(0.15, 0.85, 0.25));
        float spec = pow(max(dot(n, h), 0.0), 90.0) * 0.7;
        glass += spec;
        float alpha = mix(0.9, 1.0, fres) * mix(0.42, 1.0, uNear);
        gl_FragColor = vec4(glass, alpha);
        #include <colorspace_fragment>
      }`;

    const caps = [...document.querySelectorAll(".cap")];
    const wins = PANES.map((p, i) => {
      const map = tex(p.src);
      const mat = new THREE.ShaderMaterial({
        uniforms: {
          uMap: { value: map },
          uTime: { value: 0 },
          uNear: { value: 0 },
          uRipple: { value: 0.6 },
        },
        vertexShader: GLASS_VERT,
        fragmentShader: GLASS_FRAG,
        transparent: true,
      });
      const mesh = new THREE.Mesh(new THREE.PlaneGeometry(2.2, 1.24, 24, 16), mat);
      // a thin back pane
      const back = new THREE.Mesh(
        new THREE.PlaneGeometry(2.22, 1.26),
        new THREE.MeshBasicMaterial({ color: 0x0a0a12, transparent: true, opacity: 0.55, side: THREE.BackSide }),
      );
      const group = new THREE.Group();
      group.add(back, mesh);
      scene.add(group);
      return { i, group, mat, back, cap: caps[i] || null, title: p.title };
    });

    let qs = 0,
      qPrev = null,
      lastZoom = "",
      lastClip = "",
      lastGl = "",
      state = "off",
      titleOn = 0;
    const setState = (s) => {
      if (state === s) return;
      state = s;
      layer.classList.toggle("on", s !== "off");
      layer.style.pointerEvents = s === "inside" ? "auto" : "none";
    };

    const place = (w, q, t) => {
      const d = w.i - q;
      // later windows wait in a receding line at the side instead of piling up behind this one
      const ang = clamp(d * 0.52, -1.45, 1.45);
      const rad = 5.2 + Math.max(0, d) * 0.35;
      const x = Math.sin(ang) * rad * size * 0.88;
      const z = -4 + Math.cos(ang) * rad * 0.55 - Math.max(0, d) * 1.6;
      const y = Math.sin(ang * 0.7 + t * 0.12) * 0.35 + d * 0.08;
      w.group.position.set(x, y, z);
      w.group.lookAt(camera.position);
      const near = clamp(1 - Math.abs(d) * 0.45);
      w.group.scale.setScalar(size * (0.8 + near * 0.2));
      w.group.children.forEach((m) => (m.renderOrder = 20 - Math.abs(d)));
      w.back.material.opacity = 0.55 * near;
      w.mat.uniforms.uNear.value = near;
      w.mat.uniforms.uRipple.value = 0.04 + (1 - near) * 0.9;
      w.mat.uniforms.uTime.value = t;
      w.group.visible = d > -3.2 && d < 7;
      if (w.cap) {
        const shown = Math.abs(d) < 0.85 && state === "inside";
        w.cap.style.opacity = shown ? String(clamp(1 - Math.abs(d) * 1.6) * (1 - titleOn)) : "0";
        if (shown) {
          w.group.updateMatrixWorld();
          const v = new THREE.Vector3(0, -0.62, 0).applyMatrix4(w.group.matrixWorld).project(camera);
          const px = (v.x * 0.5 + 0.5) * vw;
          const py = (-v.y * 0.5 + 0.5) * vh;
          w.cap.style.transform = `translate(${px.toFixed(1)}px, ${py.toFixed(1)}px)`;
        }
      }
    };

    window.lyrahInside = (s, now, dt) => {
      if (!vw) {
        measure();
        if (!vw) return;
      }
      const e = clamp((s - T.zoom0) / (T.zoom1 - T.zoom0));
      if (e <= 0) {
        if (lastZoom !== "none") {
          lastZoom = "none";
          if (zoomEl) zoomEl.style.transform = "";
        }
        setState("off");
        layer.style.opacity = "0";
        return;
      }
      const z = inOut(e);
      // Fly toward the display of the last film frame
      // (layout size, not the on-screen box: that one already includes this zoom)
      const fw = frame.offsetWidth,
        fh = frame.offsetHeight;
      const fl = frame.offsetLeft - fw / 2,
        ft = frame.offsetTop - fh / 2;
      const sx0 = fl + SCR.u0 * fw,
        sy0 = ft + SCR.v0 * fh;
      const sx1 = fl + SCR.u1 * fw,
        sy1 = ft + SCR.v1 * fh;
      const sw = sx1 - sx0,
        sh = sy1 - sy0;
      const Cx = sx0 + sw / 2,
        Cy = sy0 + sh / 2;
      const KS = Math.max(vw / sw, vh / sh) * 1.04;
      const k = Math.pow(KS * 1.18, z);
      const wgt = clamp((k - 1) / (KS - 1));
      const tx = Cx + (vw / 2 - Cx) * wgt - Cx * k;
      const ty = Cy + (vh / 2 - Cy) * wgt - Cy * k;
      const zoom = `translate3d(${tx.toFixed(1)}px, ${ty.toFixed(1)}px, 0) scale(${k.toFixed(4)})`;
      if (zoomEl && zoom !== lastZoom) {
        lastZoom = zoom;
        zoomEl.style.transform = zoom;
      }
      const pts = [
        [sx0, sy0],
        [sx1, sy0],
        [sx1, sy1],
        [sx0, sy1],
      ].map(([x, y]) => [x * k + tx, y * k + ty]);
      const covered = pts[0][0] < -2 && pts[1][0] > vw + 2 && pts[0][1] < -2 && pts[2][1] > vh + 2;
      setState(covered ? "inside" : "zoom");
      const clip = covered
        ? "none"
        : `polygon(${pts.map(([x, y]) => `${x.toFixed(1)}px ${y.toFixed(1)}px`).join(",")})`;
      if (clip !== lastClip) {
        lastClip = clip;
        layer.style.clipPath = clip;
      }
      layer.style.opacity = clamp((e - 0.02) / 0.32).toFixed(3);

      let ws = Math.max((sw * k) / vw, (sh * k) / vh);
      let wcx = (sx0 + sx1) / 2 * k + tx;
      let wcy = (sy0 + sy1) / 2 * k + ty;
      const settle = out(clamp((s - T.zoom1 + 0.25) / 0.9));
      ws += (1 - ws) * settle;
      wcx += (vw / 2 - wcx) * settle;
      wcy += (vh / 2 - wcy) * settle;
      const glT = `translate3d(${(wcx - (vw * ws) / 2).toFixed(1)}px, ${(wcy - (vh * ws) / 2).toFixed(1)}px, 0) scale(${ws.toFixed(4)})`;
      if (glT !== lastGl) {
        lastGl = glT;
        canvas.style.transform = glT;
      }

      const q = (s - T.q0) / T.step;
      if (qs === 0 && q < -2) qs = q;
      qs += (q - qs) * (1 - Math.exp(-dt / 150));
      qPrev = qs;
      const t = now / 1000;
      skyMat.uniforms.uTime.value = t;
      skyMat.uniforms.uDay.value = clamp((s - T.q0) / 8);
      sky.rotation.y = t * 0.01;
      for (const c of clouds) {
        c.position.x += Math.sin(t * c.userData.spin) * 0.002;
        c.lookAt(camera.position);
      }
      camera.position.set(Math.sin(t * 0.05) * 0.15, 0.05, 8);
      camera.lookAt(0, 0, 0);
      if (title) {
        const showT = clamp((s - T.zoom1 + 0.05) / 0.35) * (1 - clamp((s - T.q0 + 0.45) / 0.35));
        titleOn = showT;
        title.style.opacity = showT.toFixed(3);
        if (showT > 0.4) title.querySelectorAll(".sing").forEach((el) => el.classList.add("in"));
      }
      for (const w of wins) place(w, qs, t);
      renderer.render(scene, camera);
    };
  }
}
