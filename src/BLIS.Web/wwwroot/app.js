window.blis = {
    getItem: (k) => localStorage.getItem(k),
    setItem: (k, v) => localStorage.setItem(k, v),
    submitForm: (id) => document.getElementById(id)?.submit(),
    downloadFile: async (fileName, contentType, streamRef) => {
        const buffer = await streamRef.arrayBuffer();
        const blob = new Blob([buffer], { type: contentType });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url; a.download = fileName ?? 'download';
        document.body.appendChild(a); a.click(); a.remove();
        URL.revokeObjectURL(url);
    }
};

/* ---------- 4x6 photo cropper (no external libraries) ---------- */
window.blis.cropper = (function () {
    let result = null;
    const W = 400, H = 600; // output 4:6 portrait

    function open(dotnetRef, title, okText, cancelText) {
        const input = document.createElement('input');
        input.type = 'file'; input.accept = 'image/*';
        input.onchange = () => { if (input.files && input.files[0]) show(input.files[0], dotnetRef, title, okText, cancelText); };
        input.click();
    }

    function show(file, dotnetRef, title, okText, cancelText) {
        const url = URL.createObjectURL(file);
        const img = new Image();
        img.onload = () => {
            const overlay = document.createElement('div');
            overlay.style.cssText = 'position:fixed;inset:0;background:rgba(15,23,42,.8);z-index:3000;display:flex;align-items:center;justify-content:center;padding:12px';
            const box = document.createElement('div');
            box.style.cssText = 'background:#fff;border-radius:16px;padding:18px;max-width:420px;width:100%;text-align:center;font-family:inherit;color:#111';
            const vw = Math.min(260, window.innerWidth - 80), vh = vw * 1.5;
            box.innerHTML = `<div style="font-weight:700;margin-bottom:8px">${title}</div>
                <div class="crop-view" style="position:relative;width:${vw}px;height:${vh}px;margin:0 auto;overflow:hidden;border-radius:8px;background:#e5e7eb;touch-action:none;cursor:grab;outline:3px solid #2563EB"></div>
                <input type="range" class="crop-zoom" min="1" max="4" step="0.01" value="1" style="width:${vw}px;margin:12px 0">
                <div style="display:flex;gap:8px;justify-content:center">
                  <button class="crop-cancel" style="padding:9px 18px;border-radius:8px;border:1px solid #cbd5e1;background:#fff;cursor:pointer;font-family:inherit">${cancelText}</button>
                  <button class="crop-ok" style="padding:9px 18px;border-radius:8px;border:0;background:#2563EB;color:#fff;font-weight:600;cursor:pointer;font-family:inherit">${okText}</button>
                </div>`;
            overlay.appendChild(box); document.body.appendChild(overlay);
            const view = box.querySelector('.crop-view'), zoom = box.querySelector('.crop-zoom');
            const el = img; el.style.cssText = 'position:absolute;left:0;top:0;user-select:none;pointer-events:none;max-width:none';
            view.appendChild(el);
            const base = Math.max(vw / img.naturalWidth, vh / img.naturalHeight); // cover
            let scale = base, x = (vw - img.naturalWidth * scale) / 2, y = (vh - img.naturalHeight * scale) / 2;
            function clamp() {
                const w = img.naturalWidth * scale, h = img.naturalHeight * scale;
                x = Math.min(0, Math.max(vw - w, x)); y = Math.min(0, Math.max(vh - h, y));
            }
            function draw() { clamp(); el.style.width = img.naturalWidth * scale + 'px'; el.style.height = img.naturalHeight * scale + 'px'; el.style.left = x + 'px'; el.style.top = y + 'px'; }
            draw();
            zoom.oninput = () => {
                const cx = vw / 2, cy = vh / 2, old = scale;
                scale = base * parseFloat(zoom.value);
                x = cx - (cx - x) * scale / old; y = cy - (cy - y) * scale / old; draw();
            };
            let drag = null;
            view.onpointerdown = e => { drag = { sx: e.clientX, sy: e.clientY, x, y }; view.setPointerCapture(e.pointerId); };
            view.onpointermove = e => { if (!drag) return; x = drag.x + e.clientX - drag.sx; y = drag.y + e.clientY - drag.sy; draw(); };
            view.onpointerup = () => drag = null;
            const close = () => { overlay.remove(); URL.revokeObjectURL(url); };
            box.querySelector('.crop-cancel').onclick = close;
            box.querySelector('.crop-ok').onclick = () => {
                const c = document.createElement('canvas'); c.width = W; c.height = H;
                const ctx = c.getContext('2d'); ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
                const k = W / vw;
                ctx.drawImage(img, x * k, y * k, img.naturalWidth * scale * k, img.naturalHeight * scale * k);
                c.toBlob(async b => {
                    result = new Uint8Array(await b.arrayBuffer());
                    close();
                    await dotnetRef.invokeMethodAsync('OnCropped');
                }, 'image/jpeg', 0.9);
            };
        };
        img.src = url;
    }

    function take() { const r = result; result = null; return r; }
    return { open, take };
})();

// ---- Installable app (PWA): desktop icon + own window ----
if ('serviceWorker' in navigator) {
    window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => { }));
}
(function () {
    let deferred = null;
    window.addEventListener('beforeinstallprompt', e => {
        e.preventDefault();
        deferred = e;
        if (document.getElementById('bis-install') || localStorage.getItem('blis.installHidden')) return;
        const b = document.createElement('div');
        b.id = 'bis-install';
        b.className = 'no-print';
        b.style.cssText = 'position:fixed;right:16px;bottom:16px;z-index:3000;display:flex;align-items:center;gap:6px;background:#0B3B5C;color:#fff;border-bottom:3px solid #C9A227;border-radius:10px;padding:8px 10px;box-shadow:0 4px 14px rgba(0,0,0,.3);font-family:inherit;font-size:14px';
        b.innerHTML = '<img src="/icons/icon-192.png" style="width:28px;height:28px" alt=""/>'
            + '<button id="bis-install-go" style="background:#C9A227;color:#082A42;border:0;border-radius:6px;padding:6px 12px;font-weight:700;cursor:pointer;font-family:inherit">ដំឡើងកម្មវិធី / Install app</button>'
            + '<button id="bis-install-x" title="Close" style="background:none;border:0;color:#fff;font-size:18px;cursor:pointer">×</button>';
        document.body.appendChild(b);
        document.getElementById('bis-install-go').onclick = async () => {
            b.remove();
            if (!deferred) return;
            deferred.prompt();
            await deferred.userChoice;
            deferred = null;
        };
        document.getElementById('bis-install-x').onclick = () => { b.remove(); localStorage.setItem('blis.installHidden', '1'); };
    });
    window.addEventListener('appinstalled', () => { const b = document.getElementById('bis-install'); if (b) b.remove(); });
})();

/* ---------- GPS position for teacher check-in ---------- */
window.blis.getLocation = function () {
    return new Promise((resolve) => {
        if (!navigator.geolocation) { resolve({ error: 'unsupported' }); return; }
        navigator.geolocation.getCurrentPosition(
            (p) => resolve({ latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy || 0 }),
            (e) => resolve({ error: e.code === 1 ? 'denied' : e.code === 3 ? 'timeout' : 'unavailable' }),
            { enableHighAccuracy: true, timeout: 20000, maximumAge: 0 });
    });
};
