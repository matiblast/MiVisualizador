// MiVisualizador · sitio web
(() => {
  "use strict";
  const REPO = "matiblast/MiVisualizador";
  const $ = (s, el = document) => el.querySelector(s);
  const $$ = (s, el = document) => [...el.querySelectorAll(s)];
  const reduceMotion = matchMedia("(prefers-reduced-motion: reduce)").matches;

  /* ---------- Menú en el celular ---------- */
  const toggle = $(".nav__toggle");
  const menu = $("#menu");
  if (toggle && menu) {
    const setOpen = (open) => {
      toggle.setAttribute("aria-expanded", String(open));
      toggle.setAttribute("aria-label", open ? "Cerrar menú" : "Abrir menú");
      menu.classList.toggle("is-open", open);
    };
    toggle.addEventListener("click", () => setOpen(toggle.getAttribute("aria-expanded") !== "true"));
    menu.addEventListener("click", (e) => { if (e.target.closest("a")) setOpen(false); });
    document.addEventListener("keydown", (e) => { if (e.key === "Escape") setOpen(false); });
  }

  /* ---------- Filtros de efectos ---------- */
  const chips = $$("[data-filter]");
  chips.forEach((chip) => chip.addEventListener("click", () => {
    const f = chip.dataset.filter;
    chips.forEach((c) => {
      const on = c === chip;
      c.classList.toggle("is-on", on);
      c.setAttribute("aria-pressed", String(on));
    });
    $$(".gallery li").forEach((li) => { li.hidden = f !== "todos" && li.dataset.cat !== f; });
  }));

  /* ---------- Copiar comandos ---------- */
  $$("[data-copy]").forEach((el) => {
    el.setAttribute("tabindex", "0");
    el.setAttribute("role", "button");
    el.setAttribute("title", "Copiar");
    const copy = async () => {
      try {
        await navigator.clipboard.writeText(el.dataset.copy);
        el.classList.add("is-copied");
        setTimeout(() => el.classList.remove("is-copied"), 1800);
      } catch { /* sin permiso: no pasa nada */ }
    };
    el.addEventListener("click", copy);
    el.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); copy(); } });
  });

  /* ---------- Aparecer al hacer scroll ---------- */
  if (!reduceMotion && "IntersectionObserver" in window) {
    const targets = $$(".section__head, .steps li, .gallery li, .extras > div, .wlist li, .keys > div, .cards li, .install li, .faq details, .shot:not(.shot--hero), .fact");
    const io = new IntersectionObserver((entries) => {
      entries.forEach((en) => {
        if (en.isIntersecting) { en.target.classList.add("is-in"); io.unobserve(en.target); }
      });
    }, { rootMargin: "0px 0px -8% 0px" });
    targets.forEach((t, i) => {
      t.classList.add("reveal");
      t.style.transitionDelay = `${(i % 4) * 60}ms`;
      io.observe(t);
    });
  }

  /* ---------- Visualizador de fondo en el inicio ----------
     No escucha nada: simula un espectro con ondas suaves, para mostrar la idea. */
  const canvas = $(".hero__fx");
  if (canvas && !reduceMotion) {
    const ctx = canvas.getContext("2d");
    const BARS = 72;
    const levels = new Float32Array(BARS);
    let w = 0, h = 0, dpr = 1, running = true, t = 0;

    const resize = () => {
      dpr = Math.min(window.devicePixelRatio || 1, 2);
      w = canvas.clientWidth; h = canvas.clientHeight;
      canvas.width = Math.round(w * dpr); canvas.height = Math.round(h * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    };
    resize();
    addEventListener("resize", resize, { passive: true });

    // Pausar cuando no se ve.
    new IntersectionObserver(([en]) => {
      running = en.isIntersecting;
      if (running) requestAnimationFrame(frame);
    }).observe(canvas);

    const colorAt = (x) => {
      // aguamarina → violeta → rosa
      const stops = [[62, 240, 200], [167, 139, 250], [255, 95, 162]];
      const p = x * 2, i = Math.min(1, Math.floor(p)), f = p - i;
      const a = stops[i], b = stops[i + 1];
      return `rgb(${a.map((v, k) => Math.round(v + (b[k] - v) * f)).join(",")})`;
    };

    function frame(now) {
      if (!running) return;
      t = now / 1000;
      ctx.clearRect(0, 0, w, h);
      const beat = Math.pow(Math.max(0, Math.sin(t * Math.PI * 2 * 1.05)), 8);
      const gap = 4;
      const bw = Math.max(3, (w - gap * (BARS - 1)) / BARS);
      const base = h * 0.62;
      for (let i = 0; i < BARS; i++) {
        const x = i / (BARS - 1);
        const bass = Math.exp(-x * 4) * (0.55 + beat * 0.6);
        const mid = 0.35 * (0.5 + 0.5 * Math.sin(t * 2.1 + x * 9));
        const hi = 0.2 * (0.5 + 0.5 * Math.sin(t * 5.3 + x * 31)) * x;
        const noise = 0.12 * Math.sin(t * 7 + i * 1.7) * Math.sin(t * 3.1 + i * .3);
        const target = Math.max(0.04, bass + mid + hi + noise);
        levels[i] += (target - levels[i]) * (target > levels[i] ? 0.35 : 0.08);
        const bh = levels[i] * h * 0.42;
        const px = i * (bw + gap);
        const grad = ctx.createLinearGradient(0, base - bh, 0, base);
        const c = colorAt(x);
        grad.addColorStop(0, c);
        grad.addColorStop(1, "rgba(10,8,18,0)");
        ctx.fillStyle = grad;
        ctx.globalAlpha = 0.9;
        ctx.fillRect(px, base - bh, bw, bh);
        // reflejo
        ctx.globalAlpha = 0.18;
        ctx.fillStyle = c;
        ctx.fillRect(px, base + 4, bw, bh * 0.25);
      }
      ctx.globalAlpha = 1;
      requestAnimationFrame(frame);
    }
    requestAnimationFrame(frame);
  }

  /* ---------- Datos en vivo de GitHub ----------
     Primero el backend propio (/api/info); si el sitio está en un hosting estático, GitHub directo. */
  const timeAgo = (iso) => {
    const d = (Date.now() - new Date(iso).getTime()) / 1000;
    const rtf = new Intl.RelativeTimeFormat("es", { numeric: "auto" });
    if (d < 3600) return rtf.format(-Math.max(1, Math.round(d / 60)), "minute");
    if (d < 86400) return rtf.format(-Math.round(d / 3600), "hour");
    if (d < 86400 * 30) return rtf.format(-Math.round(d / 86400), "day");
    return rtf.format(-Math.round(d / (86400 * 30)), "month");
  };

  const getJson = async (url, ms = 6000) => {
    const ctrl = new AbortController();
    const id = setTimeout(() => ctrl.abort(), ms);
    try {
      const r = await fetch(url, { signal: ctrl.signal, headers: { Accept: "application/json" } });
      if (!r.ok) throw new Error(r.status);
      const type = r.headers.get("content-type") || "";
      if (!type.includes("json")) throw new Error("no json");
      return await r.json();
    } finally { clearTimeout(id); }
  };

  async function loadInfo() {
    try { return await getJson("api/info"); } catch { /* sin backend */ }
    try {
      const [repo, commits, latest] = await Promise.all([
        getJson(`https://api.github.com/repos/${REPO}`),
        getJson(`https://api.github.com/repos/${REPO}/commits?per_page=1`),
        getJson(`https://api.github.com/repos/${REPO}/releases/latest`).catch(() => null),
      ]);
      const c = commits[0];
      const asset = latest?.assets?.find((x) => x.name.endsWith(".zip"));
      return {
        stars: repo.stargazers_count,
        updated: repo.pushed_at,
        lastCommit: c ? { sha: c.sha.slice(0, 7), message: c.commit.message.split("\n")[0], date: c.commit.committer.date, url: c.html_url } : null,
        release: asset ? { version: latest.tag_name.replace(/^v/, ""), download: asset.browser_download_url } : null,
      };
    } catch { return null; }
  }

  loadInfo().then((info) => {
    if (!info) return;
    const stars = $("[data-stars]");
    if (stars && typeof info.stars === "number" && info.stars > 0) {
      stars.textContent = `★ ${info.stars}`;
      stars.hidden = false;
      stars.closest("a")?.setAttribute("aria-label", `GitHub, ${info.stars} estrellas`);
    }
    const upd = $("[data-updated]");
    if (upd && info.updated) {
      upd.textContent = `Actualizado ${timeAgo(info.updated)}`;
      upd.hidden = false;
    }
    const commit = $("[data-commit]");
    if (commit && info.lastCommit) {
      commit.textContent = "Hecho por matiblast · Último cambio: ";
      const a = document.createElement("a");
      a.href = info.lastCommit.url;
      a.rel = "noopener";
      a.textContent = `${info.lastCommit.message} (${timeAgo(info.lastCommit.date)})`;
      commit.append(a);
    }
    // El botón ya apunta a la 1.0.0; si hay una versión más nueva, se actualiza solo.
    const rel = $("[data-release]");
    if (rel && info.release?.download) {
      rel.href = info.release.download;
      rel.textContent = `Descargar la versión ${String(info.release.version).replace(/^v/, "")}`;
    }
  });

  /* ---------- Formulario de ideas y errores ----------
     Solo aparece si el backend responde; si no, queda el enlace a GitHub. */
  const form = $("[data-feedback]");
  const fallback = $("[data-feedback-fallback]");
  if (form) {
    getJson("api/health", 4000).then((r) => {
      if (!r?.ok) return;
      form.hidden = false;
      if (fallback) fallback.hidden = true;
    }).catch(() => {});

    const status = $(".form__status", form);
    const button = $("button[type=submit]", form);
    const setStatus = (msg, ok) => {
      status.textContent = msg;
      status.classList.toggle("is-ok", ok === true);
      status.classList.toggle("is-err", ok === false);
    };

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const data = Object.fromEntries(new FormData(form));
      const mensaje = (data.mensaje || "").trim();
      if (mensaje.length < 5) {
        setStatus("Escribe un poco más (mínimo 5 letras).", false);
        $("textarea", form).focus();
        return;
      }
      button.disabled = true;
      setStatus("Enviando…");
      try {
        const r = await fetch("api/feedback", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ tipo: data.tipo, mensaje, contacto: data.contacto || "", website: data.website || "" }),
        });
        if (r.status === 429) throw new Error("Enviaste varios mensajes seguidos. Prueba de nuevo en unos minutos.");
        const body = await r.json().catch(() => ({}));
        if (!r.ok) throw new Error(body.error || "No se pudo enviar. Prueba de nuevo.");
        form.reset();
        setStatus("¡Gracias! Recibimos tu mensaje.", true);
      } catch (err) {
        setStatus(err.message || "No se pudo enviar. Revisa tu conexión.", false);
      } finally {
        button.disabled = false;
      }
    });
  }
})();
