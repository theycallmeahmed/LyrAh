"""
LyrAh by AHMRAH — free, open-source synced lyrics for Spotify (Windows).

Word-by-word animated lyrics in 17 visual styles that follow your Spotify
playback in real time. Lyrics come from NetEase (real per-word timings)
with LRCLIB as fallback; playback position comes from your own Spotify app
via the Spotify Web API (PKCE - no client secret). Profanity censor,
album-palette colours, Urdu script support, multi-monitor fullscreen,
an Ambient Rim in the cover colours, HD cover art resolved from
iTunes/Deezer/Cover Art Archive, a Mini Mode lyric strip, and one-click
cover wallpapers.

Free forever. If a paid app does this for $12.99, this is the free one.

Run:  python LyrAh.py
Keys: S style · T font · C cover colours · M monitor · F fullscreen
      R reload lyrics · X censor on/off · Left/Right nudge timing · Esc exit
      Right-click opens the full options menu (style, font, text size,
      display, colours, keep-screen-awake, updates, license, quit).
"""

import base64
import bisect
import difflib
import hashlib
import json
import os
import re
import secrets
import sys
import threading
import time
import urllib.parse
import urllib.request
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import tkinter as tk
from tkinter import font as tkfont
from tkinter import simpledialog

# Windows Python ships with an empty CA store for urllib ("certificate verify
# failed: unable to get local issuer certificate"). truststore makes Python
# use the Windows certificate store instead. Install once: pip install truststore
try:
    import truststore

    truststore.inject_into_ssl()
except Exception:
    pass

try:
    from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageTk

    HAVE_PIL = True
except Exception:
    HAVE_PIL = False

if getattr(sys, "frozen", False):
    HERE = os.path.dirname(os.path.abspath(sys.executable))
else:
    HERE = os.path.dirname(os.path.abspath(__file__))
CONFIG_PATH = os.path.join(HERE, "lyrah_spotify.json")
if not os.path.exists(CONFIG_PATH):
    _legacy = os.path.join(HERE, "lyricsapp_spotify.json")
    if os.path.exists(_legacy):
        CONFIG_PATH = _legacy
REDIRECT_URI = "http://127.0.0.1:8765/callback"
SCOPES = "user-read-currently-playing user-read-playback-state"
ACCENT = "#ff3b5c"
BG = "#0a0a0a"

# ------------------------------------------------------------------ config --
def load_config():
    if os.path.exists(CONFIG_PATH):
        try:
            with open(CONFIG_PATH, "r", encoding="utf-8") as fh:
                return json.load(fh)
        except Exception:
            return {}
    return {}


def save_config(cfg):
    with open(CONFIG_PATH, "w", encoding="utf-8") as fh:
        json.dump(cfg, fh)


# ------------------------------------------------------------------- auth ---
class SpotifyAuth:
    def __init__(self, cfg):
        self.cfg = cfg
        self.access_token = None
        self.expires_at = 0.0

    def _token_request(self, data):
        body = urllib.parse.urlencode(data).encode()
        req = urllib.request.Request(
            "https://accounts.spotify.com/api/token",
            data=body,
            headers={"Content-Type": "application/x-www-form-urlencoded"},
        )
        try:
            with urllib.request.urlopen(req, timeout=15) as resp:
                payload = json.load(resp)
        except urllib.error.HTTPError as err:
            detail = err.read().decode("utf-8", "replace")[:300]
            raise RuntimeError(f"Spotify token error {err.code}: {detail}")
        self.access_token = payload["access_token"]
        self.expires_at = time.time() + payload.get("expires_in", 3600) - 60
        if payload.get("refresh_token"):
            self.cfg["refresh_token"] = payload["refresh_token"]
            save_config(self.cfg)
        return self.access_token

    def login_interactive(self):
        verifier = secrets.token_urlsafe(64)[:64]
        challenge = base64.urlsafe_b64encode(
            hashlib.sha256(verifier.encode()).digest()
        ).decode().rstrip("=")
        params = urllib.parse.urlencode({
            "client_id": self.cfg["client_id"],
            "response_type": "code",
            "redirect_uri": REDIRECT_URI,
            "scope": SCOPES,
            "code_challenge_method": "S256",
            "code_challenge": challenge,
        })
        result = {}

        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):
                query = urllib.parse.parse_qs(urllib.parse.urlparse(self.path).query)
                if "code" in query:
                    result["code"] = query["code"][0]
                self.send_response(200)
                self.send_header("Content-Type", "text/html")
                self.end_headers()
                self.wfile.write(
                    b"<html><body style='font-family:sans-serif;background:#0a0a0a;"
                    b"color:#f5f5f5;text-align:center;padding-top:15%'>"
                    b"<h2>LyrAh connected. You can close this tab.</h2>"
                    b"</body></html>"
                )

            def log_message(self, *_args):
                pass

        # ThreadingHTTPServer is essential: a plain HTTPServer freezes forever
        # on the browser's spare/preconnect socket after the callback, which
        # silently blocked the token exchange.
        server = ThreadingHTTPServer(("127.0.0.1", 8765), Handler)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        webbrowser.open("https://accounts.spotify.com/authorize?" + params)
        deadline = time.time() + 300
        while "code" not in result and time.time() < deadline:
            time.sleep(0.3)
        # Exchange first; shut the listener down in the background so nothing
        # about the browser's connections can block the login.
        threading.Thread(target=server.shutdown, daemon=True).start()
        if "code" not in result:
            raise RuntimeError("Login timed out - no approval received.")
        return self._token_request({
            "grant_type": "authorization_code",
            "code": result["code"],
            "redirect_uri": REDIRECT_URI,
            "client_id": self.cfg["client_id"],
            "code_verifier": verifier,
        })

    def token(self):
        if self.access_token and time.time() < self.expires_at:
            return self.access_token
        if self.cfg.get("refresh_token"):
            return self._token_request({
                "grant_type": "refresh_token",
                "refresh_token": self.cfg["refresh_token"],
                "client_id": self.cfg["client_id"],
            })
        return self.login_interactive()


# ----------------------------------------------------------------- player ---
class Player:
    """Polls Spotify once a second; interpolates position between polls."""

    def __init__(self, auth):
        self.auth = auth
        self.lock = threading.Lock()
        self.track_id = None
        self.title = ""
        self.artist = ""
        self.duration_ms = 0
        self.art_url = None
        self._base_progress = 0
        self._base_time = time.monotonic()
        self._corr_from = None
        self._corr_t0 = 0.0
        self._playing = False
        self.error = None
        threading.Thread(target=self._loop, daemon=True).start()

    def _loop(self):
        while True:
            try:
                self._poll()
                self.error = None
            except Exception as exc:  # keep the UI alive, show the error there
                self.error = str(exc)
                print(f"[LyrAh] poll error: {exc}", flush=True)
            time.sleep(1.0)

    def _poll(self):
        req = urllib.request.Request(
            "https://api.spotify.com/v1/me/player/currently-playing",
            headers={"Authorization": f"Bearer {self.auth.token()}"},
        )
        try:
            with urllib.request.urlopen(req, timeout=10) as resp:
                status = resp.status
                raw = resp.read().decode("utf-8", "replace")
            # 204 = nothing playing: urlopen does NOT raise for it, and the
            # body is empty - parsing it as JSON crashes. Treat as no track.
            if status == 204 or not raw.strip():
                payload = None
            else:
                payload = json.loads(raw)
        except urllib.error.HTTPError as err:
            if err.code == 204:
                payload = None
            elif err.code == 429:
                time.sleep(int(err.headers.get("Retry-After", "2")))
                return
            elif err.code == 401:
                self.auth.access_token = None
                return
            else:
                raise
        with self.lock:
            if not payload or not payload.get("item"):
                self.track_id = None
                self._playing = False
                return
            item = payload["item"]
            now = time.monotonic()
            server = payload.get("progress_ms") or 0
            # If the local interpolation has drifted a little from the
            # server (it always does - the API value is stale on arrival),
            # blend the correction in over half a second instead of
            # snapping, so the words never visibly jump once a second.
            current = self._base_progress
            if self._playing:
                current += int((now - self._base_time) * 1000)
            if (item["id"] == self.track_id and self._playing
                    and bool(payload.get("is_playing"))
                    and abs(server - current) < 500):
                self._corr_from = current
                self._corr_t0 = now
            else:
                self._corr_from = None
            self.track_id = item["id"]
            self.title = item["name"]
            self.artist = ", ".join(a["name"] for a in item.get("artists", []))
            self.duration_ms = item.get("duration_ms", 0)
            images = (item.get("album") or {}).get("images") or []
            self.art_url = images[0]["url"] if images else None
            self._base_progress = server
            self._base_time = now
            self._playing = bool(payload.get("is_playing"))

    def snapshot(self):
        with self.lock:
            now = time.monotonic()
            progress = self._base_progress
            if self._playing:
                elapsed = int((now - self._base_time) * 1000)
                if self._corr_from is not None:
                    k = (now - self._corr_t0) / 0.5
                    if k >= 1.0:
                        self._corr_from = None
                        progress += elapsed
                    else:
                        local = self._corr_from + int(
                            (now - self._corr_t0) * 1000)
                        target = self._base_progress + elapsed
                        progress = int(local + (target - local) * k)
                else:
                    progress += elapsed
            if self.duration_ms:
                progress = min(progress, self.duration_ms)
            return {
                "track_id": self.track_id,
                "artist": self.artist,
                "title": self.title,
                "duration_ms": self.duration_ms,
                "art_url": self.art_url,
                "progress_ms": progress,
                "playing": self._playing,
                "error": self.error,
            }


# ----------------------------------------------------------------- lyrics ---
LRC_TAG = re.compile(r"\[(\d+):(\d+(?:\.\d+)?)\]")


def parse_lrc(lrc_text):
    lines = []
    for raw in lrc_text.splitlines():
        stamps = LRC_TAG.findall(raw)
        text = LRC_TAG.sub("", raw).strip()
        for minutes, seconds in stamps:
            lines.append((int(minutes) * 60 + float(seconds), text))
    lines.sort(key=lambda item: item[0])
    return lines


def _lrclib(path, params):
    url = "https://lrclib.net/api/" + path + "?" + urllib.parse.urlencode(params)
    req = urllib.request.Request(url, headers={"User-Agent": "LyrAh/3.0"})
    with urllib.request.urlopen(req, timeout=10) as resp:
        return json.load(resp)


def _arabic_ratio(text):
    if not text:
        return 0.0
    arabic = sum(1 for ch in text if "؀" <= ch <= "ۿ")
    return arabic / max(len(text), 1)



# ------------------------------------------------------- NetEase YRC -----
# Verci's word timings come from NetEase Cloud Music: its lyric API
# returns a "yrc" payload where every word carries its own start and
# duration - [lineStartMs,lineDurMs](wordStartMs,wordDurMs,0)word ...
# Same public endpoints, no key. LRCLIB stays as the fallback.
YRC_WORD_RE = re.compile(r"\((\d+),(\d+),\d+\)([^(]*)")


def _netease(path, params):
    qs = urllib.parse.urlencode(params)
    req = urllib.request.Request(
        f"https://music.163.com{path}?{qs}",
        headers={"User-Agent": MODERN_UA,
                 "Referer": "https://music.163.com/"})
    with urllib.request.urlopen(req, timeout=8) as resp:
        return json.loads(resp.read().decode("utf-8", "replace"))


def parse_yrc(yrc_text):
    """Parse NetEase YRC into (lines, spans): lines are (start, text),
    spans[i] is [(word_start, word_end, word_text), ...] - real per-word
    timings, the same data Verci renders from."""
    lines, spans = [], []
    for raw in yrc_text.splitlines():
        raw = raw.strip()
        if not raw.startswith("["):
            continue  # JSON credit lines and blanks
        m = re.match(r"\[(\d+),(\d+)\](.*)", raw)
        if not m:
            continue
        start = int(m.group(1)) / 1000.0
        words, parts = [], []
        for wm in YRC_WORD_RE.finditer(m.group(3)):
            ws = int(wm.group(1)) / 1000.0
            wd = int(wm.group(2)) / 1000.0
            piece = wm.group(3)
            if not piece:
                continue
            words.append((ws, ws + max(wd, 0.05), piece))
            parts.append(piece)
        joined = ""
        for piece in parts:
            if (joined and not joined[-1].isspace()
                    and not piece[0].isspace()
                    and joined[-1].isalnum() and piece[0].isalnum()):
                joined += " "
            joined += piece
        text = joined.strip()
        if not text or not words:
            continue
        lines.append((start, text))
        spans.append(words)
    return (lines, spans) if lines else None


def fetch_netease(artist, title, duration_s):
    """(lines, real_word_spans) from NetEase, or None. The right song is
    picked by a title/artist/duration score."""
    if not duration_s:
        return None
    first_artist = artist.split(",")[0].strip()
    try:
        data = _netease("/api/search/get",
                        {"s": f"{title} {first_artist}", "type": 1,
                         "limit": 8})
        songs = (data.get("result") or {}).get("songs") or []
    except Exception:
        return None
    # Score title + artist similarity together with the duration gap:
    # closest-duration alone can pick the wrong version when several
    # recordings run within a second of each other.
    def _sim(a, b):
        a = re.sub(r"[^a-z0-9]+", " ", (a or "").lower()).strip()
        b = re.sub(r"[^a-z0-9]+", " ", (b or "").lower()).strip()
        return difflib.SequenceMatcher(None, a, b).ratio() if a and b else 0.0

    best, best_score, best_gap = None, -1.0, 1e9
    for song in songs:
        gap = abs((song.get("duration") or 0) / 1000.0 - duration_s)
        t_sim = _sim(song.get("name"), title)
        names = " ".join(a.get("name", "")
                         for a in song.get("artists", []) or [])
        a_sim = _sim(names, first_artist)
        score = (t_sim * 0.55 + a_sim * 0.25
                 + max(0.0, 1.0 - gap / 10.0) * 0.20)
        if score > best_score:
            best, best_score, best_gap = song, score, gap
            best_t = t_sim
    if best is None or best_gap > 4.0 or best_t < 0.5:
        return None
    try:
        data = _netease("/api/song/lyric/v1",
                        {"id": best["id"], "tv": 1, "lv": 1, "kv": 1,
                         "yv": 1})
    except Exception:
        return None
    yrc = (data.get("yrc") or {}).get("lyric") or ""
    return parse_yrc(yrc) if yrc else None


def fetch_lyrics(artist, title, duration_s):
    """Returns (lines, real_word_spans_or_None). NetEase YRC first - it
    carries true per-word timings; LRCLIB is the line-timed fallback."""
    netease = fetch_netease(artist, title, duration_s)
    if netease:
        return netease
    first_artist = artist.split(",")[0].strip()
    get_hit = None
    try:
        hit = _lrclib("get", {
            "artist_name": first_artist, "track_name": title,
            "duration": int(duration_s),
        })
        if hit and hit.get("syncedLyrics"):
            get_hit = hit
            if _arabic_ratio(hit["syncedLyrics"]) > 0.3:
                return (parse_lrc(hit["syncedLyrics"]), None)
    except Exception:
        pass
    try:
        results = _lrclib("search", {"artist_name": first_artist,
                                      "track_name": title})
    except Exception:
        results = []
    synced = [it for it in results if it.get("syncedLyrics")]
    # Urdu songs on LRCLIB are often romanized. When an Urdu-script entry
    # exists within a few seconds of the track length, prefer it: the
    # script is what Urdu Cinema renders, and the arrow-key sync nudge
    # absorbs any small timing offset from the looser duration match.
    script = [it for it in synced
              if _arabic_ratio(it["syncedLyrics"]) > 0.3]
    for pool, max_gap in ((script, 5.0), (synced, 1e9)):
        best, best_gap = None, 1e9
        for item in pool:
            gap = abs((item.get("duration") or 0) - duration_s)
            if gap < best_gap:
                best, best_gap = item, gap
        if best is not None and best_gap <= max_gap:
            return (parse_lrc(best["syncedLyrics"]), None)
    return (parse_lrc(get_hit["syncedLyrics"]), None) if get_hit else None



# ------------------------------------------------------------- fonts -----
MODERN_UA = ("Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
             "AppleWebKit/537.36 (KHTML, like Gecko) "
             "Chrome/120.0 Safari/537.36")
PROFANITY = {
    "fuck", "fucking", "fucked", "fucker", "fuckin", "motherfucker",
    "shit", "shitty", "bullshit", "bitch", "bitches", "bitchin",
    "nigga", "niggas", "nigger", "niggers", "whore", "whores", "slut",
    "sluts", "dick", "dicks", "cock", "pussy", "asshole", "assholes",
    "bastard", "bastards", "damn", "goddamn", "cunt", "porn", "sex",
}


def censor_text(text):
    """Mask explicit words with asterisks, the way the streaming lyric
    feeds do (a five-letter word shows as *****). Punctuation and
    capitalisation around the word are preserved."""
    out = []
    for word in text.split(" "):
        core = word.strip(".,!?;:'\"()[]*_")
        if core.lower() in PROFANITY and len(core) > 1:
            start = word.find(core)
            word = (word[:start] + "*" * len(core)
                    + word[start + len(core):])
        out.append(word)
    return " ".join(out)


# family spec for the css2 API, or a direct TTF URL (Nastaliq ships only
# as woff2 subsets via css2, so it comes from the Noto project's repo)
FONT_SOURCES = {
    "Nunito-ExtraBold.ttf": "Nunito:wght@800",
    "Inter-Bold.ttf": "Inter:wght@700",
    "PlayfairDisplay-Bold.ttf": "Playfair+Display:wght@700",
    "Poppins-SemiBold.ttf": "Poppins:wght@600",
    "JetBrainsMono-Bold.ttf": "JetBrains+Mono:wght@700",
    "Caveat-Bold.ttf": "Caveat:wght@700",
    "NotoNastaliqUrdu-Bold.ttf":
        "https://github.com/notofonts/noto-fonts/raw/main/hinted/ttf/"
        "NotoNastaliqUrdu/NotoNastaliqUrdu-Bold.ttf",
}


def _valid_ttf(path):
    try:
        with open(path, "rb") as fh:
            return fh.read(4) in (b"\x00\x01\x00\x00", b"true", b"OTTO",
                                  b"ttcf")
    except Exception:
        return False


def _font_ok(path):
    """A font file is only trusted if it is a real TTF/OTF *and* Pillow can
    load it *and* it actually contains the basic Latin glyphs. A woff2 file
    renamed .ttf, a partial subset font, or a OneDrive placeholder stub all
    fail this check - which is what produced hollow-box (tofu) lyrics."""
    if not _valid_ttf(path):
        return False
    try:
        if os.path.getsize(path) < 20000:
            return False
    except Exception:
        return False
    if not HAVE_PIL:
        return True
    try:
        probe = ImageFont.truetype(path, 40)
        for ch in "AgW9":
            mask = probe.getmask(ch)
            if mask.getbbox() is None or sum(mask) == 0:
                return False
        return True
    except Exception:
        return False


# A bare user agent makes the css2 API return one complete static TTF per
# family (verified). A modern UA gets woff2 *subsets* (split by
# unicode-range), which is how partial fonts with missing letters - the
# hollow-box lyrics - ended up beside the app. Every download is still
# verified with _font_ok before it is accepted.
OLD_UA = "Mozilla/5.0"


def _download_font(fname, spec):
    import re

    urls = []
    if spec.startswith("http"):
        urls = [spec]
    else:
        css_url = ("https://fonts.googleapis.com/css2?family="
                   + spec.replace(" ", "+") + "&display=swap")
        req = urllib.request.Request(css_url,
                                     headers={"User-Agent": OLD_UA})
        with urllib.request.urlopen(req, timeout=15) as resp:
            css = resp.read().decode("utf-8", "replace")
        urls = re.findall(r"url\((https://[^)]+)\)", css)
        if not urls:
            return False
    tmp = os.path.join(HERE, fname + ".tmp")
    for url in urls:
        try:
            req = urllib.request.Request(url,
                                         headers={"User-Agent": OLD_UA})
            with urllib.request.urlopen(req, timeout=30) as resp:
                data = resp.read()
            with open(tmp, "wb") as fh:
                fh.write(data)
            if _font_ok(tmp):
                os.replace(tmp, os.path.join(HERE, fname))
                return True
        except Exception:
            pass
    try:
        os.remove(tmp)
    except Exception:
        pass
    return False


def ensure_fonts(on_done=None):
    """One-click font install: any missing or invalid font file beside the
    app downloads itself from Google Fonts on startup. Nothing to click,
    nothing to copy - just run the app once with internet on."""

    def worker():
        changed = False
        for fname, spec in FONT_SOURCES.items():
            if _font_ok(os.path.join(HERE, fname)):
                continue
            try:
                if _download_font(fname, spec):
                    changed = True
            except Exception:
                pass
        if on_done:
            on_done(changed)

    threading.Thread(target=worker, daemon=True).start()




def _download_icon_font():
    """Fetch NotoEmoji.ttf (outline emoji) beside the app. Validated with
    an emoji ink test - _font_ok would reject it for lacking Latin."""
    path = os.path.join(HERE, "NotoEmoji.ttf")
    try:
        if os.path.exists(path) and os.path.getsize(path) > 20000:
            return
    except Exception:
        pass
    try:
        req = urllib.request.Request(
            "https://fonts.googleapis.com/css2?family="
            "Noto+Emoji:wght@700&display=swap",
            headers={"User-Agent": OLD_UA})
        with urllib.request.urlopen(req, timeout=15) as resp:
            css = resp.read().decode("utf-8", "replace")
        import re as _re
        urls = _re.findall(r"url\((https://[^)]+)\)", css)
        for url in urls:
            req = urllib.request.Request(url,
                                         headers={"User-Agent": OLD_UA})
            with urllib.request.urlopen(req, timeout=30) as resp:
                data = resp.read()
            if len(data) < 20000 or data[:4] not in (
                    b"\x00\x01\x00\x00", b"true", b"OTTO"):
                continue
            if HAVE_PIL:
                tmp = path + ".tmp"
                with open(tmp, "wb") as fh:
                    fh.write(data)
                try:
                    probe = ImageFont.truetype(tmp, 60)
                    mask = probe.getmask("\U0001F525")
                    if mask.getbbox() is None or sum(mask) == 0:
                        os.remove(tmp)
                        continue
                except Exception:
                    try:
                        os.remove(tmp)
                    except Exception:
                        pass
                    continue
                os.replace(tmp, path)
            else:
                with open(path, "wb") as fh:
                    fh.write(data)
            return
    except Exception:
        pass


# -------------------------------------------------------------------- app ---
FONT_PACK = [
    ("Rounded", "Nunito-ExtraBold.ttf"),
    ("Clean", "Inter-Bold.ttf"),
    ("Serif", "PlayfairDisplay-Bold.ttf"),
    ("Geometric", "Poppins-SemiBold.ttf"),
    ("Code", "JetBrainsMono-Bold.ttf"),
    ("Handwritten", "Caveat-Bold.ttf"),
]
SYSTEM_FONTS = [r"C:\Windows\Fonts\segoeuib.ttf",
                r"C:\Windows\Fonts\arialbd.ttf"]


class LyrAh:
    """LyrAh v19.

    Styles (S): Constellation - Aurora - Living Canvas - Ambient Glow -
    Inkfall - Fisheye - Editorial - Codestyle - iMessage - Urdu Cinema -
    Stack. iMessage is a chat-thread look on pure black: lyric lines land
    as bubbles, dark on the left and blue on the right, the current line
    typing in word by word as its bubble grows. Right-click opens the
    full options menu — style, keep-awake, font, text size, display and
    colours — the same options Verci keeps in its Mac menu bar. Motion
    runs at up to 60 fps: the render tick is 16 ms, frames step every
    1/30 s of song position, and the once-a-second Spotify poll
    correction is blended in over half a second instead of snapping.
    Ambient Glow is the room-lighting mode: a palette wash that breathes
    and pulses as words land. X toggles the censor (explicit words show
    as *****). Fonts (T) beside the app; any missing or *invalid* font
    file re-downloads itself on startup - files are verified as real
    TTFs with real Latin glyphs, so lyrics can never render as boxes.
    Urdu Cinema renders Arabic-script lines in Noto Nastaliq Urdu,
    right-to-left, and is fully isolated - if anything in it fails, the
    app falls back and nothing else is touched. C toggles
    match-the-cover colours.
    Track changes crossfade the palette over ~1.6s and open with a title
    card. Per-track Song DNA: the style/font you pick during a song is
    remembered and restored next time it plays. Arrow-key sync nudges are
    remembered per track too. M moves between displays.
    """

    ROSE_RGB = (215, 140, 174)
    ROSE_PINK = (240, 150, 190)
    ROSE_HEX = "#d78cae"
    DIM_HEX = "#3d3d3d"
    MULTS = (1.0, 1.32, 0.82, 1.18, 0.92, 1.26, 0.88, 1.12)
    VOWELS = "aeiouy"
    FUNCTION_WORDS = {"the", "a", "an", "and", "or", "but", "to", "of",
                      "in", "on", "at", "it", "is", "i", "you", "me",
                      "my", "we", "so", "if", "as", "be", "do"}
    STYLES = ("constellation", "aurora", "canvas", "glow", "inkfall",
              "fisheye", "editorial", "codestyle", "imessage", "urdu",
              "stack", "ship", "branches", "web", "visual",
              "fisheyevisual", "codestylevisual")
    STYLE_NAMES = {"constellation": "Constellation", "aurora": "Aurora",
                   "canvas": "Living Canvas", "glow": "Ambient Glow",
                   "inkfall": "Inkfall", "fisheye": "Fisheye",
                   "editorial": "Editorial", "codestyle": "Codestyle",
                   "imessage": "Native Design", "urdu": "Urdu Cinema",
                   "stack": "Stack", "ship": "Ship", "branches": "Branches",
                   "web": "Web", "visual": "Visual",
                   "fisheyevisual": "Fisheye Visual",
                   "codestylevisual": "Codestyle Visual"}

    # Verci's "Visual" styles put an icon on every word that has one.
    # This is LyrAh's own word-to-icon map (emoji drawn in outline via
    # the Noto Emoji font, tinted to the word's state).
    ICONS = {
        "baby": "\U0001F476", "girl": "\U0001F467", "boy": "\U0001F466",
        "man": "\U0001F468", "woman": "\U0001F469", "love": "\u2764",
        "heart": "\u2764", "fire": "\U0001F525", "flame": "\U0001F525",
        "star": "\u2B50", "stars": "\u2B50", "moon": "\U0001F319",
        "sun": "\u2600", "night": "\U0001F319", "rain": "\U0001F327",
        "tears": "\U0001F4A7", "cry": "\U0001F622", "eyes": "\U0001F440",
        "eye": "\U0001F441", "angel": "\U0001F47C", "devil": "\U0001F608",
        "ghost": "\U0001F47B", "king": "\U0001F934", "queen": "\U0001F478",
        "crown": "\U0001F451", "money": "\U0001F4B0", "cash": "\U0001F4B5",
        "gold": "\U0001F3C6", "diamond": "\U0001F48E", "rose": "\U0001F339",
        "flower": "\U0001F338", "kiss": "\U0001F48B", "lips": "\U0001F444",
        "dance": "\U0001F483", "sing": "\U0001F3A4", "music": "\U0001F3B5",
        "song": "\U0001F3B5", "guitar": "\U0001F3B8", "piano": "\U0001F3B9",
        "phone": "\U0001F4F1", "call": "\U0001F4DE", "car": "\U0001F697",
        "drive": "\U0001F697", "road": "\U0001F6E3", "city": "\U0001F306",
        "home": "\U0001F3E0", "house": "\U0001F3E0", "door": "\U0001F6AA",
        "key": "\U0001F511", "lock": "\U0001F512", "light": "\U0001F4A1",
        "dark": "\U0001F311", "dream": "\U0001F4AD", "dreams": "\U0001F4AD",
        "heaven": "\u2601", "hell": "\U0001F525", "god": "\U0001F64F",
        "pray": "\U0001F64F", "war": "\u2694", "blood": "\U0001FA78",
        "bone": "\U0001F9B4", "sky": "\u2601", "sea": "\U0001F30A",
        "ocean": "\U0001F30A", "wave": "\U0001F30A", "wind": "\U0001F4A8",
        "storm": "\u26C8", "snow": "\u2744", "time": "\U0001F550",
        "clock": "\U0001F550", "forever": "\u267E", "old": "\U0001F474",
        "dead": "\U0001F480", "die": "\U0001F480", "life": "\U0001F331",
        "world": "\U0001F30D", "earth": "\U0001F30D", "soul": "\U0001F47B",
        "mind": "\U0001F9E0", "brain": "\U0001F9E0", "smile": "\U0001F642",
        "happy": "\U0001F642", "sad": "\U0001F622", "pain": "\U0001F494",
        "broken": "\U0001F494", "wine": "\U0001F377", "drink": "\U0001F943",
        "smoke": "\U0001F6AC", "high": "\U0001F680", "rocket": "\U0001F680",
        "run": "\U0001F3C3", "fly": "\U0001F54A", "fall": "\U0001F342",
        "burn": "\U0001F525", "cold": "\u2744", "hot": "\U0001F525",
        "blue": "\U0001F535", "red": "\U0001F534", "green": "\U0001F7E2",
        "black": "\u26AB", "white": "\u26AA",
    }

    def _icon_for(self, word):
        core = word.lower().strip(".,!?;:'\"()[]*_\u2026")
        if core in self.ICONS:
            return self.ICONS[core]
        if core.endswith("s") and core[:-1] in self.ICONS:
            return self.ICONS[core[:-1]]
        if core.endswith("ing") and core[:-3] in self.ICONS:
            return self.ICONS[core[:-3]]
        return None

    def _icon_font(self, size):
        """Noto Emoji (outline) font, downloaded beside the app on first
        run by _ensure_icon_font. None when unavailable - Visual styles
        then simply draw no icons."""
        if not hasattr(self, "_icon_fonts"):
            self._icon_fonts = {}
        size = max(10, int(size))
        if size not in self._icon_fonts:
            font = None
            path = os.path.join(HERE, "NotoEmoji.ttf")
            try:
                if os.path.exists(path) and os.path.getsize(path) > 20000:
                    font = ImageFont.truetype(path, size)
            except Exception:
                font = None
            self._icon_fonts[size] = font
        return self._icon_fonts[size]

    def _draw_icon(self, od, cx, cy, glyph, size, fill):
        font = self._icon_font(size)
        if font is None or glyph is None:
            return
        try:
            tw = font.getlength(glyph)
            od.text((cx - tw / 2, cy - size * 0.52), glyph, font=font,
                    fill=fill)
        except Exception:
            pass

    def __init__(self, root, player, cfg):
        self.root = root
        self.player = player
        self.cfg = cfg
        root.title("LyrAh by AHMRAH")
        root.configure(bg="#000000")
        root.attributes("-fullscreen", True)

        self.canvas = tk.Canvas(root, bg="#000000", highlightthickness=0,
                                cursor="arrow")
        self.canvas.pack(fill="both", expand=True)

        root.bind("<Escape>", lambda _e: root.destroy())
        root.bind("<f>", self.toggle_fullscreen)
        root.bind("<F>", self.toggle_fullscreen)
        root.bind("<Left>", lambda _e: self.nudge(-0.25))
        root.bind("<Right>", lambda _e: self.nudge(0.25))
        root.bind("<r>", lambda _e: self.reload_lyrics())
        root.bind("<R>", lambda _e: self.reload_lyrics())
        root.bind("<s>", lambda _e: self.cycle_style())
        root.bind("<S>", lambda _e: self.cycle_style())
        root.bind("<t>", lambda _e: self.cycle_font())
        root.bind("<T>", lambda _e: self.cycle_font())
        root.bind("<c>", lambda _e: self.toggle_cover_colors())
        root.bind("<C>", lambda _e: self.toggle_cover_colors())
        root.bind("<m>", lambda _e: self.move_to_next_monitor())
        root.bind("<M>", lambda _e: self.move_to_next_monitor())
        root.bind("<n>", lambda _e: self.toggle_mini())
        root.bind("<N>", lambda _e: self.toggle_mini())
        root.bind("<x>", lambda _e: self.toggle_censor())
        root.bind("<X>", lambda _e: self.toggle_censor())
        root.bind("<Configure>", lambda _e: self._invalidate())
        root.bind("<Button-3>", self._show_menu)
        self.canvas.bind("<Button-3>", self._show_menu)

        self.text_scale = float(cfg.get("text_scale", 1.0))
        self.keep_awake = bool(cfg.get("keep_awake", True))
        self._apply_keep_awake()
        threading.Thread(target=_download_icon_font,
                         daemon=True).start()

        self.fonts = []
        for label, fname in FONT_PACK:
            path = os.path.join(HERE, fname)
            if _font_ok(path):
                self.fonts.append((label, path))
        if not self.fonts:
            for path in SYSTEM_FONTS:
                if os.path.exists(path):
                    self.fonts.append(("System", path))
                    break
        self.font_label = cfg.get("font", self.fonts[0][0] if self.fonts
                                  else "System")
        if self.font_label not in [label for label, _ in self.fonts]:
            self.font_label = self.fonts[0][0] if self.fonts else "System"
        self._pil_fonts = {}

        ensure_fonts(lambda changed: self.root.after(
            0, lambda: changed and self._fonts_arrived()))
        self.style = "constellation" if HAVE_PIL else "stack"
        self.match_cover = cfg.get("match_cover", True)
        self.accent = self.ROSE_RGB
        self.accent_pink = self.ROSE_PINK
        # Ambient Rim (inspired by Lumn): a separate borderless overlay
        # window drawing a glowing ring in the cover colours. Settings
        # live in cfg["rim"] and in the right-click menu.
        self.rim = dict(self.cfg.get("rim") or {})
        for _k, _v in (("on", False), ("gradient", "2"), ("anim", "sync"),
                       ("thickness", "standard"), ("glow", "standard")):
            self.rim.setdefault(_k, _v)
        self._rim_win = None
        self._rim_label = None
        self._rim_hwnd = None
        self._rim_layered = False
        self._rim_bgra = []
        self._rim_size = (0, 0)
        self._rim_photo_cache = {}
        self._rim_frames = []
        self._rim_key = None
        self._rim_level = -1
        self._rim_pulse = 0.0
        self._rim_line = None
        self._rim_visible = False
        self._rim_last_play = 0.0
        self._rim_pal_seen = None
        self._rim_pal_since = 0.0
        if self.rim.get("on"):
            self.root.after(800, self._rim_apply)
        # Extras: HD cover resolution, a Mini Mode lyric
        # strip and cover wallpapers.
        self.hd_covers = bool(cfg.get("hd_covers", True))
        self._art_original = None
        self.mini_on = bool(cfg.get("mini_mode", False))
        self._mini_win = None
        self._mini_label = None
        self._mini_bar = None
        self._mini_text = None
        self._mini_drag = None
        if self.mini_on:
            self.root.after(900, self._mini_apply)
        self.glow_rgb = (120, 34, 6)
        self._pal_from = None
        self._pal_to = None
        self._pal_t0 = None

        self.track_id = None
        self.lines = None
        self.times = []
        self.word_stream = []
        self.stream_starts = []
        self.chorus_texts = set()
        self._now_title = ""
        self._now_artist = ""
        self._track_t0 = 0.0
        self.offset = 0.0
        self._drawn_key = None
        self._span_cache = {}
        self._real_spans = None
        self._layout_cache = {}
        self._bar_anim = None
        self._glow_base = None
        self._glow_key = None
        self._cover_img = None
        self._reveal_cache = {}
        self._frame_photo = None
        self._frame_item = None
        self._last_frame_pos = -1.0
        self._toast = None
        self.font = tkfont.Font(family="Segoe UI", size=80, weight="bold")
        self.font_state = tkfont.Font(family="Segoe UI", size=24)
        self.font_hint = tkfont.Font(family="Segoe UI", size=11)
        self.tick()

    # ------------------------------------------------------------ controls
    def toggle_fullscreen(self, _event=None):
        self.root.attributes(
            "-fullscreen", not self.root.attributes("-fullscreen"))
        self._invalidate()

    def _fonts_arrived(self):
        fonts = []
        for label, fname in FONT_PACK:
            path = os.path.join(HERE, fname)
            if _font_ok(path):
                fonts.append((label, path))
        if fonts:
            self.fonts = fonts
        self._pil_fonts.clear()
        self._invalidate()
        self._show_toast("Fonts installed - press T to browse them")

    def _save_profile(self):
        if self.track_id:
            profiles = self.cfg.setdefault("profiles", {})
            profiles[self.track_id] = {"style": self.style,
                                       "font": self.font_label}
            save_config(self.cfg)

    def cycle_style(self):
        i = self.STYLES.index(self.style)
        self._set_style(self.STYLES[(i + 1) % len(self.STYLES)])

    def _set_style(self, name):
        if not HAVE_PIL and name != "stack":
            name = "stack"
        self.style = name
        self._bar_anim = None
        self._frame_item = None
        self.canvas.delete("all")
        self._save_profile()
        self._show_toast("Style: " + self.STYLE_NAMES.get(
            name, name.capitalize()))
        self._invalidate()

    def _set_font(self, label):
        if label not in [lab for lab, _ in self.fonts]:
            return
        self.font_label = label
        self.cfg["font"] = label
        save_config(self.cfg)
        self._save_profile()
        self._show_toast(f"Font: {label}")
        self._invalidate()

    def cycle_font(self):
        if not self.fonts:
            return
        labels = [label for label, _ in self.fonts]
        i = labels.index(self.font_label)
        self.font_label = labels[(i + 1) % len(labels)]
        self.cfg["font"] = self.font_label
        save_config(self.cfg)
        self._save_profile()
        self._show_toast(f"Font: {self.font_label}")
        self._invalidate()

    def toggle_cover_colors(self):
        self.match_cover = not self.match_cover
        self.cfg["match_cover"] = self.match_cover
        save_config(self.cfg)
        if not self.match_cover:
            self._set_palette(None)
        elif self.track_id:
            snap = self.player.snapshot()
            self._load_art(snap)
        self._show_toast("Cover colours: "
                         + ("on" if self.match_cover else "off"))
        self._invalidate()

    def move_to_next_monitor(self):
        try:
            import ctypes

            class RECT(ctypes.Structure):
                _fields_ = [("left", ctypes.c_long), ("top", ctypes.c_long),
                            ("right", ctypes.c_long),
                            ("bottom", ctypes.c_long)]

            monitors = []
            proc = ctypes.WINFUNCTYPE(
                ctypes.c_bool, ctypes.c_ulong, ctypes.c_ulong,
                ctypes.POINTER(RECT), ctypes.c_double)

            def cb(_hmon, _hdc, lprc, _data):
                r = lprc.contents
                monitors.append((r.left, r.top, r.right - r.left,
                                 r.bottom - r.top))
                return True

            ctypes.windll.user32.EnumDisplayMonitors(0, None, proc(cb), 0)
            if len(monitors) < 2:
                return
            cur_x = self.root.winfo_x()
            idx = next((i for i, m in enumerate(monitors)
                        if abs(m[0] - cur_x) < 60), 0)
            nx, ny, nw, nh = monitors[(idx + 1) % len(monitors)]
            self.root.attributes("-fullscreen", False)
            self.root.geometry(f"{nw}x{nh}+{nx}+{ny}")
            self.root.after(
                200, lambda: self.root.attributes("-fullscreen", True))
            self._invalidate()
        except Exception:
            pass

    def nudge(self, delta):
        self.offset = round(self.offset + delta, 2)
        if self.track_id:
            self.cfg.setdefault("nudges", {})[self.track_id] = self.offset
            save_config(self.cfg)
        self._invalidate()

    def reload_lyrics(self):
        self.track_id = None
        self._invalidate()

    def toggle_censor(self):
        self.cfg["censor"] = not self.cfg.get("censor", True)
        save_config(self.cfg)
        self._show_toast("Censor "
                         + ("on - explicit words show as *****"
                            if self.cfg["censor"] else "off"))
        self.reload_lyrics()

    # ------------------------------------------------------------- menu ---
    def _apply_keep_awake(self):
        try:
            import ctypes
            flags = 0x80000000  # ES_CONTINUOUS
            if self.keep_awake:
                flags |= 0x00000001 | 0x00000002  # SYSTEM + DISPLAY
            ctypes.windll.kernel32.SetThreadExecutionState(flags)
        except Exception:
            pass

    def toggle_keep_awake(self):
        self.keep_awake = not self.keep_awake
        self.cfg["keep_awake"] = self.keep_awake
        save_config(self.cfg)
        self._apply_keep_awake()
        self._show_toast("Keep screen awake: "
                         + ("on" if self.keep_awake else "off"))

    def _set_text_scale(self, value):
        self.text_scale = float(value)
        self.cfg["text_scale"] = self.text_scale
        save_config(self.cfg)
        self._pil_fonts.clear()
        self._show_toast(f"Text size: {int(self.text_scale * 100)}%")
        self._invalidate()

    def _list_monitors(self):
        try:
            import ctypes

            class RECT(ctypes.Structure):
                _fields_ = [("left", ctypes.c_long), ("top", ctypes.c_long),
                            ("right", ctypes.c_long),
                            ("bottom", ctypes.c_long)]

            monitors = []
            proc = ctypes.WINFUNCTYPE(
                ctypes.c_bool, ctypes.c_ulong, ctypes.c_ulong,
                ctypes.POINTER(RECT), ctypes.c_double)

            def cb(_hmon, _hdc, lprc, _data):
                r = lprc.contents
                monitors.append((r.left, r.top, r.right - r.left,
                                 r.bottom - r.top))
                return True

            ctypes.windll.user32.EnumDisplayMonitors(0, None, proc(cb), 0)
            return monitors
        except Exception:
            return []

    def _move_to_monitor(self, monitors, i):
        try:
            nx, ny, nw, nh = monitors[i]
            self.root.attributes("-fullscreen", False)
            self.root.geometry(f"{nw}x{nh}+{nx}+{ny}")
            self.root.after(
                200, lambda: self.root.attributes("-fullscreen", True))
            self._invalidate()
        except Exception:
            pass

    def _pick_lyric_colour(self):
        try:
            from tkinter import colorchooser
            rgb, _hex = colorchooser.askcolor(title="Lyric text colour")
        except Exception:
            return
        if not rgb:
            return
        self.match_cover = False
        self.cfg["match_cover"] = False
        save_config(self.cfg)
        self._set_palette(tuple(int(c) for c in rgb))
        self._show_toast("Lyric colour set - cover sync off")
        self._invalidate()

    def _reset_colours(self):
        self.match_cover = True
        self.cfg["match_cover"] = True
        save_config(self.cfg)
        if self.track_id:
            snap = self.player.snapshot()
            self._load_art(snap)
        else:
            self._set_palette(None)
        self._show_toast("Colours reset - cover sync on")
        self._invalidate()

    def _open_updates(self):
        import webbrowser
        webbrowser.open("https://github.com/theycallmeahmed/LyrAh")

    def _show_license(self):
        from tkinter import messagebox
        messagebox.showinfo(
            "LyrAh License",
            "LyrAh by AHMRAH\nFree forever. MIT License.\n"
            "https://github.com/theycallmeahmed/LyrAh")

    def _show_menu(self, event):
        menu = tk.Menu(self.root, tearoff=0)
        style_var = tk.StringVar(value=self.style)
        style_menu = tk.Menu(menu, tearoff=0)
        for name in self.STYLES:
            style_menu.add_radiobutton(
                label=self.STYLE_NAMES.get(name, name.capitalize()),
                variable=style_var, value=name,
                command=lambda n=name: self._set_style(n))
        menu.add_cascade(label="Style", menu=style_menu)
        awake_var = tk.BooleanVar(value=self.keep_awake)
        menu.add_checkbutton(label="Keep Screen Awake", variable=awake_var,
                             command=self.toggle_keep_awake)
        menu.add_separator()
        font_var = tk.StringVar(value=self.font_label)
        font_menu = tk.Menu(menu, tearoff=0)
        if self.fonts:
            for label, _path in self.fonts:
                font_menu.add_radiobutton(
                    label=label, variable=font_var, value=label,
                    command=lambda lab=label: self._set_font(lab))
        else:
            font_menu.add_command(label="(fonts loading...)",
                                  state="disabled")
        menu.add_cascade(label="Font", menu=font_menu)
        size_var = tk.DoubleVar(value=self.text_scale)
        size_menu = tk.Menu(menu, tearoff=0)
        for pct in (0.8, 0.9, 1.0, 1.1, 1.25):
            size_menu.add_radiobutton(
                label=f"{int(pct * 100)}%", variable=size_var, value=pct,
                command=lambda p=pct: self._set_text_scale(p))
        size_menu.add_separator()
        size_menu.add_command(label="Reset",
                              command=lambda: self._set_text_scale(1.0))
        menu.add_cascade(label="Text Size", menu=size_menu)
        menu.add_separator()
        monitors = self._list_monitors()
        if len(monitors) > 1:
            disp_menu = tk.Menu(menu, tearoff=0)
            cur_x = self.root.winfo_x()
            cur = next((i for i, m in enumerate(monitors)
                        if abs(m[0] - cur_x) < 60), 0)
            disp_var = tk.IntVar(value=cur)
            for i, m in enumerate(monitors):
                disp_menu.add_radiobutton(
                    label=f"Display {i + 1} ({m[2]}x{m[3]})",
                    variable=disp_var, value=i,
                    command=lambda i=i: self._move_to_monitor(monitors, i))
            menu.add_cascade(label="Display", menu=disp_menu)
        else:
            menu.add_command(label="Move to Next Display",
                             command=self.move_to_next_monitor)
        colour_menu = tk.Menu(menu, tearoff=0)
        cover_var = tk.BooleanVar(value=self.match_cover)
        colour_menu.add_checkbutton(
            label="Auto Sync (cover colours)", variable=cover_var,
            command=self.toggle_cover_colors)
        colour_menu.add_command(label="Lyric Text...",
                                command=self._pick_lyric_colour)
        colour_menu.add_command(label="Reset Colours",
                                command=self._reset_colours)
        menu.add_cascade(label="Colour", menu=colour_menu)
        rim_menu = tk.Menu(menu, tearoff=0)
        rim_on = tk.BooleanVar(value=bool(self.rim.get("on")))
        rim_menu.add_checkbutton(label="Enabled", variable=rim_on,
                                 command=self._rim_toggle)
        rim_menu.add_separator()
        grad_var = tk.StringVar(value=self.rim.get("gradient", "2"))
        rim_menu.add_radiobutton(
            label="Gradient: Two Colours", variable=grad_var, value="2",
            command=lambda: self._rim_set("gradient", "2"))
        rim_menu.add_radiobutton(
            label="Gradient: One Colour", variable=grad_var, value="1",
            command=lambda: self._rim_set("gradient", "1"))
        anim_var = tk.StringVar(value=self.rim.get("anim", "sync"))
        rim_menu.add_radiobutton(
            label="Animation: Music Sync", variable=anim_var, value="sync",
            command=lambda: self._rim_set("anim", "sync"))
        rim_menu.add_radiobutton(
            label="Animation: Still", variable=anim_var, value="still",
            command=lambda: self._rim_set("anim", "still"))
        rim_menu.add_separator()
        th_var = tk.StringVar(value=self.rim.get("thickness", "standard"))
        for lab, val in (("Thickness: Slim", "slim"),
                         ("Thickness: Standard", "standard"),
                         ("Thickness: Wide", "wide")):
            rim_menu.add_radiobutton(
                label=lab, variable=th_var, value=val,
                command=lambda v=val: self._rim_set("thickness", v))
        gl_var = tk.StringVar(value=self.rim.get("glow", "standard"))
        for lab, val in (("Glow: Low", "low"), ("Glow: Standard", "standard"),
                         ("Glow: High", "high")):
            rim_menu.add_radiobutton(
                label=lab, variable=gl_var, value=val,
                command=lambda v=val: self._rim_set("glow", v))
        menu.add_cascade(label="Ambient Rim", menu=rim_menu)
        extras_menu = tk.Menu(menu, tearoff=0)
        hd_var = tk.BooleanVar(value=self.hd_covers)
        extras_menu.add_checkbutton(
            label="HD Covers (iTunes / Deezer / Archive)",
            variable=hd_var, command=self.toggle_hd_covers)
        mini_var = tk.BooleanVar(value=self.mini_on)
        extras_menu.add_checkbutton(label="Mini Mode (N)",
                                    variable=mini_var,
                                    command=self.toggle_mini)
        extras_menu.add_separator()
        extras_menu.add_command(label="Save Cover Wallpaper",
                                command=self._save_wallpaper)
        extras_menu.add_command(label="Set Cover as Wallpaper",
                                command=self._set_wallpaper)
        menu.add_cascade(label="Extras", menu=extras_menu)
        censor_var = tk.BooleanVar(value=bool(self.cfg.get("censor", True)))
        menu.add_checkbutton(label="Profanity Censor", variable=censor_var,
                             command=self.toggle_censor)
        fs_var = tk.BooleanVar(
            value=bool(self.root.attributes("-fullscreen")))
        menu.add_checkbutton(label="Fullscreen", variable=fs_var,
                             command=self.toggle_fullscreen)
        menu.add_command(label="Reload Lyrics", command=self.reload_lyrics)
        menu.add_separator()
        menu.add_command(label="Check for Updates...",
                         command=self._open_updates)
        menu.add_command(label="License...", command=self._show_license)
        menu.add_separator()
        menu.add_command(label="Quit LyrAh", command=self.root.destroy)
        try:
            menu.tk_popup(event.x_root, event.y_root)
        finally:
            menu.grab_release()

    def _invalidate(self):
        self._drawn_key = None
        self._last_frame_pos = -1.0

    def _show_toast(self, text):
        self._toast = (text, time.monotonic() + 1.6)

    # --------------------------------------------------------- word timing
    def _syllables(self, word):
        groups, prev_vowel = 0, False
        for ch in word.lower():
            is_vowel = ch in self.VOWELS
            if is_vowel and not prev_vowel:
                groups += 1
            prev_vowel = is_vowel
        return max(groups, 1)

    def _word_weight(self, word, is_last):
        """Phoneme-aware estimate: syllables + long-vowel/diphthong bonus,
        a discount for function words, and line-final lengthening."""
        w = word.lower().strip(".,!?;:'\"()[]")
        if not w:
            return 0.6
        weight = self._syllables(w) * 1.15
        for digraph in ("aa", "ee", "oo", "ai", "au", "ay", "ey", "oy",
                        "ea", "ie", "igh"):
            weight += 0.35 * w.count(digraph)
        weight += 0.12 * max(0, len(w) - 2 * self._syllables(w))
        if w in self.FUNCTION_WORDS:
            weight *= 0.8
        if is_last:
            weight *= 1.2
        return max(weight, 0.45)

    def _word_spans(self, idx, duration_s):
        if idx in self._span_cache:
            return self._span_cache[idx]
        real = getattr(self, "_real_spans", None)
        if real and idx < len(real) and real[idx]:
            spans = [(ws, we) for ws, we, _w in real[idx]]
            self._span_cache[idx] = spans
            return spans
        words = self.lines[idx][1].split()
        start = self.lines[idx][0]
        end = (self.lines[idx + 1][0] if idx + 1 < len(self.lines)
               else duration_s)
        end = max(end, start + 0.4)
        weights = [self._word_weight(wd, i == len(words) - 1)
                   for i, wd in enumerate(words)]
        total = sum(weights) or 1.0
        spans, t = [], start
        for weight in weights:
            span = (end - start) * weight / total
            spans.append((t, t + span))
            t += span
        self._span_cache[idx] = spans
        return spans

    def _current_word(self, idx, pos, duration_s):
        spans = self._word_spans(idx, duration_s)
        for i, (ws, we) in enumerate(spans):
            if ws <= pos < we:
                return i
        return len(spans) - 1 if pos >= spans[-1][1] else 0

    # ------------------------------------------------------ art + palette
    @staticmethod
    def _palette_of(rgb):
        if rgb is None:
            return (LyrAh.ROSE_RGB, LyrAh.ROSE_PINK, (120, 34, 6))
        pink = tuple(int(c + (255 - c) * 0.35) for c in rgb)
        glow = (int(rgb[0] * 0.50), int(rgb[1] * 0.16), int(rgb[2] * 0.10))
        return (rgb, pink, glow)

    def _set_palette(self, rgb):
        self._pal_from = (self.accent, self.accent_pink, self.glow_rgb)
        self._pal_to = self._palette_of(rgb)
        self._pal_t0 = time.monotonic()

    def _tick_palette(self):
        if self._pal_t0 is None:
            return
        t = (time.monotonic() - self._pal_t0) / 1.6
        if t >= 1.0:
            self.accent, self.accent_pink, self.glow_rgb = self._pal_to
            self._pal_t0 = None
            return
        e = self._ease_out(t)

        def lerp(a, b):
            return tuple(int(x + (y - x) * e) for x, y in zip(a, b))

        self.accent = lerp(self._pal_from[0], self._pal_to[0])
        self.accent_pink = lerp(self._pal_from[1], self._pal_to[1])
        step = int(t * 8) / 8  # glow crossfades in steps (its blur is dear)
        e8 = self._ease_out(step)
        self.glow_rgb = tuple(
            int(x + (y - x) * e8)
            for x, y in zip(self._pal_from[2], self._pal_to[2]))

    def _extract_palette(self, img):
        try:
            small = img.resize((48, 48)).convert("RGB")
            colors = small.getcolors(48 * 48) or []
            best, best_score = None, -1.0
            for count, (r, g, b) in colors:
                mx, mn = max(r, g, b), min(r, g, b)
                sat = (mx - mn) / max(mx, 1)
                val = mx / 255.0
                if val < 0.25 or val > 0.92 or sat < 0.25:
                    continue
                score = count * sat * (0.4 + val)
                if score > best_score:
                    best, best_score = (r, g, b), score
            return best
        except Exception:
            return None

    def _prepare_cover(self, img):
        """The Living Canvas backdrop: centre band of the artwork,
        blurred and darkened once per track, then only cropped/zoomed."""
        try:
            side = min(img.size)
            left = (img.size[0] - side) // 2
            top = (img.size[1] - side) // 2
            sq = img.crop((left, top, left + side, top + side))
            sq = sq.resize((960, 960))
            band = sq.crop((0, 210, 960, 750))
            band = band.filter(ImageFilter.GaussianBlur(radius=26))
            from PIL import ImageEnhance

            return ImageEnhance.Brightness(band).enhance(0.60)
        except Exception:
            return None

    # ------------------------------------------------------------ HD covers
    # Identify the recording through MusicBrainz/iTunes/Deezer, pull the
    # largest cover available, and enhance it on-device - the same chain
    # the big paid apps use, but kept to a single light file: largest
    # official artwork first, then a careful Lanczos upscale + detail
    # pass when the best available art is still small.
    @staticmethod
    def _norm_text(text):
        text = (text or "").lower()
        text = re.sub(r"\(.*?\)|\[.*?\]", " ", text)
        text = re.sub(r"[^a-z0-9]+", " ", text)
        return " ".join(text.split())

    def _fetch_json(self, url, timeout=8):
        req = urllib.request.Request(
            url, headers={
                "User-Agent": "LyrAh/18.0 "
                              "(https://github.com/theycallmeahmed/LyrAh)",
                "Accept": "application/json"})
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return json.loads(resp.read().decode("utf-8", "replace"))

    def _resolve_hd_art_url(self, title, artist):
        if not self._norm_text(title):
            return None
        query = f"{title} {artist}".strip()
        want_t = self._norm_text(title)
        want_a = self._norm_text(artist)
        # iTunes: artworkUrl100 upgrades cleanly to 1200x1200.
        try:
            data = self._fetch_json(
                "https://itunes.apple.com/search?media=music&entity=song"
                "&limit=5&term=" + urllib.parse.quote_plus(query))
            for item in (data or {}).get("results", []):
                if self._norm_text(item.get("trackName", "")) != want_t:
                    continue
                got_a = self._norm_text(item.get("artistName", ""))
                if want_a and want_a not in got_a and got_a not in want_a:
                    continue
                art = item.get("artworkUrl100") or ""
                if art:
                    return art.replace("100x100bb.jpg", "1200x1200bb.jpg")
        except Exception:
            pass
        # Deezer: cover_xl is 1000x1000.
        try:
            data = self._fetch_json(
                "https://api.deezer.com/search?limit=5&q="
                + urllib.parse.quote_plus(query))
            for item in (data or {}).get("data", []):
                if self._norm_text(item.get("title", "")) != want_t:
                    continue
                art = (item.get("album") or {}).get("cover_xl")
                if art:
                    return art
        except Exception:
            pass
        # MusicBrainz -> Cover Art Archive front-1200.
        try:
            q = (f'recording:"{title}" AND artistname:"{artist}"'
                 if artist else f'recording:"{title}"')
            data = self._fetch_json(
                "https://musicbrainz.org/ws/2/recording/?fmt=json&limit=5"
                "&query=" + urllib.parse.quote(q))
            for rec in (data or {}).get("recordings", []):
                for rel in rec.get("releases", []) or []:
                    rid = rel.get("id")
                    if rid:
                        return ("https://coverartarchive.org/release/"
                                f"{rid}/front-1200")
        except Exception:
            pass
        return None

    def _enhance_cover(self, img):
        try:
            img = img.convert("RGB")
            side = max(img.size)
            if side < 1000:
                scale = min(2.0, 1200 / max(side, 1))
                img = img.resize(
                    (int(img.size[0] * scale), int(img.size[1] * scale)),
                    Image.LANCZOS)
            img = ImageEnhance.Color(img).enhance(1.05)
            img = ImageEnhance.Contrast(img).enhance(1.04)
            img = ImageEnhance.Sharpness(img).enhance(1.6)
            return img.filter(
                ImageFilter.UnsharpMask(radius=2, percent=68, threshold=3))
        except Exception:
            return img

    def toggle_hd_covers(self):
        self.hd_covers = not self.hd_covers
        self.cfg["hd_covers"] = self.hd_covers
        try:
            save_config(self.cfg)
        except Exception:
            pass
        if self.hd_covers and self.track_id:
            snap = self.player.snapshot()
            if snap.get("track_id") == self.track_id:
                self._load_art(snap)
        self._show_toast("HD covers "
                         + ("on" if self.hd_covers else "off"))

    def _load_art(self, snap):
        if not HAVE_PIL:
            return
        url = snap["art_url"]
        track_id = snap["track_id"]
        title = snap.get("title") or ""
        artist = snap.get("artist") or ""

        def apply_image(img):
            if self.track_id != track_id:
                return
            self._art_original = img
            self._cover_img = self._prepare_cover(img)
            if self.match_cover:
                self._set_palette(self._extract_palette(img))
            self._invalidate()

        def loader():
            import io

            img = None
            if url:
                try:
                    req = urllib.request.Request(
                        url, headers={"User-Agent": "LyrAh/18.0"})
                    with urllib.request.urlopen(req, timeout=10) as resp:
                        data = resp.read()
                    img = Image.open(io.BytesIO(data)).convert("RGB")
                    self.root.after(0, lambda im=img: apply_image(im))
                except Exception:
                    img = None
            if not self.hd_covers:
                return
            try:
                hd_url = self._resolve_hd_art_url(title, artist)
                if not hd_url or hd_url == url:
                    return
                req = urllib.request.Request(
                    hd_url, headers={"User-Agent": "LyrAh/18.0"})
                with urllib.request.urlopen(req, timeout=12) as resp:
                    data = resp.read()
                hd = Image.open(io.BytesIO(data)).convert("RGB")
                if img is not None and max(hd.size) <= max(img.size):
                    return
                hd = self._enhance_cover(hd)
                self.root.after(0, lambda im=hd: apply_image(im))
            except Exception:
                pass

        threading.Thread(target=loader, daemon=True).start()

    # ------------------------------------------------------------ PIL bits
    def _font_path(self, label=None):
        label = label or self.font_label
        for lab, path in self.fonts:
            if lab == label:
                return path
        return self.fonts[0][1] if self.fonts else None

    def _pil_font(self, size, label=None):
        scale = getattr(self, "text_scale", 1.0)
        key = (label or self.font_label, size, round(scale, 2))
        if key not in self._pil_fonts:
            font = None
            px = max(8, int(size * scale))
            path = self._font_path(label)
            if path:
                try:
                    font = ImageFont.truetype(path, px)
                except Exception:
                    font = None
            if font is None:
                # Never let a bad font file blank the lyrics: fall back to
                # a Windows system font, which always covers English.
                for sys_path in SYSTEM_FONTS:
                    if os.path.exists(sys_path):
                        try:
                            font = ImageFont.truetype(sys_path, px)
                            break
                        except Exception:
                            pass
            if font is not None:
                self._pil_fonts[key] = font
                return font
            return ImageFont.load_default()  # uncached: fonts may arrive
        return self._pil_fonts[key]
        return self._pil_fonts[key]

    def _glow_base_pil(self, w, h):
        key = (w, h, self.glow_rgb)
        if self._glow_key == key and self._glow_base is not None:
            return self._glow_base
        base = Image.new("RGB", (w, h), (10, 17, 34))
        dark = Image.new("RGB", (w, h), (4, 6, 12))
        mask = Image.new("L", (w, h), 0)
        md = ImageDraw.Draw(mask)
        md.ellipse([-w * 0.25, -h * 0.35, w * 0.95, h * 0.95], fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(radius=120))
        base = Image.composite(dark, base, mask)
        gr, gg, gb = self.glow_rgb
        glow = Image.new("RGB", (w, h), (0, 0, 0))
        gd = ImageDraw.Draw(glow)
        gd.ellipse([w * 0.02, -h * 0.16, w * 0.58, h * 0.10],
                   fill=(gr, gg, gb))
        gd.ellipse([w * 0.22, h * 0.90, w * 0.72, h * 1.18],
                   fill=(int(gr * 0.85), int(gg * 0.85), int(gb * 0.85)))
        gd.ellipse([-w * 0.06, h * 0.18, w * 0.05, h * 0.72],
                   fill=(int(gr * 0.6), int(gg * 0.6), int(gb * 0.6)))
        gd.ellipse([w * 0.97, h * 0.30, w * 1.05, h * 0.80],
                   fill=(int(gr * 0.45), int(gg * 0.45), int(gb * 0.45)))
        glow = glow.filter(ImageFilter.GaussianBlur(radius=90))
        from PIL import ImageChops

        base = ImageChops.add(base, glow)
        self._glow_base = base
        self._glow_key = key
        return base

    @staticmethod
    def _ease_out_back(t):
        c1, c3 = 1.70158, 3.70158
        t = min(max(t, 0.0), 1.0)
        return 1 + c3 * (t - 1) ** 3 + c1 * (t - 1) ** 2

    @staticmethod
    def _ease_out(t):
        t = min(max(t, 0.0), 1.0)
        return 1 - (1 - t) ** 3

    @staticmethod
    def _sparkle(draw, x, y, radius, color):
        import math

        waist = radius * 0.20
        pts = []
        for k in range(8):
            ang = k * math.pi / 4
            rad = radius if k % 2 == 0 else waist
            pts.append((x + rad * math.cos(ang), y + rad * math.sin(ang)))
        draw.polygon(pts, fill=color)

    NOTE_CHARS = "♪♫♩♬"

    def _is_note_word(self, word):
        return bool(word) and all(ch in self.NOTE_CHARS for ch in word)

    def _note_font(self, size):
        """Segoe UI Symbol carries the musical-note glyphs the display
        fonts lack; without it, lyric lines that are just a note during
        instrumental breaks render as nothing."""
        key = ("symbol", size)
        if key not in self._pil_fonts:
            path = r"C:\Windows\Fonts\seguisym.ttf"
            if os.path.exists(path):
                self._pil_fonts[key] = ImageFont.truetype(path, size)
            else:
                self._pil_fonts[key] = self._pil_font(size)
        return self._pil_fonts[key]

    def _blit(self, frame):
        self._frame_photo = ImageTk.PhotoImage(frame)
        if self._frame_item is None:
            self.canvas.delete("all")
            self._frame_item = self.canvas.create_image(
                0, 0, image=self._frame_photo, anchor="nw")
        else:
            self.canvas.itemconfig(self._frame_item,
                                   image=self._frame_photo)

    def _draw_toast(self, od, w, h):
        if self._toast and time.monotonic() < self._toast[1]:
            text = self._toast[0]
            font = self._pil_font(max(15, int(h * 0.020)))
            tw = font.getlength(text)
            x, y = (w - tw) / 2, h - int(h * 0.055)
            od.rounded_rectangle([x - 16, y - 10, x + tw + 16, y + 30],
                                 radius=14, fill=(20, 24, 34, 200))
            od.text((x, y), text, font=font, fill=(235, 238, 245, 255))

    def _reveal_title_layer(self, w, h):
        key = (self.track_id, w, h, self._now_title, self.font_label)
        if key in self._reveal_cache:
            return self._reveal_cache[key]
        font, _s = self._fit_pil_font(self._now_title, int(h * 0.052),
                                      w * 0.8)
        tw = font.getlength(self._now_title)
        layer = Image.new("RGBA", (int(tw) + 16, int(h * 0.10)),
                          (0, 0, 0, 0))
        ld = ImageDraw.Draw(layer)
        ld.text((8, h * 0.012), self._now_title, font=font,
                fill=(242, 244, 248, 255))
        self._reveal_cache = {key: layer}
        return layer

    def _draw_title_card(self, frame_img, od, w, h):
        """Cinematic Reveal: departure dim, colour already crossfading,
        artist letterspaced in, title scaling 92% -> 100%, accent rule
        growing underneath, then everything hands over to the lyrics."""
        age = time.monotonic() - self._track_t0
        if age > 3.2 or not self._now_title:
            return
        out = 1.0 if age < 2.5 else max(0.0, (3.2 - age) / 0.7)
        if age < 0.35:  # departure: the old scene dims away
            od.rectangle([0, 0, w, h],
                         fill=(2, 3, 6, int(150 * (1 - age / 0.35))))
        artist_a = min(max((age - 0.45) / 0.3, 0.0), 1.0) * out
        if artist_a > 0:
            font = self._pil_font(int(h * 0.024))
            self._draw_tracked(od, w / 2, h * 0.395,
                               self._now_artist.upper(), font, 4,
                               self.accent_pink + (int(235 * artist_a),),
                               anchor_center=True)
        title_a = min(max((age - 0.95) / 0.25, 0.0), 1.0) * out
        if title_a > 0:
            layer = self._reveal_title_layer(w, h)
            scale = 0.92 + 0.08 * self._ease_out(
                min(max((age - 0.95) / 1.05, 0.0), 1.0))
            nw = max(2, int(layer.width * scale))
            nh = max(2, int(layer.height * scale))
            scaled = layer.resize((nw, nh), Image.BILINEAR)
            if title_a < 1.0:
                alpha = scaled.split()[3].point(
                    lambda v: int(v * title_a))
                scaled.putalpha(alpha)
            frame_img.alpha_composite(scaled, (int((w - nw) / 2),
                                               int(h * 0.45)))
            prog = min(max((age - 1.2) / 0.6, 0.0), 1.0) * out
            if prog > 0:
                half = (nw / 2) * prog
                od.line([w / 2 - half, h * 0.545, w / 2 + half,
                         h * 0.545], fill=self.accent + (255,), width=2)

    def _draw_dust(self, od, w, h, pos, seed_key):
        import math
        import random

        rng = random.Random(hash(("dust", seed_key)) & 0xFFFFFFFF)
        for _ in range(34):
            bx = rng.uniform(0, w)
            by = rng.uniform(0, h)
            speed = rng.uniform(0.05, 0.16)
            phase = rng.uniform(0, 6.28)
            r = rng.uniform(0.8, 2.0)
            x = bx + 14 * math.sin(pos * speed + phase)
            y = by + 10 * math.cos(pos * speed * 0.8 + phase)
            alpha = int(22 + 26 * (0.5 + 0.5 * math.sin(
                pos * speed * 1.7 + phase * 2)))
            od.ellipse([x - r, y - r, x + r, y + r],
                       fill=(220, 228, 240, alpha))

    @staticmethod
    def _tracked_width(font, text, tracking):
        return sum(font.getlength(ch) for ch in text) + \
            tracking * max(0, len(text) - 1)

    def _draw_tracked(self, od, x, y, text, font, tracking, fill,
                      anchor_center=False):
        total = self._tracked_width(font, text, tracking)
        if anchor_center:
            x -= total / 2
        for ch in text:
            od.text((x, y), ch, font=font, fill=fill)
            x += font.getlength(ch) + tracking
        return total

    # ------------------------------------------------------------- drawing
    def tick(self):
        try:
            self._render()
        except Exception:
            pass
        self.root.after(16, self.tick)

    def _render(self):
        self._tick_palette()
        snap = self.player.snapshot()
        try:
            self._rim_update(snap)
        except Exception:
            pass
        w = max(self.canvas.winfo_width(), 2)
        h = max(self.canvas.winfo_height(), 2)
        cx = w // 2
        duration_s = (snap["duration_ms"] or 0) / 1000.0

        if snap["track_id"] is None:
            self._mini_update("Press play in Spotify", False)
            if snap["error"]:
                state = f"Spotify connection problem: {snap['error']}"
            elif not self.player.auth.access_token:
                state = "Waiting for approval in your browser..."
            elif HAVE_PIL:
                self._render_idle_clock(w, h)
                return
            else:
                state = "Connected. Press play in Spotify."
            key = ("state", state, w, h)
            if key != self._drawn_key:
                self._drawn_key = key
                self._frame_item = None
                self.canvas.delete("all")
                self.canvas.create_text(
                    cx, h // 2, text=state, font=self.font_state,
                    fill="#888888", anchor="center")
                self.canvas.create_text(
                    cx, h - 22, font=self.font_hint, fill="#444444",
                    anchor="center",
                    text="S style - T font - C cover colours - M screen - "
                         "X censor - arrows nudge - Esc exit")
            return

        if snap["track_id"] != self.track_id:
            self._on_new_track(snap)

        if not self.lines:
            self._mini_update(
                f"{snap.get('title', '')} - {snap.get('artist', '')}",
                snap["playing"])
            key = ("loading", snap["track_id"], w, h)
            if key != self._drawn_key:
                self._drawn_key = key
                self._frame_item = None
                self.canvas.delete("all")
                msg = ("Loading lyrics..." if self.lines is None
                       else "No synced lyrics found for this track.")
                self.canvas.create_text(cx, h // 2, text=msg,
                                        font=self.font_state, fill="#888888",
                                        anchor="center")
            return

        pos = snap["progress_ms"] / 1000.0 + self.offset
        _mi = bisect.bisect_right(self.times, pos) - 1
        if self.lines:
            self._mini_update(
                self.lines[_mi][1] if _mi >= 0 else self.lines[0][1],
                snap["playing"])

        if self.style in ("fisheye", "fisheyevisual"):
            self._render_fisheye(pos, snap["playing"], w, h)
            return

        idx = bisect.bisect_right(self.times, pos) - 1
        if idx < 0:
            if self.style == "urdu":
                self._render_urdu(idx, pos, duration_s, w, h)
                return
            if self.style == "canvas":
                self._render_canvas(idx, pos, duration_s, w, h)
                return
            if self.style == "glow":
                self._render_glow(idx, pos, duration_s, w, h)
                return
            if self.style == "inkfall":
                self._render_inkfall(idx, pos, duration_s, w, h)
                return
            if self.style == "imessage":
                self._render_imessage(idx, pos, duration_s, w, h)
                return
            if self.style in ("aurora", "editorial"):
                self._render_lines_style(idx, pos, duration_s, w, h)
                return
            if self._drawn_key != ("intro", snap["track_id"]):
                self._drawn_key = ("intro", snap["track_id"])
                self._frame_item = None
                self.canvas.delete("all")
            return
        words = self.lines[idx][1].split()
        if not words:
            return
        cur = self._current_word(idx, pos, duration_s)

        if self.style == "constellation":
            self._render_constellation(idx, words, cur, pos, duration_s,
                                       snap["playing"], w, h)
        elif self.style in ("aurora", "editorial"):
            self._render_lines_style(idx, pos, duration_s, w, h)
        elif self.style == "canvas":
            self._render_canvas(idx, pos, duration_s, w, h)
        elif self.style == "glow":
            self._render_glow(idx, pos, duration_s, w, h)
        elif self.style == "inkfall":
            self._render_inkfall(idx, pos, duration_s, w, h)
        elif self.style == "urdu":
            self._render_urdu(idx, pos, duration_s, w, h)
        elif self.style in ("codestyle", "codestylevisual"):
            self._render_codestyle(idx, pos, duration_s, w, h)
        elif self.style == "ship":
            self._render_ship(idx, pos, duration_s, w, h)
        elif self.style == "branches":
            self._render_branches(idx, pos, duration_s, w, h)
        elif self.style == "web":
            self._render_web(idx, pos, duration_s, w, h)
        elif self.style == "visual":
            self._render_visual(idx, pos, duration_s, w, h)
        elif self.style == "imessage":
            self._render_imessage(idx, pos, duration_s, w, h)
        else:
            self._render_stack(idx, words, cur, w, h)

    def _render_idle_clock(self, w, h):
        now = time.localtime()
        key = ("clock", now.tm_hour, now.tm_min, now.tm_sec, w, h,
               self.font_label, self.glow_rgb)
        if key == self._drawn_key:
            return
        self._drawn_key = key
        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        big = self._pil_font(int(h * 0.20))
        clock = time.strftime("%H:%M", now)
        tw = big.getlength(clock)
        od.text(((w - tw) / 2, h * 0.30), clock, font=big,
                fill=(240, 243, 248, 255))
        date_font = self._pil_font(int(h * 0.034))
        date = time.strftime("%A, %d %B", now)
        tw = date_font.getlength(date)
        od.text(((w - tw) / 2, h * 0.545), date, font=date_font,
                fill=(198, 206, 218, 255))
        hint_font = self._pil_font(int(h * 0.020))
        hint = "Press play in Spotify"
        tw = hint_font.getlength(hint)
        od.text(((w - tw) / 2, h * 0.625), hint, font=hint_font,
                fill=(140, 150, 165, 255))
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # ---------------------------------------------------- constellation ---
    def _constellation_layout(self, idx, words, w, h):
        cache_key = (self.track_id, idx, w, h)
        if cache_key in self._layout_cache:
            return self._layout_cache[cache_key]
        import math
        import random

        rng = random.Random(hash((self.track_id, idx)) & 0xFFFFFFFF)
        n = len(words)
        pattern = idx % 4  # formations evolve line by line
        points = []
        y = h * 0.5
        for i in range(n):
            fx = (i + 0.5) / n
            x = w * (0.09 + 0.82 * fx) + rng.uniform(-w * 0.025, w * 0.025)
            jit = rng.uniform(-h * 0.05, h * 0.05)
            if pattern == 0:  # scatter walk
                y += rng.uniform(-h * 0.14, h * 0.14)
            elif pattern == 1:  # wave
                y = h * 0.5 + math.sin(fx * math.pi * 1.6) * h * 0.17 + jit
            elif pattern == 2:  # arc
                y = h * 0.54 - math.cos((fx - 0.5) * math.pi) * h * 0.20 \
                    + jit
            else:  # diagonal
                y = h * (0.30 + 0.40 * fx) + jit
            y = min(max(y, h * 0.16), h * 0.84)
            points.append((x, y))
        self._layout_cache[cache_key] = points
        return points

    def _render_constellation(self, idx, words, cur, pos, duration_s,
                              playing, w, h):
        if not playing and self._drawn_key == ("const", self.track_id, idx,
                                               cur, w, h, self.font_label,
                                               self.accent):
            return
        if playing and abs(pos - self._last_frame_pos) < 0.012:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("const", self.track_id, idx, cur, w, h,
                           self.font_label, self.accent)

        import math

        spans = self._word_spans(idx, duration_s)
        points = self._constellation_layout(idx, words, w, h)
        small = max(17, int(h * 0.021))
        big = int(h * 0.080)

        drift_x = 3.0 * math.sin(pos * 2 * math.pi / 7.0)
        drift_y = 2.4 * math.sin(pos * 2 * math.pi / 9.0 + 1.3)
        points = [(x + drift_x, y + drift_y) for x, y in points]

        frame = self._glow_base_pil(w, h).convert("RGBA")
        overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        od = ImageDraw.Draw(overlay)
        self._draw_dust(od, w, h, pos, self.track_id)
        white = (242, 244, 248)

        def word_size(i):
            ws, we = spans[i]
            if pos < ws:
                return None
            if pos <= we:
                e = self._ease_out_back((pos - ws) / 0.22)
                return int(small + (big - small) * e)
            e = self._ease_out((pos - we) / 0.28)
            return int(big - (big - small) * e)

        sizes = [word_size(i) for i in range(len(words))]

        for i in range(1, len(words)):
            if sizes[i] is None:
                continue
            ws = spans[i][0]
            prog = min(max((pos - ws) / 0.35, 0.0), 1.0)
            px, py = points[i - 1]
            x, y = points[i]
            od.line([px, py, px + (x - px) * prog, py + (y - py) * prog],
                    fill=(198, 210, 228, 115), width=1)

        order = [i for i in range(len(words)) if i != cur] + [cur]
        for i in order:
            size = sizes[i]
            if size is None:
                continue
            ws = spans[i][0]
            fade = min(max((pos - ws) / 0.18, 0.0), 1.0)
            x, y = points[i]
            is_cur = i == cur
            font = self._pil_font(max(size, 8))
            text = words[i].lower()
            if self._is_note_word(text):
                font = self._note_font(max(size, 8))
            tw = font.getlength(text)
            if is_cur:
                self._sparkle(od, x, y, 17 * fade + 4,
                              self.accent_pink + (int(255 * fade),))
            else:
                self._sparkle(od, x, y, 6.5, white + (int(235 * fade),))
            gap = 20 if is_cur else 11
            if x + gap + tw <= w - 10:
                tx, anchor = x + gap, "lm"
            else:
                tx, anchor = x - gap, "rm"
            if is_cur:
                wage = pos - spans[i][0]
                if wage < 0.16:  # Prism split on the word's first frames
                    off = int(5 * (1 - wage / 0.16))
                    od.text((tx - off, y), text, font=font, anchor=anchor,
                            fill=(255, 70, 90, int(110 * fade)))
                    od.text((tx + off, y), text, font=font, anchor=anchor,
                            fill=(70, 220, 255, int(110 * fade)))
            od.text((tx, y), text, font=font, anchor=anchor,
                    fill=white + (int(255 * fade),))

        self._draw_title_card(overlay, od, w, h)
        self._draw_toast(od, w, h)
        frame = Image.alpha_composite(frame, overlay).convert("RGB")
        self._blit(frame)

    # ------------------------------------------------- aurora/editorial ---
    def _aurora_bg(self, w, h, pos):
        """Low-res flowing colour fields from the track palette, upscaled.
        Rendered small (480x270) and blurred - the expensive look, cheap."""
        import math

        sw, sh = 480, 270
        img = Image.new("RGB", (sw, sh), (5, 7, 14))
        d = ImageDraw.Draw(img)
        r, g, b = self.accent
        fields = [
            (r, g, b, 0.30, 0.36, 0.16),
            (int(r * 0.45), int(g * 0.5), int(b * 1.15 + 30), 0.72, 0.62,
             0.20),
            (int(r * 1.05 + 20), int(g * 0.35), int(b * 0.55), 0.55, 0.20,
             0.13),
        ]
        for fr, fg, fb, fx, fy, rad in fields:
            cxp = sw * (fx + 0.05 * math.sin(pos * 0.11 + fx * 9))
            cyp = sh * (fy + 0.05 * math.cos(pos * 0.09 + fy * 7))
            rw, rh = sw * rad * 2.1, sh * rad * 2.4
            d.ellipse([cxp - rw, cyp - rh, cxp + rw, cyp + rh],
                      fill=(min(fr, 120), min(fg, 120), min(fb, 120)))
        img = img.filter(ImageFilter.GaussianBlur(radius=42))
        img = img.resize((w, h), Image.BILINEAR)
        from PIL import ImageEnhance

        return ImageEnhance.Brightness(img).enhance(0.82).convert("RGBA")

    def _fit_pil_font(self, text, base_size, max_width, label=None):
        size = base_size
        while size > 16:
            font = self._pil_font(size, label)
            if font.getlength(text) <= max_width:
                return font, size
            size -= 3
        return self._pil_font(size, label), size

    def _render_lines_style(self, idx, pos, duration_s, w, h):
        style = self.style
        key = (style, self.track_id, idx, round(pos * 30), w, h,
               self.font_label, self.accent)
        if key == self._drawn_key:
            return
        self._drawn_key = key

        if style == "aurora":
            frame = self._aurora_bg(w, h, pos)
        else:
            frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        self._draw_dust(od, w, h, pos, self.track_id)

        cur_idx = max(idx, 0)
        text_now = self.lines[cur_idx][1] if self.lines else ""
        is_chorus = text_now.strip().lower() in self.chorus_texts
        spans = self._word_spans(cur_idx, duration_s) if self.lines else []
        cur_word = self._current_word(cur_idx, pos, duration_s) \
            if self.lines else 0
        words = text_now.split()

        if style == "editorial":
            self._editorial_body(od, w, h, cur_idx, words, cur_word,
                                 is_chorus)
        else:
            self._aurora_body(od, w, h, cur_idx, words, cur_word, spans,
                              pos, is_chorus, ghost=(style == "aurora"))
        self._draw_title_card(frame, od, w, h)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    def _aurora_body(self, od, w, h, idx, words, cur_word, spans, pos,
                     is_chorus, ghost=False):
        if ghost and idx >= 1:
            gtext = self.lines[idx - 1][1]
            gfont, _g = self._fit_pil_font(gtext, int(h * 0.15), w * 0.92)
            gw = gfont.getlength(gtext)
            od.text(((w - gw) / 2, h * 0.14), gtext, font=gfont,
                    fill=(235, 238, 245, 16))
        base = int(h * (0.082 if is_chorus else 0.072))
        line = " ".join(words)
        font, fsize = self._fit_pil_font(line, base, w * 0.86)
        total = font.getlength(line)
        space_w = font.getlength(" ")
        x = (w - total) / 2
        cy = h * 0.46
        for i, wd in enumerate(words):
            text = wd.lower()
            wfont = self._note_font(fsize) if self._is_note_word(text) \
                else font
            ww = wfont.getlength(text)
            if i < cur_word:
                fill = self.accent_pink + (255,)
            elif i == cur_word:
                fill = (255, 255, 255, 255)
                wage = pos - spans[i][0] if i < len(spans) else 9.0
                if wage < 0.16:  # Prism: RGB layers split, then snap in
                    off = int(5 * (1 - wage / 0.16))
                    od.text((x - off, cy), text, font=wfont, anchor="lm",
                            fill=(255, 70, 90, 110))
                    od.text((x + off, cy), text, font=wfont, anchor="lm",
                            fill=(70, 220, 255, 110))
                for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                    od.text((x + dx, cy + dy), text, font=wfont,
                            fill=self.accent + (110,))
            else:
                fill = (205, 210, 220, 165)
            od.text((x, cy), text, font=wfont, anchor="lm", fill=fill)
            x += ww + space_w
        small_font = self._pil_font(int(h * 0.026))
        if idx >= 1 and not ghost:
            prev = self.lines[idx - 1][1]
            tw = small_font.getlength(prev)
            od.text(((w - tw) / 2, cy - h * 0.115), prev, font=small_font,
                    fill=(200, 206, 218, 105))
        if idx + 1 < len(self.lines):
            nxt = self.lines[idx + 1][1]
            tw = small_font.getlength(nxt)
            od.text(((w - tw) / 2, cy + h * 0.115), nxt, font=small_font,
                    fill=(200, 206, 218, 105))

    def _editorial_body(self, od, w, h, idx, words, cur_word, is_chorus):
        label = "Serif" if any(lab == "Serif" for lab, _ in self.fonts) \
            else self.font_label
        margin = w * 0.13
        # masthead
        small = self._pil_font(int(h * 0.020), label)
        self._draw_tracked(od, margin, h * 0.13,
                           self._now_artist.upper(), small, 3,
                           (190, 196, 208, 255))
        title_font = self._pil_font(int(h * 0.034), label)
        od.text((margin, h * 0.165), self._now_title, font=title_font,
                fill=(238, 240, 244, 255))
        od.line([margin, h * 0.235, w - margin, h * 0.235],
                fill=self.accent + (255,), width=2)
        # lyric block, lower third
        base = int(h * (0.078 if is_chorus else 0.068))
        line = " ".join(words)
        font, fsize = self._fit_pil_font(line, base, w * 0.74, label)
        space_w = font.getlength(" ")
        x = margin
        cy = h * 0.60
        for i, wd in enumerate(words):
            text = wd.lower()
            wfont = self._note_font(fsize) if self._is_note_word(text) \
                else font
            if i < cur_word:
                fill = self.accent_pink + (255,)
            elif i == cur_word:
                fill = (255, 255, 255, 255)
            else:
                fill = (208, 212, 220, 170)
            od.text((x, cy), text, font=wfont, anchor="lm", fill=fill)
            x += wfont.getlength(text) + space_w
        dim_font = self._pil_font(int(h * 0.024), label)
        if idx >= 1:
            od.text((margin, cy - h * 0.105), self.lines[idx - 1][1],
                    font=dim_font, fill=(198, 204, 214, 100))
        if idx + 1 < len(self.lines):
            od.text((margin, cy + h * 0.105), self.lines[idx + 1][1],
                    font=dim_font, fill=(198, 204, 214, 100))

    # --------------------------------------------------------- fisheye ---
    def _render_fisheye(self, pos, playing, w, h):
        if not self.word_stream:
            return
        if not playing and self._drawn_key == ("fish", self.track_id,
                                               round(pos * 30), w, h):
            return
        if playing and abs(pos - self._last_frame_pos) < 0.012:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("fish", self.track_id, round(pos * 30), w, h)

        gi = bisect.bisect_right(self.stream_starts, pos) - 1
        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        if gi >= 0:
            ws, we, _wd = self.word_stream[gi]
            focus = gi + min(max((pos - ws) / max(we - ws, 0.05), 0.0), 1.0)
            big_f = int(h * 0.115)
            for j in range(max(0, gi - 2), min(len(self.word_stream),
                                               gi + 3)):
                d = j - focus
                scale = 1.0 / (1.0 + 1.5 * abs(d))
                size = max(10, int(big_f * scale))
                alpha = int(255 / (1.0 + 0.85 * abs(d)))
                font = self._pil_font(size)
                text = self.word_stream[j][2].lower()
                if self._is_note_word(text):
                    font = self._note_font(size)
                tw = font.getlength(text)
                y = h / 2 + d * h * 0.17
                od.text(((w - tw) / 2, y - size * 0.55), text, font=font,
                        fill=(242, 244, 248, alpha))
                if self.style == "fisheyevisual":
                    glyph = self._icon_for(text)
                    if glyph:
                        self._draw_icon(od, w / 2, y - size * 1.02,
                                        glyph, int(size * 0.85),
                                        (255, 213, 94, alpha))
        self._draw_title_card(frame, od, w, h)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # ------------------------------------------------------- codestyle ---
    def _render_codestyle(self, idx, pos, duration_s, w, h):
        if abs(pos - self._last_frame_pos) < 0.012 and \
                self._drawn_key is not None and \
                self._drawn_key[0] == "code" and \
                self._drawn_key[2] == idx:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("code", self.track_id, idx, round(pos * 30),
                           w, h, self.font_label)

        import math

        spans = self._word_spans(idx, duration_s)
        label = "Code" if any(lab == "Code" for lab, _ in self.fonts) \
            else self.font_label
        size = max(20, int(h * 0.030))
        font = self._pil_font(size, label)
        char_w = font.getlength("M")
        line_h = size * 1.9
        margin = w * 0.07
        first = max(0, idx - 7)

        frame = Image.new("RGB", (w, h), (13, 17, 23)).convert("RGBA")
        od = ImageDraw.Draw(frame)
        od.rectangle([0, 0, w, int(h * 0.052)], fill=(22, 27, 34, 255))
        for i, dot in enumerate(((255, 95, 86), (255, 189, 46),
                                 (39, 201, 63))):
            cxp = int(margin * 0.45) + i * int(size * 0.95)
            r = int(size * 0.30)
            od.ellipse([cxp - r, int(h * 0.026) - r, cxp + r,
                        int(h * 0.026) + r], fill=dot + (255,))
        name = (self._now_title or "lyrics").replace(" ", "_").lower()
        od.text((margin, h * 0.014), f"{name}.txt", font=font,
                fill=(160, 170, 185, 255))

        y = h * 0.13
        for li in range(first, min(len(self.lines), idx + 1)):
            is_cur = li == idx
            num = f"{li + 1:>3}"
            od.text((margin, y), num, font=font,
                    fill=(90, 100, 115, 255) if not is_cur
                    else (150, 160, 175, 255))
            x = margin + 5 * char_w
            words = self.lines[li][1].split()
            if is_cur:
                done_w = self._current_word(li, pos, duration_s)
                spans_li = spans
                for wi, wd in enumerate(words):
                    if wi < done_w:
                        fill = (126, 231, 135, 255)
                    elif wi == done_w:
                        fill = (240, 246, 252, 255)
                    else:
                        fill = (110, 118, 129, 255)
                    wfont = self._note_font(size) \
                        if self._is_note_word(wd) else font
                    od.text((x, y), wd, font=wfont, fill=fill)
                    x += wfont.getlength(wd) + font.getlength(" ")
                    if self.style == "codestylevisual":
                        glyph = self._icon_for(wd)
                        if glyph:
                            self._draw_icon(
                                od, x - font.getlength(" ")
                                + char_w * 0.42, y + size * 0.52,
                                glyph, int(size * 0.95),
                                (255, 213, 94, 255))
                            x += char_w * 1.1
                ws, we = spans_li[done_w]
                frac = min(max((pos - ws) / max(we - ws, 0.05), 0.0), 1.0)
                typed = int(len(words[done_w]) * frac)
                bx = margin + 5 * char_w
                for wd in words[:done_w]:
                    bx += font.getlength(wd) + font.getlength(" ")
                    if self.style == "codestylevisual" \
                            and self._icon_for(wd):
                        bx += char_w * 1.1
                bx += font.getlength(words[done_w][:typed])
                if math.sin(pos * 2 * math.pi * 1.6) > -0.2:
                    od.rectangle([bx + 3, y + 2, bx + 3 + char_w * 0.62,
                                  y + size * 1.18],
                                 fill=(248, 81, 73, 255))
            else:
                lfont = self._note_font(size) if all(
                    self._is_note_word(wd) for wd in words) else font
                od.text((x, y), " ".join(words), font=lfont,
                        fill=(88, 96, 108, 255))
            y += line_h
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # --------------------------------------------------------- imessage ---
    def _render_imessage(self, idx, pos, duration_s, w, h):
        # Native Design, matched to Verci's own reel footage: a thread of
        # right-aligned bubbles on pure black. The line being sung is a
        # bright blue bubble, shown whole from its first moment - no word
        # typing in this style. The next two lines wait underneath in
        # charcoal, exactly as they will be sung, and flip blue when their
        # turn comes; lines already sung stay above in dimming blue. When
        # the song steps to the next line the whole thread glides up one
        # slot instead of jumping.
        key = ("imessage", self.track_id, idx, round(pos * 30), w, h,
               self.font_label)
        if key == self._drawn_key:
            return
        self._drawn_key = key

        frame = Image.new("RGB", (w, h), (0, 0, 0)).convert("RGBA")
        od = ImageDraw.Draw(frame)
        if not self.lines:
            self._draw_toast(od, w, h)
            self._blit(frame.convert("RGB"))
            return

        size = max(20, int(h * 0.032))
        font = self._pil_font(size, self.font_label)
        space_w = font.getlength(" ")
        line_h = int(size * 1.30)
        pad_x = int(size * 0.62)
        pad_y = int(size * 0.40)
        margin = int(w * 0.055)
        gap = int(size * 0.55)
        max_text_w = int(w * 0.58) - 2 * pad_x
        white = (255, 255, 255)
        blue = (11, 112, 214)
        charcoal = (46, 44, 42)

        def shaped(text):
            if _arabic_ratio(text) > 0.3:
                try:
                    import arabic_reshaper
                    from bidi.algorithm import get_display
                    return get_display(arabic_reshaper.reshape(text))
                except Exception:
                    return text
            return text

        # Window: up to 3 sung lines, the current line, 2 upcoming.
        if idx < 0:
            win = list(range(0, min(3, len(self.lines))))
        else:
            win = list(range(max(0, idx - 3),
                             min(len(self.lines), idx + 3)))

        def layout(li):
            words = self.lines[li][1].split()
            if not words:
                return None
            wrapped, cur_words, cur_w = [], [], 0.0
            for wd in words:
                ww = font.getlength(shaped(wd))
                add = ww if not cur_words else ww + space_w
                if cur_words and cur_w + add > max_text_w:
                    wrapped.append(cur_words)
                    cur_words, cur_w = [wd], ww
                else:
                    cur_words.append(wd)
                    cur_w += add
            if cur_words:
                wrapped.append(cur_words)
            text_w = max(
                sum(font.getlength(shaped(wd)) for wd in lw)
                + space_w * (len(lw) - 1) for lw in wrapped)
            return (wrapped, int(text_w) + 2 * pad_x,
                    len(wrapped) * line_h + 2 * pad_y - int(size * 0.30))

        items = {}
        for li in win:
            lay = layout(li)
            if lay:
                items[li] = lay

        def positions(window):
            # y of each line in a window whose current line (its idx) is
            # anchored at 40% of the height; history above, previews below.
            ys = {}
            if not window:
                return ys
            cur_li = min(window, key=lambda l: abs(l - idx)) \
                if idx >= 0 else window[0]
            y = int(h * 0.40)
            seq = sorted(window)
            ci = seq.index(cur_li)
            for l in reversed(seq[:ci]):
                y -= items[l][2] + gap
                ys[l] = y
            ys[cur_li] = int(h * 0.40)
            y = int(h * 0.40) + items[cur_li][2] + gap
            for l in seq[ci + 1:]:
                ys[l] = y
                y += items[l][2] + gap
            return ys

        now = time.monotonic()
        if getattr(self, "_imsg_idx", None) != idx:
            self._imsg_prev = getattr(self, "_imsg_last", {})
            self._imsg_t0 = now
            self._imsg_idx = idx
        glide = min(1.0, (now - self._imsg_t0) / 0.45)
        ease = 1 - (1 - glide) ** 3
        target = positions(win)
        prev = self._imsg_prev or {}
        last = {}

        def bubble(li, y, alpha):
            wrapped, bw, bh = items[li]
            if idx < 0 or li > idx:
                base, dim = charcoal, 1.0
            elif li == idx:
                base, dim = blue, 1.0
            else:
                base = blue
                dim = max(0.38, 1.0 - 0.20 * (idx - li))
            fill = tuple(int(c * dim) for c in base)
            layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
            ld = ImageDraw.Draw(layer)
            x0 = w - margin - bw
            a = int(255 * alpha)
            ld.rounded_rectangle([x0, y, x0 + bw, y + bh],
                                 radius=int(size * 0.52),
                                 fill=fill + (a,))
            tail_y = y + bh - int(size * 0.10)
            ld.polygon([(x0 + bw - int(size * 0.30), tail_y),
                        (x0 + bw - int(size * 0.02),
                         y + bh + int(size * 0.20)),
                        (x0 + bw - int(size * 0.72), tail_y)],
                       fill=fill + (a,))
            tcol = tuple(int(c * dim) for c in white) + (a,) \
                if li <= idx else white + (a,)
            ty = y + pad_y - int(size * 0.13)
            for lw in wrapped:
                tx = x0 + pad_x
                for wd in lw:
                    disp = shaped(wd)
                    ld.text((tx, ty), disp, font=font, fill=tcol)
                    tx += font.getlength(disp) + space_w
                ty += line_h
            frame.alpha_composite(layer)
            last[li] = (y, alpha)

        for li in sorted(target):
            ty_ = target[li]
            if li in prev and glide < 1.0:
                py_, pa_ = prev[li]
                y = py_ + (ty_ - py_) * ease
                alpha = pa_ + (1.0 - pa_) * ease
            elif li in prev:
                y, alpha = ty_, 1.0
            else:
                y, alpha = ty_, ease if li <= idx else 1.0
            bubble(li, int(y), alpha)
        # Lines that just left the window glide up and fade out.
        if glide < 1.0:
            for li, (py_, pa_) in prev.items():
                if li not in target and li in items:
                    bubble(li, int(py_ - (items[li][2] + gap) * ease),
                           pa_ * (1 - ease))
                    last.pop(li, None)
        self._imsg_last = last
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # ------------------------------------------------------------ stack ---
    def _render_stack(self, idx, words, cur, w, h):
        key = (self.track_id, idx, cur, w, h, self.font_label, self.accent)
        if key == self._drawn_key:
            return
        self._drawn_key = key
        self.canvas.delete("all")
        n = len(words)
        cx = w // 2
        avail_h = h * 0.86
        line_h = avail_h / n
        base_size = int(min(line_h * 0.98, w * 0.16))
        start_y = h * 0.07

        sung_fill = "#%02x%02x%02x" % self.accent
        self.font = tkfont.Font(family="Segoe UI", size=base_size,
                                weight="bold")

        def font_for(i, size):
            return tkfont.Font(family="Segoe UI", size=size, weight="bold")

        widths = []
        for i, wd in enumerate(words):
            size = int(base_size * self.MULTS[i % len(self.MULTS)])
            fnt = font_for(i, size)
            widths.append((size, fnt, fnt.measure(wd.lower())))
        widest = max(item[2] for item in widths)
        if widest > w * 0.92:
            scale = (w * 0.92) / widest
            widths = [(max(10, int(s * scale)), font_for(i, max(10, int(
                s * scale))), font_for(i, max(10, int(s * scale))).measure(
                wd.lower()))
                for i, (s, _f, _m) in enumerate(widths)
                for wd in [words[i]]]
            widest = max(item[2] for item in widths)

        targets = []
        for i in range(n):
            size = widths[i][0]
            targets.append((cx - widest / 2, start_y + i * line_h
                            + (line_h - size) / 2))

        now = time.monotonic()
        anim = self._bar_anim
        if anim is None or anim[0] != (self.track_id, idx):
            fx, fy = targets[cur]
            self._bar_anim = ((self.track_id, idx), fx, fy, fx, fy, now)
            anim = self._bar_anim
        elif anim[4] != targets[cur][0] or anim[5] != targets[cur][1]:
            self._bar_anim = ((self.track_id, idx), anim[2], anim[3],
                              targets[cur][0], targets[cur][1], now)
            anim = self._bar_anim
        _k, x0, y0, x1, y1, t0 = anim
        tt = min(max((now - t0) / 0.22, 0.0), 1.0)
        ease = 1 - (1 - tt) ** 3
        bar_x = x0 + (x1 - x0) * ease
        bar_y = y0 + (y1 - y0) * ease
        cur_size = widths[cur][0]
        slant = cur_size * 0.28
        bar_w = widest * 1.03
        pad_y = cur_size * 0.14
        pts = [bar_x - slant / 2, bar_y - pad_y,
               bar_x + bar_w + slant / 2, bar_y - pad_y,
               bar_x + bar_w - slant / 2, bar_y + cur_size + pad_y,
               bar_x + slant / 2, bar_y + cur_size + pad_y]
        self.canvas.create_polygon(pts, fill=sung_fill, outline="")

        for i, wd in enumerate(words):
            size, fnt, _m = widths[i]
            x = cx - widest / 2
            y = start_y + i * line_h + line_h / 2
            fill = "#f2f4f8" if i == cur else (
                sung_fill if i < cur else self.DIM_HEX)
            self.canvas.create_text(x, y, text=wd.lower(), font=fnt,
                                    fill=fill, anchor="w")
        if self._toast and time.monotonic() < self._toast[1]:
            self.canvas.create_text(
                cx, h - 30, text=self._toast[0], fill="#c8cede",
                font=self.font_hint, anchor="center")

    # ------------------------------------------- living canvas/inkfall ---
    def _render_canvas(self, idx, pos, duration_s, w, h):
        key = ("canvas", self.track_id, idx, round(pos * 30), w, h,
               self.font_label, self.accent, self._cover_img is not None)
        if key == self._drawn_key:
            return
        self._drawn_key = key
        import math

        if self._cover_img is not None:
            scale = 1.06 + 0.02 * math.sin(pos * 0.07)
            cw, chh = 960 / scale, 540 / scale
            cxp = 480 + 16 * math.sin(pos * 0.045)
            cyp = 270 + 10 * math.cos(pos * 0.038)
            box = (int(cxp - cw / 2), int(cyp - chh / 2),
                   int(cxp + cw / 2), int(cyp + chh / 2))
            frame = self._cover_img.crop(box).resize(
                (w, h), Image.BILINEAR).convert("RGBA")
        else:
            frame = self._aurora_bg(w, h, pos)
        is_chorus = bool(idx >= 0 and self.lines and
                         self.lines[idx][1].strip().lower()
                         in self.chorus_texts)
        if is_chorus:
            from PIL import ImageEnhance

            frame = ImageEnhance.Brightness(
                frame.convert("RGB")).enhance(1.13).convert("RGBA")
        od = ImageDraw.Draw(frame)
        self._draw_dust(od, w, h, pos, self.track_id)
        if idx >= 0 and self.lines:
            words = self.lines[idx][1].split()
            cur = self._current_word(idx, pos, duration_s)
            spans = self._word_spans(idx, duration_s)
            self._aurora_body(od, w, h, idx, words, cur, spans, pos,
                              is_chorus, ghost=True)
        self._draw_title_card(frame, od, w, h)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    def _render_glow(self, idx, pos, duration_s, w, h):
        """Ambient Glow - the room-lighting half of the setup (the Lumn
        effect, built into the app): a big soft wash in the track's own
        palette that breathes slowly, pulses each time a word lands and
        lifts on the chorus, with the current line centred over it.
        Made for the TV in a dark room."""
        key = ("glow", self.track_id, idx, round(pos * 30), w, h,
               self.font_label, self.accent, self.glow_rgb)
        if key == self._drawn_key:
            return
        self._drawn_key = key
        import math

        from PIL import ImageEnhance

        pulse = 0.0
        is_chorus = False
        if idx >= 0 and self.lines:
            spans = self._word_spans(idx, duration_s)
            cur = self._current_word(idx, pos, duration_s)
            if 0 <= cur < len(spans):
                pulse = math.exp(-3.0 * max(pos - spans[cur][0], 0.0))
            is_chorus = (self.lines[idx][1].strip().lower()
                         in self.chorus_texts)
        breathe = 0.05 * math.sin(pos * 0.45)
        level = 0.72 + breathe + 0.38 * pulse + (0.13 if is_chorus else 0.0)
        frame = ImageEnhance.Brightness(
            self._glow_base_pil(w, h).convert("RGB")).enhance(level)
        frame = frame.convert("RGBA")
        od = ImageDraw.Draw(frame)
        self._draw_dust(od, w, h, pos, self.track_id)
        if idx >= 0 and self.lines:
            words = self.lines[idx][1].split()
            cur = self._current_word(idx, pos, duration_s)
            spans = self._word_spans(idx, duration_s)
            self._aurora_body(od, w, h, idx, words, cur, spans, pos,
                              is_chorus, ghost=True)
        self._draw_title_card(frame, od, w, h)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    def _render_inkfall(self, idx, pos, duration_s, w, h):
        key = ("ink", self.track_id, idx, round(pos * 30), w, h,
               self.font_label, self.accent)
        if key == self._drawn_key:
            return
        self._drawn_key = key
        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        self._draw_dust(od, w, h, pos, self.track_id)
        if idx >= 0 and self.lines:
            words = self.lines[idx][1].split()
            spans = self._word_spans(idx, duration_s)
            cur = self._current_word(idx, pos, duration_s)
            line = " ".join(words)
            font, fsize = self._fit_pil_font(line, int(h * 0.070),
                                             w * 0.86)
            total = font.getlength(line)
            space_w = font.getlength(" ")
            x = (w - total) / 2
            cy = h * 0.47
            for i, wd in enumerate(words):
                text = wd.lower()
                wfont = self._note_font(fsize) \
                    if self._is_note_word(text) else font
                ww = wfont.getlength(text)
                ws, we = spans[i]
                if pos >= ws:
                    fade = min(max((pos - ws) / 0.30, 0.0), 1.0)
                    if i == cur:
                        pad = int(fsize * 0.35)
                        layer = Image.new(
                            "RGBA", (int(ww) + pad * 2, int(fsize * 1.7)),
                            (0, 0, 0, 0))
                        ld = ImageDraw.Draw(layer)
                        ld.text((pad, fsize * 0.35), text, font=wfont,
                                fill=self.accent + (255,))
                        layer = layer.filter(ImageFilter.GaussianBlur(
                            radius=max(2, int(fsize * 0.10))))
                        la = layer.split()[3].point(
                            lambda v: int(v * 0.55 * fade))
                        layer.putalpha(la)
                        frame.alpha_composite(
                            layer, (int(x - pad), int(cy - fsize * 0.85)))
                        fill = (255, 255, 255, int(255 * fade))
                    elif i < cur:
                        fill = self.accent_pink + (int(255 * fade),)
                    else:
                        fill = (205, 210, 220, int(165 * fade))
                    od.text((x, cy), text, font=wfont, anchor="lm",
                            fill=fill)
                x += ww + space_w
            small_font = self._pil_font(int(h * 0.026))
            if idx >= 1:
                prev = self.lines[idx - 1][1]
                tw = small_font.getlength(prev)
                od.text(((w - tw) / 2, cy - h * 0.115), prev,
                        font=small_font, fill=(200, 206, 218, 90))
            if idx + 1 < len(self.lines):
                nxt = self.lines[idx + 1][1]
                tw = small_font.getlength(nxt)
                od.text(((w - tw) / 2, cy + h * 0.115), nxt,
                        font=small_font, fill=(200, 206, 218, 90))
        self._draw_title_card(frame, od, w, h)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    def _draw_silk(self, od, w, h, pos):
        """Flowing translucent ribbons behind the Urdu composition."""
        import math

        for frac, amp, speed, alpha in ((0.28, 26, 0.05, 30),
                                        (0.55, 34, 0.035, 20),
                                        (0.78, 22, 0.06, 26)):
            base_y = h * frac
            top, bot = [], []
            for xi in range(0, w + 1, 16):
                ph = pos * speed * 6.28 + xi / w * 4.2 + frac * 9
                yy = base_y + amp * math.sin(ph)
                top.append((xi, yy))
                bot.append((xi, yy + 13 + 5 * math.sin(ph + 1.2)))
            od.polygon(top + bot[::-1], fill=self.accent + (alpha,))

    # ------------------------------------------------------------ urdu ---
    @staticmethod
    def _is_arabic(text):
        return any("؀" <= ch <= "ۿ" for ch in text)

    def _urdu_font(self, size):
        key = ("nastaliq", size)
        if key not in self._pil_fonts:
            path = os.path.join(HERE, "NotoNastaliqUrdu-Bold.ttf")
            font = None
            if _font_ok(path):
                try:
                    font = ImageFont.truetype(path, size)
                except Exception:
                    font = None
            self._pil_fonts[key] = (font if font is not None
                                    else self._pil_font(size))
        return self._pil_fonts[key]

    def _urdu_display(self, word, font):
        """(display_text, width, draw_kwargs) for Urdu text. Prefers
        Pillow's libraqm shaping (direction/language), falls back to
        arabic-reshaper + python-bidi, then to the raw word. Isolated:
        any failure degrades the look, never the app."""
        try:
            from PIL import features

            if features.check("raqm"):
                kw = {"direction": "rtl", "language": "ur"}
                return word, font.getlength(word, **kw), kw
        except Exception:
            pass
        try:
            import arabic_reshaper
            from bidi.algorithm import get_display

            shaped = get_display(arabic_reshaper.reshape(word))
            return shaped, font.getlength(shaped), {}
        except Exception:
            return word, font.getlength(word), {}

    def _render_urdu(self, idx, pos, duration_s, w, h):
        try:
            self._render_urdu_inner(idx, pos, duration_s, w, h)
        except Exception:
            # Urdu Cinema can fail without taking anything else down:
            # fall back to Aurora for this frame.
            try:
                if idx >= 0 and self.lines:
                    self.style = "aurora"
                    self._render_lines_style(idx, pos, duration_s, w, h)
                    self.style = "urdu"
            except Exception:
                pass

    def _render_urdu_inner(self, idx, pos, duration_s, w, h):
        key = ("urdu", self.track_id, idx, round(pos * 30), w, h,
               self.accent)
        if key == self._drawn_key:
            return
        self._drawn_key = key
        frame = self._aurora_bg(w, h, pos)
        od = ImageDraw.Draw(frame)
        self._draw_dust(od, w, h, pos, self.track_id)
        self._draw_silk(od, w, h, pos)
        if idx >= 0 and self.lines:
            line = self.lines[idx][1]
            if self._is_arabic(line):
                self._urdu_body(od, w, h, idx, pos, duration_s)
            else:
                words = line.split()
                cur = self._current_word(idx, pos, duration_s)
                spans = self._word_spans(idx, duration_s)
                self._aurora_body(od, w, h, idx, words, cur, spans, pos,
                                  line.strip().lower()
                                  in self.chorus_texts)
        self._draw_title_card(frame, od, w, h)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    def _urdu_body(self, od, w, h, idx, pos, duration_s):
        words = self.lines[idx][1].split()
        cur = self._current_word(idx, pos, duration_s)
        font = self._urdu_font(int(h * 0.072))
        space_w = font.getlength(" ") * 2.2
        rendered = [self._urdu_display(wd, font) for wd in words]
        total = sum(r[1] for r in rendered) + space_w * (len(words) - 1)
        if total > w * 0.88:
            font = self._urdu_font(
                max(20, int(h * 0.072 * (w * 0.88) / total)))
            rendered = [self._urdu_display(wd, font) for wd in words]
            total = sum(r[1] for r in rendered) + \
                space_w * (len(words) - 1)
        cursor = (w + total) / 2  # right edge: words flow right-to-left
        cy = h * 0.47
        for i, (disp, width, kw) in enumerate(rendered):
            left = cursor - width
            if i < cur:
                fill = self.accent_pink + (255,)
            elif i == cur:
                fill = (255, 255, 255, 255)
                for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                    od.text((left + dx, cy + dy), disp, font=font,
                            fill=self.accent + (110,), anchor="lm", **kw)
            else:
                fill = (208, 213, 222, 175)
            od.text((left, cy), disp, font=font, anchor="lm", fill=fill,
                    **kw)
            cursor = left - space_w
        small = self._urdu_font(int(h * 0.034))
        for j, yy in ((idx - 1, cy - h * 0.185),
                      (idx + 1, cy + h * 0.185)):
            if 0 <= j < len(self.lines):
                disp, tw, kw = self._urdu_display(self.lines[j][1], small)
                od.text(((w - tw) / 2, yy), disp, font=small, anchor="lm",
                        fill=(200, 206, 218, 110), **kw)

    # ------------------------------------------------------------ ship ---
    def _render_ship(self, idx, pos, duration_s, w, h):
        """Verci's Ship: lines lie on a wall that drifts and tilts in 3D;
        words land one by one, the current word in a solid white tile."""
        if abs(pos - self._last_frame_pos) < 0.012 and self._drawn_key \
                and self._drawn_key[0] == "ship" \
                and self._drawn_key[2] == idx:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("ship", self.track_id, idx, round(pos * 30),
                           w, h, self.font_label)
        import math

        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        drift = -((pos * 11) % 46) + math.sin(pos * 0.33) * 9
        for li, yfrac, scale, base_alpha in (
                (idx - 1, 0.26, 0.60, 85), (idx, 0.50, 1.0, 255),
                (idx + 1, 0.74, 0.60, 85)):
            if li < 0 or li >= len(self.lines):
                continue
            size = max(14, int(h * 0.047 * scale))
            font = self._pil_font(size)
            words = self.lines[li][1].split()
            if not words:
                continue
            cur_w = (self._current_word(li, pos, duration_s)
                     if li == idx else -1)
            space = font.getlength(" ")
            total = (sum(font.getlength(wd) for wd in words)
                     + space * (len(words) - 1))
            x = (w - total) / 2 + drift * scale
            ybase = h * yfrac
            for wi, wd in enumerate(words):
                twd = font.getlength(wd)
                y = ybase + (x + twd / 2 - w / 2) * 0.055
                if li < idx:
                    alpha = base_alpha
                elif li > idx:
                    alpha = int(base_alpha * 0.55)
                elif wi < cur_w:
                    alpha = 235
                elif wi == cur_w:
                    alpha = 255
                else:
                    alpha = 70
                if li == idx and wi == cur_w:
                    pad = size * 0.16
                    od.rounded_rectangle(
                        [x - pad, y - size * 0.14, x + twd + pad,
                         y + size * 1.26], radius=size * 0.18,
                        fill=(245, 247, 250, 255))
                    od.text((x, y), wd, font=font, fill=(10, 12, 16, 255))
                else:
                    od.text((x, y), wd, font=font,
                            fill=(240, 243, 248, alpha))
                x += twd + space
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # -------------------------------------------------------- branches ---
    def _render_branches(self, idx, pos, duration_s, w, h):
        """Verci's Branches: one line draws itself as a curving branch;
        every word lights a node on it."""
        if abs(pos - self._last_frame_pos) < 0.012 and self._drawn_key \
                and self._drawn_key[0] == "branch" \
                and self._drawn_key[2] == idx:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("branch", self.track_id, idx, round(pos * 30),
                           w, h, self.font_label)
        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        words = self.lines[idx][1].split()
        spans = self._word_spans(idx, duration_s)
        cur = self._current_word(idx, pos, duration_s)
        line_start = self.lines[idx][0]
        line_end = spans[-1][1] if spans else line_start + 1.0
        span_range = max(line_end - line_start, 0.05)
        wob = ((idx * 37) % 50 - 25) / 100.0
        p0 = (w * 0.05, h * (0.60 + wob * 0.3))
        pc = (w * 0.50, h * (0.16 + wob))
        p1 = (w * 0.95, h * (0.52 - wob * 0.3))

        def curve(t):
            return ((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * pc[0]
                    + t * t * p1[0],
                    (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * pc[1]
                    + t * t * p1[1])

        od.line([curve(i / 60.0) for i in range(61)],
                fill=self.accent + (52,), width=3)
        t_cur = min(max((spans[cur][0] - line_start) / span_range, 0.0),
                    1.0) if spans else 0.0
        sung = [curve(i / 60.0) for i in range(int(t_cur * 60) + 1)]
        if len(sung) > 1:
            od.line(sung, fill=self.accent + (215,), width=4)
        for wi, wd in enumerate(words):
            t = (min(max((spans[wi][0] - line_start) / span_range, 0.0),
                     1.0) if spans
                 else wi / max(len(words) - 1, 1))
            x, y = curve(t)
            if wi == cur:
                od.ellipse([x - 15, y - 15, x + 15, y + 15],
                           fill=self.accent + (60,))
                od.ellipse([x - 7, y - 7, x + 7, y + 7],
                           fill=self.accent + (255,))
                size, fill = int(h * 0.040), (245, 247, 250, 255)
            elif wi < cur:
                od.ellipse([x - 5, y - 5, x + 5, y + 5],
                           fill=(240, 243, 248, 230))
                size, fill = int(h * 0.029), (240, 243, 248, 225)
            else:
                od.ellipse([x - 4, y - 4, x + 4, y + 4],
                           fill=(200, 206, 216, 110))
                size, fill = int(h * 0.029), (196, 202, 212, 120)
            font = self._pil_font(size)
            tw = font.getlength(wd)
            ty = y - size * 1.55 if wi % 2 == 0 else y + size * 0.55
            od.text((x - tw / 2, ty), wd, font=font, fill=fill)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # ------------------------------------------------------------- web ---
    def _render_web(self, idx, pos, duration_s, w, h):
        """Verci's Web: the line is spun into a spider's web, a strand
        per word, the web drawing itself as the line is sung."""
        if abs(pos - self._last_frame_pos) < 0.012 and self._drawn_key \
                and self._drawn_key[0] == "web" \
                and self._drawn_key[2] == idx:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("web", self.track_id, idx, round(pos * 30),
                           w, h, self.font_label)
        import math

        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        words = self.lines[idx][1].split()
        spans = self._word_spans(idx, duration_s)
        cur = self._current_word(idx, pos, duration_s)
        line_start = self.lines[idx][0]
        line_end = spans[-1][1] if spans else line_start + 1.0
        progress = min(max((pos - line_start)
                           / max(line_end - line_start, 0.05), 0.0), 1.0)
        cx, cy = w / 2, h / 2
        radius = min(w, h) * 0.37
        spokes = 8
        base_alpha = int(46 + 90 * progress)

        def pol(a, r):
            return (cx + r * math.cos(a), cy + r * math.sin(a))

        for ring_r in (radius * 0.36, radius * 0.64, radius * 0.92):
            ring = []
            for s_i in range(spokes):
                a0 = s_i * 2 * math.pi / spokes - math.pi / 2
                a1 = (s_i + 1) * 2 * math.pi / spokes - math.pi / 2
                ring.append(pol(a0, ring_r))
                ring.append(pol((a0 + a1) / 2, ring_r * 0.93))
            od.line(ring + [ring[0]], fill=self.accent + (base_alpha,),
                    width=2)
        for s_i in range(spokes):
            a = s_i * 2 * math.pi / spokes - math.pi / 2
            od.line([pol(a, radius * 0.08), pol(a, radius * 0.97)],
                    fill=self.accent + (base_alpha,), width=2)
        for wi, wd in enumerate(words):
            frac_i = wi / max(len(words), 1)
            a = (wi % spokes) * 2 * math.pi / spokes - math.pi / 2
            x, y = pol(a, radius * (0.16 + 0.78 * frac_i))
            if wi == cur:
                od.ellipse([x - 13, y - 13, x + 13, y + 13],
                           fill=self.accent + (70,))
                od.ellipse([x - 6, y - 6, x + 6, y + 6],
                           fill=self.accent + (255,))
                size, fill = int(h * 0.036), (245, 247, 250, 255)
            elif wi < cur:
                od.ellipse([x - 4, y - 4, x + 4, y + 4],
                           fill=(240, 243, 248, 225))
                size, fill = int(h * 0.027), (240, 243, 248, 225)
            else:
                size, fill = int(h * 0.027), (196, 202, 212, 115)
            font = self._pil_font(size)
            tw = font.getlength(wd)
            od.text((x - tw / 2, y - size * 1.7), wd, font=font, fill=fill)
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # ---------------------------------------------------------- visual ---
    def _render_visual(self, idx, pos, duration_s, w, h):
        """Verci's Visual: the current line centred, an icon above every
        word that has one; previous and next lines plain above/below."""
        if abs(pos - self._last_frame_pos) < 0.012 and self._drawn_key \
                and self._drawn_key[0] == "visual" \
                and self._drawn_key[2] == idx:
            return
        self._last_frame_pos = pos
        self._drawn_key = ("visual", self.track_id, idx, round(pos * 30),
                           w, h, self.font_label)
        frame = self._glow_base_pil(w, h).convert("RGBA")
        od = ImageDraw.Draw(frame)
        small = self._pil_font(int(h * 0.030))
        for li, yy in ((idx - 1, h * 0.13), (idx + 1, h * 0.84)):
            if 0 <= li < len(self.lines):
                text = self.lines[li][1]
                tw = small.getlength(text)
                od.text(((w - tw) / 2, yy), text, font=small,
                        fill=(205, 210, 220, 95))
        words = self.lines[idx][1].split()
        cur = self._current_word(idx, pos, duration_s)
        size = int(h * 0.052)
        font = self._pil_font(size)
        space = font.getlength(" ")
        widths = [font.getlength(wd) for wd in words]
        rows_idx = [list(range(len(words)))]
        if (sum(widths) + space * (len(words) - 1) > w * 0.88
                and len(words) > 1):
            total_w = sum(widths) + space * (len(words) - 1)
            best_k, best_diff, run = 1, 1e18, 0
            for k in range(1, len(words)):
                run += widths[k - 1] + space
                if abs(total_w - 2 * run) < best_diff:
                    best_diff, best_k = abs(total_w - 2 * run), k
            rows_idx = [list(range(best_k)),
                        list(range(best_k, len(words)))]
        row_h = size * 2.05
        y0 = h / 2 - row_h * len(rows_idx) / 2
        for r, row in enumerate(rows_idx):
            total = sum(widths[i] for i in row) + space * (len(row) - 1)
            x = (w - total) / 2
            y = y0 + r * row_h + size * 0.95
            for wi in row:
                wd = words[wi]
                if wi < cur:
                    fill = (240, 243, 248, 235)
                    icon_fill = (255, 213, 94, 235)
                elif wi == cur:
                    fill = (245, 247, 250, 255)
                    icon_fill = (255, 213, 94, 255)
                else:
                    fill = (198, 204, 214, 130)
                    icon_fill = (170, 176, 188, 130)
                od.text((x, y), wd, font=font, fill=fill)
                glyph = self._icon_for(wd)
                if glyph:
                    self._draw_icon(od, x + widths[wi] / 2,
                                    y - size * 0.52, glyph,
                                    int(size * 0.92), icon_fill)
                x += widths[wi] + space
        self._draw_toast(od, w, h)
        self._blit(frame.convert("RGB"))

    # ---------------------------------------------------------- mini mode --
    # A slim always-on-top lyric strip above the taskbar showing the
    # current line. Drag it anywhere; N toggles it.
    def toggle_mini(self):
        self.mini_on = not self.mini_on
        self.cfg["mini_mode"] = self.mini_on
        try:
            save_config(self.cfg)
        except Exception:
            pass
        self._mini_apply()
        self._show_toast("Mini Mode "
                         + ("on" if self.mini_on else "off"))

    def _mini_apply(self):
        if not self.mini_on:
            if self._mini_win is not None:
                try:
                    self._mini_win.destroy()
                except Exception:
                    pass
                self._mini_win = None
                self._mini_label = None
                self._mini_bar = None
                self._mini_text = None
            return
        if self._mini_win is not None:
            return
        win = tk.Toplevel(self.root)
        win.withdraw()
        try:
            win.wm_overrideredirect(1)
        except Exception:
            try:
                win.overrideredirect(True)
            except Exception:
                pass
        try:
            win.attributes("-topmost", True)
            win.attributes("-alpha", 0.94)
        except Exception:
            pass
        sw = win.winfo_screenwidth()
        sh = win.winfo_screenheight()
        width = min(860, max(420, sw - 80))
        height = 64
        win.geometry(f"{width}x{height}+{(sw - width) // 2}"
                     f"+{sh - height - 56}")
        frame = tk.Frame(win, bg="#050505", highlightthickness=1,
                         highlightbackground="#2b2b2b")
        frame.pack(fill="both", expand=True)
        bar = tk.Frame(frame, bg="#ff3b5c", width=5)
        bar.pack(side="left", fill="y")
        lbl = tk.Label(frame, text="LyrAh", bg="#050505", fg="#f2f2f2",
                       font=("Segoe UI", 17, "bold"), anchor="w")
        lbl.pack(side="left", fill="both", expand=True, padx=12)

        def press(event):
            self._mini_drag = (event.x_root - win.winfo_x(),
                               event.y_root - win.winfo_y())

        def drag(event):
            if self._mini_drag:
                win.geometry(f"+{event.x_root - self._mini_drag[0]}"
                             f"+{event.y_root - self._mini_drag[1]}")

        for widget in (win, frame, bar, lbl):
            widget.bind("<ButtonPress-1>", press)
            widget.bind("<B1-Motion>", drag)
            widget.bind("<Button-3>", self._show_menu)
        self._mini_win = win
        self._mini_label = lbl
        self._mini_bar = bar
        self._mini_text = None
        win.deiconify()

    def _mini_update(self, text, playing=True):
        if not self.mini_on:
            return
        if self._mini_win is None:
            self._mini_apply()
            if self._mini_win is None:
                return
        text = " ".join((text or "").split())
        if len(text) > 92:
            text = text[:91] + "…"
        if text == self._mini_text:
            return
        self._mini_text = text
        try:
            self._mini_label.configure(
                text=text or "LyrAh",
                fg="#ffffff" if playing else "#9a9a9a")
            r, g, b = self.accent
            self._mini_bar.configure(bg=f"#{r:02x}{g:02x}{b:02x}")
        except Exception:
            pass

    # ----------------------------------------------------------- wallpaper --
    # Make a wallpaper from the song you are hearing: blurred cover
    # backdrop, the artwork as a centred card, title and artist
    # underneath. Saved beside LyrAh.py.
    def _make_wallpaper(self):
        if not HAVE_PIL or self._art_original is None:
            self._show_toast("No cover art loaded yet")
            return None
        try:
            W, H = 1920, 1080
            cover = self._art_original.convert("RGB")
            scale = max(W / cover.size[0], H / cover.size[1])
            bg = cover.resize(
                (int(cover.size[0] * scale) + 1,
                 int(cover.size[1] * scale) + 1), Image.LANCZOS)
            bx = (bg.size[0] - W) // 2
            by = (bg.size[1] - H) // 2
            bg = bg.crop((bx, by, bx + W, by + H))
            bg = bg.filter(ImageFilter.GaussianBlur(radius=34))
            bg = ImageEnhance.Brightness(bg).enhance(0.52)
            out = bg.convert("RGBA")
            side = 720
            card = cover.resize((side, side), Image.LANCZOS)
            shadow = Image.new("RGBA", (side + 28, side + 28),
                               (0, 0, 0, 0))
            sd = ImageDraw.Draw(shadow)
            sd.rounded_rectangle([14, 14, side + 14, side + 14],
                                 radius=30, fill=(0, 0, 0, 160))
            shadow = shadow.filter(ImageFilter.GaussianBlur(radius=12))
            cx = (W - side) // 2
            cy = (H - side) // 2 - 44
            out.alpha_composite(shadow, (cx - 14, cy - 14))
            out.alpha_composite(card.convert("RGBA"), (cx, cy))
            d = ImageDraw.Draw(out)
            title = self._now_title or "LyrAh"
            artist = self._now_artist or ""
            tf = self._pil_font(46)
            tw = tf.getlength(title)
            d.text(((W - tw) / 2, cy + side + 30), title, font=tf,
                   fill=(245, 245, 245, 255))
            if artist:
                af = self._pil_font(29)
                tw = af.getlength(artist)
                d.text(((W - tw) / 2, cy + side + 90), artist, font=af,
                       fill=(205, 205, 205, 255))
            path = os.path.join(HERE, "lyrah_wallpaper.jpg")
            out.convert("RGB").save(path, quality=92)
            return path
        except Exception:
            self._show_toast("Wallpaper failed")
            return None

    def _save_wallpaper(self):
        if self._make_wallpaper():
            self._show_toast("Wallpaper saved beside LyrAh.py")

    def _set_wallpaper(self):
        path = self._make_wallpaper()
        if not path:
            return
        if sys.platform == "win32":
            try:
                import ctypes

                ctypes.windll.user32.SystemParametersInfoW(20, 0, path, 3)
                self._show_toast("Wallpaper set")
            except Exception:
                self._show_toast("Could not set wallpaper")
        else:
            self._show_toast("Wallpaper saved - set it from your OS")

    # ------------------------------------------------------ ambient rim --
    # A glowing ring of light around the screen edge, in the current
    # cover's colours. On Windows it is a per-pixel-alpha layered
    # window (UpdateLayeredWindow): the centre is truly transparent,
    # the glow is a soft falloff with light spilling inward, and clicks
    # pass through. Other platforms fall back to a colour-keyed window.
    # The pulse on line changes stands in for true audio beat sync,
    # which needs system-audio capture this app does not do.
    def _rim_save(self):
        self.cfg["rim"] = self.rim
        try:
            save_config(self.cfg)
        except Exception:
            pass

    def _rim_toggle(self):
        self.rim["on"] = not self.rim.get("on")
        self._rim_save()
        self._rim_apply()

    def _rim_set(self, key, value):
        self.rim[key] = value
        self._rim_key = None  # force a frame rebuild
        self._rim_save()

    def _rim_apply(self):
        if not self.rim.get("on"):
            if self._rim_win is not None:
                try:
                    self._rim_win.destroy()
                except Exception:
                    pass
                self._rim_win = None
                self._rim_label = None
                self._rim_hwnd = None
                self._rim_layered = False
                self._rim_visible = False
            return
        if self._rim_win is not None:
            return
        try:
            win = tk.Toplevel(self.root)
            # Set the borderless flag BEFORE the window is ever mapped:
            # calling overrideredirect on an already-visible window is
            # what produced the "expected boolean value but got None"
            # TclError on Windows.
            win.withdraw()
            try:
                win.wm_overrideredirect(1)
            except Exception:
                try:
                    win.overrideredirect(True)
                except Exception:
                    pass
            try:
                win.attributes("-topmost", True)
            except Exception:
                pass
            w = win.winfo_screenwidth()
            h = win.winfo_screenheight()
            win.geometry(f"{w}x{h}+0+0")
            self._rim_win = win
            self._rim_label = None
            self._rim_hwnd = None
            self._rim_layered = False
            self._rim_key = None
            self._rim_visible = True
            if sys.platform == "win32":
                try:
                    import ctypes

                    win.update_idletasks()
                    hwnd = ctypes.windll.user32.GetParent(
                        win.winfo_id()) or win.winfo_id()
                    ex = ctypes.windll.user32.GetWindowLongW(hwnd, -20)
                    ctypes.windll.user32.SetWindowLongW(
                        hwnd, -20, ex | 0x80000 | 0x20 | 0x80 | 0x8000000)
                    self._rim_hwnd = hwnd
                    self._rim_layered = True
                except Exception:
                    self._rim_hwnd = None
                    self._rim_layered = False
            if not self._rim_layered:
                try:
                    win.attributes("-transparentcolor", "black")
                except Exception:
                    pass  # unsupported here; ring still draws
                lbl = tk.Label(win, bg="black", borderwidth=0,
                               highlightthickness=0)
                lbl.place(x=0, y=0, relwidth=1, relheight=1)
                self._rim_label = lbl
            win.deiconify()
        except Exception:
            self._rim_win = None
            self._rim_hwnd = None
            self._rim_layered = False
            self._show_toast("Ambient Rim could not start on this system")

    def _rim_build_frames(self, w, h):
        thick = {"slim": 3, "standard": 6, "wide": 11}.get(
            self.rim.get("thickness", "standard"), 6)
        glow_r, glow_a = {"low": (10, 90), "standard": (22, 130),
                          "high": (42, 190)}.get(
                              self.rim.get("glow", "standard"), (22, 130))
        a = self.accent
        b = self.accent_pink if self.rim.get("gradient", "2") == "2" else a
        # two-colour gradient (left-right blended with top-bottom),
        # masked into a rounded ring at the very edge of the screen
        grad = Image.new("RGB", (max(w, 2), 1))
        gd = ImageDraw.Draw(grad)
        for x in range(max(w, 2)):
            t = x / max(w - 1, 1)
            gd.point((x, 0), fill=tuple(
                int(a[i] + (b[i] - a[i]) * t) for i in range(3)))
        grad = grad.resize((w, h))
        r = int(min(w, h) * 0.02)
        ring_mask = Image.new("L", (w, h), 0)
        md = ImageDraw.Draw(ring_mask)
        md.rounded_rectangle([0, 0, w - 1, h - 1], radius=r,
                             outline=255, width=thick)
        ring = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ring.paste(grad, (0, 0), ring_mask)
        glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        glow.paste(grad, (0, 0), ring_mask)
        glow = glow.filter(ImageFilter.GaussianBlur(radius=glow_r))
        ga = glow.getchannel("A").point(lambda v: v * glow_a // 255)
        glow.putalpha(ga)
        # inner spill: a wide, faint band of light falling inward from
        # the edge - this is what makes it read as light, not a border
        outer = Image.new("L", (w, h), 0)
        ImageDraw.Draw(outer).rounded_rectangle(
            [0, 0, w - 1, h - 1], radius=r, fill=255)
        inner = Image.new("L", (w, h), 0)
        spill_px = 72
        ImageDraw.Draw(inner).rounded_rectangle(
            [spill_px, spill_px, w - 1 - spill_px, h - 1 - spill_px],
            radius=r, fill=255)
        spill_mask = ImageChops.subtract(outer, inner)
        spill = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        spill.paste(grad, (0, 0), spill_mask)
        spill = spill.filter(ImageFilter.GaussianBlur(radius=30))
        spill.putalpha(spill.getchannel("A").point(
            lambda v: v * 90 // 255))
        base_alpha = 0 if self._rim_layered else 255
        frames = []
        bgra_frames = []
        for i in range(8):
            scale = (i + 1) / 8.0
            frame = Image.new("RGBA", (w, h), (0, 0, base_alpha))
            s2 = spill.copy()
            s2.putalpha(s2.getchannel("A").point(
                lambda v: int(v * (0.35 + 0.65 * scale))))
            frame.alpha_composite(s2)
            g2 = glow.copy()
            g2.putalpha(g2.getchannel("A").point(
                lambda v: int(v * scale)))
            frame.alpha_composite(g2)
            r2 = ring.copy()
            r2.putalpha(r2.getchannel("A").point(
                lambda v: int(v * (0.35 + 0.65 * scale))))
            frame.alpha_composite(r2)
            frames.append(frame)
            if self._rim_layered:
                alpha = frame.getchannel("A")
                chans = [ImageChops.multiply(c, alpha)
                         for c in frame.convert("RGB").split()]
                bgra = Image.merge("RGBA",
                                   (chans[2], chans[1], chans[0], alpha))
                bgra_frames.append(bgra.tobytes())
        self._rim_frames = frames
        self._rim_bgra = bgra_frames
        self._rim_size = (w, h)
        self._rim_photo_cache = {}
        self._rim_key = (w, h, a, b, self.rim.get("thickness"),
                         self.rim.get("glow"),
                         self.rim.get("gradient"))
        self._rim_level = -1

    def _rim_blit(self, data, w, h):
        """Push one premultiplied BGRA frame to the layered window."""
        try:
            import ctypes
            from ctypes import wintypes

            user32 = ctypes.windll.user32
            gdi32 = ctypes.windll.gdi32

            class BITMAPINFOHEADER(ctypes.Structure):
                _fields_ = [("biSize", wintypes.DWORD),
                            ("biWidth", wintypes.LONG),
                            ("biHeight", wintypes.LONG),
                            ("biPlanes", wintypes.WORD),
                            ("biBitCount", wintypes.WORD),
                            ("biCompression", wintypes.DWORD),
                            ("biSizeImage", wintypes.DWORD),
                            ("biXPelsPerMeter", wintypes.LONG),
                            ("biYPelsPerMeter", wintypes.LONG),
                            ("biClrUsed", wintypes.DWORD),
                            ("biClrImportant", wintypes.DWORD)]

            class POINT(ctypes.Structure):
                _fields_ = [("x", wintypes.LONG), ("y", wintypes.LONG)]

            class SIZE(ctypes.Structure):
                _fields_ = [("cx", wintypes.LONG), ("cy", wintypes.LONG)]

            class BLENDFUNCTION(ctypes.Structure):
                _fields_ = [("BlendOp", ctypes.c_byte),
                            ("BlendFlags", ctypes.c_byte),
                            ("SourceConstantAlpha", ctypes.c_byte),
                            ("AlphaFormat", ctypes.c_byte)]

            hdc_screen = user32.GetDC(0)
            hdc_mem = gdi32.CreateCompatibleDC(hdc_screen)
            bmi = BITMAPINFOHEADER()
            bmi.biSize = ctypes.sizeof(BITMAPINFOHEADER)
            bmi.biWidth = w
            bmi.biHeight = -h  # top-down DIB
            bmi.biPlanes = 1
            bmi.biBitCount = 32
            bmi.biCompression = 0
            bits = ctypes.c_void_p()
            hbmp = gdi32.CreateDIBSection(hdc_mem, ctypes.byref(bmi), 0,
                                          ctypes.byref(bits), None, 0)
            if not hbmp:
                gdi32.DeleteDC(hdc_mem)
                user32.ReleaseDC(0, hdc_screen)
                return
            ctypes.memmove(bits, data, len(data))
            old = gdi32.SelectObject(hdc_mem, hbmp)
            dst = POINT(0, 0)
            src = POINT(0, 0)
            size = SIZE(w, h)
            blend = BLENDFUNCTION(0, 0, 255, 1)  # AC_SRC_OVER + ALPHA
            user32.UpdateLayeredWindow(
                self._rim_hwnd, hdc_screen, ctypes.byref(dst),
                ctypes.byref(size), hdc_mem, ctypes.byref(src), 0,
                ctypes.byref(blend), 2)  # ULW_ALPHA
            gdi32.SelectObject(hdc_mem, old)
            gdi32.DeleteObject(hbmp)
            gdi32.DeleteDC(hdc_mem)
            user32.ReleaseDC(0, hdc_screen)
        except Exception:
            pass

    def _rim_update(self, snap):
        if not self.rim.get("on"):
            return
        if self._rim_win is None:
            self._rim_apply()
            if self._rim_win is None:
                return
        now = time.time()
        if snap.get("playing"):
            self._rim_last_play = now
            if not self._rim_visible:
                self._rim_win.deiconify()
                self._rim_visible = True
        elif self._rim_visible and now - self._rim_last_play > 4:
            self._rim_win.withdraw()
            self._rim_visible = False
        if not self._rim_visible:
            return
        pal = (self.accent, self.accent_pink)
        if pal != self._rim_pal_seen:
            self._rim_pal_seen = pal
            self._rim_pal_since = now
        w = self._rim_win.winfo_screenwidth()
        h = self._rim_win.winfo_screenheight()
        want = (w, h, self.accent,
                self.accent_pink if self.rim.get("gradient", "2") == "2"
                else self.accent,
                self.rim.get("thickness"), self.rim.get("glow"),
                self.rim.get("gradient"))
        if want != self._rim_key and now - self._rim_pal_since > 0.5:
            self._rim_build_frames(w, h)
        if not self._rim_frames:
            return
        idx = -1
        if getattr(self, "times", None):
            pos = (snap.get("progress_ms") or 0) / 1000.0
            idx = bisect.bisect_right(self.times, pos) - 1
        if idx != self._rim_line:
            self._rim_line = idx
            self._rim_pulse = 1.0
        self._rim_pulse *= 0.94
        if self.rim.get("anim", "sync") == "still":
            bright = 0.8
        else:
            bright = 0.45 + 0.55 * self._rim_pulse
        level = max(0, min(7, round(bright * 7)))
        if level != self._rim_level:
            self._rim_level = level
            if self._rim_layered and self._rim_bgra:
                bw, bh = self._rim_size
                self._rim_blit(self._rim_bgra[level], bw, bh)
            elif self._rim_label is not None:
                photo = self._rim_photo_cache.get(level)
                if photo is None:
                    photo = ImageTk.PhotoImage(self._rim_frames[level])
                    self._rim_photo_cache[level] = photo
                self._rim_label.configure(image=photo)

    # ---------------------------------------------------------- mini mode --
    # A slim always-on-top lyric strip above the taskbar showing the
    # current line. Drag it anywhere; N toggles it.
    def toggle_mini(self):
        self.mini_on = not self.mini_on
        self.cfg["mini_mode"] = self.mini_on
        try:
            save_config(self.cfg)
        except Exception:
            pass
        self._mini_apply()
        self._show_toast("Mini Mode "
                         + ("on" if self.mini_on else "off"))

    def _mini_apply(self):
        if not self.mini_on:
            if self._mini_win is not None:
                try:
                    self._mini_win.destroy()
                except Exception:
                    pass
                self._mini_win = None
                self._mini_label = None
                self._mini_bar = None
                self._mini_text = None
            return
        if self._mini_win is not None:
            return
        win = tk.Toplevel(self.root)
        win.overrideredirect(True)
        try:
            win.attributes("-topmost", True)
            win.attributes("-alpha", 0.94)
        except Exception:
            pass
        sw = win.winfo_screenwidth()
        sh = win.winfo_screenheight()
        width = min(860, max(420, sw - 80))
        height = 64
        win.geometry(f"{width}x{height}+{(sw - width) // 2}"
                     f"+{sh - height - 56}")
        frame = tk.Frame(win, bg="#050505", highlightthickness=1,
                         highlightbackground="#2b2b2b")
        frame.pack(fill="both", expand=True)
        bar = tk.Frame(frame, bg="#ff3b5c", width=5)
        bar.pack(side="left", fill="y")
        lbl = tk.Label(frame, text="LyrAh", bg="#050505", fg="#f2f2f2",
                       font=("Segoe UI", 17, "bold"), anchor="w")
        lbl.pack(side="left", fill="both", expand=True, padx=12)

        def press(event):
            self._mini_drag = (event.x_root - win.winfo_x(),
                               event.y_root - win.winfo_y())

        def drag(event):
            if self._mini_drag:
                win.geometry(f"+{event.x_root - self._mini_drag[0]}"
                             f"+{event.y_root - self._mini_drag[1]}")

        for widget in (win, frame, bar, lbl):
            widget.bind("<ButtonPress-1>", press)
            widget.bind("<B1-Motion>", drag)
            widget.bind("<Button-3>", self._show_menu)
        self._mini_win = win
        self._mini_label = lbl
        self._mini_bar = bar
        self._mini_text = None

    def _mini_update(self, text, playing=True):
        if not self.mini_on:
            return
        if self._mini_win is None:
            self._mini_apply()
            if self._mini_win is None:
                return
        text = " ".join((text or "").split())
        if len(text) > 92:
            text = text[:91] + "…"
        if text == self._mini_text:
            return
        self._mini_text = text
        try:
            self._mini_label.configure(
                text=text or "LyrAh",
                fg="#ffffff" if playing else "#9a9a9a")
            r, g, b = self.accent
            self._mini_bar.configure(bg=f"#{r:02x}{g:02x}{b:02x}")
        except Exception:
            pass

    # ----------------------------------------------------------- wallpaper --
    # Make a wallpaper from the song you are hearing: blurred cover
    # backdrop, the artwork as a centred card, title and artist
    # underneath. Saved beside LyrAh.py.
    def _make_wallpaper(self):
        if not HAVE_PIL or self._art_original is None:
            self._show_toast("No cover art loaded yet")
            return None
        try:
            W, H = 1920, 1080
            cover = self._art_original.convert("RGB")
            scale = max(W / cover.size[0], H / cover.size[1])
            bg = cover.resize(
                (int(cover.size[0] * scale) + 1,
                 int(cover.size[1] * scale) + 1), Image.LANCZOS)
            bx = (bg.size[0] - W) // 2
            by = (bg.size[1] - H) // 2
            bg = bg.crop((bx, by, bx + W, by + H))
            bg = bg.filter(ImageFilter.GaussianBlur(radius=34))
            bg = ImageEnhance.Brightness(bg).enhance(0.52)
            out = bg.convert("RGBA")
            side = 720
            card = cover.resize((side, side), Image.LANCZOS)
            shadow = Image.new("RGBA", (side + 28, side + 28),
                               (0, 0, 0, 0))
            sd = ImageDraw.Draw(shadow)
            sd.rounded_rectangle([14, 14, side + 14, side + 14],
                                 radius=30, fill=(0, 0, 0, 160))
            shadow = shadow.filter(ImageFilter.GaussianBlur(radius=12))
            cx = (W - side) // 2
            cy = (H - side) // 2 - 44
            out.alpha_composite(shadow, (cx - 14, cy - 14))
            out.alpha_composite(card.convert("RGBA"), (cx, cy))
            d = ImageDraw.Draw(out)
            title = self._now_title or "LyrAh"
            artist = self._now_artist or ""
            tf = self._pil_font(46)
            tw = tf.getlength(title)
            d.text(((W - tw) / 2, cy + side + 30), title, font=tf,
                   fill=(245, 245, 245, 255))
            if artist:
                af = self._pil_font(29)
                tw = af.getlength(artist)
                d.text(((W - tw) / 2, cy + side + 90), artist, font=af,
                       fill=(205, 205, 205, 255))
            path = os.path.join(HERE, "lyrah_wallpaper.jpg")
            out.convert("RGB").save(path, quality=92)
            return path
        except Exception:
            self._show_toast("Wallpaper failed")
            return None

    def _save_wallpaper(self):
        if self._make_wallpaper():
            self._show_toast("Wallpaper saved beside LyrAh.py")

    def _set_wallpaper(self):
        path = self._make_wallpaper()
        if not path:
            return
        if sys.platform == "win32":
            try:
                import ctypes

                ctypes.windll.user32.SystemParametersInfoW(20, 0, path, 3)
                self._show_toast("Wallpaper set")
            except Exception:
                self._show_toast("Could not set wallpaper")
        else:
            self._show_toast("Wallpaper saved - set it from your OS")

    # ------------------------------------------------------ ambient rim --
    # A Lumn-style glowing ring around the screen edge, in the current
    # cover's colours. It lives in its own borderless topmost window;
    # the centre is keyed transparent on Windows (-transparentcolor)
    # and clicks pass through (WS_EX_TRANSPARENT). Lumn reads the real
    # system audio for its beat sync; LyrAh cannot, so Music Sync here
    # pulses on line changes instead - same feel, honest mechanism.
    def _rim_save(self):
        self.cfg["rim"] = self.rim
        try:
            save_config(self.cfg)
        except Exception:
            pass

    def _rim_toggle(self):
        self.rim["on"] = not self.rim.get("on")
        self._rim_save()
        self._rim_apply()

    def _rim_set(self, key, value):
        self.rim[key] = value
        self._rim_key = None  # force a frame rebuild
        self._rim_save()

    def _rim_apply(self):
        if not self.rim.get("on"):
            if self._rim_win is not None:
                try:
                    self._rim_win.destroy()
                except Exception:
                    pass
                self._rim_win = None
                self._rim_label = None
                self._rim_visible = False
            return
        if self._rim_win is not None:
            return
        win = tk.Toplevel(self.root)
        win.overrideredirect(True)
        try:
            win.attributes("-topmost", True)
        except Exception:
            pass
        w = win.winfo_screenwidth()
        h = win.winfo_screenheight()
        win.geometry(f"{w}x{h}+0+0")
        try:
            win.attributes("-transparentcolor", "black")
        except Exception:
            pass  # not supported on this platform; ring still draws
        lbl = tk.Label(win, bg="black", borderwidth=0, highlightthickness=0)
        lbl.place(x=0, y=0, relwidth=1, relheight=1)
        self._rim_win = win
        self._rim_label = lbl
        self._rim_key = None
        self._rim_visible = True
        if sys.platform == "win32":
            try:
                import ctypes
                win.update_idletasks()
                hwnd = ctypes.windll.user32.GetParent(win.winfo_id()) \
                    or win.winfo_id()
                ex = ctypes.windll.user32.GetWindowLongW(hwnd, -20)
                ctypes.windll.user32.SetWindowLongW(
                    hwnd, -20, ex | 0x80000 | 0x20 | 0x80 | 0x8000000)
            except Exception:
                pass

    def _rim_build_frames(self, w, h):
        thick = {"slim": 3, "standard": 6, "wide": 11}.get(
            self.rim.get("thickness", "standard"), 6)
        glow_r, glow_a = {"low": (10, 90), "standard": (22, 130),
                          "high": (42, 190)}.get(
                              self.rim.get("glow", "standard"), (22, 130))
        a = self.accent
        b = self.accent_pink if self.rim.get("gradient", "2") == "2" else a
        # horizontal two-colour gradient, masked into a rounded ring
        grad = Image.new("RGB", (max(w, 2), 1))
        gd = ImageDraw.Draw(grad)
        for x in range(max(w, 2)):
            t = x / max(w - 1, 1)
            gd.point((x, 0), fill=tuple(
                int(a[i] + (b[i] - a[i]) * t) for i in range(3)))
        grad = grad.resize((w, h))
        ring_mask = Image.new("L", (w, h), 0)
        md = ImageDraw.Draw(ring_mask)
        r = int(min(w, h) * 0.02)
        md.rounded_rectangle([1, 1, w - 2, h - 2], radius=r,
                             outline=255, width=thick)
        ring = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ring.paste(grad, (0, 0), ring_mask)
        glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        glow.paste(grad, (0, 0), ring_mask)
        glow = glow.filter(ImageFilter.GaussianBlur(radius=glow_r))
        ga = glow.getchannel("A").point(lambda v: v * glow_a // 255)
        glow.putalpha(ga)
        frames = []
        for i in range(8):
            scale = (i + 1) / 8.0
            frame = Image.new("RGBA", (w, h), (0, 0, 0, 255))
            g2 = glow.copy()
            g2.putalpha(g2.getchannel("A").point(
                lambda v: int(v * scale)))
            r2 = ring.copy()
            r2.putalpha(r2.getchannel("A").point(
                lambda v: int(v * (0.35 + 0.65 * scale))))
            frame.alpha_composite(g2)
            frame.alpha_composite(r2)
            frames.append(ImageTk.PhotoImage(frame))
        self._rim_frames = frames
        self._rim_key = (w, h, a, b, self.rim.get("thickness"),
                         self.rim.get("glow"),
                         self.rim.get("gradient"))
        self._rim_level = -1

    def _rim_update(self, snap):
        if not self.rim.get("on"):
            return
        if self._rim_win is None:
            self._rim_apply()
            if self._rim_win is None:
                return
        now = time.time()
        if snap.get("playing"):
            self._rim_last_play = now
            if not self._rim_visible:
                self._rim_win.deiconify()
                self._rim_visible = True
        elif self._rim_visible and now - self._rim_last_play > 4:
            self._rim_win.withdraw()
            self._rim_visible = False
        if not self._rim_visible:
            return
        pal = (self.accent, self.accent_pink)
        if pal != self._rim_pal_seen:
            self._rim_pal_seen = pal
            self._rim_pal_since = now
        w = self._rim_win.winfo_screenwidth()
        h = self._rim_win.winfo_screenheight()
        want = (w, h, self.accent,
                self.accent_pink if self.rim.get("gradient", "2") == "2"
                else self.accent,
                self.rim.get("thickness"), self.rim.get("glow"),
                self.rim.get("gradient"))
        if want != self._rim_key and now - self._rim_pal_since > 0.5:
            self._rim_build_frames(w, h)
        if not self._rim_frames:
            return
        idx = -1
        if getattr(self, "times", None):
            pos = (snap.get("progress_ms") or 0) / 1000.0
            idx = bisect.bisect_right(self.times, pos) - 1
        if idx != self._rim_line:
            self._rim_line = idx
            self._rim_pulse = 1.0
        self._rim_pulse *= 0.94
        if self.rim.get("anim", "sync") == "still":
            bright = 0.8
        else:
            bright = 0.45 + 0.55 * self._rim_pulse
        level = max(0, min(7, round(bright * 7)))
        if level != self._rim_level:
            self._rim_level = level
            self._rim_label.configure(image=self._rim_frames[level])
    # -------------------------------------------------------- track flow
    def _on_new_track(self, snap):
        self.track_id = snap["track_id"]
        self._now_title = snap.get("title") or ""
        self._now_artist = snap.get("artist") or ""
        self._track_t0 = time.monotonic()
        self.lines = None
        self.times = []
        self.word_stream = []
        self.stream_starts = []
        self.chorus_texts = set()
        self._span_cache = {}
        self._real_spans = None
        self._layout_cache = {}
        self._bar_anim = None
        self._frame_item = None
        self.offset = self.cfg.get("nudges", {}).get(self.track_id, 0.0)
        self._drawn_key = None
        self._last_frame_pos = -1.0
        self._cover_img = None
        self._art_original = None
        profile = self.cfg.get("profiles", {}).get(self.track_id)
        if profile:
            style = profile.get("style")
            if style in self.STYLES and (HAVE_PIL or style == "stack"):
                self.style = style
            font_label = profile.get("font")
            if font_label in [lab for lab, _ in self.fonts]:
                self.font_label = font_label
        self._load_art(snap)
        title, artist = snap["title"], snap["artist"]
        duration_ms = snap["duration_ms"]
        track_id = snap["track_id"]

        def loader():
            result = fetch_lyrics(artist, title,
                                  (duration_ms or 0) / 1000.0)
            if self.track_id != track_id:
                return

            def apply():
                if self.track_id != track_id:
                    return
                got_lines, got_spans = result if result else ([], None)
                self.lines = got_lines
                self._real_spans = got_spans
                if self.cfg.get("censor", True):
                    self.lines = [(t, censor_text(x))
                                  for t, x in self.lines]
                    if self._real_spans:
                        self._real_spans = [
                            [(ws, we, censor_text(wd))
                             for ws, we, wd in line_spans]
                            for line_spans in self._real_spans]
                self.times = [t for t, _ in self.lines]
                counts = {}
                for _t, text in self.lines:
                    norm = text.strip().lower()
                    counts[norm] = counts.get(norm, 0) + 1
                self.chorus_texts = {t for t, c in counts.items()
                                     if c >= 2}
                total_chars = sum(len(t) for _t, t in self.lines)
                arabic_chars = sum(
                    1 for _t, t in self.lines for ch in t
                    if "؀" <= ch <= "ۿ")
                if total_chars and arabic_chars / total_chars > 0.35 \
                        and self.track_id not in \
                        self.cfg.get("profiles", {}):
                    self.style = "urdu"
                    self._show_toast(
                        "Urdu lyrics - Urdu Cinema style (S to change)")
                duration_s = (duration_ms or 0) / 1000.0
                self.word_stream = []
                self.stream_starts = []
                for li in range(len(self.lines)):
                    if self._real_spans and li < len(self._real_spans) \
                            and self._real_spans[li]:
                        for ws, we, wd in self._real_spans[li]:
                            if wd.strip():
                                self.word_stream.append((ws, we,
                                                         wd.strip()))
                                self.stream_starts.append(ws)
                        continue
                    words = self.lines[li][1].split()
                    spans = self._word_spans(li, duration_s)
                    for wi, wd in enumerate(words):
                        self.word_stream.append((spans[wi][0],
                                                 spans[wi][1], wd))
                        self.stream_starts.append(spans[wi][0])
                self._drawn_key = None

            self.root.after(0, apply)

        threading.Thread(target=loader, daemon=True).start()


def main():
    cfg = load_config()
    if not cfg.get("client_id"):
        setup = tk.Tk()
        setup.withdraw()
        client_id = simpledialog.askstring(
            "LyrAh by AHMRAH — setup", "Paste your Spotify app Client ID:")
        setup.destroy()
        if not client_id:
            return
        cfg["client_id"] = client_id.strip()
        save_config(cfg)
    auth = SpotifyAuth(cfg)
    player = Player(auth)
    root = tk.Tk()
    LyrAh(root, player, cfg)
    root.mainloop()


if __name__ == "__main__":
    main()
