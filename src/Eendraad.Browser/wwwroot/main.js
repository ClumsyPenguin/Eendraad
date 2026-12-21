import { dotnet } from './_framework/dotnet.js'

const is_browser = typeof window != "undefined";
if (!is_browser) throw new Error(`Expected to be running in a browser`);

// used by the application to hand a finished file to the user
globalThis.eendraadDownload = (name, bytes) => {
    const url = URL.createObjectURL(new Blob([bytes]));
    const a = document.createElement('a');
    a.href = url; a.download = name; a.style.display = 'none';
    document.body.appendChild(a); a.click(); a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
};

// a small key-value store in IndexedDB, used to keep the program's files between visits
const openStore = () => new Promise((resolve, reject) => {
    const request = indexedDB.open('eendraad', 1);
    request.onupgradeneeded = () => request.result.createObjectStore('files');
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
});
const run = async (mode, fn) => {
    const db = await openStore();
    return new Promise((resolve, reject) => {
        const tx = db.transaction('files', mode);
        const result = fn(tx.objectStore('files'));
        tx.oncomplete = () => { db.close(); resolve(result && 'result' in result ? result.result : undefined); };
        tx.onerror = () => { db.close(); reject(tx.error); };
        tx.onabort = () => { db.close(); reject(tx.error ?? new Error('storage aborted')); };        // a full storage aborts without an error event
    });
};
globalThis.eendraadStore = {
    list: async () => JSON.stringify(await run('readonly', s => s.getAllKeys())),
    get: async key => (await run('readonly', s => s.get(key))) ?? '',
    set: async (key, base64) => { await run('readwrite', s => s.put(base64, key)); },
    remove: async key => { await run('readwrite', s => s.delete(key)); },
};

// reads page 1 of a PDF (an architect's plan) and returns it as a PNG, base64 encoded; pdf.js is loaded the first time it is needed
let pdfjs;
globalThis.eendraadPdfToPng = async (bytes, maxSide) => {
    pdfjs ??= await import('./pdfjs/pdf.min.mjs');
    pdfjs.GlobalWorkerOptions.workerSrc = new URL('./pdfjs/pdf.worker.min.mjs', import.meta.url).href;
    const task = pdfjs.getDocument({ data: new Uint8Array(bytes) });
    const doc = await task.promise;
    try {
        const page = await doc.getPage(1);
        const natural = page.getViewport({ scale: 1 });
        const scale = Math.min(4, maxSide / Math.max(natural.width, natural.height));
        const viewport = page.getViewport({ scale });
        const canvas = document.createElement('canvas');
        canvas.width = Math.ceil(viewport.width); canvas.height = Math.ceil(viewport.height);
        const context = canvas.getContext('2d');
        context.fillStyle = 'white'; context.fillRect(0, 0, canvas.width, canvas.height);        // paper is white, not transparent
        await page.render({ canvasContext: context, canvas, viewport }).promise;
        const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/png'));
        // handed back as base64 text: that is what the .NET interop passes across a promise
        return await new Promise(resolve => { const reader = new FileReader(); reader.onload = () => resolve(String(reader.result).split(',')[1]); reader.readAsDataURL(blob); });
    } finally { await task.destroy(); }
};

// Offline support (installable app). Not while developing on localhost, where a cache only gets in the way; ?sw=1 turns it on there for testing.
{
    const local = ['localhost', '127.0.0.1', '[::1]'].includes(location.hostname);
    if ('serviceWorker' in navigator && (!local || new URLSearchParams(location.search).has('sw')))
        navigator.serviceWorker.register('./service-worker.js').catch(e => console.warn('service worker not registered', e));
}

// The runtime files are fetched before the worker controls the page on a first visit. Once the runtime is up, hand the worker the list of
// what was loaded so it can keep a copy, and the app also starts offline the next time.
function cacheLoadedFiles() {
    if (!('serviceWorker' in navigator)) return;
    navigator.serviceWorker.ready.then(reg => reg.active?.postMessage({ type: 'cache-loaded', urls: performance.getEntriesByType('resource').map(e => e.name) }));
}

const dotnetRuntime = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

cacheLoadedFiles();
const config = dotnetRuntime.getConfig();

await dotnetRuntime.runMain(config.mainAssemblyName, [globalThis.location.href]);
