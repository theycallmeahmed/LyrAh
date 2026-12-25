// Meet-section preview tabs and a gentle auto-advance.
const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
const screen = document.getElementById("meet-screen");
const tabs = document.querySelectorAll(".tabs [role='tab']");
if (screen && tabs.length) {
  const imgs = [...screen.querySelectorAll("img")];
  let i = 0, timer;
  const show = (n) => {
    i = (n + imgs.length) % imgs.length;
    imgs.forEach((im, k) => im.classList.toggle("on", k === i));
    tabs.forEach((t, k) => t.setAttribute("aria-selected", String(k === i)));
  };
  tabs.forEach((t) => t.addEventListener("click", () => { show(+t.dataset.i); restart(); }));
  const restart = () => {
    clearInterval(timer);
    if (calm) return;
    timer = setInterval(() => show(i + 1), 4200);
  };
  restart();
}
