globalThis.laststop = {
    address: () => location.origin + location.pathname,
    query: () => decodeURIComponent(location.search + location.hash),
    // Two soft notes, like a train door.
    chime: () => {
        const a = globalThis.laststop.audio ??= new AudioContext();
        [[659, 0], [523, .28]].forEach(([hz, at]) => {
            const o = a.createOscillator(), g = a.createGain(), t = a.currentTime + at;
            o.frequency.value = hz;
            g.gain.setValueAtTime(0, t);
            g.gain.linearRampToValueAtTime(.25, t + .02);
            g.gain.exponentialRampToValueAtTime(.001, t + .7);
            o.connect(g).connect(a.destination);
            o.start(t);
            o.stop(t + .75);
        });
    },
    awake: async on => {
        try {
            if (on) globalThis.laststop.lock = await navigator.wakeLock?.request("screen");
            else await globalThis.laststop.lock?.release();
        } catch { /* a phone low on battery may refuse */ }
    }
};
