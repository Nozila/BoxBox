// Keeps the shell of the panel, so that it opens at once and can say when the computer is off. What the computer answers is never kept here. It also shows the notices, which arrive closed and are opened by the browser.
const C='box-qPDKZlLa',F=['./','rede.js','app.js','app.css','icon-192.png','app.webmanifest'].map(x=>new URL(x,location).pathname);
addEventListener('install',e=>e.waitUntil(caches.open(C).then(c=>c.addAll(F)).then(()=>skipWaiting())));
addEventListener('activate',e=>e.waitUntil(caches.keys().then(k=>Promise.all(k.filter(n=>n!==C).map(n=>caches.delete(n)))).then(()=>clients.claim())));
addEventListener('fetch',e=>{const u=new URL(e.request.url);if(e.request.method!=='GET'||u.origin!==location.origin||u.pathname.startsWith('/api/')||!F.includes(u.pathname))return;e.respondWith(fetch(e.request).then(r=>{if(r.ok){const c=r.clone();e.waitUntil(caches.open(C).then(x=>x.put(u.pathname,c)))}return r}).catch(()=>caches.match(u.pathname)))});
addEventListener('push',e=>{let d={};try{d=e.data.json()}catch{}e.waitUntil(registration.showNotification(d.t||'Box Box',{body:d.b||'Tem um aviso para você.',icon:'icon-192.png',badge:'icon-96.png',lang:'pt-BR'}))});
addEventListener('notificationclick',e=>{e.notification.close();e.waitUntil(clients.matchAll({type:'window',includeUncontrolled:true}).then(l=>l.length?l[0].focus():clients.openWindow('./')))});
