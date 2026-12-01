// Measures what the user waits for: from the click until the component inside `hostId` has rendered
// `readySelector` and then stops changing the DOM. The time shown is the last DOM change; the measurement
// ends 1.5 s after the last change once the content is there.
window.perfWatch = function (hostId, outId, readySelector) {
    const host = document.getElementById(hostId);
    const out = document.getElementById(outId);
    if (!host || !out) return;
    if (host._perfObserver) host._perfObserver.disconnect();
    const start = performance.now();
    let last = start, quiet;
    out.textContent = 'rendering…';
    delete out.dataset.ms;
    const tick = () => {
        clearTimeout(quiet);
        quiet = setTimeout(() => {
            if (readySelector && !host.querySelector(readySelector)) { tick(); return; }
            observer.disconnect();
            out.textContent = (last - start).toFixed(0) + ' ms';
            out.dataset.ms = Math.round(last - start);
        }, 1500);
    };
    const observer = new MutationObserver(() => { last = performance.now(); tick(); });
    observer.observe(host, { childList: true, subtree: true, attributes: true, characterData: true });
    host._perfObserver = observer;
    tick();
};
