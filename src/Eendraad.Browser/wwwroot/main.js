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
    });
};
globalThis.eendraadStore = {
    list: async () => JSON.stringify(await run('readonly', s => s.getAllKeys())),
    get: async key => (await run('readonly', s => s.get(key))) ?? '',
    set: async (key, base64) => { await run('readwrite', s => s.put(base64, key)); },
    remove: async key => { await run('readwrite', s => s.delete(key)); },
};

const dotnetRuntime = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

const config = dotnetRuntime.getConfig();

await dotnetRuntime.runMain(config.mainAssemblyName, [globalThis.location.href]);
