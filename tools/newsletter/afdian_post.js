// Afdian article steps for the Chinese newsletter, run one step at a time in the article editor
// (afdian.com/edit/article: New Post, then Article) with the browser tool's javascript_exec.
// Used on 2026-12-01. The editor is Froala v2 (jQuery). Afdian may change its page: check each
// result before the next step. Never press Publish for the maintainer; he publishes.
//
// Return values: the browser tool blocks a result that holds a URL with a query string. Return
// counts and path parts, not whole URLs.

// ---- Step 1: stop the browser's page translator, and get the editor.
// Edge's translator rewrote the whole editor body into English (_msthash attributes) once. Run
// this before any text goes in, and check for _msthash after step 5.
document.documentElement.setAttribute('translate', 'no');
document.documentElement.classList.add('notranslate');
document.body.setAttribute('translate', 'no');
document.body.classList.add('notranslate');
window.__claudeEd = (window.jQuery || window.$)(document.querySelector('.fr-box').parentElement).data('froala.editor');
window.__claudeEd.el.setAttribute('translate', 'no');
window.__claudeEd.el.classList.add('notranslate');

// ---- Step 2: a private file input that holds the local files for the later steps.
// Then give the browser tool's file_upload this input (find "hidden file input claude-files"),
// in calls of at most 10 MB each: upload_jpg/*.jpg, afdian_body.html and cover_2x1.jpg.
(() => {
  let i = document.getElementById('claude-files');
  if (!i) {
    i = document.createElement('input');
    i.type = 'file'; i.multiple = true; i.id = 'claude-files'; i.style.display = 'none';
    document.body.appendChild(i);
  }
  window.__cf = [];
  i.onchange = () => { for (const f of i.files) window.__cf.push(f); };
  return 'listening';
})();

// ---- Step 3: upload each picture to Afdian's image store through the editor.
// Six pictures per call keeps a call inside the tool's time limit. Each URL carries the picture's
// size (w1200_h2612 and so on): compare it with the graphic.
async function uploadPictures(names) {
  const ed = window.__claudeEd;
  window.__urls = window.__urls || {};
  for (const name of names) {
    const f = window.__cf.find(x => x.name === name);
    ed.events.focus(); ed.selection.setAtEnd(ed.el); ed.selection.restore();
    const before = [...ed.el.querySelectorAll('img')].map(i => i.src);
    ed.image.upload([f]);
    let src = null;
    for (let k = 0; k < 80 && !src; k++) {
      await new Promise(r => setTimeout(r, 400));
      const fresh = [...ed.el.querySelectorAll('img')].filter(i => /^https?:/.test(i.src) && !before.includes(i.src));
      if (fresh.length && !ed.el.querySelector('.is-uploading')) src = fresh[0].src;
    }
    window.__urls[name.slice(0, 2)] = src;
  }
  return Object.keys(window.__urls).sort().map(k => k + ' ' + (window.__urls[k] ? window.__urls[k].split('/common/')[1].split('?')[0] : 'FAILED'));
}
// uploadPictures(['01_devbuild.jpg', '02_roles_1.jpg', ...]);

// ---- Step 4: put in the body and the title. The ?imageView2 part is cut, so the page shows the
// full 1200 px picture. The body replaces the test pictures that step 3 left in the editor.
async function setBodyAndTitle(title) {
  const ed = window.__claudeEd;
  let body = await window.__cf.find(x => x.name === 'afdian_body.html').text();
  const missing = [];
  body = body.replace(/<p>\{\{IMG:(\d\d)\}\}<\/p>/g, (m, n) => {
    const u = window.__urls[n];
    if (!u) { missing.push(n); return m; }
    return '<p><img class="fr-fil fr-dib" src="' + u.split('?')[0] + '"></p>';
  });
  ed.html.set(body); ed.undo.saveStep(); ed.events.trigger('contentChanged');
  const t = document.querySelector('input.tit-input');
  Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(t, title);
  t.dispatchEvent(new Event('input', { bubbles: true }));
  t.dispatchEvent(new Event('change', { bubbles: true }));
  return { missing, imgs: ed.el.querySelectorAll('img').length, title: t.value };
}

// ---- Step 5: prove the body. Compare with the same count and hash of afdian_body.html made in
// Python (tags and {{IMG:NN}} removed, all white space removed). Read window.__hh in a second call.
(() => {
  const t = document.querySelector('.fr-element').textContent.replace(/\s+/g, '');
  crypto.subtle.digest('SHA-256', new TextEncoder().encode(t)).then(h => {
    window.__hh = t.length + ' ' + [...new Uint8Array(h)].map(b => b.toString(16).padStart(2, '0')).join('').slice(0, 16);
  });
  return 'translated nodes: ' + document.querySelector('.fr-element').querySelectorAll('[_msthash]').length;
})();

// ---- Step 6: the cover. The file_upload tool can fill the cover input, but the page's upload
// component does not see it. Put the file in through a DataTransfer and send a change event.
(() => {
  const f = window.__cf.filter(x => x.name === 'cover_2x1.jpg').pop();
  const inp = document.querySelector('.upload-banner-box input[type=file]');
  const dt = new DataTransfer(); dt.items.add(f);
  inp.files = dt.files;
  inp.dispatchEvent(new Event('change', { bubbles: true }));
  return 'sent ' + f.size;
})();

// ---- Step 7: the plan. Open "Select a plan" and choose Public by hand or by a click; the panel
// must then show "Public". Then remove the private input:
// document.getElementById('claude-files')?.remove(); delete window.__cf;
